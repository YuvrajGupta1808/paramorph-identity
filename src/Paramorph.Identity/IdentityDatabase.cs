using Microsoft.EntityFrameworkCore;
using Paramorph.Identity.Repositories;

namespace Paramorph.Identity;

/// <summary>Keeps the tables of sign-in up to date.</summary>
public static class IdentityDatabase
{
    /// <summary>Changes the tables to what this version needs. It runs before a new version starts.</summary>
    /// <param name="migrationsConnection">The connection of the database user that may change tables.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>A task that ends once the tables are up to date.</returns>
    public static async Task MigrateAsync(string migrationsConnection, CancellationToken cancellationToken)
    {
        DbContextOptionsBuilder<AccountDbContext> options = new();
        DatabaseConnector.ConnectForMigrations(options, migrationsConnection);
        await using AccountDbContext context = new(options.Options);
        await context.Database.MigrateAsync(cancellationToken);
    }
}
