using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Paramorph.Identity.Routes;

/// <summary>Answers for a body that cannot be read and for a database that is away. The server answers for the rest.</summary>
internal sealed partial class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemHttpResult? problem = ShapeProblem(exception);
        if (problem is null)
        {
            return false;
        }

        Endpoint? endpoint = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint;
        await SmallWindow.ShapeRefusal(httpContext, endpoint, problem).ExecuteAsync(httpContext);
        return true;
    }

    private static bool IsDatabaseAway(Exception? exception) => exception switch
    {
        null => false,
        PostgresException refusal => refusal.IsTransient,
        NpgsqlException => true,
        _ => IsDatabaseAway(exception.InnerException),
    };

    [LoggerMessage(LogLevel.Error, "The database could not be reached: {ExceptionType}")]
    private static partial void LogDatabaseAway(ILogger logger, string exceptionType);

    private ProblemHttpResult? ShapeProblem(Exception exception)
    {
        if (exception is BadHttpRequestException badRequest)
        {
            return ApiProblem.RequestNotValid(badRequest.StatusCode);
        }

        if (!IsDatabaseAway(exception))
        {
            return null;
        }

        LogDatabaseAway(logger, exception.GetType().Name);
        return ApiProblem.Unavailable();
    }
}
