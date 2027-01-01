using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Paramorph.Identity.IntegrationTests.Setup;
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
    public async Task Link_StillWorks_AfterASecondOneWasAskedFor_ButNotAfterANewPassword()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        using HttpResponseMessage first = await browser.PostAsync("/api/accounts", new { email = TestAccounts.Email });
        string firstToken = server.Mailbox.ReadNewestToken();
        using HttpResponseMessage second = await browser.PostAsync("/api/accounts", new { email = TestAccounts.Email });
        string secondToken = server.Mailbox.ReadNewestToken();

        using HttpResponseMessage firstUse =
            await browser.SetPasswordAsync(TestAccounts.Email, firstToken, TestAccounts.Password);
        using HttpResponseMessage secondUse =
            await browser.SetPasswordAsync(TestAccounts.Email, secondToken, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, firstUse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, secondUse.StatusCode);
    }

    [Fact]
    public async Task Link_StaysValidAndNothingIsSaved_WhenThePasswordIsRefused()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        using HttpResponseMessage signUp =
            await browser.PostAsync("/api/accounts", new { email = TestAccounts.Email });
        string token = server.Mailbox.ReadNewestToken();

        using HttpResponseMessage refused = await browser.SetPasswordAsync(TestAccounts.Email, token, "too short");
        object? isConfirmed = await server.QueryAsync("SELECT is_email_confirmed FROM identity.accounts");
        using HttpResponseMessage accepted =
            await browser.SetPasswordAsync(TestAccounts.Email, token, TestAccounts.Password);

        Assert.Contains("password-not-allowed", await ReadBodyAsync(refused), StringComparison.Ordinal);
        Assert.False((bool)isConfirmed!);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
    }

    [Fact]
    public async Task NewPassword_SignsInHere_SignsOutElsewhere_AndEndsAPause()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser otherBrowser = await server.SignUpAsync();
        using TestBrowser browser = server.OpenBrowser();
        using HttpResponseMessage link =
            await browser.PostAsync("/api/password-reset-links", new { email = TestAccounts.Email });
        await server.QueryAsync("UPDATE identity.accounts SET lockout_ends_at = now() + interval '5 minutes'");

        using HttpResponseMessage reset = await browser.SetPasswordAsync(
            TestAccounts.Email, server.Mailbox.ReadNewestToken(), NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Contains("has a new password", server.Mailbox.Emails.Last().Text, StringComparison.Ordinal);
        Assert.Equal(TestAccounts.Email, await browser.ReadSignedInEmailAsync());
        Assert.Null(await otherBrowser.ReadSignedInEmailAsync());
        using HttpResponseMessage oldPassword =
            await otherBrowser.SignInAsync(TestAccounts.Email, TestAccounts.Password);
        using HttpResponseMessage newPassword = await otherBrowser.SignInAsync(TestAccounts.Email, NewPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, newPassword.StatusCode);
    }

    [Theory]
    [InlineData("6 days", "3 days", 2)]
    [InlineData("8 days", "1 hour", 2)]
    [InlineData("8 days", "3 days", 1)]
    public async Task SignUp_DeletesAnUnconfirmedAccount_OnlyWhenItAndItsLastLinkAreOld(
        string accountAge, string linkAge, long expectedAccounts)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        using HttpResponseMessage oldSignUp =
            await browser.PostAsync("/api/accounts", new { email = "old@example.invalid" });
        await server.QueryAsync($"UPDATE identity.accounts SET created_at = now() - interval '{accountAge}'");
        await server.QueryAsync($"UPDATE identity.email_sends SET sent_at = now() - interval '{linkAge}'");

        using HttpResponseMessage signUp =
            await browser.PostAsync("/api/accounts", new { email = TestAccounts.Email });

        Assert.Equal(expectedAccounts, await server.QueryAsync("SELECT count(*) FROM identity.accounts"));
    }

    private static Task<string> ReadBodyAsync(HttpResponseMessage answer) =>
        answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
