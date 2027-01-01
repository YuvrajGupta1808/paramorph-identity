using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Paramorph.Identity.Services;

/// <summary>Sends emails through the service Resend.</summary>
internal sealed class ResendEmailSender(
    HttpClient httpClient, ILogger<ResendEmailSender> logger, EmailServiceSettings settings) : IAccountEmailSender
{
    private const string IdempotencyHeader = "Idempotency-Key";
    private const int MaxTries = 2;
    private static readonly Uri _emailsUrl = new("https://api.resend.com/emails");
    private static readonly TimeSpan _tryTimeout = TimeSpan.FromSeconds(5);

    /// <inheritdoc />
    public async Task SendAsync(AccountEmail email, CancellationToken cancellationToken)
    {
        // The service sends an email with the same key only once, so a second try never makes a second email.
        string idempotencyKey = Guid.CreateVersion7().ToString();
        string? failure = null;
        for (int tryNumber = 1; tryNumber <= MaxTries; tryNumber++)
        {
            failure = await TrySendAsync(email, idempotencyKey, cancellationToken);
            if (failure is null)
            {
                return;
            }
        }

        logger.EmailFailed(email.AccountId, failure!);
    }

    private async Task<string?> TrySendAsync(
        AccountEmail email, string idempotencyKey, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_tryTimeout);
        try
        {
            using HttpRequestMessage request = CreateRequest(email, idempotencyKey);
            using HttpResponseMessage response = await httpClient.SendAsync(request, timeout.Token);
            return response.IsSuccessStatusCode ? null : $"the service answered {(int)response.StatusCode}";
        }
        catch (HttpRequestException exception)
        {
            return $"the service could not be reached ({exception.HttpRequestError})";
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return "the service did not answer in time";
        }
    }

    private HttpRequestMessage CreateRequest(AccountEmail email, string idempotencyKey)
    {
        HttpRequestMessage request = new(HttpMethod.Post, _emailsUrl)
        {
            Content = JsonContent.Create(new
            {
                from = settings.From,
                subject = email.Subject,
                text = email.Text,
                to = new[] { email.To },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        request.Headers.Add(IdempotencyHeader, idempotencyKey);
        return request;
    }
}
