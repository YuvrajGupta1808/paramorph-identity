using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Paramorph.Identity.Repositories;

/// <summary>Sets how the program talks to PostgreSQL, the same for the server and the migrations.</summary>
internal static class DatabaseConnector
{
    private const int CommandTimeoutSeconds = 5;
    private const int ConnectTimeoutSeconds = 3;

    // The smallest database at Google allows 25, and four copies of the server can run during a release.
    private const int MaxConnectionsPerServer = 5;

    private const int MaxRetries = 1;
    private const string MigrationsTable = "migrations";
    private static readonly TimeSpan _longestRetryDelay = TimeSpan.FromSeconds(1);

    /// <summary>Connects the tables to a database.</summary>
    /// <param name="options">The options to fill.</param>
    /// <param name="connection">The connection string of a user of this database.</param>
    internal static void Connect(DbContextOptionsBuilder options, string connection)
    {
        NpgsqlConnectionStringBuilder limitedConnection = new(connection)
        {
            CommandTimeout = CommandTimeoutSeconds,
            MaxPoolSize = MaxConnectionsPerServer,
            Timeout = ConnectTimeoutSeconds,
        };
        options.UseNpgsql(limitedConnection.ConnectionString, database => database
            .EnableRetryOnFailure(MaxRetries, _longestRetryDelay, errorCodesToAdd: null)
            .MigrationsHistoryTable(MigrationsTable, AccountDbContext.SchemaName));
    }
}
