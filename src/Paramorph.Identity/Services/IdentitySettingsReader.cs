using Microsoft.Extensions.Configuration;
using Npgsql;
using Paramorph.Identity.Models;
using Paramorph.Identity.Utils;
using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Paramorph.Identity.Services;

/// <summary>Reads the settings from the environment, once at the start.</summary>
public sealed class IdentitySettingsReader
{
    private const string AppUrlName = "PARAMORPH_APP_URL";
    private const string DatabaseConnectionName = "PARAMORPH_DATABASE_CONNECTION";
    private const string EmailApiKeyName = "PARAMORPH_EMAIL_API_KEY";
    private const string EmailFromName = "PARAMORPH_EMAIL_FROM";
    private const string KeyCertificateName = "PARAMORPH_KEY_CERTIFICATE";
    private const string PasswordEmailsPerDayName = "PARAMORPH_PASSWORD_EMAILS_PER_DAY";
    private const string SignUpEmailsPerDayName = "PARAMORPH_SIGN_UP_EMAILS_PER_DAY";
    private const string StaffContactEmailName = "PARAMORPH_STAFF_CONTACT_EMAIL";

    private readonly IConfiguration _configuration;
    private readonly bool _isDevelopment;
    private readonly SortedSet<string> _wrongNames = new(StringComparer.Ordinal);

    private IdentitySettingsReader(IConfiguration configuration, bool isDevelopment)
    {
        _configuration = configuration;
        _isDevelopment = isDevelopment;
    }

    /// <summary>Reads and checks every setting.</summary>
    /// <param name="configuration">The environment variables.</param>
    /// <param name="isDevelopment">
    /// True on one computer. Only there the settings for emails and the certificate may be missing.
    /// </param>
    /// <returns>The settings.</returns>
    /// <exception cref="InvalidOperationException">
    /// Settings are missing or cannot be right. The message names them, and never their values.
    /// </exception>
    public static IdentitySettings Read(IConfiguration configuration, bool isDevelopment) =>
        new IdentitySettingsReader(configuration, isDevelopment).ReadAll();

    private IdentitySettings ReadAll()
    {
        Uri? appUrl = ReadAppUrl();
        string? databaseConnection = ReadDatabaseConnection();
        EmailLimits emailLimits = new(
            PasswordLinksPerDay: ReadCount(PasswordEmailsPerDayName),
            SignUpLinksPerDay: ReadCount(SignUpEmailsPerDayName));
        EmailServiceSettings? emailService = ReadEmailService();
        X509Certificate2? keyCertificate = ReadKeyCertificate();
        string? staffContactEmail = ReadAddress(StaffContactEmailName);
        if (_wrongNames.Count > 0 || appUrl is null || databaseConnection is null || staffContactEmail is null)
        {
            throw new InvalidOperationException(
                $"These settings are missing or cannot be right: {string.Join(", ", _wrongNames)}.");
        }

        return new IdentitySettings
        {
            AppUrl = appUrl,
            DatabaseConnection = databaseConnection,
            EmailLimits = emailLimits,
            EmailService = emailService,
            KeyCertificate = keyCertificate,
            StaffContactEmail = staffContactEmail,
        };
    }

    private string? ReadAddress(string name)
    {
        string? address = _configuration[name];
        return EmailAddressReader.IsAddress(address) ? address : Refuse<string>(name);
    }

    private Uri? ReadAppUrl()
    {
        bool isUrl = Uri.TryCreate(_configuration[AppUrlName], UriKind.Absolute, out Uri? url);
        return isUrl && url!.Scheme == Uri.UriSchemeHttps && url.PathAndQuery == "/" && url.Fragment.Length == 0
            ? url
            : Refuse<Uri>(AppUrlName);
    }

    private int ReadCount(string name)
    {
        bool isCount = int.TryParse(
            _configuration[name], NumberStyles.None, CultureInfo.InvariantCulture, out int count);
        if (!isCount)
        {
            Refuse<string>(name);
        }

        return count;
    }

    private string? ReadDatabaseConnection()
    {
        string? connection = _configuration[DatabaseConnectionName];
        try
        {
            return string.IsNullOrEmpty(new NpgsqlConnectionStringBuilder(connection).Host)
                ? Refuse<string>(DatabaseConnectionName)
                : connection;
        }
        catch (ArgumentException)
        {
            return Refuse<string>(DatabaseConnectionName);
        }
    }

    private EmailServiceSettings? ReadEmailService()
    {
        string? apiKey = _configuration[EmailApiKeyName];
        if (_isDevelopment && string.IsNullOrEmpty(apiKey))
        {
            return null;
        }

        string? from = ReadAddress(EmailFromName);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return Refuse<EmailServiceSettings>(EmailApiKeyName);
        }

        return from is null ? null : new EmailServiceSettings(apiKey, from);
    }

    private X509Certificate2? ReadKeyCertificate()
    {
        string? certificate = _configuration[KeyCertificateName];
        if (_isDevelopment && string.IsNullOrEmpty(certificate))
        {
            return null;
        }

        try
        {
            // One text holds both the certificate and its key.
            return X509Certificate2.CreateFromPem(certificate, certificate);
        }
        catch (CryptographicException)
        {
            return Refuse<X509Certificate2>(KeyCertificateName);
        }
    }

    private TSetting? Refuse<TSetting>(string name)
        where TSetting : class
    {
        _wrongNames.Add(name);
        return null;
    }
}
