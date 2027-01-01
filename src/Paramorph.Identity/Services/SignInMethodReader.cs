using Microsoft.AspNetCore.Identity;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Services;

/// <summary>Reads in which ways an account signs in.</summary>
internal sealed class SignInMethodReader(UserManager<Account> userManager)
{
    private const string PasswordMethod = "password";

    /// <summary>Reads the ways in.</summary>
    /// <param name="account">The account.</param>
    /// <returns>Their names as the API uses them, in alphabetical order.</returns>
    internal async Task<IReadOnlyList<string>> ReadAsync(Account account)
    {
        IList<UserLoginInfo> externalLogins = await userManager.GetLoginsAsync(account);
        IEnumerable<string> methods = externalLogins.Select(login => login.LoginProvider);
        if (account.PasswordHash is not null)
        {
            methods = methods.Append(PasswordMethod);
        }

        return [.. methods.Order(StringComparer.Ordinal)];
    }
}
