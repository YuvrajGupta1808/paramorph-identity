namespace Paramorph.Identity.Credits;

/// <summary>The answer to giving a credit back.</summary>
/// <param name="Status">What happened.</param>
/// <param name="CreditsLeft">The credits that are left. Null when the status is Unavailable.</param>
public sealed record CreditReturn(CreditReturnStatus Status, int? CreditsLeft);
