using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;
using Paramorph.Identity.Routes;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

namespace Paramorph.Identity.Services;

/// <summary>Sets up the way to Google and GitHub and back. The framework protects it with state and PKCE.</summary>
internal static class ExternalProviders
{
    private const string EmailField = "email";
    private static readonly TimeSpan _callTimeout = TimeSpan.FromSeconds(10);

    private static readonly Uri _gitHubEmailsUrl = new("https://api.github.com/user/emails");

    /// <summary>Adds the providers that have settings.</summary>
    /// <param name="authentication">The ways to sign in of the server.</param>
    /// <param name="settings">The settings.</param>
    internal static void Add(AuthenticationBuilder authentication, IdentitySettings settings)
    {
        if (settings.GitHub is not null)
        {
            authentication.AddOAuth(ExternalProvider.GitHub, options => SetGitHub(options, settings.GitHub));
        }

        if (settings.Google is not null)
        {
            authentication.AddGoogle(ExternalProvider.Google, options => SetGoogle(options, settings.Google));
        }
    }

    /// <summary>Reads which providers the login page can offer.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>Their names, in alphabetical order.</returns>
    internal static IReadOnlyList<string> ReadOffered(IdentitySettings settings)
    {
        List<string> providers = [];
        if (settings.GitHub is not null)
        {
            providers.Add(ExternalProvider.GitHub);
        }

        if (settings.Google is not null)
        {
            providers.Add(ExternalProvider.Google);
        }

        return providers;
    }

    private static void AddEmail(OAuthCreatingTicketContext context, string? confirmedEmail)
    {
        if (confirmedEmail is not null)
        {
            context.Identity!.AddClaim(new Claim(ClaimTypes.Email, confirmedEmail));
        }
    }

    private static Task AddGoogleEmailAsync(OAuthCreatingTicketContext context)
    {
        bool isConfirmed = context.User.TryGetProperty("email_verified", out JsonElement isVerified)
            && isVerified.ValueKind == JsonValueKind.True;
        AddEmail(context, isConfirmed ? context.User.GetProperty(EmailField).GetString() : null);
        return Task.CompletedTask;
    }

    private static async Task AddGitHubIdentityAsync(OAuthCreatingTicketContext context)
    {
        using JsonDocument user = await ReadGitHubAsync(context, new Uri(context.Options.UserInformationEndpoint));
        context.RunClaimActions(user.RootElement);

        using JsonDocument emails = await ReadGitHubAsync(context, _gitHubEmailsUrl);
        JsonElement primaryEmail = emails.RootElement.EnumerateArray().FirstOrDefault(
            email => email.GetProperty("primary").GetBoolean() && email.GetProperty("verified").GetBoolean());
        AddEmail(context, primaryEmail.ValueKind == JsonValueKind.Undefined
            ? null
            : primaryEmail.GetProperty(EmailField).GetString());
    }

    private static Task ReturnFailureAsync(RemoteFailureContext context)
    {
        // The message can hold what the provider sent, so only the kind of failure goes to the log.
        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(ExternalProviders))
            .ExternalSignInFailed(context.Scheme.Name, context.Failure?.GetType().Name ?? "unknown");
        IdentitySettings settings = context.HttpContext.RequestServices.GetRequiredService<IdentitySettings>();
        context.Response.Redirect(SmallWindow.WriteClosingUrl(settings, SmallWindow.FailedResult));
        context.HandleResponse();
        return Task.CompletedTask;
    }

    private static async Task<JsonDocument> ReadGitHubAsync(OAuthCreatingTicketContext context, Uri url)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
        using HttpResponseMessage response =
            await context.Backchannel.SendAsync(request, context.HttpContext.RequestAborted);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonDocument>(context.HttpContext.RequestAborted)
            ?? throw new JsonException("GitHub sent an empty answer.");
    }

    private static void SetCommon(OAuthOptions options, string provider, ExternalProviderSettings settings)
    {
        options.BackchannelTimeout = _callTimeout;
        options.CallbackPath = $"/api/external-sign-ins/{provider}/callback";
        options.ClientId = settings.ClientId;
        options.ClientSecret = settings.ClientSecret;
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Events.OnRemoteFailure = ReturnFailureAsync;
        options.SignInScheme = IdentityConstants.ExternalScheme;
        options.UsePkce = true;

        // Only the ID and a confirmed address are wanted. Google's package would also read name and picture.
        options.ClaimActions.Clear();
        options.Scope.Clear();
    }

    private static void SetGitHub(OAuthOptions options, ExternalProviderSettings settings)
    {
        SetCommon(options, ExternalProvider.GitHub, settings);
        options.AuthorizationEndpoint = "https://github.com/login/oauth/authorize";
        options.ClaimActions.MapJsonKey(ClaimTypes.NameIdentifier, "id");
        options.Events.OnCreatingTicket = AddGitHubIdentityAsync;
        options.Scope.Add("user:email");
        options.TokenEndpoint = "https://github.com/login/oauth/access_token";
        options.UserInformationEndpoint = "https://api.github.com/user";
    }

    private static void SetGoogle(OAuthOptions options, ExternalProviderSettings settings)
    {
        SetCommon(options, ExternalProvider.Google, settings);
        options.ClaimActions.MapJsonKey(ClaimTypes.NameIdentifier, "sub");
        options.Events.OnCreatingTicket = AddGoogleEmailAsync;
        options.Scope.Add("email");
        options.Scope.Add("openid");
    }
}
