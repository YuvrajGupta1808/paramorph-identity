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

    // A migration may fill a column or build an index on a full table.
    private const int MigrationTimeoutSeconds = 600;

    // A schema of its own, in which the server has no rights. Otherwise a fault in the server could make the next
    // release run old migrations again.
    private const string MigrationsSchema = "identity_migrations";

    private const string MigrationsTable = "migrations";
    private static readonly TimeSpan _longestRetryDelay = TimeSpan.FromSeconds(1);

    /// <summary>Connects the server to its database.</summary>
    /// <param name="options">The options to fill.</param>
    /// <param name="connection">The connection string of the user that reads and writes rows.</param>
    internal static void Connect(DbContextOptionsBuilder options, string connection) =>
        Connect(options, connection, CommandTimeoutSeconds);

    /// <summary>Connects a migration to the database. Its commands may take much longer.</summary>
    /// <param name="options">The options to fill.</param>
    /// <param name="connection">The connection string of the user that may change tables.</param>
    internal static void ConnectForMigrations(DbContextOptionsBuilder options, string connection) =>
        Connect(options, connection, MigrationTimeoutSeconds);

    private static void Connect(DbContextOptionsBuilder options, string connection, int commandTimeoutSeconds)
    {
        NpgsqlConnectionStringBuilder limitedConnection = new(connection)
        {
            CommandTimeout = commandTimeoutSeconds,
            MaxPoolSize = MaxConnectionsPerServer,
            Timeout = ConnectTimeoutSeconds,
        };
        options.UseNpgsql(limitedConnection.ConnectionString, database => database
            .EnableRetryOnFailure(MaxRetries, _longestRetryDelay, errorCodesToAdd: null)
            .MigrationsHistoryTable(MigrationsTable, MigrationsSchema));
    }
}
