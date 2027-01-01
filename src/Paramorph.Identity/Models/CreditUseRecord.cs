namespace Paramorph.Identity.Models;

/// <summary>One AI request that took a credit.</summary>
internal sealed class CreditUseRecord
{
    /// <summary>The account that used the credit.</summary>
    public Guid AccountId { get; init; }

    /// <summary>The request. It is the key, so that one request never costs two credits.</summary>
    public Guid RequestId { get; init; }

    /// <summary>When the credit came back, or null.</summary>
    public DateTimeOffset? ReturnedAt { get; init; }

    /// <summary>When the credit was taken.</summary>
    public DateTimeOffset UsedAt { get; init; }
}
