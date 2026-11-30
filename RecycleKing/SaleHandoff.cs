namespace RecycleKing;

/// <summary>Only a later Framework.Update can confirm stable readiness between sales.</summary>
internal sealed class SaleHandoff
{
    private long? idleFrame;

    internal void Reset() => idleFrame = null;

    internal bool Ready(long frame, bool nativeReady)
    {
        if (!nativeReady) { Reset(); return false; }
        if (idleFrame is null || frame < idleFrame.Value)
        {
            idleFrame = frame;
            return false;
        }
        return frame > idleFrame.Value;
    }
}

internal sealed class SaleMenuHandoff
{
    private readonly SaleHandoff stable = new();
    private long requestedAtFrame;
    private int observedRow = -1;

    internal void Reset(long requestedAtFrame)
    {
        this.requestedAtFrame = requestedAtFrame;
        observedRow = -1;
        stable.Reset();
    }

    internal bool Ready(long frame, int row)
    {
        if (row != observedRow)
        {
            stable.Reset();
            observedRow = row;
        }
        return stable.Ready(frame, frame > requestedAtFrame && row >= 0);
    }
}
