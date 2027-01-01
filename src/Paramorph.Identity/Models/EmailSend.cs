namespace Paramorph.Identity.Models;

/// <summary>A counted email. It outlives its account, so a deletion gives no emails back.</summary>
internal sealed class EmailSend
{
    /// <summary>The account, or null once it is deleted.</summary>
    public Guid? AccountId { get; init; }

    /// <summary>The key of the row.</summary>
    public Guid Id { get; init; }

    /// <summary>What the email was for.</summary>
    public EmailKind Kind { get; init; }

    /// <summary>When it was counted.</summary>
    public DateTimeOffset SentAt { get; init; }
}
