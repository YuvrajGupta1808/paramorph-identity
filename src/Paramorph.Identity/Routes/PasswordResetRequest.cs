using System.Text.Json.Serialization;

namespace Paramorph.Identity.Routes;

/// <summary>Sets a password through a link.</summary>
/// <param name="Email">The address from the link.</param>
/// <param name="Password">The password the person chose.</param>
/// <param name="Token">The secret from the link.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record PasswordResetRequest(string? Email, string? Password, string? Token);
