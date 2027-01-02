using Microsoft.Net.Http.Headers;
using Paramorph.Identity.IntegrationTests.Setup;
using System.Net;

namespace Paramorph.Identity.IntegrationTests;

public sealed class SessionTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task SignIn_SetsANewCookieEachTime()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        string? firstValue = browser.SessionCookieValue;

        using HttpResponseMessage signIn = await browser.SignInAsync(TestAccounts.Email, TestAccounts.Password);

        Assert.NotEqual(firstValue, browser.SessionCookieValue);
    }

    [Fact]
    public async Task SignIn_SetsASafeCookie()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();

        using HttpResponseMessage signIn = await browser.SignInAsync(TestAccounts.Email, TestAccounts.Password);

        SetCookieHeaderValue cookie = SetCookieHeaderValue
            .ParseList([.. signIn.Headers.GetValues(HeaderNames.SetCookie)])
            .Single(header => header.Name == TestBrowser.SessionCookie);
        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Secure);
        Assert.Equal(SameSiteMode.Lax, cookie.SameSite);
        Assert.Equal("/", cookie.Path.Value);
        Assert.False(cookie.Domain.HasValue);
        Assert.InRange(
            cookie.Expires!.Value - DateTimeOffset.UtcNow, TimeSpan.FromDays(13.99), TimeSpan.FromDays(14.01));
    }

    [Fact]
    public async Task Session_IsNotSentAgain_WhenItIsUsed()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        server.Clock.JumpAhead(TimeSpan.FromDays(13));

        using HttpResponseMessage answer = await browser.GetAsync("/api/sessions/current");

        bool isSentAgain = answer.Headers.TryGetValues(HeaderNames.SetCookie, out IEnumerable<string>? cookies)
            && cookies.Any(cookie => cookie.StartsWith(TestBrowser.SessionCookie, StringComparison.Ordinal));
        Assert.False(isSentAgain);
    }

    [Fact]
    public async Task Session_EndsAfter14Days_ThoughItIsUsedEveryDay()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        string session = browser.SessionCookieValue!;

        for (int day = 1; day < 14; day++)
        {
            server.Clock.JumpAhead(TimeSpan.FromDays(1));
            using HttpResponseMessage answer = await browser.GetAsync("/api/sessions/current");
        }

        string? emailOnDay13 = await ReadEmailWithAsync(server, session);
        server.Clock.JumpAhead(TimeSpan.FromDays(1));
        string? emailOnDay14 = await ReadEmailWithAsync(server, session);
        Assert.Equal(TestAccounts.Email, emailOnDay13);
        Assert.Null(emailOnDay14);
    }

    [Fact]
    public async Task SignOutEverywhere_EndsTheSessionInASecondBrowser()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser first = await server.SignUpAsync();
        using TestBrowser second = server.OpenBrowser();
        using HttpResponseMessage signIn = await second.SignInAsync(TestAccounts.Email, TestAccounts.Password);
        string? emailBefore = await second.ReadSignedInEmailAsync();

        using HttpResponseMessage signOut = await first.DeleteAsync("/api/sessions");

        Assert.Equal(TestAccounts.Email, emailBefore);
        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.Null(await first.ReadSignedInEmailAsync());
        Assert.Null(await second.ReadSignedInEmailAsync());
    }

    [Fact]
    public async Task State_ShowsEachPersonOnlyTheirOwnAccount()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser ada = await server.SignUpAsync("ada@example.invalid");
        using TestBrowser bob = await server.SignUpAsync("bob@example.invalid");
        using TestBrowser visitor = server.OpenBrowser();

        Assert.Equal("ada@example.invalid", await ada.ReadSignedInEmailAsync());
        Assert.Equal("bob@example.invalid", await bob.ReadSignedInEmailAsync());
        Assert.Null(await visitor.ReadSignedInEmailAsync());
    }

    [Fact]
    public async Task State_NamesTheStaffsAddress_WithoutASignIn()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser visitor = server.OpenBrowser();

        string? address = (await visitor.ReadStateAsync()).GetProperty("staffContactEmail").GetString();

        Assert.Equal(TestServerHost.StaffContactEmail, address);
    }

    private static async Task<string?> ReadEmailWithAsync(TestServerHost server, string session)
    {
        using TestBrowser browser = server.OpenBrowser();
        browser.CopySession(session);
        return await browser.ReadSignedInEmailAsync();
    }
}
