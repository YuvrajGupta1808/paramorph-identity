using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;
using Paramorph.Identity.Repositories;
using Paramorph.Identity.Utils;

namespace Paramorph.Identity.Services;

/// <summary>Sign-up and forgotten password: both send a link, and the link sets the password.</summary>
internal sealed class PasswordLinkService(
    AccountEmailWriter emailWriter,
    AccountRepository accountRepository,
    EmailSendRepository emailSendRepository,
    IAccountEmailSender emailSender,
    ILogger<PasswordLinkService> logger,
    ResponsePacer responsePacer,
    SignInManager<Account> signInManager,
    SignInMethodReader signInMethodReader,
    TimeProvider timeProvider,
    UserManager<Account> userManager)
{
    private static readonly TimeSpan _countedEmailLifetime = TimeSpan.FromDays(2);
    private static readonly TimeSpan _recentLinkAge = TimeSpan.FromDays(1);
    private static readonly TimeSpan _shortestAnswer = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan _unconfirmedLifetime = TimeSpan.FromDays(7);

    /// <summary>Sends a link for a new password, if the address has an account.</summary>
    /// <param name="email">The address.</param>
    /// <param name="cancellationToken">Ends the work.</param>
    /// <returns>The same for a known and an unknown address.</returns>
    internal Task<LinkRequestStatus> SendPasswordLinkAsync(string email, CancellationToken cancellationToken) =>
        responsePacer.RunAsync(_shortestAnswer, async () =>
        {
            if (await IsPausedAsync(EmailKind.PasswordLink, cancellationToken))
            {
                return LinkRequestStatus.EmailPaused;
            }

            Account? account = await userManager.FindByEmailAsync(email);
            return account is null
                ? LinkRequestStatus.Accepted
                : await SendAsync(account, EmailKind.PasswordLink, cancellationToken);
        });

    /// <summary>Makes an account if the address has none, and sends a link to choose its password.</summary>
    /// <param name="email">The address.</param>
    /// <param name="cancellationToken">Ends the work.</param>
    /// <returns>The same for a known and an unknown address.</returns>
    internal Task<LinkRequestStatus> SendSignUpLinkAsync(string email, CancellationToken cancellationToken) =>
        responsePacer.RunAsync(_shortestAnswer, async () =>
        {
            if (await IsPausedAsync(EmailKind.SignUpLink, cancellationToken))
            {
                return LinkRequestStatus.EmailPaused;
            }

            await CleanUpAsync(cancellationToken);
            Account account = await FindOrCreateAsync(email);
            return await SendAsync(account, EmailKind.SignUpLink, cancellationToken);
        });

    /// <summary>Sets the first or a new password, and signs the person in here and out everywhere else.</summary>
    /// <param name="email">The address from the link.</param>
    /// <param name="token">The secret from the link.</param>
    /// <param name="password">The password the person chose.</param>
    /// <param name="cancellationToken">Ends the sending of the email that tells about it.</param>
    /// <returns>Whether the password is set.</returns>
    internal async Task<PasswordResetStatus> SetPasswordAsync(
        string email, string token, string password, CancellationToken cancellationToken)
    {
        Account? account = await userManager.FindByEmailAsync(email);
        if (account is null)
        {
            return PasswordResetStatus.LinkNotValid;
        }

        bool isFirstSignIn = !account.EmailConfirmed;

        // Identity saves these three together with the password, and nothing when the link or password is refused.
        account.AccessFailedCount = 0;
        account.EmailConfirmed = true;
        account.LockoutEnd = null;
        IdentityResult result = await userManager.ResetPasswordAsync(account, token, password);
        if (!result.Succeeded)
        {
            return IsLinkRefused(result) ? PasswordResetStatus.LinkNotValid : PasswordResetStatus.PasswordNotAllowed;
        }

        logger.PasswordSet(account.Id);
        await signInManager.SignInAsync(account, isPersistent: true);
        if (!isFirstSignIn)
        {
            await emailSender.SendAsync(emailWriter.WriteNewPassword(account), cancellationToken);
        }

        return PasswordResetStatus.PasswordSet;
    }

    // Two uses of one link at the same moment: the second finds the account changed.
    private static bool IsLinkRefused(IdentityResult result) => result.Errors.Any(error => error.Code
        is nameof(IdentityErrorDescriber.ConcurrencyFailure) or nameof(IdentityErrorDescriber.InvalidToken));

    private async Task CleanUpAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        await accountRepository.DeleteUnconfirmedAsync(
            createdBefore: now - _unconfirmedLifetime, lastLinkBefore: now - _recentLinkAge, cancellationToken);
        await emailSendRepository.DeleteOldAsync(sentBefore: now - _countedEmailLifetime, cancellationToken);
    }

    private async Task<Account> FindOrCreateAsync(string email)
    {
        Account? knownAccount = await userManager.FindByEmailAsync(email);
        if (knownAccount is not null)
        {
            return knownAccount;
        }

        Account newAccount = Account.Create(email, timeProvider.GetUtcNow());
        if (await accountRepository.TryCreateAsync(newAccount))
        {
            return newAccount;
        }

        return await userManager.FindByEmailAsync(email)
            ?? throw new InvalidOperationException("The address was taken, and then its account was gone.");
    }

    private async Task<bool> IsPausedAsync(EmailKind kind, CancellationToken cancellationToken)
    {
        bool isPaused = await emailSendRepository.IsDailyLimitReachedAsync(kind, cancellationToken);
        if (isPaused)
        {
            logger.EmailsUsedUp(kind.ToString());
        }

        return isPaused;
    }

    private async Task<LinkRequestStatus> SendAsync(
        Account account, EmailKind kind, CancellationToken cancellationToken)
    {
        EmailPermission permission = await emailSendRepository.RequestAsync(account.Id, kind, cancellationToken);
        if (permission == EmailPermission.DailyLimitReached)
        {
            return LinkRequestStatus.EmailPaused;
        }

        if (permission == EmailPermission.Granted)
        {
            await emailSender.SendAsync(await WriteEmailAsync(account, kind), cancellationToken);
        }

        return LinkRequestStatus.Accepted;
    }

    private async Task<AccountEmail> WriteEmailAsync(Account account, EmailKind kind)
    {
        if (kind == EmailKind.SignUpLink && account.EmailConfirmed)
        {
            return emailWriter.WriteAccountExists(account, await signInMethodReader.ReadAsync(account));
        }

        string token = await userManager.GeneratePasswordResetTokenAsync(account);
        return kind == EmailKind.SignUpLink
            ? emailWriter.WriteSignUpLink(account, token)
            : emailWriter.WritePasswordLink(account, token);
    }
}
