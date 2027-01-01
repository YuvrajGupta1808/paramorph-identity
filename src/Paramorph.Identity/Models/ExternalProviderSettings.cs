namespace Paramorph.Identity.Models;

/// <summary>How Paramorph is registered at Google or GitHub.</summary>
/// <param name="ClientId">The public name of the registration.</param>
/// <param name="ClientSecret">Its secret.</param>
public sealed record ExternalProviderSettings(string ClientId, string ClientSecret)
{
    /// <summary>Leaves the secret out, so that a log of the settings never holds it.</summary>
    /// <returns>The public name only.</returns>
    public override string ToString() => $"{nameof(ExternalProviderSettings)} {{ ClientId = {ClientId} }}";
}
