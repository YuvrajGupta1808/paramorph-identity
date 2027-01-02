using System.Text.Json.Serialization;

namespace Paramorph.Identity.Routes;

/// <summary>Asks for a link.</summary>
/// <param name="Email">The address.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record EmailRequest(string? Email);
