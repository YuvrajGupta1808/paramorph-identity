using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Paramorph.Identity.Credits;
using Paramorph.Identity.Models;
using Paramorph.Identity.Repositories;
using Paramorph.Identity.Routes;
using Paramorph.Identity.Services;
using Paramorph.Identity.Utils;

namespace Paramorph.Identity;

/// <summary>Adds sign-in to a server.</summary>
public static class IdentityServices
{
    /// <summary>The name of the rule that lets only the app call the API from another address.</summary>
    internal const string AppOriginPolicy = "paramorph-app";

    /// <summary>The header that carries the CSRF token.</summary>
    internal const string CsrfHeader = "X-CSRF-TOKEN";

    private const string ApplicationName = "paramorph";
    private const string CsrfCookie = "__Host-paramorph-csrf";
    private const string CsrfFormField = "csrfToken";
    private const string ExternalCookie = "__Host-paramorph-external";

    // OWASP's number for PBKDF2 with HMAC-SHA512, which Identity uses. Its own default is 100,000.
    private const int PasswordHashRounds = 220_000;

    private const string SessionCookie = "__Host-paramorph-session";
    private static readonly TimeSpan _externalLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan _sessionLifetime = TimeSpan.FromDays(14);

    /// <summary>Registers everything that sign-in needs.</summary>
    /// <param name="services">The services of the server.</param>
    /// <param name="settings">The settings, from <see cref="IdentitySettingsReader"/>.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddParamorphIdentity(
        this IServiceCollection services, IdentitySettings settings)
    {
        services.AddSingleton(settings);
        services.TryAddSingleton(TimeProvider.System);
        services.AddDbContext<AccountDbContext>(
            options => DatabaseConnector.Connect(options, settings.DatabaseConnection));
        AddAccounts(services);
        AddEmails(services, settings);
        AddKeys(services, settings);
        AddRequestRules(services, settings);
        AddWaysIn(services, settings);
        return services;
    }

    private static void AddAccounts(IServiceCollection services)
    {
        services.AddIdentityCore<Account>(SetAccountRules)
            .AddEntityFrameworkStores<AccountDbContext>()
            .AddPasswordValidator<PasswordRules>()
            .AddSignInManager()
            .AddTokenProvider<DataProtectorTokenProvider<Account>>(TokenOptions.DefaultProvider);
        services.Configure<DataProtectionTokenProviderOptions>(
            options => options.TokenLifespan = AccountEmailWriter.LinkLifetime);
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = PasswordHashRounds);
        services.AddScoped<AccountDeletionService>();
        services.AddScoped<AccountRepository>();
        services.AddScoped<CreditRepository>();
        services.AddScoped<EmailSendRepository>();
        services.AddScoped<ExternalSignInService>();
        services.AddScoped<ICreditMeter, CreditMeter>();
        services.AddScoped<PasswordLinkService>();
        services.AddScoped<SessionAccountReader>();
        services.AddScoped<SessionAge>();
        services.AddScoped<SignInMethodReader>();
        services.AddScoped<SignInService>();
        services.AddSingleton<PasswordTurns>();
        services.AddSingleton<ResponsePacer>();
        services.AddSingleton<VisitorLimits>();
    }

    private static void AddEmails(IServiceCollection services, IdentitySettings settings)
    {
        services.AddSingleton<AccountEmailWriter>();
        if (settings.EmailService is null)
        {
            services.AddSingleton<IAccountEmailSender, LogEmailSender>();
            return;
        }

        services.AddSingleton(settings.EmailService);
        services.AddHttpClient<IAccountEmailSender, ResendEmailSender>();
    }

    private static void AddKeys(IServiceCollection services, IdentitySettings settings)
    {
        IDataProtectionBuilder keys = services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToDbContext<AccountDbContext>();
        if (settings.KeyCertificate is not null)
        {
            keys.ProtectKeysWithCertificate(settings.KeyCertificate);
        }
    }

    private static void AddRequestRules(IServiceCollection services, IdentitySettings settings)
    {
        services.AddAntiforgery(options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.Name = CsrfCookie;
            options.Cookie.Path = "/";
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.FormFieldName = CsrfFormField;
            options.HeaderName = CsrfHeader;
        });

        // A route without a setting of its own is closed.
        services.AddAuthorizationBuilder().SetFallbackPolicy(
            new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddCors(options => options.AddPolicy(AppOriginPolicy, policy => policy
            .WithOrigins(settings.AppUrl.GetLeftPart(UriPartial.Authority))
            .WithExposedHeaders("Retry-After")
            .WithHeaders("Content-Type", CsrfHeader)
            .WithMethods(HttpMethods.Delete, HttpMethods.Get, HttpMethods.Post)
            .AllowCredentials()));
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddProblemDetails();

        // Otherwise a body that cannot be read would get an empty answer without a code.
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
    }

    private static void AddWaysIn(IServiceCollection services, IdentitySettings settings)
    {
        AuthenticationBuilder authentication = services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme, options =>
            {
                SetCookieRules(options, SessionCookie, _sessionLifetime);
                options.Events.OnRedirectToAccessDenied = AnswerSignInNeededAsync;
                options.Events.OnRedirectToLogin = AnswerSignInNeededAsync;
                options.Events.OnValidatePrincipal = CompareStampAsync;
            })
            .AddCookie(
                IdentityConstants.ExternalScheme,
                options => SetCookieRules(options, ExternalCookie, _externalLifetime));
        ExternalProviders.Add(authentication, settings);
    }

    private static Task AnswerSignInNeededAsync(RedirectContext<CookieAuthenticationOptions> context)
    {
        Endpoint? endpoint = context.HttpContext.GetEndpoint();
        bool isSmallWindow = endpoint?.Metadata.GetMetadata<SmallWindow>() is not null;
        return SmallWindow
            .ShapeRefusal(
                context.HttpContext,
                endpoint,
                isSmallWindow ? ApiProblem.SignInAgain() : ApiProblem.SignInNeeded())
            .ExecuteAsync(context.HttpContext);
    }

    // Compared on every request, so that "sign out everywhere" and a new password work at once. Identity's own
    // SecurityStampValidator needs a cookie for a second step at sign-in, and sends the session cookie again with
    // each answer, which lets a slow one undo a sign-out. So only its comparison is used.
    private static async Task CompareStampAsync(CookieValidatePrincipalContext context)
    {
        SignInManager<Account> signInManager =
            context.HttpContext.RequestServices.GetRequiredService<SignInManager<Account>>();
        if (await signInManager.ValidateSecurityStampAsync(context.Principal) is null)
        {
            context.RejectPrincipal();
        }
    }

    private static void SetAccountRules(IdentityOptions options)
    {
        options.Password.RequireDigit = false;
        options.Password.RequiredLength = PasswordRules.MinLength;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.SignIn.RequireConfirmedEmail = true;
    }

    private static void SetCookieRules(CookieAuthenticationOptions options, string name, TimeSpan lifetime)
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.Name = name;
        options.Cookie.Path = "/";
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.ExpireTimeSpan = lifetime;
        options.SlidingExpiration = false;
    }
}
