using Microsoft.Extensions.DependencyInjection;
using Paramorph.Identity.IntegrationTests.Setup;
using Paramorph.Identity.Models;
using Paramorph.Identity.Repositories;
using System.Net;

namespace Paramorph.Identity.IntegrationTests;

public sealed class EmailLimitTests(DatabaseFixture fixture)
{
    [Theory]
    [InlineData("PasswordLink", "/api/password-reset-links", 29, HttpStatusCode.Accepted)]
    [InlineData("PasswordLink", "/api/password-reset-links", 30, HttpStatusCode.ServiceUnavailable)]
    [InlineData("SignUpLink", "/api/accounts", 49, HttpStatusCode.Accepted)]
    [InlineData("SignUpLink", "/api/accounts", 50, HttpStatusCode.ServiceUnavailable)]
    public async Task LinkRequest_IsRefusedForEverybody_OnceTheDaysEmailsAreUsedUp(
        string kind, string path, int sentToday, HttpStatusCode expected)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        await server.QueryAsync(
            "INSERT INTO identity.email_sends (id, kind, sent_at) "
            + $"SELECT gen_random_uuid(), '{kind}', now() - interval '1 hour' FROM generate_series(1, {sentToday})");
        using TestBrowser browser = server.OpenBrowser();

        using HttpResponseMessage answer = await browser.PostAsync(path, new { email = TestAccounts.Email });

        Assert.Equal(expected, answer.StatusCode);
    }

    [Fact]
    public async Task Request_GrantsThreeInAnHour_Though40ArriveTogether()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        Guid accountId = (Guid)(await server.QueryAsync("SELECT id FROM identity.accounts"))!;
        await server.QueryAsync("DELETE FROM identity.email_sends");

        EmailPermission[] permissions =
            await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => RequestAsync(server, accountId)));

        Assert.Equal(3, permissions.Count(permission => permission == EmailPermission.Granted));
        Assert.Equal(37, permissions.Count(permission => permission == EmailPermission.AccountLimitReached));
        Assert.Equal(3L, await server.QueryAsync("SELECT count(*) FROM identity.email_sends"));
    }

    [Fact]
    public async Task Request_StopsAtTenADay()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        Guid accountId = (Guid)(await server.QueryAsync("SELECT id FROM identity.accounts"))!;
        await server.QueryAsync(
            "DELETE FROM identity.email_sends; INSERT INTO identity.email_sends (id, account_id, kind, sent_at) "
            + $"SELECT gen_random_uuid(), '{accountId}', 'SignUpLink', now() - interval '2 hours' "
            + "FROM generate_series(1, 9)");

        EmailPermission tenth = await RequestAsync(server, accountId);
        EmailPermission eleventh = await RequestAsync(server, accountId);

        Assert.Equal(EmailPermission.Granted, tenth);
        Assert.Equal(EmailPermission.AccountLimitReached, eleventh);
    }

    private static async Task<EmailPermission> RequestAsync(TestServerHost server, Guid accountId)
    {
        await using AsyncServiceScope scope = server.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EmailSendRepository>()
            .RequestAsync(accountId, EmailKind.PasswordLink, TestContext.Current.CancellationToken);
    }
}
