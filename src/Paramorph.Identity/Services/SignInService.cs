using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;
using Paramorph.Identity.Repositories;
using Paramorph.Identity.Utils;
using System.Security.Claims;
using System.Threading.RateLimiting;

namespace Paramorph.Identity.Services;

/// <summary>Signs people in with an email address and a password, and signs them out.</summary>
internal sealed class SignInService(
    AccountRepository accountRepository,
    ILogger<SignInService> logger,
    PasswordTurns passwordTurns,
    ResponsePacer responsePacer,
    SignInManager<Account> signInManager,
    UserManager<Account> userManager)
{
    private static readonly TimeSpan _shortestAnswer = TimeSpan.FromSeconds(1);

    // The same for every address, so that the waiting line does not show which ones have a password to check.
    private static readonly TimeSpan _turnLength = TimeSpan.FromSeconds(0.5);

    /// <summary>Checks an address and a password, and signs the person in.</summary>
    /// <param name="email">The address.</param>
    /// <param name="password">The password.</param>
    /// <param name="cancellationToken">Gives up the place in the line.</param>
    /// <returns>Whether the person is signed in. A failure never says why.</returns>
    internal Task<SignInStatus> SignInAsync(string email, string password, CancellationToken cancellationToken) =>
        responsePacer.RunAsync(_shortestAnswer, () => TakeTurnAsync(email, password, cancellationToken));

    /// <summary>Removes the cookie from this browser.</summary>
    /// <returns>A task that ends with the answer prepared.</returns>
    internal Task SignOutAsync() => signInManager.SignOutAsync();

    /// <summary>Ends every session of an account, in all browsers.</summary>
    /// <param name="user">The signed-in person.</param>
    /// <returns>False when the account is gone.</returns>
    /// <exception cref="InvalidOperationException">Identity could not store the change.</exception>
    internal async Task<bool> TrySignOutEverywhereAsync(ClaimsPrincipal user)
    {
        Account? account = await userManager.GetUserAsync(user);
        if (account is null)
        {
            return false;
        }

        IdentityResult result = await userManager.UpdateSecurityStampAsync(account);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"The sessions of account {account.Id} could not be ended: {result}");
        }

        await signInManager.SignOutAsync();
        logger.SignedOutEverywhere(account.Id);
        return true;
    }

    private async Task<SignInStatus> TakeTurnAsync(
        string email, string password, CancellationToken cancellationToken)
    {
        using RateLimitLease turn =
            await passwordTurns.WaitAsync(userManager.NormalizeEmail(email), cancellationToken);
        return turn.IsAcquired
            ? await responsePacer.RunAsync(_turnLength, () => CheckAsync(email, password))
            : SignInStatus.TooManyRequests;
    }

    private async Task<SignInStatus> CheckAsync(string email, string password)
    {
        // Read only after the turn has come. An account read before would not know about the latest wrong tries.
        Account? account = await accountRepository.FindLatestAsync(email);
        if (account is null)
        {
            return SignInStatus.Failed;
        }

        SignInResult result = await signInManager.CheckPasswordSignInAsync(
            account, password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            LogFailure(account, result);
            return SignInStatus.Failed;
        }

        await signInManager.SignInAsync(account, isPersistent: true);
        logger.SignedIn(account.Id);
        return SignInStatus.SignedIn;
    }

    private void LogFailure(Account account, SignInResult result)
    {
        logger.SignInFailed(account.Id, result.ToString());
        if (result.IsLockedOut)
        {
            logger.PasswordSignInPaused(account.Id);
        }
    }
}
