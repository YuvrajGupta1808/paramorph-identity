using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Paramorph.Identity.Credits;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Repositories;

/// <summary>Takes credits and gives them back, so that two requests never use the same last one.</summary>
internal sealed class CreditRepository(AccountDbContext context, TimeProvider timeProvider)
{
    /// <summary>Reads the credits of an account.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>What it got and what it used.</returns>
    internal Task<CreditAccount> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.CreditAccounts.AsNoTracking()
            .SingleAsync(credits => credits.AccountId == accountId, cancellationToken);

    /// <summary>Gives the credit of a request back, at most once.</summary>
    /// <param name="accountId">The account that used it.</param>
    /// <param name="requestId">The request.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>What happened, and the credits that are left.</returns>
    internal Task<CreditReturn> ReturnAsync(Guid accountId, Guid requestId, CancellationToken cancellationToken) =>
        InTransactionAsync(cancellation => ReturnOneAsync(accountId, requestId, cancellation), cancellationToken);

    /// <summary>Takes one credit for a request, unless none is left.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="requestId">The request.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>What happened, and the credits that are left.</returns>
    /// <exception cref="InvalidOperationException">The request cannot belong to this account.</exception>
    internal Task<CreditUse> UseAsync(Guid accountId, Guid requestId, CancellationToken cancellationToken) =>
        InTransactionAsync(cancellation => UseOneAsync(accountId, requestId, cancellation), cancellationToken);

    private async Task<TResult> InTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> work, CancellationToken cancellationToken) =>
        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async cancellation =>
            {
                // Work that wants to keep its changes commits them. Anything else is undone here.
                await using IDbContextTransaction transaction =
                    await context.Database.BeginTransactionAsync(cancellation);
                return await work(cancellation);
            },
            cancellationToken);

    private async Task<int> ReadCreditsLeftAsync(Guid accountId, CancellationToken cancellationToken)
    {
        CreditAccount credits = await ReadAsync(accountId, cancellationToken);
        return credits.CreditsGranted - credits.CreditsUsed;
    }

    private async Task<CreditUse> ReadEarlierUseAsync(
        Guid accountId, Guid requestId, CancellationToken cancellationToken)
    {
        CreditUseRecord earlierUse = await context.CreditUses.AsNoTracking()
            .SingleAsync(use => use.RequestId == requestId, cancellationToken);
        return earlierUse.AccountId == accountId && earlierUse.ReturnedAt is null
            ? new CreditUse(CreditUseStatus.Used, await ReadCreditsLeftAsync(accountId, cancellationToken))
            : throw new InvalidOperationException(
                $"Request {requestId} belongs to another account, or its credit was already given back.");
    }

    private async Task<CreditReturn> ReturnOneAsync(
        Guid accountId, Guid requestId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        int returnedUses = await context.CreditUses
            .Where(use => use.RequestId == requestId && use.AccountId == accountId && use.ReturnedAt == null)
            .ExecuteUpdateAsync(use => use.SetProperty(row => row.ReturnedAt, now), cancellationToken);
        if (returnedUses == 0)
        {
            return new CreditReturn(
                CreditReturnStatus.NothingToReturn, await ReadCreditsLeftAsync(accountId, cancellationToken));
        }

        await context.CreditAccounts.Where(credits => credits.AccountId == accountId).ExecuteUpdateAsync(
            credits => credits.SetProperty(row => row.CreditsUsed, row => row.CreditsUsed - 1), cancellationToken);
        int creditsLeft = await ReadCreditsLeftAsync(accountId, cancellationToken);
        await context.Database.CommitTransactionAsync(cancellationToken);
        return new CreditReturn(CreditReturnStatus.Returned, creditsLeft);
    }

    private async Task<CreditUse> UseOneAsync(Guid accountId, Guid requestId, CancellationToken cancellationToken)
    {
        if (!await TryWriteUseAsync(accountId, requestId, cancellationToken))
        {
            return await ReadEarlierUseAsync(accountId, requestId, cancellationToken);
        }

        // One command, so PostgreSQL lets a second request wait here and then checks the condition again.
        int changedAccounts = await context.CreditAccounts
            .Where(credits => credits.AccountId == accountId && credits.CreditsUsed < credits.CreditsGranted)
            .ExecuteUpdateAsync(
                credits => credits.SetProperty(row => row.CreditsUsed, row => row.CreditsUsed + 1),
                cancellationToken);
        if (changedAccounts == 0)
        {
            return new CreditUse(CreditUseStatus.OutOfCredits, CreditsLeft: 0);
        }

        int creditsLeft = await ReadCreditsLeftAsync(accountId, cancellationToken);
        await context.Database.CommitTransactionAsync(cancellationToken);
        return new CreditUse(CreditUseStatus.Used, creditsLeft);
    }

    // False when this request took a credit before.
    private async Task<bool> TryWriteUseAsync(Guid accountId, Guid requestId, CancellationToken cancellationToken)
    {
        try
        {
            int addedUses = await context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO identity.credit_uses (request_id, account_id, used_at)
                VALUES ({requestId}, {accountId}, {timeProvider.GetUtcNow()})
                ON CONFLICT (request_id) DO NOTHING
                """,
                cancellationToken);
            return addedUses == 1;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            throw new InvalidOperationException($"Account {accountId} does not exist any more.", exception);
        }
    }
}
