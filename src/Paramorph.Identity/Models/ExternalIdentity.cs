namespace Paramorph.Identity.Models;

/// <summary>The person as Google or GitHub names them.</summary>
/// <param name="Provider">One of <see cref="ExternalProvider"/>.</param>
/// <param name="Key">The fixed ID at the provider, which stays when the address changes.</param>
/// <param name="ConfirmedEmail">An address that the provider has confirmed, or null.</param>
internal sealed record ExternalIdentity(string Provider, string Key, string? ConfirmedEmail);
