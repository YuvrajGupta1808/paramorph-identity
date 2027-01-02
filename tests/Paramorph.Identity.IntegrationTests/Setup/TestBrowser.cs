using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>Behaves like the app in one browser: it keeps cookies and sends the anti-forgery token.</summary>
internal sealed class TestBrowser : IDisposable
{
    internal const string AddressHeader = "X-Test-Address";
    private const string AntiForgeryHeader = "X-Anti-Forgery-Token";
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

    internal async Task<string> ReadAntiForgeryTokenAsync() =>
        (await ReadStateAsync()).GetProperty("antiForgeryToken").GetString()!;

    internal Task<HttpResponseMessage> GetAsync(string path) => _client.GetAsync(new Uri(path, UriKind.Relative));

    internal async Task<HttpResponseMessage> DeleteAsync(string path) =>
        await SendAsync(HttpMethod.Delete, path, body: null, await ReadAntiForgeryTokenAsync());

    internal async Task<HttpResponseMessage> PostAsync(string path, object body) =>
        await SendAsync(HttpMethod.Post, path, body, await ReadAntiForgeryTokenAsync());

    internal async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, object? body, string? antiForgeryToken, string? origin = TestServerHost.AppOrigin)
    {
        using HttpRequestMessage request = new(method, new Uri(path, UriKind.Relative));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (antiForgeryToken is not null)
        {
            request.Headers.Add(AntiForgeryHeader, antiForgeryToken);
        }

        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        return await _client.SendAsync(request);
    }

    internal Task<HttpResponseMessage> SignInAsync(string email, string password) =>
        PostAsync("/api/sessions", new { email, password });

    internal Task<HttpResponseMessage> SetPasswordAsync(string email, string token, string password) =>
        PostAsync("/api/password-resets", new { email, password, token });
}
