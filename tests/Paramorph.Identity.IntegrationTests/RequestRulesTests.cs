using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Paramorph.Identity.IntegrationTests.Setup;
using System.Net;
using System.Text.Json;

namespace Paramorph.Identity.IntegrationTests;

public sealed class RequestRulesTests(DatabaseFixture fixture)
{
    private static readonly string[] _openRoutes =
    [
        "DELETE /api/sessions/current",
        "GET /api/external-sign-ins/result",
        "GET /api/sessions/current",
        "POST /api/accounts",
        "POST /api/external-sign-ins",
        "POST /api/password-reset-links",
        "POST /api/password-resets",
        "POST /api/sessions",
    ];

    [Fact]
    public async Task Routes_AreClosedToVisitors_UnlessTheyAreOnTheOpenList()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser visitor = server.OpenBrowser();
        string csrfToken = await visitor.ReadCsrfTokenAsync();

        string[] openRoutes = [.. ReadRoutes(server)
            .Where(route => route.Metadata.GetMetadata<IAllowAnonymous>() is not null).Select(Describe)];
        foreach (RouteEndpoint route in ReadRoutes(server).Where(route => !_openRoutes.Contains(Describe(route))))
        {
            using HttpResponseMessage answer =
                await visitor.SendAsync(ReadMethod(route), ReadPath(route), body: null, csrfToken);
            Assert.Equal("sign-in", ReadRefusal(answer, await ReadTextAsync(answer))[..7]);
        }

        Assert.Equal(_openRoutes, openRoutes.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("no token")]
    [InlineData("token of somebody else")]
    [InlineData("foreign origin")]
    [InlineData("no origin")]
    public async Task ChangingRoutes_RefuseARequest_ThatMayComeFromAnotherSite(string trick)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser ada = await server.SignUpAsync("ada@example.invalid");
        using TestBrowser bob = await server.SignUpAsync("bob@example.invalid");
        string? csrfToken = trick switch
        {
            "no token" => null,
            "token of somebody else" => await bob.ReadCsrfTokenAsync(),
            _ => await ada.ReadCsrfTokenAsync(),
        };
        string? origin = trick switch
        {
            "foreign origin" => "https://evil.example.invalid",
            "no origin" => null,
            _ => TestServerHost.AppOrigin,
        };

        foreach (RouteEndpoint route in ReadRoutes(server).Where(route => ReadMethod(route) != HttpMethod.Get))
        {
            // Every body is readable, so that only the missing trust can stop the request.
            object? body = ReadMethod(route) == HttpMethod.Post ? new { email = "ada@example.invalid" } : null;
            using HttpResponseMessage answer =
                await ada.SendAsync(ReadMethod(route), ReadPath(route), body, csrfToken, origin);
            Assert.Equal("request-not-trusted", ReadRefusal(answer, await ReadTextAsync(answer)));
        }

        Assert.Equal("ada@example.invalid", await ada.ReadSignedInEmailAsync());
    }

    [Theory]
    [InlineData("https://app.example.invalid", true)]
    [InlineData("https://evil.example.invalid", false)]
    public async Task State_CanBeReadFromAnotherAddress_OnlyByTheApp(string origin, bool isExpected)
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();

        using HttpResponseMessage answer = await browser.SendAsync(
            HttpMethod.Get, "/api/sessions/current", body: null, csrfToken: null, origin);

        Assert.Equal(isExpected, answer.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Route_AnswersWithACode_WhenTheBodyHasAnUnknownField()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();

        using HttpResponseMessage answer = await browser.PostAsync(
            "/api/accounts", new { email = TestAccounts.Email, isStaff = true });

        string text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Contains("request-not-valid", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Route_Answers503WithoutDetails_WhenTheDatabaseIsAway()
    {
        await using TestServerHost server = await TestServerHost.StartWithoutDatabaseAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();

        using HttpResponseMessage answer = await browser.GetAsync("/api/sessions/current");

        string text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
        Assert.Contains("\"unavailable\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Npgsql", text, StringComparison.Ordinal);
    }

    private static string Describe(RouteEndpoint route) => $"{ReadMethod(route)} {ReadPath(route)}";

    private static HttpMethod ReadMethod(RouteEndpoint route) =>
        new(route.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods.Single());

    private static string ReadPath(RouteEndpoint route) =>
        route.RoutePattern.RawText!.Replace("{provider}", "google", StringComparison.Ordinal);

    // A route in the small window sends it to the closing page. Every other route answers with a code.
    private static string ReadRefusal(HttpResponseMessage answer, string text) => answer.Headers.Location is null
        ? JsonDocument.Parse(text).RootElement.GetProperty("code").GetString()!
        : TestBrowser.ReadResult(answer.Headers.Location);

    private static Task<string> ReadTextAsync(HttpResponseMessage answer) =>
        answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    private static IEnumerable<RouteEndpoint> ReadRoutes(TestServerHost server) =>
        server.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
}
