namespace Paramorph.Identity.Models;

/// <summary>What happened to a sign-in with an email address and a password.</summary>
internal enum SignInStatus
{
    /// <summary>Refused. The reason is never told, because it would show who has an account.</summary>
    Failed,

    /// <summary>The person is signed in.</summary>
    SignedIn,

    /// <summary>Too many tries for this address are waiting.</summary>
    TooManyRequests,
}
