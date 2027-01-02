using Npgsql;
using Paramorph.Identity.IntegrationTests.Setup;

namespace Paramorph.Identity.IntegrationTests;

public sealed class DatabaseRightsTests(DatabaseFixture fixture)
{
    [Theory]
    [InlineData("CREATE TABLE identity.extra (id int)")]
    [InlineData("CREATE TABLE public.extra (id int)")]
    [InlineData("ALTER TABLE identity.accounts ADD COLUMN extra int")]
    [InlineData("DELETE FROM identity_migrations.migrations")]
    [InlineData("DROP TABLE identity.accounts")]
    public async Task ServerUser_CannotChangeTheTables(string sql)
    {
        string database = await fixture.CreateDatabaseAsync();
        await using NpgsqlConnection connection = new(fixture.ConnectAsServer(database));
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand command = new(sql, connection);

        PostgresException refusal = await Assert.ThrowsAsync<PostgresException>(
            () => command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refusal.SqlState);
    }
}
