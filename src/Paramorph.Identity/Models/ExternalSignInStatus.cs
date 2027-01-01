namespace Paramorph.Identity.Models;

/// <summary>What a visit to Google or GitHub led to.</summary>
internal enum ExternalSignInStatus
{
    /// <summary>This Google or GitHub account opens another Paramorph account.</summary>
    AlreadyUsed,

    /// <summary>The new way in is connected.</summary>
    Connected,

    /// <summary>Cancelled, or the provider did not answer.</summary>
    Failed,

    /// <summary>The address has an account, and the person has to sign in to it in a known way first.</summary>
    LinkNeeded,

    /// <summary>The provider gave no confirmed address.</summary>
    NoVerifiedEmail,

    /// <summary>The person is signed in.</summary>
    SignedIn,

    /// <summary>This visitor made too many new accounts.</summary>
    TooManyRequests,
}
