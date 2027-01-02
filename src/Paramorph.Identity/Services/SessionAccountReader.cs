using Microsoft.AspNetCore.Identity;
using Paramorph.Identity.Models;
using System.Security.Claims;

namespace Paramorph.Identity.Services;

/// <summary>Reads what the app shows about the signed-in account.</summary>
internal sealed class SessionAccountReader(SignInMethodReader signInMethodReader, UserManager<Account> userManager)
{
    /// <summary>Reads the account.</summary>
    /// <param name="user">The person of the request.</param>
    /// <returns>The account, or null without a sign-in.</returns>
    internal async Task<SessionAccount?> ReadAsync(ClaimsPrincipal user)
    {
        Account? account = await userManager.GetUserAsync(user);
        return account is null
            ? null
            : new SessionAccount(account.Email!, await signInMethodReader.ReadAsync(account));
    }
}
