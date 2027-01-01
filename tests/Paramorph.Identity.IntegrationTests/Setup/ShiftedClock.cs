namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>A clock that runs as usual and can jump ahead, so that a test does not wait 14 days.</summary>
internal sealed class ShiftedClock : TimeProvider
{
    private TimeSpan _shift = TimeSpan.Zero;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _shift;

    internal void JumpAhead(TimeSpan time) => _shift += time;
}
