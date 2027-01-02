using Microsoft.Extensions.Time.Testing;
using Paramorph.Identity.Utils;

namespace Paramorph.Identity.UnitTests.Utils;

public sealed class ResponsePacerTests
{
    [Fact]
    public async Task RunAsync_AnswersOnlyAfterTheShortestTime_WhenTheWorkIsFaster()
    {
        FakeTimeProvider clock = new();
        ResponsePacer pacer = new(clock);

        Task<int> answer = pacer.RunAsync(TimeSpan.FromSeconds(1), () => Task.FromResult(7));
        clock.Advance(TimeSpan.FromMilliseconds(999));
        bool isEarly = answer.IsCompleted;
        clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.False(isEarly);
        Assert.Equal(7, await answer);
    }
}
