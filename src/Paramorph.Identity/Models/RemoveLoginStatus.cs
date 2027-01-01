namespace Paramorph.Identity.Models;

/// <summary>What happened to the request to remove a way in.</summary>
internal enum RemoveLoginStatus
{
    /// <summary>The account changed at the same moment, and nothing was removed.</summary>
    ChangedMeanwhile,

    /// <summary>Without this way in, nobody could open the account any more.</summary>
    LastWayIn,

    /// <summary>The way in is gone.</summary>
    Removed,
}
