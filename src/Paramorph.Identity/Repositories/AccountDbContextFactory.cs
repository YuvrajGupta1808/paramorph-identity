using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Paramorph.Identity.Repositories;

/// <summary>Lets the command line tool of Entity Framework write migrations without a running server.</summary>
internal sealed class AccountDbContextFactory : IDesignTimeDbContextFactory<AccountDbContext>
{
    // Writing a migration never connects, so no real server or password is needed.
    private const string UnusedConnection = "Host=localhost;Database=paramorph";

    /// <inheritdoc />
    public AccountDbContext CreateDbContext(string[] args)
    {
        DbContextOptionsBuilder<AccountDbContext> options = new();
        DatabaseConnector.ConnectForMigrations(options, UnusedConnection);
        return new AccountDbContext(options.Options);
    }
}
