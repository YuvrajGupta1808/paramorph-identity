using Paramorph.Identity.Models;
using System.Threading.RateLimiting;

namespace Paramorph.Identity.Services;

/// <summary>
/// Counts what each visitor does. The counts are in memory, so another copy of the server counts on its own.
/// </summary>
internal sealed class VisitorLimits : IDisposable
{
    private readonly Dictionary<VisitorLimit, PartitionedRateLimiter<string>> _limiters = new()
    {
        [VisitorLimit.AnyRequest] = CreateLimiter(maxRequests: 120, TimeSpan.FromMinutes(1)),
        [VisitorLimit.Email] = CreateLimiter(maxRequests: 10, TimeSpan.FromDays(1)),
        [VisitorLimit.NewAccount] = CreateLimiter(maxRequests: 10, TimeSpan.FromHours(1)),
        [VisitorLimit.SignIn] = CreateLimiter(maxRequests: 10, TimeSpan.FromMinutes(1)),
    };

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (PartitionedRateLimiter<string> limiter in _limiters.Values)
        {
            limiter.Dispose();
        }
    }

    /// <summary>Counts one request of a visitor.</summary>
    /// <param name="limit">The limit to count under.</param>
    /// <param name="visitorKey">The visitor.</param>
    /// <returns>Null when the request may go on, otherwise how long to wait.</returns>
    internal TimeSpan? CountRequest(VisitorLimit limit, string visitorKey)
    {
        using RateLimitLease lease = _limiters[limit].AttemptAcquire(visitorKey);
        if (lease.IsAcquired)
        {
            return null;
        }

        return lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter) ? retryAfter : TimeSpan.Zero;
    }

    private static PartitionedRateLimiter<string> CreateLimiter(int maxRequests, TimeSpan window) =>
        PartitionedRateLimiter.Create<string, string>(
            visitorKey => RateLimitPartition.GetFixedWindowLimiter(visitorKey, _ => new()
            {
                PermitLimit = maxRequests,
                Window = window,
            }));
}
