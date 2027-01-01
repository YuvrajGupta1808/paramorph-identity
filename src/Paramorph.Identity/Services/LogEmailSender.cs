using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Services;

/// <summary>Writes emails to the log, on one computer only. The settings refuse this anywhere else.</summary>
internal sealed class LogEmailSender(ILogger<LogEmailSender> logger) : IAccountEmailSender
{
    /// <inheritdoc />
    public Task SendAsync(AccountEmail email, CancellationToken cancellationToken)
    {
        logger.EmailWritten(email.To, email.Subject, email.Text);
        return Task.CompletedTask;
    }
}
