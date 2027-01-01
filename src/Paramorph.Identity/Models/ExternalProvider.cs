namespace Paramorph.Identity.Models;

/// <summary>The names of the companies that can say who a person is. The API and the database use them too.</summary>
internal static class ExternalProvider
{
    /// <summary>Sign-in with a GitHub account.</summary>
    internal const string GitHub = "github";

    /// <summary>Sign-in with a Google account.</summary>
    internal const string Google = "google";
}
