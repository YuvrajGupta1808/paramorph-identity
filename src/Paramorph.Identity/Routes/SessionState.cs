namespace Paramorph.Identity.Routes;

/// <summary>What the app knows about the session.</summary>
/// <param name="Account">The signed-in account, or null without a sign-in.</param>
/// <param name="CreditsForNewAccount">The AI credits that a new account gets.</param>
/// <param name="CsrfToken">The token for every request that changes something.</param>
/// <param name="ExternalProviders">The providers that the login page offers, in alphabetical order.</param>
/// <param name="StaffContactEmail">The address people write to for help.</param>
internal sealed record SessionState(
    SessionAccount? Account,
    int CreditsForNewAccount,
    string CsrfToken,
    IReadOnlyList<string> ExternalProviders,
    string StaffContactEmail);
