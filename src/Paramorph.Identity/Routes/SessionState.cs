using Paramorph.Identity.Models;

namespace Paramorph.Identity.Routes;

/// <summary>What the app knows about the session.</summary>
/// <param name="Account">The signed-in account, or null without a sign-in.</param>
/// <param name="AntiForgeryToken">The token for every request that changes something.</param>
/// <param name="StaffContactEmail">The address people write to for help.</param>
internal sealed record SessionState(SessionAccount? Account, string AntiForgeryToken, string StaffContactEmail);
