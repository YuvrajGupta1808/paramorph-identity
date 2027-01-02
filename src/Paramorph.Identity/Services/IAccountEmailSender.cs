using Paramorph.Identity.Models;

namespace Paramorph.Identity.Services;

/// <summary>Sends emails to the owners of accounts.</summary>
internal interface IAccountEmailSender
{
    /// <summary>
    /// Sends one email. A failure goes to the log and is not thrown, because the page cannot tell it. Nothing can
    /// cancel it, because the email is counted already and a person may close the page right away.
    /// </summary>
    /// <param name="email">The email.</param>
    /// <returns>A task that ends once the email is out or has failed for good.</returns>
    public Task SendAsync(AccountEmail email);
}
