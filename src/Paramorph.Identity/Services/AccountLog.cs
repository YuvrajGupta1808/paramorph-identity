using Microsoft.Extensions.Logging;

namespace Paramorph.Identity.Services;

/// <summary>What is written to the log. It holds account IDs, and never an address, a password or a token.</summary>
internal static partial class AccountLog
{
    [LoggerMessage(LogLevel.Information, "Account {AccountId} was deleted")]
    internal static partial void AccountDeleted(this ILogger logger, Guid accountId);

    [LoggerMessage(LogLevel.Error, "The credit of account {AccountId} for request {RequestId} did not come back")]
    internal static partial void CreditNotReturned(this ILogger logger, Guid accountId, Guid requestId);

    [LoggerMessage(LogLevel.Error, "No credit of account {AccountId} could be taken for request {RequestId}")]
    internal static partial void CreditNotTaken(this ILogger logger, Guid accountId, Guid requestId);

    [LoggerMessage(LogLevel.Error, "The email for account {AccountId} could not be sent: {Reason}")]
    internal static partial void EmailFailed(this ILogger logger, Guid accountId, string reason);

    [LoggerMessage(LogLevel.Warning, "The emails of the kind {EmailKind} are used up for the day")]
    internal static partial void EmailsUsedUp(this ILogger logger, string emailKind);

    [LoggerMessage(LogLevel.Information, "Email to {Address} (only on one computer): {Subject}\n{Text}")]
    internal static partial void EmailWritten(this ILogger logger, string address, string subject, string text);

    [LoggerMessage(LogLevel.Warning, "The sign-in with {Provider} failed: {Reason}")]
    internal static partial void ExternalSignInFailed(this ILogger logger, string provider, string reason);

    [LoggerMessage(LogLevel.Information, "Account {AccountId} connected {Provider}")]
    internal static partial void LoginConnected(this ILogger logger, Guid accountId, string provider);

    [LoggerMessage(LogLevel.Information, "Account {AccountId} removed {Provider}")]
    internal static partial void LoginRemoved(this ILogger logger, Guid accountId, string provider);

    [LoggerMessage(LogLevel.Information, "Account {AccountId} chose a new password")]
    internal static partial void PasswordSet(this ILogger logger, Guid accountId);

    [LoggerMessage(LogLevel.Warning, "Account {AccountId} is paused after too many wrong passwords")]
    internal static partial void PasswordSignInPaused(this ILogger logger, Guid accountId);

    [LoggerMessage(LogLevel.Information, "Account {AccountId} signed in")]
    internal static partial void SignedIn(this ILogger logger, Guid accountId);

    [LoggerMessage(LogLevel.Information, "Account {AccountId} signed out everywhere")]
    internal static partial void SignedOutEverywhere(this ILogger logger, Guid accountId);

    [LoggerMessage(LogLevel.Information, "A sign-in to account {AccountId} failed: {Reason}")]
    internal static partial void SignInFailed(this ILogger logger, Guid accountId, string reason);
}
