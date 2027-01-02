using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Paramorph.Identity.IntegrationTests.Setup;
using System.Net;

namespace Paramorph.Identity.IntegrationTests;

public sealed class RequestRulesTests(DatabaseFixture fixture)
{
    private static readonly string[] _openRoutes =
    [
        "DELETE /api/sessions/current",
        "GET /api/sessions/current",
        "POST /api/accounts",
        "POST /api/password-reset-links",
        "POST /api/password-resets",
        "POST /api/sessions",
    ];

    [Fact]
    public async Task Routes_AreClosedToVisitors_UnlessTheyAreOnTheOpenList()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser visitor = server.OpenBrowser();
        string antiForgeryToken = await visitor.ReadAntiForgeryTokenAsync();

        string[] openRoutes = [.. ReadRoutes(server)
            .Where(route => route.Metadata.GetMetadata<IAllowAnonymous>() is not null).Select(Describe)];
        foreach (RouteEndpoint route in ReadRoutes(server).Where(route => !_openRoutes.Contains(Describe(route))))
        {
            using HttpResponseMessage answer =
                await visitor.SendAsync(ReadMethod(route), ReadPath(route), body: null, antiForgeryToken);
            Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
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
        string? antiForgeryToken = trick switch
        {
            "no token" => null,
            "token of somebody else" => await bob.ReadAntiForgeryTokenAsync(),
            _ => await ada.ReadAntiForgeryTokenAsync(),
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
                await ada.SendAsync(ReadMethod(route), ReadPath(route), body, antiForgeryToken, origin);
            string text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
            Assert.Contains("request-not-trusted", text, StringComparison.Ordinal);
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
            HttpMethod.Get, "/api/sessions/current", body: null, antiForgeryToken: null, origin);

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
    public async Task LinkRequests_AreRefused_AfterTenOfOneVisitor()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();
        string antiForgeryToken = await browser.ReadAntiForgeryTokenAsync();

        HttpResponseMessage[] answers = await Task.WhenAll(Enumerable.Range(0, 11).Select(number =>
            browser.SendAsync(
                HttpMethod.Post,
                number % 2 == 0 ? "/api/accounts" : "/api/password-reset-links",
                new { email = $"visitor{number}@example.invalid" },
                antiForgeryToken)));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Requests_AreRefused_After120OfOneVisitorInAMinute()
    {
        await using TestServerHost server = await TestServerHost.StartAsync(fixture);
        using TestBrowser browser = server.OpenBrowser();

        HttpResponseMessage[] answers = await Task.WhenAll(
            Enumerable.Range(0, 121).Select(_ => browser.GetAsync("/api/sessions/current")));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData(16 * 1024, HttpStatusCode.Forbidden)]
    [InlineData((16 * 1024) + 1, HttpStatusCode.RequestEntityTooLarge)]
    public async Task Body_IsReadOnlyUpTo16Kilobytes(int bodyBytes, HttpStatusCode expected)
    {
        await using TestServerHost server = await TestServerHost.StartOnNetworkAsync(fixture);
        using HttpClient client = new() { BaseAddress = server.NetworkAddress };
        client.DefaultRequestHeaders.Add(TestBrowser.AddressHeader, "10.0.0.1");
        const string Start = "{\"email\":\"";
        const string End = "\"}";
        string body = Start + new string('a', bodyBytes - Start.Length - End.Length) + End;
        using StringContent content = new(body, mediaType: new("application/json"));

        using HttpResponseMessage answer = await client.PostAsync(
            new Uri("/api/accounts", UriKind.Relative), content, TestContext.Current.CancellationToken);

        // A body that was read gets the next refusal: the anti-forgery token is missing.
        Assert.Equal(expected, answer.StatusCode);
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

    private static string ReadPath(RouteEndpoint route) => route.RoutePattern.RawText!;

    private static IEnumerable<RouteEndpoint> ReadRoutes(TestServerHost server) =>
        server.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
}
