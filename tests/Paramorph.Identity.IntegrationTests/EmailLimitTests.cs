using Microsoft.Extensions.DependencyInjection;
using Paramorph.Identity.IntegrationTests.Setup;
using Paramorph.Identity.Models;
using Paramorph.Identity.Repositories;
using System.Net;

namespace Paramorph.Identity.IntegrationTests;

public sealed class EmailLimitTests(DatabaseFixture fixture)
{
    [Theory]
    [InlineData("PasswordLink", "/api/password-reset-links", 19, HttpStatusCode.Accepted)]
    [InlineData("PasswordLink", "/api/password-reset-links", 20, HttpStatusCode.ServiceUnavailable)]
    [InlineData("SignUpLink", "/api/accounts", 39, HttpStatusCode.Accepted)]
    [InlineData("SignUpLink", "/api/accounts", 40, HttpStatusCode.ServiceUnavailable)]
    public async Task LinkRequest_IsRefusedForEverybody_OnceTheDaysEmailsAreUsedUp(
        string kind, string path, int sentToday, HttpStatusCode expected)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        await CountEmailsAsync(server, kind, sentToday);
        using TestBrowser browser = server.OpenBrowser();

        using HttpResponseMessage answer = await browser.PostAsync(path, new { email = TestAccounts.Email });

        Assert.Equal(expected, answer.StatusCode);
    }

    [Theory]
    [InlineData(TestAccounts.Email, 0)]
    [InlineData(TestAccounts.Email, 3)]
    [InlineData("nobody@example.invalid", 0)]
    public async Task LinkRequest_CountsForTheDay_WhetherOrNotAnEmailGoesOut(string email, int linksOfAccount)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        await server.QueryAsync("DELETE FROM identity.email_sends");
        for (int link = 0; link < linksOfAccount; link++)
        {
            await RequestAsync(server, await ReadAccountIdAsync(server));
        }

        await CountEmailsAsync(server, "PasswordLink", 19 - linksOfAccount);

        using HttpResponseMessage last = await browser.PostAsync("/api/password-reset-links", new { email });
        using HttpResponseMessage tooMany = await browser.PostAsync(
            "/api/password-reset-links", new { email = "somebody@example.invalid" });

        Assert.Equal(HttpStatusCode.Accepted, last.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, tooMany.StatusCode);
    }

    [Fact]
    public async Task Request_GrantsThreeInAnHour_Though20ArriveTogether()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        Guid accountId = await ReadAccountIdAsync(server);
        await server.QueryAsync("DELETE FROM identity.email_sends");

        EmailPermission[] permissions =
            await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => RequestAsync(server, accountId)));

        Assert.Equal(3, permissions.Count(permission => permission == EmailPermission.Granted));
        Assert.Equal(17, permissions.Count(permission => permission == EmailPermission.AccountLimitReached));
        Assert.Equal(3L, await server.QueryAsync("SELECT count(account_id) FROM identity.email_sends"));
    }

    [Fact]
    public async Task Request_StopsAtTenADay()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        Guid accountId = await ReadAccountIdAsync(server);
        await server.QueryAsync("DELETE FROM identity.email_sends");
        await server.QueryAsync(
            """
            INSERT INTO identity.email_sends (id, account_id, kind, sent_at)
            SELECT gen_random_uuid(), $1, 'SignUpLink', now() - interval '2 hours' FROM generate_series(1, 9)
            """,
            accountId);

        EmailPermission tenth = await RequestAsync(server, accountId);
        EmailPermission eleventh = await RequestAsync(server, accountId);

        Assert.Equal(EmailPermission.Granted, tenth);
        Assert.Equal(EmailPermission.AccountLimitReached, eleventh);
    }

    private static Task<object?> CountEmailsAsync(TestServerHost server, string kind, int count) =>
        server.QueryAsync(
            """
            INSERT INTO identity.email_sends (id, kind, sent_at)
            SELECT gen_random_uuid(), $1, now() - interval '1 hour' FROM generate_series(1, $2)
            """,
            kind,
            count);

    private static async Task<Guid> ReadAccountIdAsync(TestServerHost server) =>
        (Guid)(await server.QueryAsync("SELECT id FROM identity.accounts"))!;

    private static async Task<EmailPermission> RequestAsync(TestServerHost server, Guid accountId)
    {
        await using AsyncServiceScope scope = server.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EmailSendRepository>()
            .RequestLinkAsync(accountId, EmailKind.PasswordLink, TestContext.Current.CancellationToken);
    }
}
