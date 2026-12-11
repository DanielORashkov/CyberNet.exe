using System;

/// <summary>
/// CyberNet: turns the time between two drawn frames into fight frames, so that the fight runs at 60 a second on every
/// computer. A fast screen draws some frames without a new fight frame, a slow one gets several at once; in between
/// the fighters are drawn part of the way (see Alpha).
/// </summary>
public class FightClock
{
    /// <summary>The clock of the running fight.</summary>
    public static readonly FightClock Main = new FightClock();

    /// <summary>A screen this close to 60 Hz (in fight frames) gets exactly one fight frame per drawn frame, without a hiccup now and then.</summary>
    private const double Snap = 0.02;
    /// <summary>Fight time that may be missing before the next fight frame runs: uneven frame times must not cause a double one.</summary>
    private const double Slack = 0.1;

    private double _ahead;

    /// <summary>How much of the way from the fight frame before to the latest one is drawn: 1 = the latest.</summary>
    public float Alpha { get; private set; } = 1f;
    /// <summary>Fight time that passed with this drawn frame, in fight frames (0 while paused).</summary>
    public float Frames { get; private set; }
    /// <summary>The same in seconds.</summary>
    public float Seconds => Frames / FightTiming.FramesPerSecond;

    public void Reset()
    {
        _ahead = 0;
        Alpha = 1f;
        Frames = 0f;
    }

    /// <summary>Call once per drawn frame. Returns how many fight frames to run now.</summary>
    public int Advance(double seconds)
    {
        double frames = Math.Max(0, seconds) * FightTiming.FramesPerSecond;
        if (Math.Abs(frames - 1) < Snap)
            frames = 1 + Math.Max(-Snap, Math.Min(Snap, -_ahead)); // one each, and after a hitch slowly back into step
        frames = Math.Min(frames, FightTiming.MaxCatchUp);
        Frames = (float)frames;
        _ahead += frames;
        int run = 0;
        while (_ahead > Slack)
        {
            _ahead -= 1;
            run++;
        }
        Alpha = (float)Math.Min(1, 1 + _ahead);
        return run;
    }
}
