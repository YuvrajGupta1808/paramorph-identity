using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Paramorph.Identity.IntegrationTests.Setup;
using Paramorph.Identity.Services;
using System.Diagnostics;
using System.Net;

namespace Paramorph.Identity.IntegrationTests;

public sealed class SignUpTests(DatabaseFixture fixture)
{
    private const string NewPassword = "another long sentence";

    [Fact]
    public async Task SignUp_LandsInTheSameAccount_AfterSigningOutAndInAgain()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        using HttpResponseMessage signOut = await browser.DeleteAsync("/api/sessions/current");
        string? emailAfterSignOut = await browser.ReadSignedInEmailAsync();

        using HttpResponseMessage signIn = await browser.SignInAsync(TestAccounts.Email, TestAccounts.Password);

        Assert.Null(emailAfterSignOut);
        Assert.Equal(HttpStatusCode.NoContent, signIn.StatusCode);
        Assert.Equal(TestAccounts.Email, await browser.ReadSignedInEmailAsync());
        Assert.Equal(1L, await server.QueryAsync("SELECT count(*) FROM identity.accounts"));
    }

    [Fact]
    public async Task SignUp_MakesOneAccount_WhenTwoArriveTogether()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser first = server.OpenBrowser();
        using TestBrowser second = server.OpenBrowser();

        HttpResponseMessage[] answers = await Task.WhenAll(
            first.PostAsync("/api/accounts", new { email = "ada@example.invalid" }),
            second.PostAsync("/api/accounts", new { email = "ADA@example.invalid" }));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Accepted, answer.StatusCode));
        Assert.Equal(1L, await server.QueryAsync("SELECT count(*) FROM identity.accounts"));
    }

    [Theory]
    [InlineData("/api/accounts")]
    [InlineData("/api/password-reset-links")]
    public async Task LinkRequest_GetsTheSameAnswer_ForAKnownAndAnUnknownAddress(string path)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();

        using HttpResponseMessage known = await browser.PostAsync(path, new { email = TestAccounts.Email });
        using HttpResponseMessage unknown = await browser.PostAsync(path, new { email = "bob@example.invalid" });

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(await ReadBodyAsync(known), await ReadBodyAsync(unknown));
    }

    [Fact]
    public async Task SignUp_SendsNoLinkToAConfirmedAccount()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();

        using HttpResponseMessage answer =
            await browser.PostAsync("/api/accounts", new { email = TestAccounts.Email });

        string text = server.Mailbox.Emails.Last().Text;
        Assert.Contains("already has an account", text, StringComparison.Ordinal);
        Assert.DoesNotContain("token=", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Link_WorksOnlyOnce()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();

        using HttpResponseMessage secondUse = await browser.SetPasswordAsync(
            TestAccounts.Email, server.Mailbox.ReadNewestToken(), NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, secondUse.StatusCode);
        Assert.Contains("link-not-valid", await ReadBodyAsync(secondUse), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Link_DoesNotWork_AfterItsTime()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture, services =>
            services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.Zero));
        using TestBrowser browser = server.OpenBrowser();
        using HttpResponseMessage signUp =
            await browser.PostAsync("/api/accounts", new { email = TestAccounts.Email });

        using HttpResponseMessage answer = await browser.SetPasswordAsync(
            TestAccounts.Email, server.Mailbox.ReadNewestToken(), TestAccounts.Password);

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Null(await browser.ReadSignedInEmailAsync());
    }

    [Fact]
    public async Task Link_StillWorks_AfterASecondOneWasAskedFor()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        string firstToken = await AskForLinkAsync(server, browser, "/api/accounts");
        await AskForLinkAsync(server, browser, "/api/accounts");

        using HttpResponseMessage answer =
            await browser.SetPasswordAsync(TestAccounts.Email, firstToken, TestAccounts.Password);

        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
    }

    [Fact]
    public async Task Link_DoesNotWork_AfterANewPasswordThroughAnotherOne()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        string firstToken = await AskForLinkAsync(server, browser, "/api/accounts");
        string secondToken = await AskForLinkAsync(server, browser, "/api/accounts");
        using HttpResponseMessage firstUse =
            await browser.SetPasswordAsync(TestAccounts.Email, firstToken, TestAccounts.Password);

        using HttpResponseMessage answer =
            await browser.SetPasswordAsync(TestAccounts.Email, secondToken, NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    }

    [Fact]
    public async Task Link_StaysValid_WhenThePasswordIsRefused()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        string token = await AskForLinkAsync(server, browser, "/api/accounts");
        using HttpResponseMessage refused = await browser.SetPasswordAsync(TestAccounts.Email, token, "too short");

        using HttpResponseMessage accepted =
            await browser.SetPasswordAsync(TestAccounts.Email, token, TestAccounts.Password);

        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
    }

    [Fact]
    public async Task Link_ConfirmsNothing_WhenThePasswordIsRefused()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        string token = await AskForLinkAsync(server, browser, "/api/accounts");

        using HttpResponseMessage refused = await browser.SetPasswordAsync(TestAccounts.Email, token, "too short");

        Assert.Contains("password-not-allowed", await ReadBodyAsync(refused), StringComparison.Ordinal);
        Assert.Equal(false, await server.QueryAsync("SELECT is_email_confirmed FROM identity.accounts"));
    }

    [Fact]
    public async Task LinkRequest_TakesAsLong_ForAKnownAndAnUnknownAddress_WhenTheEmailServiceHangs()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        server.Mailbox.SendingTime = ResendEmailSender.LongestTime;

        TimeSpan known = await MeasureLinkRequestAsync(browser, TestAccounts.Email);
        TimeSpan unknown = await MeasureLinkRequestAsync(browser, "nobody@example.invalid");

        Assert.InRange(known - unknown, TimeSpan.FromSeconds(-0.5), TimeSpan.FromSeconds(0.5));
    }

    [Fact]
    public async Task LinkLifetime_IsTheOneThatTheEmailNames()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);

        TimeSpan lifetime =
            server.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value.TokenLifespan;

        Assert.Equal(TimeSpan.FromHours(3), lifetime);
        Assert.Equal(AccountEmailWriter.LinkLifetime, lifetime);
    }

    [Fact]
    public async Task NewPassword_SignsInHere()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser firstBrowser = await server.SignUpAsync();
        using TestBrowser browser = server.OpenBrowser();

        await ChooseNewPasswordAsync(server, browser);

        Assert.Equal(TestAccounts.Email, await browser.ReadSignedInEmailAsync());
    }

    [Fact]
    public async Task NewPassword_SignsOutEveryOtherBrowser()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser otherBrowser = await server.SignUpAsync();
        using TestBrowser browser = server.OpenBrowser();

        await ChooseNewPasswordAsync(server, browser);

        Assert.Null(await otherBrowser.ReadSignedInEmailAsync());
    }

    [Theory]
    [InlineData(TestAccounts.Password, HttpStatusCode.Unauthorized)]
    [InlineData(NewPassword, HttpStatusCode.NoContent)]
    public async Task NewPassword_ReplacesTheOldOne(string password, HttpStatusCode expected)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        await ChooseNewPasswordAsync(server, browser);

        using HttpResponseMessage answer = await browser.SignInAsync(TestAccounts.Email, password);

        Assert.Equal(expected, answer.StatusCode);
    }

    [Fact]
    public async Task NewPassword_EndsAPause()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        await server.QueryAsync("UPDATE identity.accounts SET lockout_ends_at = now() + interval '5 minutes'");

        await ChooseNewPasswordAsync(server, browser);

        using HttpResponseMessage answer = await browser.SignInAsync(TestAccounts.Email, NewPassword);
        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
    }

    [Theory]
    [InlineData(6, 3, 2)]
    [InlineData(8, 0, 2)]
    [InlineData(8, 3, 1)]
    public async Task SignUp_DeletesAnUnconfirmedAccount_OnlyWhenItAndItsLastLinkAreOld(
        int accountAgeDays, int linkAgeDays, long expectedAccounts)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        using HttpResponseMessage oldSignUp =
            await browser.PostAsync("/api/accounts", new { email = "old@example.invalid" });
        await server.QueryAsync(
            "UPDATE identity.accounts SET created_at = now() - $1", TimeSpan.FromDays(accountAgeDays));
        await server.QueryAsync(
            "UPDATE identity.email_sends SET sent_at = now() - $1", TimeSpan.FromDays(linkAgeDays));

        using HttpResponseMessage signUp =
            await browser.PostAsync("/api/accounts", new { email = TestAccounts.Email });

        Assert.Equal(expectedAccounts, await server.QueryAsync("SELECT count(*) FROM identity.accounts"));
    }

    private static async Task<string> AskForLinkAsync(TestServerHost server, TestBrowser browser, string path)
    {
        using HttpResponseMessage answer = await browser.PostAsync(path, new { email = TestAccounts.Email });
        Assert.Equal(HttpStatusCode.Accepted, answer.StatusCode);
        return server.Mailbox.ReadNewestToken();
    }

    private static async Task ChooseNewPasswordAsync(TestServerHost server, TestBrowser browser)
    {
        string token = await AskForLinkAsync(server, browser, "/api/password-reset-links");
        using HttpResponseMessage answer = await browser.SetPasswordAsync(TestAccounts.Email, token, NewPassword);
        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
    }

    private static async Task<TimeSpan> MeasureLinkRequestAsync(TestBrowser browser, string email)
    {
        string antiForgeryToken = await browser.ReadAntiForgeryTokenAsync();
        long start = Stopwatch.GetTimestamp();
        using HttpResponseMessage answer = await browser.SendAsync(
            HttpMethod.Post, "/api/password-reset-links", new { email }, antiForgeryToken);
        return Stopwatch.GetElapsedTime(start);
    }

    private static Task<string> ReadBodyAsync(HttpResponseMessage answer) =>
        answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
