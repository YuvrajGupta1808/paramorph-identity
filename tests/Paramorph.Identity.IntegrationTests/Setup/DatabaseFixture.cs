using Npgsql;
using Paramorph.Identity.IntegrationTests.Setup;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(DatabaseFixture))]

namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>One PostgreSQL for all tests. Each test gets a database of its own, copied from one with all tables.</summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private const string AppPassword = "test-app-password-not-real";
    private const string MigrationsPassword = "test-migrations-password-not-real";
    private const string TemplateDatabase = "template_with_tables";

    // PostgreSQL copies a template for one connection at a time.
    private readonly SemaphoreSlim _copying = new(1);
    private readonly PostgreSqlContainer _server = new PostgreSqlBuilder("postgres:17-alpine")
        .WithCommand("-c", "max_connections=400")
        .Build();

    public async ValueTask DisposeAsync()
    {
        _copying.Dispose();
        await _server.DisposeAsync();
    }

    public async ValueTask InitializeAsync()
    {
        await _server.StartAsync();
        await ExecuteAsAdministratorAsync("postgres", $"CREATE DATABASE {TemplateDatabase}");
        string createUsers = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "create-users.sql"));
        await ExecuteAsAdministratorAsync(TemplateDatabase, createUsers
            .Replace("SERVER_APP_PASSWORD", AppPassword, StringComparison.Ordinal)
            .Replace("SERVER_MIGRATIONS_PASSWORD", MigrationsPassword, StringComparison.Ordinal));
        await IdentityPipeline.MigrateAsync(
            Connect(TemplateDatabase, "server_migrations", MigrationsPassword), CancellationToken.None);
        NpgsqlConnection.ClearAllPools();
    }

    /// <summary>Makes a database with all tables and no rows.</summary>
    /// <returns>Its name.</returns>
    internal async Task<string> CreateDatabaseAsync()
    {
        string name = $"test_{Guid.CreateVersion7():N}";
        await _copying.WaitAsync();
        try
        {
            await ExecuteAsAdministratorAsync("postgres", $"CREATE DATABASE {name} TEMPLATE {TemplateDatabase}");
        }
        finally
        {
            _copying.Release();
        }

        return name;
    }

    /// <summary>The connection that the server uses.</summary>
    /// <param name="database">The name of the database.</param>
    /// <returns>The connection string.</returns>
    internal string ConnectAsServer(string database) => Connect(database, "server_app", AppPassword);

    /// <summary>Runs a command with all rights, for what a test has to arrange.</summary>
    /// <param name="database">The name of the database.</param>
    /// <param name="sql">The command.</param>
    /// <returns>The first value that came back.</returns>
    internal async Task<object?> ExecuteAsAdministratorAsync(string database, string sql)
    {
        NpgsqlConnectionStringBuilder connection = new(_server.GetConnectionString())
        {
            Database = database,
            Pooling = false,
        };
        await using NpgsqlConnection administrator = new(connection.ConnectionString);
        await administrator.OpenAsync();
        await using NpgsqlCommand command = new(sql, administrator);
        return await command.ExecuteScalarAsync();
    }

    private string Connect(string database, string user, string password) =>
        new NpgsqlConnectionStringBuilder(_server.GetConnectionString())
        {
            Database = database,
            Password = password,
            Username = user,
        }.ConnectionString;
}
