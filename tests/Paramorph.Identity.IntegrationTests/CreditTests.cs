using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Paramorph.Identity.Credits;
using Paramorph.Identity.IntegrationTests.Setup;
using System.Text.Json;

namespace Paramorph.Identity.IntegrationTests;

public sealed class CreditTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task State_ShowsTheCreditsThatTheServerCounts()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        Guid accountId = await ReadAccountIdAsync(server);
        await UseAsync(server, accountId, Guid.NewGuid());

        JsonElement state = await browser.ReadStateAsync();

        Assert.Equal(20, state.GetProperty("creditsForNewAccount").GetInt32());
        Assert.Equal(20, state.GetProperty("account").GetProperty("creditsGranted").GetInt32());
        Assert.Equal(19, state.GetProperty("account").GetProperty("creditsLeft").GetInt32());
    }

    [Fact]
    public async Task Account_GetsItsCredits_AlsoWhenItSignsUpWithGoogle()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();

        await browser.VisitProviderAsync("google");

        JsonElement account = (await browser.ReadStateAsync()).GetProperty("account");
        Assert.Equal(20, account.GetProperty("creditsLeft").GetInt32());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public async Task UseCredit_GivesExactlyTheCreditsThatAreLeft_When40RequestsArriveTogether(int creditsLeft)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        Guid accountId = await ReadAccountIdAsync(server);
        await server.QueryAsync($"UPDATE identity.credit_accounts SET credits_used = 20 - {creditsLeft}");

        CreditUse[] answers =
            await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => UseAsync(server, accountId, Guid.NewGuid())));

        Assert.Equal(creditsLeft, answers.Count(answer => answer.Status == CreditUseStatus.Used));
        Assert.Equal(
            40 - creditsLeft, answers.Count(answer => answer == new CreditUse(CreditUseStatus.OutOfCredits, 0)));
        Assert.Equal(20, await server.QueryAsync("SELECT credits_used FROM identity.credit_accounts"));
        Assert.Equal((long)creditsLeft, await server.QueryAsync("SELECT count(*) FROM identity.credit_uses"));
    }

    [Fact]
    public async Task UseCredit_TakesOne_WhenTheSameRequestAsksTenTimesTogether()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        Guid accountId = await ReadAccountIdAsync(server);
        Guid requestId = Guid.NewGuid();

        CreditUse[] answers =
            await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => UseAsync(server, accountId, requestId)));

        Assert.All(answers, answer => Assert.Equal(new CreditUse(CreditUseStatus.Used, 19), answer));
    }

    [Fact]
    public async Task ReturnCredit_GivesOneBack_WhenItIsAskedTenTimesTogether()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        Guid accountId = await ReadAccountIdAsync(server);
        Guid requestId = Guid.NewGuid();
        await UseAsync(server, accountId, requestId);
        await UseAsync(server, accountId, Guid.NewGuid());

        CreditReturn[] answers =
            await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => ReturnAsync(server, accountId, requestId)));

        Assert.Single(answers, answer => answer == new CreditReturn(CreditReturnStatus.Returned, 19));
        Assert.Equal(9, answers.Count(answer => answer.Status == CreditReturnStatus.NothingToReturn));
        Assert.Equal(1, await server.QueryAsync("SELECT credits_used FROM identity.credit_accounts"));
    }

    [Fact]
    public async Task ReturnCredit_ReturnsNothing_ForARequestThatNeverUsedOneOrBelongsToSomebodyElse()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser ada = await server.SignUpAsync("ada@example.invalid");
        Guid adasAccountId = await ReadAccountIdAsync(server);
        using TestBrowser bob = await server.SignUpAsync("bob@example.invalid");
        Guid bobsAccountId = await ReadAccountIdAsync(server, "bob@example.invalid");
        Guid adasRequestId = Guid.NewGuid();
        await UseAsync(server, adasAccountId, adasRequestId);

        CreditReturn unknown = await ReturnAsync(server, adasAccountId, Guid.NewGuid());
        CreditReturn foreign = await ReturnAsync(server, bobsAccountId, adasRequestId);

        Assert.Equal(new CreditReturn(CreditReturnStatus.NothingToReturn, 19), unknown);
        Assert.Equal(new CreditReturn(CreditReturnStatus.NothingToReturn, 20), foreign);
    }

    [Theory]
    [InlineData("returned")]
    [InlineData("somebody else")]
    [InlineData("deleted account")]
    public async Task UseCredit_Throws_WhenTheRequestCannotBelongToTheAccount(string reason)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        Guid accountId = await ReadAccountIdAsync(server);
        Guid requestId = Guid.NewGuid();
        await UseAsync(server, accountId, requestId);
        Guid askingAccountId = accountId;
        switch (reason)
        {
            case "returned":
                await ReturnAsync(server, accountId, requestId);
                break;
            case "somebody else":
                using (TestBrowser bob = await server.SignUpAsync("bob@example.invalid"))
                {
                    askingAccountId = await ReadAccountIdAsync(server, "bob@example.invalid");
                }

                break;
            default:
                await server.QueryAsync("DELETE FROM identity.accounts");
                break;
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => UseAsync(server, askingAccountId, requestId));
    }

    [Fact]
    public async Task Credits_AreUnavailable_AndNothingIsThrown_WhenTheDatabaseIsAway()
    {
        await using TestServerHost server = await TestServerHost.StartWithoutDatabaseAsync(fixture);

        CreditUse use = await UseAsync(server, Guid.NewGuid(), Guid.NewGuid());
        CreditReturn creditReturn = await ReturnAsync(server, Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(new CreditUse(CreditUseStatus.Unavailable, null), use);
        Assert.Equal(new CreditReturn(CreditReturnStatus.Unavailable, null), creditReturn);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(21)]
    public async Task Database_RefusesACountThatCannotBe(int creditsUsed)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();

        PostgresException refusal = await Assert.ThrowsAsync<PostgresException>(
            () => server.QueryAsync($"UPDATE identity.credit_accounts SET credits_used = {creditsUsed}"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, refusal.SqlState);
    }

    private static async Task<Guid> ReadAccountIdAsync(TestServerHost server, string email = TestAccounts.Email) =>
        (Guid)(await server.QueryAsync($"SELECT id FROM identity.accounts WHERE email = '{email}'"))!;

    private static async Task<CreditReturn> ReturnAsync(TestServerHost server, Guid accountId, Guid requestId)
    {
        await using AsyncServiceScope scope = server.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICreditMeter>()
            .ReturnCreditAsync(accountId, requestId, CancellationToken.None);
    }

    private static async Task<CreditUse> UseAsync(TestServerHost server, Guid accountId, Guid requestId)
    {
        await using AsyncServiceScope scope = server.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICreditMeter>()
            .UseCreditAsync(accountId, requestId, TestContext.Current.CancellationToken);
    }
}
