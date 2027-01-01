using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Routes;

/// <summary>
/// Marks the routes that are opened in a small window, and sends that window to the app's closing page. The app
/// cannot read the window, so an answer in JSON would stay on the screen and never arrive.
/// </summary>
internal sealed class SmallWindow : IEndpointFilter
{
    /// <summary>The result for everything that has no name of its own.</summary>
    internal const string FailedResult = "failed";

    private const string ClosingPage = "signed-in.html";

    // The codes that the closing page knows. Any other refusal is "failed".
    private static readonly HashSet<string> _knownCodes =
        ["request-not-trusted", "sign-in-again", "too-many-requests", "unavailable"];

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        object? answer = await next(context);
        object? plainAnswer = answer is INestedHttpResult nested ? nested.Result : answer;
        return plainAnswer is ProblemHttpResult problem ? ShapeRefusal(context.HttpContext, problem) : answer;
    }

    /// <summary>Shapes a refusal for the route it belongs to.</summary>
    /// <param name="httpContext">The request.</param>
    /// <param name="endpoint">The route, or null when none was found.</param>
    /// <param name="problem">The refusal.</param>
    /// <returns>The way to the closing page for a small window, otherwise the refusal itself.</returns>
    internal static IResult ShapeRefusal(HttpContext httpContext, Endpoint? endpoint, ProblemHttpResult problem) =>
        endpoint?.Metadata.GetMetadata<SmallWindow>() is null ? problem : ShapeRefusal(httpContext, problem);

    /// <summary>Writes the address of the closing page.</summary>
    /// <param name="settings">The settings, which hold the app's address.</param>
    /// <param name="result">One of the fixed results.</param>
    /// <param name="signInMethods">The ways in to name, or nothing.</param>
    /// <returns>The address.</returns>
    internal static string WriteClosingUrl(
        IdentitySettings settings, string result, IReadOnlyCollection<string>? signInMethods = null)
    {
        string methods = signInMethods is { Count: > 0 } ? $"&methods={string.Join(',', signInMethods)}" : string.Empty;
        return $"{settings.AppUrl}{ClosingPage}#result={result}{methods}";
    }

    private static RedirectHttpResult ShapeRefusal(HttpContext httpContext, ProblemHttpResult problem)
    {
        IdentitySettings settings =
            (IdentitySettings)httpContext.RequestServices.GetService(typeof(IdentitySettings))!;
        string code = ApiProblem.ReadCode(problem);
        return TypedResults.Redirect(
            WriteClosingUrl(settings, _knownCodes.Contains(code) ? code : FailedResult));
    }
}
