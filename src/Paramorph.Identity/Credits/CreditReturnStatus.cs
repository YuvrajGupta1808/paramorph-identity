namespace Paramorph.Identity.Credits;

/// <summary>Whether a credit came back.</summary>
public enum CreditReturnStatus
{
    /// <summary>The request never used a credit, or its credit came back before.</summary>
    NothingToReturn,

    /// <summary>The credit is back.</summary>
    Returned,

    /// <summary>The count could not be changed.</summary>
    Unavailable,
}
