using Microsoft.AspNetCore.Identity;
using Paramorph.Identity.Models;
using Paramorph.Identity.Repositories;
using Paramorph.Identity.Routes;
using System.Security.Claims;

namespace Paramorph.Identity.Services;

/// <summary>Reads what the app shows about the signed-in account.</summary>
internal sealed class SessionAccountReader(
    CreditRepository creditRepository, SignInMethodReader signInMethodReader, UserManager<Account> userManager)
{
    /// <summary>Reads the account of a session.</summary>
    /// <param name="session">The person of the session, so that nobody can ask for another account.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>The account, or null without a sign-in.</returns>
    internal async Task<SessionAccount?> ReadAsync(ClaimsPrincipal session, CancellationToken cancellationToken)
    {
        Account? account = await userManager.GetUserAsync(session);
        if (account is null)
        {
            return null;
        }

        CreditAccount credits = await creditRepository.ReadAsync(account.Id, cancellationToken);
        return new SessionAccount(
            credits.CreditsGranted,
            credits.CreditsGranted - credits.CreditsUsed,
            account.Email!,
            await signInMethodReader.ReadAsync(account));
    }
}
