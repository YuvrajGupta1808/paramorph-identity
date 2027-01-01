using Paramorph.Identity.Models;

namespace Paramorph.Identity.Services;

/// <summary>Sends emails to the owners of accounts.</summary>
internal interface IAccountEmailSender
{
    /// <summary>Sends one email. A failure goes to the log and is not thrown, because the page cannot tell it.</summary>
    /// <param name="email">The email.</param>
    /// <param name="cancellationToken">Ends the sending.</param>
    /// <returns>A task that ends once the email is out or has failed for good.</returns>
    public Task SendAsync(AccountEmail email, CancellationToken cancellationToken);
}
