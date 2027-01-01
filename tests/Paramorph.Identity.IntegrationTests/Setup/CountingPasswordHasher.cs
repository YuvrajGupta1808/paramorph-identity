using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>Identity's own hasher, which also counts how many passwords were really checked.</summary>
internal sealed class CountingPasswordHasher(IOptions<PasswordHasherOptions> options) : PasswordHasher<Account>(options)
{
    private static readonly Lock _counting = new();

    internal static Dictionary<Guid, int> ChecksByAccount { get; } = [];

    public override PasswordVerificationResult VerifyHashedPassword(
        Account user, string hashedPassword, string providedPassword)
    {
        lock (_counting)
        {
            ChecksByAccount[user.Id] = ChecksByAccount.GetValueOrDefault(user.Id) + 1;
        }

        return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }
}
