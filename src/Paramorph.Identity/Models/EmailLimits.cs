namespace Paramorph.Identity.Models;

/// <summary>
/// How many emails may go out in a day, for all accounts together. They are settings, because every environment
/// shares the one daily number of the email service.
/// </summary>
/// <param name="PasswordLinksPerDay">
/// Links for a new password. Each one can lead to a second email that tells about the new password, so this number
/// counts twice against the daily number of the email service.
/// </param>
/// <param name="SignUpLinksPerDay">Links for a sign-up.</param>
public sealed record EmailLimits(int PasswordLinksPerDay, int SignUpLinksPerDay);
