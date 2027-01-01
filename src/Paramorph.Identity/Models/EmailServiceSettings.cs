namespace Paramorph.Identity.Models;

/// <summary>How to reach the service that sends the emails.</summary>
/// <param name="ApiKey">The secret key of the service.</param>
/// <param name="From">The sender's address.</param>
public sealed record EmailServiceSettings(string ApiKey, string From)
{
    /// <summary>Leaves the key out, so that a log of the settings never holds it.</summary>
    /// <returns>The sender's address only.</returns>
    public override string ToString() => $"{nameof(EmailServiceSettings)} {{ From = {From} }}";
}
