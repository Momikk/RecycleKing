namespace RecycleKing;

internal enum NativeStartupRelease { DailyRoutinesReady, TimedOut }

internal static class NativeStartupWait
{
    internal const int MaximumWaitSeconds = 60;
    private static readonly TimeSpan MaximumWait = TimeSpan.FromSeconds(MaximumWaitSeconds);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    internal static CancellationTokenSource CreateStartupCancellation(bool coldBoot, CancellationToken loadCancellation)
    {
        loadCancellation.ThrowIfCancellationRequested();
        // The host's load timeout does not own the deferred boot task after LoadAsync returns.
        return coldBoot ? new CancellationTokenSource() : CancellationTokenSource.CreateLinkedTokenSource(loadCancellation);
    }

    internal static bool IsDailyRoutinesReady(bool isLoaded, IEnumerable<string> commandNames)
        => isLoaded && commandNames.Contains("/pdr", StringComparer.Ordinal);

    internal static async Task<NativeStartupRelease> WaitAsync(Func<bool> isDailyRoutinesReady,
        CancellationToken cancellationToken, TimeProvider? clock = null)
    {
        clock ??= TimeProvider.System;
        var startedAt = clock.GetTimestamp();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (isDailyRoutinesReady()) return NativeStartupRelease.DailyRoutinesReady;
            var remaining = MaximumWait - clock.GetElapsedTime(startedAt);
            if (remaining <= TimeSpan.Zero) return NativeStartupRelease.TimedOut;
            var delay = remaining < PollInterval ? remaining : PollInterval;
            await Task.Delay(delay, clock, cancellationToken).ConfigureAwait(false);
        }
    }
}
