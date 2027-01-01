using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Paramorph.Identity.Models;
using Paramorph.Identity.Services;
using Paramorph.Identity.Utils;

namespace Paramorph.Identity.Routes;

/// <summary>Sign-in with email, sign-out, and the state that the app shows.</summary>
internal static class SessionRoutes
{
    /// <summary>Adds the routes.</summary>
    /// <param name="api">The group of all routes of this repo.</param>
    internal static void Map(IEndpointRouteBuilder api)
    {
        api.MapPost("/sessions", SignInAsync)
            .AllowAnonymous()
            .AddEndpointFilter(new VisitorLimitFilter(VisitorLimit.SignIn));
        api.MapDelete("/sessions", SignOutEverywhereAsync);
        api.MapGet("/sessions/current", ReadStateAsync).AllowAnonymous();
        api.MapDelete("/sessions/current", SignOutAsync).AllowAnonymous();
    }

    private static async Task<Ok<SessionState>> ReadStateAsync(
        IAntiforgery antiforgery,
        HttpContext httpContext,
        IdentitySettings settings,
        SignInMethodReader signInMethodReader,
        UserManager<Account> userManager)
    {
        Account? account = await userManager.GetUserAsync(httpContext.User);
        SessionAccount? sessionAccount = account is null
            ? null
            : new SessionAccount(account.Email!, await signInMethodReader.ReadAsync(account));
        string csrfToken = antiforgery.GetAndStoreTokens(httpContext).RequestToken
            ?? throw new InvalidOperationException("The framework made no CSRF token.");
        return TypedResults.Ok(new SessionState(
            sessionAccount, csrfToken, ExternalProviders.ReadOffered(settings), settings.StaffContactEmail));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> SignInAsync(
        SignInRequest request, SignInService service, CancellationToken cancellationToken)
    {
        bool isReadable = EmailAddressReader.IsAddress(request.Email)
            && request.Password is { Length: <= PasswordRules.MaxLength };
        if (!isReadable)
        {
            return ApiProblem.RequestNotValid();
        }

        SignInStatus status = await service.SignInAsync(request.Email!, request.Password!, cancellationToken);
        return status switch
        {
            SignInStatus.Failed => ApiProblem.SignInFailed(),
            SignInStatus.SignedIn => TypedResults.NoContent(),
            SignInStatus.TooManyRequests => ApiProblem.TooManyRequests(),
            _ => throw new InvalidOperationException($"No answer for {status}."),
        };
    }

    private static async Task<NoContent> SignOutAsync(SignInService service)
    {
        await service.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> SignOutEverywhereAsync(
        HttpContext httpContext, SignInService service, UserManager<Account> userManager)
    {
        Account? account = await userManager.GetUserAsync(httpContext.User);
        if (account is null)
        {
            return ApiProblem.SignInNeeded();
        }

        await service.SignOutEverywhereAsync(account);
        return TypedResults.NoContent();
    }
}
