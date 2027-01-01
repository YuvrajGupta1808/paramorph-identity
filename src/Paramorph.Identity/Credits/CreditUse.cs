namespace Paramorph.Identity.Credits;

/// <summary>The answer to a request for one credit.</summary>
/// <param name="Status">What happened.</param>
/// <param name="CreditsLeft">The credits that are left. Null when the status is Unavailable.</param>
public sealed record CreditUse(CreditUseStatus Status, int? CreditsLeft);
