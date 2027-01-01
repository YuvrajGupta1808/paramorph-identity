using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Repositories;

/// <summary>What Identity's own store does not do: races between two requests, and the clean-up.</summary>
internal sealed class AccountRepository(
    AccountDbContext context, IdentitySettings settings, UserManager<Account> userManager)
{
    /// <summary>Connects a way in, unless another account has it.</summary>
    /// <param name="account">The account.</param>
    /// <param name="login">The Google or GitHub account.</param>
    /// <returns>False when it opens another account.</returns>
    /// <exception cref="InvalidOperationException">Identity refused it for another reason.</exception>
    internal Task<bool> TryConnectAsync(Account account, UserLoginInfo login) =>
        TrySaveAsync(async () => Require(await userManager.AddLoginAsync(account, login)));

    /// <summary>Stores a new account together with its way in, unless another request was faster.</summary>
    /// <param name="account">The account to store.</param>
    /// <param name="login">The Google or GitHub account.</param>
    /// <returns>False when the address or the way in is taken.</returns>
    /// <exception cref="InvalidOperationException">Identity refused one of the two for another reason.</exception>
    internal Task<bool> TryCreateAsync(Account account, UserLoginInfo login) =>
        TrySaveAsync(() => context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // Together, because an account without a way in could not be opened by its owner.
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();
            await CreateAsync(account);
            Require(await userManager.AddLoginAsync(account, login));
            await transaction.CommitAsync();
        }));

    /// <summary>Stores a new account, unless another request has just stored the same address.</summary>
    /// <param name="account">The account to store.</param>
    /// <returns>False when the address is taken.</returns>
    /// <exception cref="InvalidOperationException">Identity refused the account for another reason.</exception>
    internal Task<bool> TryCreateAsync(Account account) =>
        TrySaveAsync(() => CreateAsync(account));

    /// <summary>Deletes accounts that nobody confirmed, except those that got a link recently.</summary>
    /// <param name="createdBefore">Only accounts older than this are deleted.</param>
    /// <param name="lastLinkBefore">An account with a later link is kept.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>How many accounts were deleted.</returns>
    internal Task<int> DeleteUnconfirmedAsync(
        DateTimeOffset createdBefore, DateTimeOffset lastLinkBefore, CancellationToken cancellationToken) =>
        context.Users
            .Where(account => !account.EmailConfirmed && account.CreatedAt < createdBefore)
            .Where(account => !context.EmailSends.Any(
                send => send.AccountId == account.Id && send.SentAt >= lastLinkBefore))
            .ExecuteDeleteAsync(cancellationToken);

    private static bool IsTaken(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Identity refused a change to an account: {result}");
        }
    }

    private async Task CreateAsync(Account account)
    {
        // Saved together with the account, so that no account is ever without its credits.
        context.CreditAccounts.Add(new CreditAccount
        {
            AccountId = account.Id,
            CreditsGranted = settings.CreditsPerAccount,
        });
        Require(await userManager.CreateAsync(account));
    }

    private async Task<bool> TrySaveAsync(Func<Task> save)
    {
        try
        {
            await save();
            return true;
        }
        catch (DbUpdateException exception) when (IsTaken(exception))
        {
            // Without this, the refused rows would be saved again with the next change.
            context.ChangeTracker.Clear();
            return false;
        }
    }
}
