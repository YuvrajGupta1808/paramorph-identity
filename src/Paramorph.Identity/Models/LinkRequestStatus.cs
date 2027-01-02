namespace Paramorph.Identity.Models;

/// <summary>What happened to the request for a link.</summary>
internal enum LinkRequestStatus
{
    /// <summary>Done. It says nothing about whether the address has an account.</summary>
    Accepted,

    /// <summary>The emails of this kind are used up for the day, for everybody.</summary>
    EmailPaused,
}
