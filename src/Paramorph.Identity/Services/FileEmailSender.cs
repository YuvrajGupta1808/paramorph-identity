using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Services;

/// <summary>
/// Writes emails into a folder beside the server, on one computer only. The settings refuse this anywhere else. They
/// do not go to the log, because a link in them opens an account.
/// </summary>
internal sealed class FileEmailSender(IHostEnvironment environment, ILogger<FileEmailSender> logger)
    : IAccountEmailSender
{
    private const string FolderName = ".emails";

    /// <inheritdoc />
    public async Task SendAsync(AccountEmail email)
    {
        DirectoryInfo folder = Directory.CreateDirectory(Path.Combine(environment.ContentRootPath, FolderName));

        // The folder ignores itself, so git leaves it out in every repo that uses this one.
        await File.WriteAllTextAsync(Path.Combine(folder.FullName, ".gitignore"), "*\n");

        // The ID begins with the time, so the newest email comes last in the folder.
        string path = Path.Combine(folder.FullName, $"{Guid.CreateVersion7()}.txt");
        await File.WriteAllTextAsync(path, $"To: {email.To}\nSubject: {email.Subject}\n\n{email.Text}\n");
        logger.EmailWritten(email.AccountId, path);
    }
}
