namespace Paramorph.Identity.Models;

/// <summary>
/// How many emails may go out in a day, for all accounts together. They are settings, because every environment
/// shares the one daily number of the email service.
/// </summary>
/// <param name="PasswordLinksPerDay">Links for a new password.</param>
/// <param name="SignUpLinksPerDay">Links for a sign-up.</param>
public sealed record EmailLimits(int PasswordLinksPerDay, int SignUpLinksPerDay);
