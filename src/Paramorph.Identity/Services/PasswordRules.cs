using Microsoft.AspNetCore.Identity;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Services;

/// <summary>Refuses passwords that are easy to guess although they are long enough.</summary>
internal sealed class PasswordRules : IPasswordValidator<Account>
{
    /// <summary>The longest password. Hashing a longer one would only cost time.</summary>
    internal const int MaxLength = 128;

    // NIST asks for 15 when a password is the only check (SP 800-63B-4, section 3.1.1.2).
    internal const int MinLength = 15;

    private const string CommonPasswordsResource = "Paramorph.Identity.Resources.common-passwords.txt";
    private static readonly Lazy<HashSet<string>> _commonPasswords = new(ReadCommonPasswords);

    /// <inheritdoc />
    public Task<IdentityResult> ValidateAsync(UserManager<Account> manager, Account user, string? password) =>
        Task.FromResult(IsAllowed(user.Email, password)
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError { Code = "PasswordNotAllowed" }));

    private static bool IsAllowed(string? email, string? password)
    {
        if (password is null || password.Length is < MinLength or > MaxLength)
        {
            return false;
        }

        return !string.Equals(password, email, StringComparison.OrdinalIgnoreCase)
            && !_commonPasswords.Value.Contains(password);
    }

    private static HashSet<string> ReadCommonPasswords()
    {
        using Stream stream = typeof(PasswordRules).Assembly.GetManifestResourceStream(CommonPasswordsResource)
            ?? throw new InvalidOperationException($"The resource {CommonPasswordsResource} is missing.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
