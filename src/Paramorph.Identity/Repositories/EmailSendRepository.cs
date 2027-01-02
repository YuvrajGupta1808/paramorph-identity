using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Repositories;

/// <summary>Counts the emails, so that nobody floods a mailbox or uses up the day's emails.</summary>
internal sealed class EmailSendRepository(
    AccountDbContext context, IdentitySettings settings, TimeProvider timeProvider)
{
    // Any fixed number works, as long as nothing else in this database locks the same one.
    private const long CountingLock = 7_268_001;

    private const int MaxLinksPerAccountAndDay = 10;
    private const int MaxLinksPerAccountAndHour = 3;

    /// <summary>Says whether the emails of a kind are used up for the day, for everybody.</summary>
    /// <param name="kind">What the email is for.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>True when no more may be sent.</returns>
    internal async Task<bool> IsDailyLimitReachedAsync(EmailKind kind, CancellationToken cancellationToken)
    {
        DateTimeOffset oneDayAgo = timeProvider.GetUtcNow().AddDays(-1);
        int sentToday = await context.EmailSends.CountAsync(
            send => send.Kind == kind && send.SentAt > oneDayAgo, cancellationToken);
        return sentToday >= ReadDailyLimit(kind);
    }

    /// <summary>
    /// Asks to send one link. It counts for the day also when no email goes out. Otherwise the day's count would
    /// tell a stranger which addresses have an account.
    /// </summary>
    /// <param name="accountId">The account that gets the email, or null when the address has none.</param>
    /// <param name="kind">What the email is for.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>Whether it may go out, or which limit stands against it.</returns>
    internal Task<EmailPermission> RequestLinkAsync(
        Guid? accountId, EmailKind kind, CancellationToken cancellationToken) =>
        context.Database.CreateExecutionStrategy().ExecuteAsync(
            cancellation => CountOneAsync(accountId, kind, cancellation), cancellationToken);

    /// <summary>Deletes rows that no limit looks at any more.</summary>
    /// <param name="sentBefore">Only older rows are deleted.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>How many rows were deleted.</returns>
    internal Task<int> DeleteOldAsync(DateTimeOffset sentBefore, CancellationToken cancellationToken) =>
        context.EmailSends.Where(send => send.SentAt < sentBefore).ExecuteDeleteAsync(cancellationToken);

    private async Task<EmailPermission> CountOneAsync(
        Guid? accountId, EmailKind kind, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction =
            await context.Database.BeginTransactionAsync(cancellationToken);

        // Without the lock, requests at the same moment all count before any of them adds its row.
        await context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({CountingLock})", cancellationToken);
        if (await IsDailyLimitReachedAsync(kind, cancellationToken))
        {
            return EmailPermission.DailyLimitReached;
        }

        bool isAccountFull = accountId is not null
            && await IsAccountLimitReachedAsync(accountId.Value, cancellationToken);

        // Without the account, so that asking again and again does not keep its mailbox closed.
        Guid? countedAccountId = isAccountFull ? null : accountId;

        // A tracked row would be added twice when the database connection breaks and this runs again.
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO identity.email_sends (id, account_id, kind, sent_at)
            VALUES ({Guid.CreateVersion7()}, {countedAccountId}, {kind.ToString()}, {timeProvider.GetUtcNow()})
            """,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return isAccountFull ? EmailPermission.AccountLimitReached : EmailPermission.Granted;
    }

    private async Task<bool> IsAccountLimitReachedAsync(Guid accountId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset oneDayAgo = now.AddDays(-1);
        DateTimeOffset oneHourAgo = now.AddHours(-1);
        List<DateTimeOffset> sentToday = await context.EmailSends
            .Where(send => send.AccountId == accountId && send.SentAt > oneDayAgo)
            .Select(send => send.SentAt)
            .ToListAsync(cancellationToken);
        return sentToday.Count >= MaxLinksPerAccountAndDay
            || sentToday.Count(sentAt => sentAt > oneHourAgo) >= MaxLinksPerAccountAndHour;
    }

    private int ReadDailyLimit(EmailKind kind) => kind switch
    {
        EmailKind.PasswordLink => settings.EmailLimits.PasswordLinksPerDay,
        EmailKind.SignUpLink => settings.EmailLimits.SignUpLinksPerDay,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "This kind of email has no limit."),
    };
}
