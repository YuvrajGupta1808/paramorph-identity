using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Paramorph.Identity.Models;
using Paramorph.Identity.Services;
using Paramorph.Identity.Utils;
using System.Security.Claims;

namespace Paramorph.Identity.Routes;

/// <summary>Sign-in with Google and GitHub, and connecting them to an account.</summary>
internal static class ExternalSignInRoutes
{
    // Kept in the sealed state that travels to the provider and back. It tells a sign-in from a connection.
    private const string ConnectingAccountKey = "paramorph.connecting-account";

    private const string ProviderField = "provider";
    private const string ResultPath = "/api/external-sign-ins/result";

    /// <summary>Adds the routes that the app calls.</summary>
    /// <param name="api">The group of all routes with answers in JSON.</param>
    internal static void Map(IEndpointRouteBuilder api) =>
        api.MapDelete("/external-logins/{provider}", RemoveAsync);

    /// <summary>Adds the routes that are opened in the small window.</summary>
    /// <param name="smallWindow">The group of the routes that end on the closing page.</param>
    internal static void MapSmallWindow(IEndpointRouteBuilder smallWindow)
    {
        smallWindow.MapPost("/external-logins", StartConnectingAsync)
            .AddEndpointFilter(new VisitorLimitFilter(VisitorLimit.SignIn));
        smallWindow.MapPost("/external-sign-ins", StartSignInAsync)
            .AllowAnonymous()
            .AddEndpointFilter(new VisitorLimitFilter(VisitorLimit.SignIn));
        smallWindow.MapGet("/external-sign-ins/result", FinishAsync).AllowAnonymous();
    }

    private static async Task<RedirectHttpResult> FinishAsync(
        HttpContext httpContext,
        ExternalSignInService service,
        IdentitySettings settings,
        SignInManager<Account> signInManager,
        UserManager<Account> userManager,
        CancellationToken cancellationToken)
    {
        ExternalLoginInfo? login = await signInManager.GetExternalLoginInfoAsync();
        await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        ExternalSignInResult result = ExternalSignInResult.From(ExternalSignInStatus.Failed);
        if (login is not null)
        {
            ExternalIdentity identity = new(
                login.LoginProvider, login.ProviderKey, login.Principal.FindFirstValue(ClaimTypes.Email));
            string? connectingAccountId = login.AuthenticationProperties?.GetString(ConnectingAccountKey);
            result = connectingAccountId is null
                ? await service.SignInAsync(
                    identity, VisitorAddressReader.ReadKey(httpContext.Connection.RemoteIpAddress))
                : await ConnectAsync(connectingAccountId, identity);
        }

        return TypedResults.Redirect(
            SmallWindow.WriteClosingUrl(settings, NameResult(result.Status), result.SignInMethods));

        async Task<ExternalSignInResult> ConnectAsync(string accountId, ExternalIdentity identity)
        {
            // The person who comes back has to be the one who started.
            Account? account = await userManager.GetUserAsync(httpContext.User);
            return account?.Id.ToString() == accountId
                ? await service.ConnectAsync(account, identity, cancellationToken)
                : ExternalSignInResult.From(ExternalSignInStatus.Failed);
        }
    }

    private static string NameResult(ExternalSignInStatus status) => status switch
    {
        ExternalSignInStatus.AlreadyUsed => "already-used",
        ExternalSignInStatus.Connected => "connected",
        ExternalSignInStatus.Failed => SmallWindow.FailedResult,
        ExternalSignInStatus.LinkNeeded => "link-needed",
        ExternalSignInStatus.NoVerifiedEmail => "no-verified-email",
        ExternalSignInStatus.SignedIn => "signed-in",
        ExternalSignInStatus.TooManyRequests => "too-many-requests",
        _ => throw new InvalidOperationException($"No result for {status}."),
    };

    private static async Task<string?> ReadProviderAsync(
        HttpRequest request, IdentitySettings settings, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return null;
        }

        IFormCollection form = await request.ReadFormAsync(cancellationToken);
        string? provider = form[ProviderField];
        return provider is not null && ExternalProviders.ReadOffered(settings).Contains(provider) ? provider : null;
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> RemoveAsync(
        string provider,
        HttpContext httpContext,
        ExternalSignInService service,
        SessionAge sessionAge,
        UserManager<Account> userManager,
        CancellationToken cancellationToken)
    {
        if (provider is not (ExternalProvider.GitHub or ExternalProvider.Google))
        {
            return ApiProblem.RequestNotValid();
        }

        Account? account = await userManager.GetUserAsync(httpContext.User);
        if (account is null || !await sessionAge.IsRecentAsync(httpContext))
        {
            return ApiProblem.SignInAgain();
        }

        RemoveLoginStatus status = await service.RemoveAsync(account, provider, cancellationToken);
        switch (status)
        {
            case RemoveLoginStatus.ChangedMeanwhile:
                return ApiProblem.ChangedMeanwhile();
            case RemoveLoginStatus.LastWayIn:
                return ApiProblem.LastWayIn();
            case RemoveLoginStatus.Removed:
                await sessionAge.KeepSessionAsync(httpContext, account);
                return TypedResults.NoContent();
            default:
                throw new InvalidOperationException($"No answer for {status}.");
        }
    }

    private static async Task<Results<ChallengeHttpResult, ProblemHttpResult>> StartConnectingAsync(
        HttpContext httpContext,
        IdentitySettings settings,
        SessionAge sessionAge,
        SignInManager<Account> signInManager,
        UserManager<Account> userManager,
        CancellationToken cancellationToken)
    {
        string? provider = await ReadProviderAsync(httpContext.Request, settings, cancellationToken);
        if (provider is null)
        {
            return ApiProblem.RequestNotValid();
        }

        if (!await sessionAge.IsRecentAsync(httpContext))
        {
            return ApiProblem.SignInAgain();
        }

        AuthenticationProperties properties =
            signInManager.ConfigureExternalAuthenticationProperties(provider, ResultPath);
        properties.SetString(ConnectingAccountKey, userManager.GetUserId(httpContext.User));
        return TypedResults.Challenge(properties, [provider]);
    }

    private static async Task<Results<ChallengeHttpResult, ProblemHttpResult>> StartSignInAsync(
        HttpRequest request,
        IdentitySettings settings,
        SignInManager<Account> signInManager,
        CancellationToken cancellationToken)
    {
        string? provider = await ReadProviderAsync(request, settings, cancellationToken);
        return provider is null
            ? ApiProblem.RequestNotValid()
            : TypedResults.Challenge(
                signInManager.ConfigureExternalAuthenticationProperties(provider, ResultPath), [provider]);
    }
}
