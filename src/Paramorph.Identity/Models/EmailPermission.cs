namespace Paramorph.Identity.Models;

/// <summary>Whether an email may be sent now.</summary>
internal enum EmailPermission
{
    /// <summary>This account had its emails for now.</summary>
    AccountLimitReached,

    /// <summary>All accounts together had the emails of this kind for the day.</summary>
    DailyLimitReached,

    /// <summary>The email may go out, and it is counted.</summary>
    Granted,
}
