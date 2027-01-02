using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Paramorph.Identity.Routes;

/// <summary>The refusals of the API. The app reads the code, and no text of an exception ever gets in.</summary>
internal static class ApiProblem
{
    private const string CodeField = "code";

    /// <summary>The emails of this kind are used up for the day.</summary>
    /// <returns>The answer.</returns>
    internal static ProblemHttpResult EmailPaused() =>
        Create(StatusCodes.Status503ServiceUnavailable, "email-paused");

    /// <summary>The link is wrong, too old, or was used before.</summary>
    /// <returns>The answer.</returns>
    internal static ProblemHttpResult LinkNotValid() => Create(StatusCodes.Status400BadRequest, "link-not-valid");

    /// <summary>The password breaks one of the rules.</summary>
    /// <returns>The answer.</returns>
    internal static ProblemHttpResult PasswordNotAllowed() =>
        Create(StatusCodes.Status400BadRequest, "password-not-allowed");

    /// <summary>The body is not what the route expects.</summary>
    /// <param name="statusCode">400, or 413 for a body that is too large.</param>
    /// <returns>The answer.</returns>
    internal static ProblemHttpResult RequestNotValid(int statusCode = StatusCodes.Status400BadRequest) =>
        Create(statusCode, "request-not-valid");

    /// <summary>The request may come from another site.</summary>
    /// <returns>The answer.</returns>
    internal static ProblemHttpResult RequestNotTrusted() =>
        Create(StatusCodes.Status403Forbidden, "request-not-trusted");

    /// <summary>The address and the password do not open an account. It never says why.</summary>
    /// <returns>The answer.</returns>
    internal static ProblemHttpResult SignInFailed() =>
        Create(StatusCodes.Status401Unauthorized, "sign-in-failed");

    /// <summary>The route is for signed-in people.</summary>
    /// <returns>The answer.</returns>
    internal static ProblemHttpResult SignInNeeded() =>
        Create(StatusCodes.Status401Unauthorized, "sign-in-needed");

    /// <summary>A limit is reached.</summary>
    /// <returns>The answer.</returns>
    internal static ProblemHttpResult TooManyRequests() =>
        Create(StatusCodes.Status429TooManyRequests, "too-many-requests");

    /// <summary>The database is away.</summary>
    /// <returns>The answer.</returns>
    internal static ProblemHttpResult Unavailable() =>
        Create(StatusCodes.Status503ServiceUnavailable, "unavailable");

    private static ProblemHttpResult Create(int statusCode, string code) => TypedResults.Problem(
        statusCode: statusCode, extensions: new Dictionary<string, object?> { [CodeField] = code });
}
