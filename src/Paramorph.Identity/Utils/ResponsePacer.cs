namespace Paramorph.Identity.Utils;

/// <summary>Holds answers back, so that their speed does not show who has an account.</summary>
internal sealed class ResponsePacer(TimeProvider timeProvider)
{
    /// <summary>Runs work and answers after a shortest time at the earliest.</summary>
    /// <typeparam name="TResult">What the work returns.</typeparam>
    /// <param name="shortestTime">How long the answer takes at least.</param>
    /// <param name="work">The work to run.</param>
    /// <returns>What the work returned.</returns>
    internal async Task<TResult> RunAsync<TResult>(TimeSpan shortestTime, Func<Task<TResult>> work)
    {
        Task wait = Task.Delay(shortestTime, timeProvider);
        TResult result = await work();
        await wait;
        return result;
    }
}
