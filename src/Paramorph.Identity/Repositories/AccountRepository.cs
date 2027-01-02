using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Repositories;

/// <summary>What Identity's own store does not do: fresh reads, a race between two sign-ups, and the clean-up.</summary>
internal sealed class AccountRepository(AccountDbContext context, UserManager<Account> userManager)
{
    /// <summary>
    /// Finds an account as it is in the database now. A request with a session has read its account before, and
    /// Entity Framework would hand out that older copy.
    /// </summary>
    /// <param name="email">The address.</param>
    /// <returns>The account, or null when the address has none.</returns>
    internal Task<Account?> FindLatestAsync(string email)
    {
        context.ChangeTracker.Clear();
        return userManager.FindByEmailAsync(email);
    }

    /// <summary>Stores a new account, unless another request has just stored the same address.</summary>
    /// <param name="account">The account to store.</param>
    /// <returns>False when the address is taken.</returns>
    /// <exception cref="InvalidOperationException">Identity refused the account for another reason.</exception>
    internal async Task<bool> TryCreateAsync(Account account)
    {
        try
        {
            IdentityResult result = await userManager.CreateAsync(account);
            return result.Succeeded
                ? true
                : throw new InvalidOperationException($"Identity refused a new account: {result}");
        }
        catch (DbUpdateException exception) when (IsTaken(exception))
        {
            // Without this, the refused account would be saved again with the next change.
            context.ChangeTracker.Clear();
            return false;
        }
    }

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
}
