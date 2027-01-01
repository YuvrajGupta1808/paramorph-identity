using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>Behaves like the app in one browser: it keeps cookies and sends the CSRF token.</summary>
internal sealed class TestBrowser : IDisposable
{
    internal const string AddressHeader = "X-Test-Address";
    internal const string CsrfHeader = "X-CSRF-TOKEN";
    internal const string SessionCookie = "__Host-paramorph-session";

    private static readonly Uri _apiUrl = new("https://api.example.invalid");
    private readonly HttpClient _client;
    private readonly CookieContainer _cookies = new();

    internal TestBrowser(TestServer server, IPAddress address)
    {
        CookieContainerHandler cookieHandler = new(_cookies) { InnerHandler = server.CreateHandler() };
        _client = new HttpClient(cookieHandler) { BaseAddress = _apiUrl };
        _client.DefaultRequestHeaders.Add(AddressHeader, address.ToString());
    }

    internal string? SessionCookieValue => _cookies.GetCookies(_apiUrl)[SessionCookie]?.Value;

    public void Dispose() => _client.Dispose();

    /// <summary>Continues from another internet address.</summary>
    internal void MoveTo(IPAddress address)
    {
        _client.DefaultRequestHeaders.Remove(AddressHeader);
        _client.DefaultRequestHeaders.Add(AddressHeader, address.ToString());
    }

    /// <summary>Puts the session of another browser into this one, as a thief would.</summary>
    internal void CopySession(string value) =>
        _cookies.Add(_apiUrl, new Cookie(SessionCookie, value, "/") { Secure = true });

    internal async Task<JsonElement> ReadStateAsync()
    {
        using HttpResponseMessage response = await GetAsync("/api/sessions/current");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    internal async Task<string?> ReadSignedInEmailAsync()
    {
        JsonElement account = (await ReadStateAsync()).GetProperty("account");
        return account.ValueKind == JsonValueKind.Null ? null : account.GetProperty("email").GetString();
    }

    internal async Task<string> ReadCsrfTokenAsync() =>
        (await ReadStateAsync()).GetProperty("csrfToken").GetString()!;

    internal Task<HttpResponseMessage> GetAsync(string path) => _client.GetAsync(new Uri(path, UriKind.Relative));

    internal async Task<HttpResponseMessage> DeleteAsync(string path) =>
        await SendAsync(HttpMethod.Delete, path, body: null, await ReadCsrfTokenAsync());

    internal async Task<HttpResponseMessage> PostAsync(string path, object body) =>
        await SendAsync(HttpMethod.Post, path, body, await ReadCsrfTokenAsync());

    internal async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, object? body, string? csrfToken, string? origin = TestServerHost.AppOrigin)
    {
        using HttpRequestMessage request = new(method, new Uri(path, UriKind.Relative));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (csrfToken is not null)
        {
            request.Headers.Add(CsrfHeader, csrfToken);
        }

        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        return await _client.SendAsync(request);
    }

    /// <summary>Sends a form, as the app does to open the small window.</summary>
    internal async Task<HttpResponseMessage> PostFormAsync(string path, string provider, string? csrfToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri(path, UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["csrfToken"] = csrfToken ?? string.Empty,
                ["provider"] = provider,
            }),
        };
        request.Headers.Add("Origin", TestServerHost.AppOrigin);
        return await _client.SendAsync(request);
    }

    /// <summary>Goes to Google or GitHub, agrees there, and comes back.</summary>
    /// <returns>Where the small window ends, after the #.</returns>
    internal async Task<string> VisitProviderAsync(
        string provider, string path = "/api/external-sign-ins", string? state = null, Action? beforeFinish = null)
    {
        using HttpResponseMessage start = await PostFormAsync(path, provider, await ReadCsrfTokenAsync());
        Uri providerUrl = start.Headers.Location!;
        if (providerUrl.Fragment.Length > 0)
        {
            return ReadResult(providerUrl);
        }

        string sentState = QueryHelpers.ParseQuery(providerUrl.Query)["state"]!;
        using HttpResponseMessage callback = await GetAsync(
            $"/api/external-sign-ins/{provider}/callback?code=test-code"
            + $"&state={Uri.EscapeDataString(state ?? sentState)}");
        Uri next = callback.Headers.Location!;
        if (next.IsAbsoluteUri)
        {
            return ReadResult(next);
        }

        beforeFinish?.Invoke();
        using HttpResponseMessage finish = await GetAsync(next.ToString());
        return ReadResult(finish.Headers.Location!);
    }

    internal Task<HttpResponseMessage> SignInAsync(string email, string password) =>
        PostAsync("/api/sessions", new { email, password });

    internal Task<HttpResponseMessage> SetPasswordAsync(string email, string token, string password) =>
        PostAsync("/api/password-resets", new { email, password, token });

    /// <summary>Reads the result for the app, and checks that the window ends on the app's own page.</summary>
    internal static string ReadResult(Uri closingUrl)
    {
        Assert.Equal($"{TestServerHost.AppOrigin}/signed-in.html", closingUrl.GetLeftPart(UriPartial.Path));
        return closingUrl.Fragment["#result=".Length..];
    }
}
