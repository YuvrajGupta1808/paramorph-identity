using Microsoft.AspNetCore.WebUtilities;
using Paramorph.Identity.IntegrationTests.Setup;
using System.Net;
using System.Text.Json;

namespace Paramorph.Identity.IntegrationTests;

public sealed class ExternalSignInTests(DatabaseFixture fixture)
{
    private const string ConnectPath = "/api/external-logins";

    [Theory]
    [InlineData("google", "email openid")]
    [InlineData("github", "user:email")]
    public async Task Start_AsksOnlyForTheAddress_AndUsesPkce(string provider, string expectedScope)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();

        using HttpResponseMessage start = await browser.PostFormAsync(
            "/api/external-sign-ins", provider, await browser.ReadCsrfTokenAsync());

        Dictionary<string, Microsoft.Extensions.Primitives.StringValues> query =
            QueryHelpers.ParseQuery(start.Headers.Location!.Query);
        Assert.Equal(expectedScope, query["scope"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal(
            $"https://api.example.invalid/api/external-sign-ins/{provider}/callback", query["redirect_uri"]);
    }

    [Theory]
    [InlineData("google")]
    [InlineData("github")]
    public async Task SignIn_MakesAnAccount_AndLandsInItAgain_ThoughTheAddressChanged(string provider)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();

        string first = await browser.VisitProviderAsync(provider);
        string[] methods = await ReadMethodsAsync(browser);
        using HttpResponseMessage signOut = await browser.DeleteAsync("/api/sessions/current");
        server.Providers.Email = "new-address@example.invalid";
        string second = await browser.VisitProviderAsync(provider);

        Assert.Equal("signed-in", first);
        Assert.Equal([provider], methods);
        Assert.Equal("signed-in", second);
        Assert.Equal(TestAccounts.Email, await browser.ReadSignedInEmailAsync());
        Assert.Equal(1L, await server.QueryAsync("SELECT count(*) FROM identity.accounts"));
    }

    [Theory]
    [InlineData("google")]
    [InlineData("github")]
    public async Task SignIn_IsRefused_WhenTheProviderDidNotConfirmTheAddress(string provider)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        server.Providers.IsEmailVerified = false;

        string result = await browser.VisitProviderAsync(provider);

        Assert.Equal("no-verified-email", result);
        Assert.Null(await browser.ReadSignedInEmailAsync());
        Assert.Equal(0L, await server.QueryAsync("SELECT count(*) FROM identity.accounts"));
    }

    [Fact]
    public async Task SignIn_NamesTheKnownWay_AndOpensNothing_WhenTheAddressHasAConfirmedAccount()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser owner = await server.SignUpAsync();
        using TestBrowser browser = server.OpenBrowser();

        string result = await browser.VisitProviderAsync("google");

        Assert.Equal("link-needed&methods=password", result);
        Assert.Null(await browser.ReadSignedInEmailAsync());
        Assert.Equal(["password"], await ReadMethodsAsync(owner));
    }

    [Fact]
    public async Task SignIn_ConfirmsAnAccount_ThatNobodyConfirmedYet()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        using HttpResponseMessage signUp =
            await browser.PostAsync("/api/accounts", new { email = TestAccounts.Email });

        string result = await browser.VisitProviderAsync("google");

        Assert.Equal("signed-in", result);
        Assert.Equal(["google"], await ReadMethodsAsync(browser));
        Assert.Equal(1L, await server.QueryAsync("SELECT count(*) FROM identity.accounts"));
    }

    [Fact]
    public async Task SignIn_Works_WhileThePasswordIsPaused()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        await browser.VisitProviderAsync("google");
        await server.QueryAsync("UPDATE identity.accounts SET lockout_ends_at = now() + interval '5 minutes'");

        string result = await browser.VisitProviderAsync("google");

        Assert.Equal("signed-in", result);
    }

    [Fact]
    public async Task SignIn_Fails_WithTheStateOfAnotherBrowser_OrWhenTheProviderIsAway()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser attacker = server.OpenBrowser();
        using TestBrowser victim = server.OpenBrowser();
        using HttpResponseMessage attackerStart = await attacker.PostFormAsync(
            "/api/external-sign-ins", "google", await attacker.ReadCsrfTokenAsync());
        string attackerState = QueryHelpers.ParseQuery(attackerStart.Headers.Location!.Query)["state"]!;

        string withForeignState = await victim.VisitProviderAsync("google", state: attackerState);
        server.Providers.IsAway = true;
        string whileAway = await victim.VisitProviderAsync("github");

        Assert.Equal("failed", withForeignState);
        Assert.Equal("failed", whileAway);
        Assert.Null(await victim.ReadSignedInEmailAsync());
    }

    [Fact]
    public async Task SignIn_MakesAtMostTenAccountsAnHour_ForOneVisitor()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        IPAddress address = IPAddress.Parse("192.0.2.1");
        List<string> results = [];

        for (int person = 1; person <= 11; person++)
        {
            server.Providers.Email = $"person{person}@example.invalid";
            server.Providers.PersonId = person;
            using TestBrowser browser = server.OpenBrowser(address);
            results.Add(await VisitFromAsync(server, browser, address));
        }

        Assert.Equal(10, results.Count(result => result == "signed-in"));
        Assert.Equal("too-many-requests", results[^1]);
    }

    [Fact]
    public async Task Connect_AddsAWayIn_AndTellsTheOwner()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        server.Providers.Email = "other@example.invalid";

        string result = await browser.VisitProviderAsync("github", ConnectPath);
        using HttpResponseMessage signOut = await browser.DeleteAsync("/api/sessions/current");
        string signIn = await browser.VisitProviderAsync("github");

        Assert.Equal("connected", result);
        Assert.Equal("signed-in", signIn);
        Assert.Equal(TestAccounts.Email, await browser.ReadSignedInEmailAsync());
        Assert.Equal(["github", "password"], await ReadMethodsAsync(browser));
        Assert.Contains("github account can now sign in", server.Mailbox.Emails.Last().Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connect_IsRefused_WhenTheProviderAccountOpensAnotherAccount()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser ada = await server.SignUpAsync();
        using TestBrowser bob = server.OpenBrowser();
        server.Providers.Email = "bob@example.invalid";
        await bob.VisitProviderAsync("google");

        string result = await ada.VisitProviderAsync("google", ConnectPath);

        Assert.Equal("already-used", result);
        Assert.Equal(["password"], await ReadMethodsAsync(ada));
        Assert.Equal("bob@example.invalid", await bob.ReadSignedInEmailAsync());
    }

    [Fact]
    public async Task Connect_Fails_WhenSomebodyElseIsSignedInByTheTimeItComesBack()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser ada = await server.SignUpAsync("ada@example.invalid");
        using TestBrowser bob = await server.SignUpAsync("bob@example.invalid");

        string result = await ada.VisitProviderAsync(
            "google", ConnectPath, beforeFinish: () => ada.CopySession(bob.SessionCookieValue!));

        Assert.Equal("failed", result);
        Assert.Equal(0L, await server.QueryAsync("SELECT count(*) FROM identity.external_logins"));
    }

    [Fact]
    public async Task Remove_TakesTheWayInAway_KeepsThisSession_AndEndsTheOthers()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        await browser.VisitProviderAsync("google", ConnectPath);
        using TestBrowser otherBrowser = server.OpenBrowser();
        await otherBrowser.VisitProviderAsync("google");

        using HttpResponseMessage remove = await browser.DeleteAsync("/api/external-logins/google");

        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(["password"], await ReadMethodsAsync(browser));
        Assert.Null(await otherBrowser.ReadSignedInEmailAsync());
        Assert.Contains("can no longer sign in", server.Mailbox.Emails.Last().Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Remove_RefusesTheLastWayIn()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        await browser.VisitProviderAsync("google");

        using HttpResponseMessage remove = await browser.DeleteAsync("/api/external-logins/google");

        Assert.Equal(HttpStatusCode.Conflict, remove.StatusCode);
        Assert.Equal(["google"], await ReadMethodsAsync(browser));
    }

    [Fact]
    public async Task Remove_LeavesOneWayIn_WhenTheLastTwoAreRemovedTogether()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        await browser.VisitProviderAsync("google");
        await browser.VisitProviderAsync("github", ConnectPath);
        string csrfToken = await browser.ReadCsrfTokenAsync();

        HttpResponseMessage[] answers = await Task.WhenAll(
            browser.SendAsync(HttpMethod.Delete, "/api/external-logins/google", body: null, csrfToken),
            browser.SendAsync(HttpMethod.Delete, "/api/external-logins/github", body: null, csrfToken));

        Assert.True(answers.Count(answer => answer.StatusCode == HttpStatusCode.NoContent) <= 1);
        Assert.NotEqual(0L, await server.QueryAsync("SELECT count(*) FROM identity.external_logins"));
    }

    [Fact]
    public async Task Change_NeedsANewSignIn_After11Minutes_ThoughTheSessionWasUsedInBetween()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        await browser.VisitProviderAsync("google", ConnectPath);
        server.Clock.JumpAhead(TimeSpan.FromMinutes(6));
        string? emailInBetween = await browser.ReadSignedInEmailAsync();
        server.Clock.JumpAhead(TimeSpan.FromMinutes(5));

        using HttpResponseMessage remove = await browser.DeleteAsync("/api/external-logins/google");
        string connect = await browser.VisitProviderAsync("github", ConnectPath);

        Assert.Equal(TestAccounts.Email, emailInBetween);
        Assert.Equal(HttpStatusCode.Forbidden, remove.StatusCode);
        Assert.Equal("sign-in-again", connect);
    }

    [Fact]
    public async Task Remove_DoesNotMakeTheSignInLookNew()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        await browser.VisitProviderAsync("google", ConnectPath);
        await browser.VisitProviderAsync("github", ConnectPath);
        server.Clock.JumpAhead(TimeSpan.FromMinutes(9));
        using HttpResponseMessage first = await browser.DeleteAsync("/api/external-logins/google");
        server.Clock.JumpAhead(TimeSpan.FromMinutes(2));

        using HttpResponseMessage second = await browser.DeleteAsync("/api/external-logins/github");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, second.StatusCode);
    }

    private static async Task<string[]> ReadMethodsAsync(TestBrowser browser)
    {
        JsonElement account = (await browser.ReadStateAsync()).GetProperty("account");
        return [.. account.GetProperty("signInMethods").EnumerateArray().Select(method => method.GetString()!)];
    }

    // Starts at another address, because one visitor may start only ten times a minute, and finishes at the given one.
    private static async Task<string> VisitFromAsync(TestServerHost server, TestBrowser browser, IPAddress address)
    {
        browser.MoveTo(new IPAddress([198, 51, 100, (byte)(server.Providers.PersonId)]));
        return await browser.VisitProviderAsync("google", beforeFinish: () => browser.MoveTo(address));
    }
}
