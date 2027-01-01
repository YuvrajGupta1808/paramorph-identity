namespace Paramorph.Identity.Credits;

/// <summary>Whether an AI request may run.</summary>
public enum CreditUseStatus
{
    /// <summary>No credit is left, and the AI must not run.</summary>
    OutOfCredits,

    /// <summary>The count could not be read, and the AI must not run.</summary>
    Unavailable,

    /// <summary>One credit is taken, and the AI may run.</summary>
    Used,
}
