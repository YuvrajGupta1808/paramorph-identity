using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>Answers in place of Google and GitHub, with the fields that the real ones send.</summary>
internal sealed class FakeProviders : HttpMessageHandler
{
    internal string Email { get; set; } = TestAccounts.Email;

    internal bool IsAway { get; set; }

    internal bool IsEmailVerified { get; set; } = true;

    /// <summary>The fixed ID of the person, at both providers.</summary>
    internal int PersonId { get; set; } = 1;

    internal static void Use(IServiceCollection services)
    {
        services.AddSingleton<FakeProviders>();
        services.AddOptions<GoogleOptions>("google")
            .Configure<FakeProviders>((options, providers) => options.BackchannelHttpHandler = providers);
        services.AddOptions<OAuthOptions>("github")
            .Configure<FakeProviders>((options, providers) => options.BackchannelHttpHandler = providers);
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage answer = new(IsAway ? HttpStatusCode.BadGateway : HttpStatusCode.OK)
        {
            Content = JsonContent.Create(Answer(request.RequestUri!)),
        };
        return Task.FromResult(answer);
    }

    private object Answer(Uri url) => (url.Host, url.AbsolutePath) switch
    {
        ("oauth2.googleapis.com", "/token") or ("github.com", "/login/oauth/access_token") =>
            new { access_token = "test-token-not-real", token_type = "Bearer" },
        ("www.googleapis.com", _) =>
            new { email = Email, email_verified = IsEmailVerified, sub = $"google-{PersonId}" },
        ("api.github.com", "/user") => new { email = "public@example.invalid", id = PersonId, login = "ada" },
        ("api.github.com", "/user/emails") => new object[]
        {
            new { email = "second@example.invalid", primary = false, verified = true },
            new { email = Email, primary = true, verified = IsEmailVerified },
        },
        _ => throw new InvalidOperationException($"Nobody should call {url}."),
    };
}
