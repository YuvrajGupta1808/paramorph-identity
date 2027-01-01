namespace Paramorph.Identity.Routes;

/// <summary>The signed-in account, as the app sees it.</summary>
/// <param name="CreditsGranted">The AI credits it got.</param>
/// <param name="CreditsLeft">The AI credits that are left.</param>
/// <param name="Email">The address.</param>
/// <param name="SignInMethods">The ways in, in alphabetical order.</param>
internal sealed record SessionAccount(
    int CreditsGranted, int CreditsLeft, string Email, IReadOnlyList<string> SignInMethods);
