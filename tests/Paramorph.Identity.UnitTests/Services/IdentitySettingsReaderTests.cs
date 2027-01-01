using Microsoft.Extensions.Configuration;
using Paramorph.Identity.Models;
using Paramorph.Identity.Services;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Paramorph.Identity.UnitTests.Services;

public sealed class IdentitySettingsReaderTests
{
    [Fact]
    public void Read_ReturnsEverySetting_WhenAllAreRight()
    {
        IdentitySettings settings = Read(CreateValues(), isDevelopment: false);

        Assert.Equal("https://app.example.invalid/", settings.AppUrl.ToString());
        Assert.Equal(20, settings.CreditsPerAccount);
        Assert.Equal(new EmailLimits(PasswordLinksPerDay: 30, SignUpLinksPerDay: 50), settings.EmailLimits);
        Assert.Equal("test-key-not-real", settings.EmailService?.ApiKey);
        Assert.True(settings.KeyCertificate?.HasPrivateKey);
        Assert.Equal("staff@example.invalid", settings.StaffContactEmail);
    }

    [Theory]
    [InlineData("PARAMORPH_AI_CREDITS_PER_ACCOUNT", "-1")]
    [InlineData("PARAMORPH_AI_CREDITS_PER_ACCOUNT", "nonsense-value")]
    [InlineData("PARAMORPH_APP_URL", "http://app.example.invalid")]
    [InlineData("PARAMORPH_APP_URL", "https://app.example.invalid/path")]
    [InlineData("PARAMORPH_DATABASE_CONNECTION", "nonsense-value")]
    [InlineData("PARAMORPH_EMAIL_FROM", "nonsense-value")]
    [InlineData("PARAMORPH_KEY_CERTIFICATE", "nonsense-value")]
    [InlineData("PARAMORPH_STAFF_CONTACT_EMAIL", "nonsense-value")]
    public void Read_NamesTheSettingAndNotItsValue_WhenItCannotBeRight(string name, string value)
    {
        Dictionary<string, string?> values = CreateValues();
        values[name] = value;

        InvalidOperationException exception =
            Assert.Throws<InvalidOperationException>(() => Read(values, isDevelopment: false));

        Assert.Contains(name, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(value, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("PARAMORPH_AI_CREDITS_PER_ACCOUNT")]
    [InlineData("PARAMORPH_APP_URL")]
    [InlineData("PARAMORPH_DATABASE_CONNECTION")]
    [InlineData("PARAMORPH_EMAIL_API_KEY")]
    [InlineData("PARAMORPH_EMAIL_FROM")]
    [InlineData("PARAMORPH_GITHUB_CLIENT_ID")]
    [InlineData("PARAMORPH_GITHUB_CLIENT_SECRET")]
    [InlineData("PARAMORPH_GOOGLE_CLIENT_ID")]
    [InlineData("PARAMORPH_GOOGLE_CLIENT_SECRET")]
    [InlineData("PARAMORPH_KEY_CERTIFICATE")]
    [InlineData("PARAMORPH_PASSWORD_EMAILS_PER_DAY")]
    [InlineData("PARAMORPH_SIGN_UP_EMAILS_PER_DAY")]
    [InlineData("PARAMORPH_STAFF_CONTACT_EMAIL")]
    public void Read_NamesTheSetting_WhenItIsMissing(string name)
    {
        Dictionary<string, string?> values = CreateValues();
        values.Remove(name);

        InvalidOperationException exception =
            Assert.Throws<InvalidOperationException>(() => Read(values, isDevelopment: false));

        Assert.Contains(name, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_NeedsNoOutsideServiceAndNoCertificate_OnOneComputer()
    {
        Dictionary<string, string?> values = CreateValues();
        values.Remove("PARAMORPH_EMAIL_API_KEY");
        values.Remove("PARAMORPH_EMAIL_FROM");
        values.Remove("PARAMORPH_GITHUB_CLIENT_ID");
        values.Remove("PARAMORPH_GITHUB_CLIENT_SECRET");
        values.Remove("PARAMORPH_GOOGLE_CLIENT_ID");
        values.Remove("PARAMORPH_GOOGLE_CLIENT_SECRET");
        values.Remove("PARAMORPH_KEY_CERTIFICATE");

        IdentitySettings settings = Read(values, isDevelopment: true);

        Assert.Null(settings.EmailService);
        Assert.Null(settings.GitHub);
        Assert.Null(settings.Google);
        Assert.Null(settings.KeyCertificate);
    }

    [Fact]
    public void ToString_HoldsNoSecret()
    {
        IdentitySettings settings = Read(CreateValues(), isDevelopment: false);

        string text = $"{settings} {settings.EmailService} {settings.GitHub} {settings.Google}";

        Assert.DoesNotContain("not-real", text, StringComparison.Ordinal);
    }

    private static string CreateCertificatePem()
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 certificate =
            request.CreateSelfSigned(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddYears(1));
        return certificate.ExportCertificatePem() + "\n" + key.ExportPkcs8PrivateKeyPem();
    }

    private static Dictionary<string, string?> CreateValues() => new()
    {
        ["PARAMORPH_AI_CREDITS_PER_ACCOUNT"] = "20",
        ["PARAMORPH_APP_URL"] = "https://app.example.invalid",
        ["PARAMORPH_DATABASE_CONNECTION"] = "Host=database.example.invalid;Password=test-password-not-real",
        ["PARAMORPH_EMAIL_API_KEY"] = "test-key-not-real",
        ["PARAMORPH_EMAIL_FROM"] = "hello@example.invalid",
        ["PARAMORPH_GITHUB_CLIENT_ID"] = "github-client",
        ["PARAMORPH_GITHUB_CLIENT_SECRET"] = "test-secret-not-real",
        ["PARAMORPH_GOOGLE_CLIENT_ID"] = "google-client",
        ["PARAMORPH_GOOGLE_CLIENT_SECRET"] = "test-secret-not-real",
        ["PARAMORPH_KEY_CERTIFICATE"] = CreateCertificatePem(),
        ["PARAMORPH_PASSWORD_EMAILS_PER_DAY"] = "30",
        ["PARAMORPH_SIGN_UP_EMAILS_PER_DAY"] = "50",
        ["PARAMORPH_STAFF_CONTACT_EMAIL"] = "staff@example.invalid",
    };

    private static IdentitySettings Read(Dictionary<string, string?> values, bool isDevelopment) =>
        IdentitySettingsReader.Read(
            new ConfigurationBuilder().AddInMemoryCollection(values).Build(), isDevelopment);
}
