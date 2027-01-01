namespace Paramorph.Identity.Models;

/// <summary>How many credits an account got, and how many it used.</summary>
internal sealed class CreditAccount
{
    /// <summary>The account.</summary>
    public Guid AccountId { get; init; }

    /// <summary>What it got.</summary>
    public int CreditsGranted { get; init; }

    /// <summary>What it used. The database keeps it between 0 and what it got.</summary>
    public int CreditsUsed { get; init; }
}
