using Microsoft.AspNetCore.Identity;

namespace Paramorph.Identity.Models;

/// <summary>A person's account. The user name that Identity asks for is the ID as text.</summary>
internal sealed class Account : IdentityUser<Guid>
{
    /// <summary>When the account was made, to find those that nobody confirmed.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Makes a new account, which is not stored yet.</summary>
    /// <param name="email">Its address.</param>
    /// <param name="createdAt">The time of now.</param>
    /// <returns>The account, not confirmed and without a way in.</returns>
    internal static Account Create(string email, DateTimeOffset createdAt)
    {
        Guid accountId = Guid.CreateVersion7();
        return new Account
        {
            CreatedAt = createdAt,
            Email = email,
            Id = accountId,
            UserName = accountId.ToString(),
        };
    }
}
