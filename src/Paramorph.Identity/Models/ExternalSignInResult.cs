namespace Paramorph.Identity.Models;

/// <summary>How a visit to Google or GitHub ended.</summary>
/// <param name="Status">What happened.</param>
/// <param name="SignInMethods">With LinkNeeded, the ways in that the account has. Otherwise empty.</param>
internal sealed record ExternalSignInResult(ExternalSignInStatus Status, IReadOnlyList<string> SignInMethods)
{
    /// <summary>A result without ways in.</summary>
    /// <param name="status">What happened.</param>
    /// <returns>The result.</returns>
    internal static ExternalSignInResult From(ExternalSignInStatus status) => new(status, []);
}
