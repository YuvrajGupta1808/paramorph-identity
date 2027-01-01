namespace Paramorph.Identity.Models;

/// <summary>One email to the person who owns an account.</summary>
/// <param name="AccountId">The account, for the log, which never holds the address.</param>
/// <param name="To">The address that is stored in the account.</param>
/// <param name="Subject">The subject line.</param>
/// <param name="Text">The plain text.</param>
internal sealed record AccountEmail(Guid AccountId, string To, string Subject, string Text);
