namespace Paramorph.Identity.Models;

/// <summary>The signed-in account, as the app sees it.</summary>
/// <param name="Email">The address.</param>
/// <param name="SignInMethods">The ways in, in alphabetical order.</param>
internal sealed record SessionAccount(string Email, IReadOnlyList<string> SignInMethods);
