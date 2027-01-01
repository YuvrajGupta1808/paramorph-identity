using Paramorph.Identity.Models;
using Paramorph.Identity.Services;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>Keeps the emails that the server would send.</summary>
internal sealed partial class FakeMailbox : IAccountEmailSender
{
    private readonly ConcurrentQueue<AccountEmail> _emails = new();

    internal IReadOnlyCollection<AccountEmail> Emails => _emails;

    public Task SendAsync(AccountEmail email, CancellationToken cancellationToken)
    {
        _emails.Enqueue(email);
        return Task.CompletedTask;
    }

    /// <summary>Reads the secret from the link in the newest email.</summary>
    /// <returns>The secret.</returns>
    internal string ReadNewestToken() =>
        Uri.UnescapeDataString(TokenInLink().Match(_emails.Last().Text).Groups["token"].Value);

    [GeneratedRegex(@"#choose-password\?email=\S+&token=(?<token>\S+)")]
    private static partial Regex TokenInLink();
}
