using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Services;

/// <summary>Knows when the person signed in, so that an unlocked computer is not enough to change an account.</summary>
internal sealed class SessionAge(SignInManager<Account> signInManager, TimeProvider timeProvider)
{
    private static readonly TimeSpan _recentAge = TimeSpan.FromMinutes(10);

    /// <summary>Says whether the sign-in is recent enough to change the ways in or delete the account.</summary>
    /// <param name="httpContext">The request.</param>
    /// <returns>True within 10 minutes after the sign-in.</returns>
    internal async Task<bool> IsRecentAsync(HttpContext httpContext)
    {
        AuthenticateResult session = await httpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        return session.Properties?.IssuedUtc is DateTimeOffset signedInAt
            && timeProvider.GetUtcNow() - signedInAt <= _recentAge;
    }

    /// <summary>Gives this browser a new cookie with the old dates, after a change that ended every session.</summary>
    /// <param name="httpContext">The request.</param>
    /// <param name="account">The account.</param>
    /// <returns>A task that ends with the cookie prepared.</returns>
    internal async Task KeepSessionAsync(HttpContext httpContext, Account account)
    {
        AuthenticateResult session = await httpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        await signInManager.SignInAsync(account, new AuthenticationProperties
        {
            ExpiresUtc = session.Properties?.ExpiresUtc,
            IsPersistent = true,
            IssuedUtc = session.Properties?.IssuedUtc,
        });
    }
}
