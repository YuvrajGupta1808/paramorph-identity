using System.Net;

namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>Makes accounts the way a person does.</summary>
internal static class TestAccounts
{
    internal const string Email = "ada@example.invalid";
    internal const string Password = "a long sentence for ada";

    /// <summary>Signs up, opens the link and chooses a password.</summary>
    /// <returns>The browser, signed in.</returns>
    internal static async Task<TestBrowser> SignUpAsync(this TestServerHost server, string email = Email)
    {
        TestBrowser browser = server.OpenBrowser();
        using HttpResponseMessage signUp = await browser.PostAsync("/api/accounts", new { email });
        Assert.Equal(HttpStatusCode.Accepted, signUp.StatusCode);
        using HttpResponseMessage reset =
            await browser.SetPasswordAsync(email, server.Mailbox.ReadNewestToken(), Password);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        return browser;
    }
}
