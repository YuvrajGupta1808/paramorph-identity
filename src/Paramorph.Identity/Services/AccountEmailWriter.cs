using Paramorph.Identity.Models;

namespace Paramorph.Identity.Services;

/// <summary>Writes the texts of the emails, with links that open the app.</summary>
internal sealed class AccountEmailWriter(IdentitySettings settings)
{
    /// <summary>How long a link works. The texts and the links share it.</summary>
    internal static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(3);

    private const string ChoosePasswordPage = "choose-password";

    /// <summary>Tells somebody who signs up again that there is an account already.</summary>
    /// <param name="account">The account.</param>
    /// <param name="signInMethods">The ways in, as the API names them.</param>
    /// <returns>The email.</returns>
    internal AccountEmail WriteAccountExists(Account account, IReadOnlyCollection<string> signInMethods) => Write(
        account,
        "You already have a Paramorph Studio account",
        $"""
        Somebody, probably you, tried to sign up to Paramorph Studio with this address. It already has an account.

        How it signs in: {string.Join(", ", signInMethods)}.
        Open {settings.AppUrl} and press "Sign in". "Forgot password?" is there too.

        If this was not you, you do not have to do anything.
        """);

    /// <summary>Writes the email with the link for a new password.</summary>
    /// <param name="account">The account.</param>
    /// <param name="token">The secret of the link.</param>
    /// <returns>The email.</returns>
    internal AccountEmail WritePasswordLink(Account account, string token) => Write(
        account,
        "Choose a new password for Paramorph Studio",
        $"""
        Open this link to choose a new password for Paramorph Studio. It works once, for {LinkLifetime.TotalHours:0} hours:

        {WriteLink(account, token)}

        If you did not ask for it, you do not have to do anything. Your password stays as it is.
        """);

    /// <summary>Writes the email with the link that finishes a sign-up.</summary>
    /// <param name="account">The account.</param>
    /// <param name="token">The secret of the link.</param>
    /// <returns>The email.</returns>
    internal AccountEmail WriteSignUpLink(Account account, string token) => Write(
        account,
        "Finish your sign-up to Paramorph Studio",
        $"""
        Open this link to choose your password for Paramorph Studio. It works once, for {LinkLifetime.TotalHours:0} hours:

        {WriteLink(account, token)}

        If you did not sign up, you do not have to do anything. The account is deleted after some days.
        """);

    private static AccountEmail Write(Account account, string subject, string text) =>
        new(account.Id, ReadAddress(account), subject, text);

    private static string ReadAddress(Account account) =>
        account.Email ?? throw new InvalidOperationException($"Account {account.Id} has no address.");

    // A browser sends nothing after the # to any server, so the secret stays out of every server's log.
    private string WriteLink(Account account, string token) =>
        $"{settings.AppUrl}#{ChoosePasswordPage}"
        + $"?email={Uri.EscapeDataString(ReadAddress(account))}&token={Uri.EscapeDataString(token)}";
}
