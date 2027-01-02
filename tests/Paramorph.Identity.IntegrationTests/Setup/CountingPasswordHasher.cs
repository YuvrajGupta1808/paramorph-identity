using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Paramorph.Identity.Models;
using System.Collections.Concurrent;

namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>Identity's own hasher, which also counts how many passwords were really checked.</summary>
internal sealed class CountingPasswordHasher(IOptions<PasswordHasherOptions> options) : PasswordHasher<Account>(options)
{
    internal static ConcurrentDictionary<Guid, int> ChecksByAccount { get; } = [];

    public override PasswordVerificationResult VerifyHashedPassword(
        Account user, string hashedPassword, string providedPassword)
    {
        ChecksByAccount.AddOrUpdate(user.Id, 1, (_, checks) => checks + 1);
        return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }
}
