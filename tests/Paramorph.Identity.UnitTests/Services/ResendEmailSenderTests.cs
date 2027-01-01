using Microsoft.Extensions.Logging.Abstractions;
using Paramorph.Identity.Models;
using Paramorph.Identity.Services;
using System.Net;

namespace Paramorph.Identity.UnitTests.Services;

public sealed class ResendEmailSenderTests
{
    private static readonly AccountEmail _email =
        new(Guid.Empty, "ada@example.invalid", "A subject", "A text");

    [Fact]
    public async Task SendAsync_SendsOnce_WhenTheServiceAccepts()
    {
        using FakeEmailService service = new(HttpStatusCode.OK);

        await SendAsync(service);

        FakeEmailService.Call call = Assert.Single(service.Calls);
        Assert.Equal("Bearer test-key-not-real", call.Authorization);
        Assert.Contains("\"to\":[\"ada@example.invalid\"]", call.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(null)]
    public async Task SendAsync_TriesTwiceWithTheSameKeyAndDoesNotThrow_WhenTheServiceFails(HttpStatusCode? answer)
    {
        using FakeEmailService service = new(answer);

        await SendAsync(service);

        Assert.Equal(2, service.Calls.Count);
        Assert.Single(service.Calls.Select(call => call.IdempotencyKey).Distinct());
    }

    private static async Task SendAsync(FakeEmailService service)
    {
        using HttpClient client = new(service, disposeHandler: false);
        ResendEmailSender sender = new(
            client,
            NullLogger<ResendEmailSender>.Instance,
            new EmailServiceSettings("test-key-not-real", "hello@example.invalid"));
        await sender.SendAsync(_email, TestContext.Current.CancellationToken);
    }

    private sealed class FakeEmailService(HttpStatusCode? answer) : HttpMessageHandler
    {
        internal List<Call> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add(new Call(
                request.Headers.Authorization?.ToString(),
                await request.Content!.ReadAsStringAsync(cancellationToken),
                request.Headers.GetValues("Idempotency-Key").Single()));
            return answer is null
                ? throw new HttpRequestException("unreachable")
                : new HttpResponseMessage(answer.Value);
        }

        internal sealed record Call(string? Authorization, string Body, string IdempotencyKey);
    }
}
