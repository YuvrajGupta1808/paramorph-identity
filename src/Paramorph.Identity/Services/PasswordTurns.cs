using System.Threading.RateLimiting;

namespace Paramorph.Identity.Services;

/// <summary>Lets one password at a time be checked for each address, so that the pause after wrong ones holds.</summary>
internal sealed class PasswordTurns : IDisposable
{
    private const int MaxAtOnce = 1;
    private const int MaxWaiting = 3;

    private readonly PartitionedRateLimiter<string> _turns = PartitionedRateLimiter.Create<string, string>(
        normalizedEmail => RateLimitPartition.GetConcurrencyLimiter(normalizedEmail, _ => new()
        {
            PermitLimit = MaxAtOnce,
            QueueLimit = MaxWaiting,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        }));

    /// <inheritdoc />
    public void Dispose() => _turns.Dispose();

    /// <summary>Waits for the turn of an address.</summary>
    /// <param name="normalizedEmail">
    /// The address after Identity's normalizing. As typed, upper and lower case would each get a line of their own.
    /// </param>
    /// <param name="cancellationToken">Gives up the place in the line.</param>
    /// <returns>A turn, which ends when it is disposed. It is not acquired when too many wait already.</returns>
    internal ValueTask<RateLimitLease> WaitAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        _turns.AcquireAsync(normalizedEmail, permitCount: 1, cancellationToken);
}
