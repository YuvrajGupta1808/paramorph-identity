using Npgsql;

namespace Paramorph.Identity.Repositories;

/// <summary>Tells a database that is away from a mistake in the code.</summary>
internal static class DatabaseFailure
{
    /// <summary>Looks for the reason of a failure.</summary>
    /// <param name="exception">What was thrown. Entity Framework wraps the reason in exceptions of its own.</param>
    /// <returns>True when the database was away, full or too slow.</returns>
    internal static bool IsAway(Exception? exception) => exception switch
    {
        null => false,
        PostgresException refusal => refusal.IsTransient,
        NpgsqlException => true,
        _ => IsAway(exception.InnerException),
    };
}
