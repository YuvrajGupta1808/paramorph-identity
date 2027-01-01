using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Services;

/// <summary>Deletes an account with everything that belongs to it.</summary>
internal sealed class AccountDeletionService(
    ILogger<AccountDeletionService> logger, SignInManager<Account> signInManager, UserManager<Account> userManager)
{
    /// <summary>Deletes an account and signs out. The database removes its other rows together with it.</summary>
    /// <param name="account">The account of the session.</param>
    /// <returns>False when the account changed at the same moment, and nothing was deleted.</returns>
    internal async Task<bool> TryDeleteAsync(Account account)
    {
        IdentityResult result = await userManager.DeleteAsync(account);
        if (!result.Succeeded)
        {
            return false;
        }

        await signInManager.SignOutAsync();
        logger.AccountDeleted(account.Id);
        return true;
    }
}
