using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Paramorph.Identity.Models;
using Paramorph.Identity.Services;
using Paramorph.Identity.Utils;

namespace Paramorph.Identity.Routes;

/// <summary>Sign-up, the links that set a password, and deleting the account.</summary>
internal static class AccountRoutes
{
    /// <summary>Adds the routes.</summary>
    /// <param name="api">The group of all routes of this repo.</param>
    internal static void Map(IEndpointRouteBuilder api)
    {
        api.MapPost("/accounts", SignUpAsync)
            .AllowAnonymous()
            .AddEndpointFilter(new VisitorLimitFilter(VisitorLimit.NewAccount))
            .AddEndpointFilter(new VisitorLimitFilter(VisitorLimit.Email));
        api.MapDelete("/accounts/current", DeleteAsync);
        api.MapPost("/password-reset-links", SendPasswordLinkAsync)
            .AllowAnonymous()
            .AddEndpointFilter(new VisitorLimitFilter(VisitorLimit.Email));
        api.MapPost("/password-resets", SetPasswordAsync)
            .AllowAnonymous()
            .AddEndpointFilter(new VisitorLimitFilter(VisitorLimit.SignIn));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(
        HttpContext httpContext,
        AccountDeletionService service,
        SessionAge sessionAge,
        UserManager<Account> userManager)
    {
        Account? account = await userManager.GetUserAsync(httpContext.User);
        if (account is null || !await sessionAge.IsRecentAsync(httpContext))
        {
            return ApiProblem.SignInAgain();
        }

        return await service.TryDeleteAsync(account) ? TypedResults.NoContent() : ApiProblem.ChangedMeanwhile();
    }

    private static async Task<Results<Accepted, ProblemHttpResult>> SendPasswordLinkAsync(
        EmailRequest request, PasswordLinkService service, CancellationToken cancellationToken) =>
        EmailAddressReader.IsAddress(request.Email)
            ? ShapeLinkAnswer(await service.SendPasswordLinkAsync(request.Email!, cancellationToken))
            : ApiProblem.RequestNotValid();

    private static async Task<Results<NoContent, ProblemHttpResult>> SetPasswordAsync(
        PasswordResetRequest request, PasswordLinkService service, CancellationToken cancellationToken)
    {
        bool isComplete = EmailAddressReader.IsAddress(request.Email)
            && request.Password is not null && request.Token is not null;
        if (!isComplete)
        {
            return ApiProblem.RequestNotValid();
        }

        PasswordResetStatus status = await service.SetPasswordAsync(
            request.Email!, request.Token!, request.Password!, cancellationToken);
        return status switch
        {
            PasswordResetStatus.LinkNotValid => ApiProblem.LinkNotValid(),
            PasswordResetStatus.PasswordNotAllowed => ApiProblem.PasswordNotAllowed(),
            PasswordResetStatus.PasswordSet => TypedResults.NoContent(),
            _ => throw new InvalidOperationException($"No answer for {status}."),
        };
    }

    private static Results<Accepted, ProblemHttpResult> ShapeLinkAnswer(LinkRequestStatus status) =>
        status == LinkRequestStatus.EmailPaused
            ? ApiProblem.EmailPaused()
            : TypedResults.Accepted((string?)null);

    private static async Task<Results<Accepted, ProblemHttpResult>> SignUpAsync(
        EmailRequest request, PasswordLinkService service, CancellationToken cancellationToken) =>
        EmailAddressReader.IsAddress(request.Email)
            ? ShapeLinkAnswer(await service.SendSignUpLinkAsync(request.Email!, cancellationToken))
            : ApiProblem.RequestNotValid();
}
