namespace RecycleKing;

internal enum NativeStartupRelease { DailyRoutinesReady, TimedOut }

internal static class NativeStartupWait
{
    private static readonly TimeSpan MaximumWait = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    internal static async Task<NativeStartupRelease> WaitAsync(Func<bool> isDailyRoutinesLoaded,
        CancellationToken cancellationToken, TimeProvider? clock = null)
    {
        clock ??= TimeProvider.System;
        var startedAt = clock.GetTimestamp();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (isDailyRoutinesLoaded()) return NativeStartupRelease.DailyRoutinesReady;
            var remaining = MaximumWait - clock.GetElapsedTime(startedAt);
            if (remaining <= TimeSpan.Zero) return NativeStartupRelease.TimedOut;
            var delay = remaining < PollInterval ? remaining : PollInterval;
            await Task.Delay(delay, clock, cancellationToken).ConfigureAwait(false);
        }
    }
}
