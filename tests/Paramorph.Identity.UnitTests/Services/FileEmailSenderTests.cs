using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;
using Paramorph.Identity.Services;

namespace Paramorph.Identity.UnitTests.Services;

public sealed class FileEmailSenderTests : IDisposable
{
    private const string SecretLink = "https://app.example.invalid/#token=test-token-not-real";
    private readonly DirectoryInfo _serverFolder = Directory.CreateTempSubdirectory("paramorph-test-");

    public void Dispose() => _serverFolder.Delete(recursive: true);

    [Fact]
    public async Task SendAsync_WritesTheLinkToAFileThatGitIgnores_AndNotToTheLog()
    {
        KeptLog log = new();
        FileEmailSender sender = new(new ServerFolder(_serverFolder.FullName), log);

        await sender.SendAsync(
            new AccountEmail(Guid.Empty, "ada@example.invalid", "A subject", SecretLink));

        string folder = Path.Combine(_serverFolder.FullName, ".emails");
        string email = await File.ReadAllTextAsync(
            Assert.Single(Directory.GetFiles(folder, "*.txt")), TestContext.Current.CancellationToken);
        string ignored = await File.ReadAllTextAsync(
            Path.Combine(folder, ".gitignore"), TestContext.Current.CancellationToken);
        string line = Assert.Single(log.Lines);
        Assert.Contains(SecretLink, email, StringComparison.Ordinal);
        Assert.Equal("*\n", ignored);
        Assert.DoesNotContain("token", line, StringComparison.Ordinal);
        Assert.DoesNotContain("ada@", line, StringComparison.Ordinal);
    }

    private sealed class KeptLog : ILogger<FileEmailSender>
    {
        internal List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, exception));
    }

    private sealed class ServerFolder(string path) : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "test";

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

        public string ContentRootPath { get; set; } = path;

        public string EnvironmentName { get; set; } = Environments.Development;
    }
}
