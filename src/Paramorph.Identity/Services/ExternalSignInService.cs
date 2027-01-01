using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;
using Paramorph.Identity.Repositories;
using Paramorph.Identity.Utils;

namespace Paramorph.Identity.Services;

/// <summary>Decides what happens after somebody comes back from Google or GitHub.</summary>
internal sealed class ExternalSignInService(
    AccountEmailWriter emailWriter,
    AccountRepository accountRepository,
    IAccountEmailSender emailSender,
    ILogger<ExternalSignInService> logger,
    SignInManager<Account> signInManager,
    SignInMethodReader signInMethodReader,
    TimeProvider timeProvider,
    UserManager<Account> userManager,
    VisitorLimits visitorLimits)
{
    /// <summary>Connects a Google or GitHub account to the signed-in account.</summary>
    /// <param name="account">The signed-in account.</param>
    /// <param name="identity">The person as the provider names them.</param>
    /// <param name="cancellationToken">Ends the sending of the email that tells about it.</param>
    /// <returns>What happened.</returns>
    internal async Task<ExternalSignInResult> ConnectAsync(
        Account account, ExternalIdentity identity, CancellationToken cancellationToken)
    {
        Account? owner = await userManager.FindByLoginAsync(identity.Provider, identity.Key);
        if (owner is not null)
        {
            return ExternalSignInResult.From(
                owner.Id == account.Id ? ExternalSignInStatus.Connected : ExternalSignInStatus.AlreadyUsed);
        }

        // One account of each provider, because a way in is removed by the name of its provider.
        IReadOnlyList<string> methods = await signInMethodReader.ReadAsync(account);
        if (methods.Contains(identity.Provider))
        {
            return ExternalSignInResult.From(ExternalSignInStatus.Failed);
        }

        if (!await accountRepository.TryConnectAsync(account, CreateLogin(identity)))
        {
            return ExternalSignInResult.From(ExternalSignInStatus.AlreadyUsed);
        }

        logger.LoginConnected(account.Id, identity.Provider);
        await emailSender.SendAsync(emailWriter.WriteLoginConnected(account, identity.Provider), cancellationToken);
        return ExternalSignInResult.From(ExternalSignInStatus.Connected);
    }

    /// <summary>Removes a way in. Identity then ends every session, so the caller signs this browser in again.</summary>
    /// <param name="account">The signed-in account.</param>
    /// <param name="provider">The name of the provider.</param>
    /// <param name="cancellationToken">Ends the sending of the email that tells about it.</param>
    /// <returns>Whether it is gone.</returns>
    internal async Task<RemoveLoginStatus> RemoveAsync(
        Account account, string provider, CancellationToken cancellationToken)
    {
        IList<UserLoginInfo> logins = await userManager.GetLoginsAsync(account);
        UserLoginInfo? login = logins.SingleOrDefault(known => known.LoginProvider == provider);
        if (login is null)
        {
            return RemoveLoginStatus.Removed;
        }

        if (logins.Count == 1 && account.PasswordHash is null)
        {
            return RemoveLoginStatus.LastWayIn;
        }

        // Two removals at once would each see the other way in. The second then finds the account changed.
        IdentityResult result =
            await userManager.RemoveLoginAsync(account, login.LoginProvider, login.ProviderKey);
        if (!result.Succeeded)
        {
            return RemoveLoginStatus.ChangedMeanwhile;
        }

        logger.LoginRemoved(account.Id, provider);
        await emailSender.SendAsync(emailWriter.WriteLoginRemoved(account, provider), cancellationToken);
        return RemoveLoginStatus.Removed;
    }

    /// <summary>Signs a person in, and makes an account for a new one.</summary>
    /// <param name="identity">The person as the provider names them.</param>
    /// <param name="visitorKey">The visitor, for the limit on new accounts.</param>
    /// <returns>What happened.</returns>
    internal async Task<ExternalSignInResult> SignInAsync(ExternalIdentity identity, string visitorKey)
    {
        Account? knownAccount = await userManager.FindByLoginAsync(identity.Provider, identity.Key);
        if (knownAccount is not null)
        {
            return await OpenSessionAsync(knownAccount);
        }

        // An address counts only when the provider confirmed it. Otherwise anybody could name somebody else's.
        if (!EmailAddressReader.IsAddress(identity.ConfirmedEmail))
        {
            return ExternalSignInResult.From(ExternalSignInStatus.NoVerifiedEmail);
        }

        Account? sameAddress = await userManager.FindByEmailAsync(identity.ConfirmedEmail!);
        if (sameAddress is null)
        {
            return await CreateAccountAsync(identity, visitorKey);
        }

        return sameAddress.EmailConfirmed
            ? new ExternalSignInResult(
                ExternalSignInStatus.LinkNeeded, await signInMethodReader.ReadAsync(sameAddress))
            : await ConfirmAccountAsync(sameAddress, identity);
    }

    private static UserLoginInfo CreateLogin(ExternalIdentity identity) =>
        new(identity.Provider, identity.Key, providerDisplayName: null);

    private async Task<ExternalSignInResult> ConfirmAccountAsync(Account account, ExternalIdentity identity)
    {
        // It has no password yet, because choosing one confirms the address. So nobody else has a way in.
        account.EmailConfirmed = true;
        return await accountRepository.TryConnectAsync(account, CreateLogin(identity))
            ? await OpenSessionAsync(account)
            : ExternalSignInResult.From(ExternalSignInStatus.Failed);
    }

    private async Task<ExternalSignInResult> CreateAccountAsync(ExternalIdentity identity, string visitorKey)
    {
        if (visitorLimits.CountRequest(VisitorLimit.NewAccount, visitorKey) is not null)
        {
            return ExternalSignInResult.From(ExternalSignInStatus.TooManyRequests);
        }

        Account account = Account.Create(identity.ConfirmedEmail!, timeProvider.GetUtcNow());
        account.EmailConfirmed = true;
        if (await accountRepository.TryCreateAsync(account, CreateLogin(identity)))
        {
            return await OpenSessionAsync(account);
        }

        // A second click in the same moment made the account already.
        Account? madeMeanwhile = await userManager.FindByLoginAsync(identity.Provider, identity.Key);
        return madeMeanwhile is null
            ? ExternalSignInResult.From(ExternalSignInStatus.Failed)
            : await OpenSessionAsync(madeMeanwhile);
    }

    private async Task<ExternalSignInResult> OpenSessionAsync(Account account)
    {
        // A pause is about the password. Otherwise a stranger who guesses would also lock out Google and GitHub.
        if (account.LockoutEnd is not null)
        {
            await userManager.SetLockoutEndDateAsync(account, null);
        }

        await signInManager.SignInAsync(account, isPersistent: true);
        logger.SignedIn(account.Id);
        return ExternalSignInResult.From(ExternalSignInStatus.SignedIn);
    }
}
