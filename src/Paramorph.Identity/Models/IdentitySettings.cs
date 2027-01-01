using System.Security.Cryptography.X509Certificates;

namespace Paramorph.Identity.Models;

/// <summary>The settings of sign-in, read and checked once at the start.</summary>
public sealed record IdentitySettings
{
    /// <summary>The app's address, without a path. Only this address may call the API.</summary>
    public required Uri AppUrl { get; init; }

    /// <summary>The AI credits that a new account gets, once.</summary>
    public required int CreditsPerAccount { get; init; }

    /// <summary>How to reach the database as the user with the fewest rights.</summary>
    public required string DatabaseConnection { get; init; }

    /// <summary>How many emails may go out in a day.</summary>
    public required EmailLimits EmailLimits { get; init; }

    /// <summary>The email service, or null on one computer, where emails go to the log.</summary>
    public EmailServiceSettings? EmailService { get; init; }

    /// <summary>The registration at GitHub, or null on one computer, where this way in is then not offered.</summary>
    public ExternalProviderSettings? GitHub { get; init; }

    /// <summary>The registration at Google, or null on one computer, where this way in is then not offered.</summary>
    public ExternalProviderSettings? Google { get; init; }

    /// <summary>Seals the keys for cookies and links, or null on one computer.</summary>
    public X509Certificate2? KeyCertificate { get; init; }

    /// <summary>The address people write to for help.</summary>
    public required string StaffContactEmail { get; init; }

    /// <summary>Leaves the secrets out, so that a log of the settings never holds them.</summary>
    /// <returns>The app's address only.</returns>
    public override string ToString() => $"{nameof(IdentitySettings)} {{ {nameof(AppUrl)} = {AppUrl} }}";
}
