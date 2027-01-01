using Microsoft.Extensions.DependencyInjection;
using Paramorph.Identity.Credits;
using Paramorph.Identity.IntegrationTests.Setup;
using System.Net;

namespace Paramorph.Identity.IntegrationTests;

public sealed class AccountDeletionTests(DatabaseFixture fixture)
{
    private const string AccountPath = "/api/accounts/current";

    [Fact]
    public async Task Delete_LeavesNoRowOfTheAccount_InAnyTable()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        await browser.VisitProviderAsync("google", "/api/external-logins");
        Guid accountId = (Guid)(await server.QueryAsync("SELECT id FROM identity.accounts"))!;
        await using (AsyncServiceScope scope = server.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ICreditMeter>()
                .UseCreditAsync(accountId, Guid.NewGuid(), TestContext.Current.CancellationToken);
        }

        string mentionsBefore = await CountMentionsAsync(server, accountId);
        using HttpResponseMessage answer = await browser.DeleteAsync(AccountPath);

        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
        Assert.Equal("accounts credit_accounts credit_uses email_sends external_logins", mentionsBefore);
        Assert.Equal(string.Empty, await CountMentionsAsync(server, accountId));
    }

    [Fact]
    public async Task Delete_SignsOutEverywhere_AndLeavesOtherAccountsAlone()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        using TestBrowser otherBrowser = server.OpenBrowser();
        using HttpResponseMessage signIn =
            await otherBrowser.SignInAsync(TestAccounts.Email, TestAccounts.Password);
        using TestBrowser bob = await server.SignUpAsync("bob@example.invalid");

        using HttpResponseMessage answer = await browser.DeleteAsync(AccountPath);

        Assert.Null(browser.SessionCookieValue);
        Assert.Null(await otherBrowser.ReadSignedInEmailAsync());
        Assert.Equal("bob@example.invalid", await bob.ReadSignedInEmailAsync());
    }

    [Fact]
    public async Task Delete_KeepsTheDaysCountOfEmails()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();

        using HttpResponseMessage answer = await browser.DeleteAsync(AccountPath);

        Assert.Equal(1L, await server.QueryAsync("SELECT count(*) FROM identity.email_sends"));
    }

    [Fact]
    public async Task Delete_NeedsANewSignIn_After11Minutes()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        server.Clock.JumpAhead(TimeSpan.FromMinutes(11));

        using HttpResponseMessage answer = await browser.DeleteAsync(AccountPath);

        Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
        Assert.Equal(TestAccounts.Email, await browser.ReadSignedInEmailAsync());
    }

    // Looks at every table of the schema, so that a table that comes later is looked at too.
    private static async Task<string> CountMentionsAsync(TestServerHost server, Guid accountId)
    {
        string tables = (string)(await server.QueryAsync(
            "SELECT string_agg(table_name, ' ' ORDER BY table_name) "
            + "FROM information_schema.tables WHERE table_schema = 'identity'"))!;
        List<string> mentioning = [];
        foreach (string table in tables.Split(' '))
        {
            object? rows = await server.QueryAsync(
                $"SELECT count(*) FROM identity.{table} AS line WHERE line::text LIKE '%{accountId}%'");
            if (rows is > 0L)
            {
                mentioning.Add(table);
            }
        }

        return string.Join(' ', mentioning);
    }
}
