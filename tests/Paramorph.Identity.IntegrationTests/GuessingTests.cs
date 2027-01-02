using Paramorph.Identity.IntegrationTests.Setup;
using System.Diagnostics;
using System.Net;

namespace Paramorph.Identity.IntegrationTests;

public sealed class GuessingTests(DatabaseFixture fixture)
{
    private const int MaxChecksBeforePause = 5;
    private const string UnknownEmail = "nobody@example.invalid";
    private const string WrongPassword = "a wrong long sentence";

    [Fact]
    public async Task SignIn_ChecksFivePasswords_ThenPauses_ThoughManyArriveTogetherInOtherSpellings()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser owner = await server.SignUpAsync();
        Guid accountId = (Guid)(await server.QueryAsync("SELECT id FROM identity.accounts"))!;

        for (int round = 0; round < 3; round++)
        {
            await Task.WhenAll(Enumerable.Range(0, 50).Select(number => GuessAsync(server, SpellDifferently(number))));
        }

        using HttpResponseMessage whilePaused = await owner.SignInAsync(TestAccounts.Email, TestAccounts.Password);
        await server.QueryAsync("UPDATE identity.accounts SET lockout_ends_at = now() - interval '1 second'");
        using HttpResponseMessage afterPause = await owner.SignInAsync(TestAccounts.Email, TestAccounts.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, whilePaused.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, afterPause.StatusCode);
        Assert.Equal(MaxChecksBeforePause + 1, CountingPasswordHasher.ChecksByAccount[accountId]);
    }

    [Fact]
    public async Task SignIn_ChecksNoMorePasswords_WhenTheBrowserIsAlreadySignedIn()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser owner = await server.SignUpAsync();
        Guid accountId = (Guid)(await server.QueryAsync("SELECT id FROM identity.accounts"))!;

        for (int round = 0; round < 3; round++)
        {
            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => GuessWithSessionAsync(server, owner)));
        }

        Assert.Equal(MaxChecksBeforePause, CountingPasswordHasher.ChecksByAccount[accountId]);
    }

    [Fact]
    public async Task SignIn_GivesTheSameStatuses_ForAKnownAndAnUnknownAddress_WhenTenArriveTogether()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser owner = await server.SignUpAsync();

        HttpStatusCode[] known = await GuessTogetherAsync(server, TestAccounts.Email);
        HttpStatusCode[] unknown = await GuessTogetherAsync(server, UnknownEmail);

        Assert.Equal(known.Order(), unknown.Order());
        Assert.Equal(4, known.Count(status => status == HttpStatusCode.Unauthorized));
        Assert.Equal(6, known.Count(status => status == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task SignIn_GivesTheSameAnswer_ForEveryKindOfFailure()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = await server.SignUpAsync();
        using HttpResponseMessage unconfirmedSignUp =
            await browser.PostAsync("/api/accounts", new { email = "unconfirmed@example.invalid" });

        string wrongPassword = await FailAsync(browser, TestAccounts.Email);
        string unknown = await FailAsync(browser, UnknownEmail);
        string unconfirmed = await FailAsync(browser, "unconfirmed@example.invalid");
        await server.QueryAsync("UPDATE identity.accounts SET lockout_ends_at = now() + interval '5 minutes'");
        string paused = await FailAsync(browser, TestAccounts.Email);

        Assert.Contains("sign-in-failed", wrongPassword, StringComparison.Ordinal);
        Assert.Equal(wrongPassword, unknown);
        Assert.Equal(wrongPassword, unconfirmed);
        Assert.Equal(wrongPassword, paused);
    }

    [Fact]
    public async Task SignIn_IsRefused_AfterTenTriesOfOneVisitorInAMinute()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        string antiForgeryToken = await browser.ReadAntiForgeryTokenAsync();

        HttpResponseMessage[] answers = await Task.WhenAll(Enumerable.Range(0, 11).Select(number =>
            browser.SendAsync(
                HttpMethod.Post,
                "/api/sessions",
                new { email = $"visitor{number}@example.invalid", password = WrongPassword },
                antiForgeryToken)));

        HttpResponseMessage refused =
            Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.TooManyRequests);
        Assert.NotNull(refused.Headers.RetryAfter);
    }

    private static async Task<string> FailAsync(TestBrowser browser, string email)
    {
        string antiForgeryToken = await browser.ReadAntiForgeryTokenAsync();
        long start = Stopwatch.GetTimestamp();
        using HttpResponseMessage answer = await browser.SendAsync(
            HttpMethod.Post, "/api/sessions", new { email, password = WrongPassword }, antiForgeryToken);
        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
        Assert.True(Stopwatch.GetElapsedTime(start) >= TimeSpan.FromMilliseconds(950), "The answer came too early.");
        string body = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Each answer has a random number of its own, for finding it in the log.
        return System.Text.RegularExpressions.Regex.Replace(body, "\"traceId\":\"[^\"]*\"", string.Empty);
    }

    private static async Task<HttpStatusCode> GuessAsync(TestServerHost server, string email)
    {
        using TestBrowser guesser = server.OpenBrowser();
        using HttpResponseMessage answer = await guesser.SignInAsync(email, WrongPassword);
        return answer.StatusCode;
    }

    private static async Task GuessWithSessionAsync(TestServerHost server, TestBrowser owner)
    {
        using TestBrowser guesser = server.OpenBrowser();
        guesser.CopySession(owner.SessionCookieValue!);
        using HttpResponseMessage answer = await guesser.SignInAsync(TestAccounts.Email, WrongPassword);
    }

    private static async Task<HttpStatusCode[]> GuessTogetherAsync(TestServerHost server, string email)
    {
        TestBrowser[] guessers = [.. Enumerable.Range(0, 10).Select(_ => server.OpenBrowser())];
        string[] antiForgeryTokens = await Task.WhenAll(guessers.Select(guesser => guesser.ReadAntiForgeryTokenAsync()));
        HttpResponseMessage[] answers = await Task.WhenAll(guessers.Zip(antiForgeryTokens, (guesser, antiForgeryToken) =>
            guesser.SendAsync(
                HttpMethod.Post, "/api/sessions", new { email, password = WrongPassword }, antiForgeryToken)));
        return [.. answers.Select(answer => answer.StatusCode)];
    }

    // Turns letters into capitals by the bits of the number, so that each try looks like another address.
    private static string SpellDifferently(int number) => string.Concat(TestAccounts.Email.Select(
        (letter, place) => place < 6 && (number & (1 << place)) != 0 ? char.ToUpperInvariant(letter) : letter));
}
