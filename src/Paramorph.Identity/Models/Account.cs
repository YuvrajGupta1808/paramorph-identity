using Microsoft.AspNetCore.Identity;

namespace Paramorph.Identity.Models;

/// <summary>A person's account. The user name that Identity asks for is the ID as text.</summary>
internal sealed class Account : IdentityUser<Guid>
{
    /// <summary>When the account was made, to find those that nobody confirmed.</summary>
    public DateTimeOffset CreatedAt { get; init; }
}
