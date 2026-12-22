using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The on-screen stick: turns the place of the thumb into one of the eight directions of the keyboard's W A S D
/// (numpad notation on the screen: 5 = nothing, 4 = left, 6 = right, 2 = down, 8 = up, 1 3 7 9 = the diagonals).
/// Pure logic, so it can be tested without a screen. All lengths are in the same unit (TouchControls uses points).
///
/// It is made for quarter circles under a thumb that cannot feel where the middle is:
/// - The middle is where the thumb lands. Only a thumb that lands on one of the drawn arrows gets that direction at once.
/// - A thumb that goes further out pulls the middle along, so rolling it from down to the side always goes through the
///   diagonal, wherever the thumb has got to by then, and turning round never takes long.
/// - Move reports every direction the thumb went through on its way, also when a slow phone only sees it before and after.
///   A quick quarter circle never loses its diagonal, but a motion the thumb did not make is never made up.
/// - Up starts higher and needs a longer way than the other directions. And right after a quarter circle the middle comes
///   along upwards: a round movement often ends a little too high, and he must not jump instead of using his power.
/// - A crouch held for a while counts as a new "down" when the thumb rolls off it quickly. A motion has to be done in one
///   go, so at a keyboard the player taps S again; a thumb would have to leave the glass for that. (A thumb that only
///   drifts to the side is no motion.)
/// </summary>
public class TouchStick
{
    /// <summary>Closer to the middle than this (share of the radius) is no direction.</summary>
    public const float DeadZone = 0.3f;
    /// <summary>The same for the three directions with up in them: they jump.</summary>
    public const float DeadZoneUp = 0.5f;
    /// <summary>The thumb is never further from the middle than this (share of the radius): the middle comes along.</summary>
    public const float Leash = 0.9f;
    /// <summary>Degrees below and above the horizontal where straight left / right ends, and where straight down / up begins.</summary>
    public const float SideEndsBelow = 30f, SideEndsAbove = 33f, DownBegins = 67.5f, UpBegins = 68f;
    /// <summary>A direction is kept until the thumb is this many degrees past its edge, so it does not flicker there. Little on the way of a quarter circle.</summary>
    public const float Hysteresis = 4f, HysteresisInMotion = 1f;
    /// <summary>A thumb that lands this far from the drawn middle (share of the radius) meant the arrow there.</summary>
    public const float ArrowFrom = 0.5f, ArrowTo = 1.6f;

    /// <summary>From down to the side in this many seconds, at least this far from the middle (share of the radius), is a quarter circle.</summary>
    private const float RollSeconds = 0.35f, RolledFrom = 0.65f;
    /// <summary>So long after it he does not jump: as long as a button makes it a power (MotionInputReader.ButtonWindow).</summary>
    private const float NoJumpSeconds = 0.25f;
    /// <summary>How steep the thumb is above the middle then (the tangent of 20 degrees).</summary>
    private const float SteepestAfterRoll = 0.364f;
    /// <summary>Down for longer than this is a held crouch. The thumb rolls off it when it moved this far (share of its way from the middle) in the last moment.</summary>
    private const float HeldSeconds = 0.15f, QuickWay = 0.3f, QuickSeconds = 0.08f;

    public float Radius { get; private set; } = 48f;
    /// <summary>Where the stick is drawn while nobody touches it.</summary>
    public Vector2 Home { get; private set; }
    public Vector2 Middle { get; private set; }
    public Vector2 Thumb { get; private set; }
    public bool Held { get; private set; }
    public int Direction { get; private set; } = 5;

    /// <summary>Where the thumb was in the last moment.</summary>
    private readonly List<(float time, Vector2 at)> _trail = new List<(float, Vector2)>();
    private float _since, _leftDown, _rolled;
    private int _rolledTo;

    public void Place(Vector2 home, float radius)
    {
        Home = home;
        Radius = Mathf.Max(1f, radius);
        if (!Held) Middle = Thumb = home;
    }

    /// <summary>The thumb lands. Its direction, if any, is added to passed.</summary>
    /// <param name="time">In seconds, for all three.</param>
    public void Begin(Vector2 at, float time, List<int> passed)
    {
        Held = true;
        float fromHome = (at - Home).magnitude / Radius;
        Middle = fromHome >= ArrowFrom && fromHome <= ArrowTo ? Home : at;
        Thumb = Middle;
        Direction = 5;
        _since = time;
        _leftDown = _rolled = float.NegativeInfinity;
        _trail.Clear();
        _trail.Add((time, at));
        Move(at, time, null);
        if (Direction != 5) passed?.Add(Direction);
    }

    /// <summary>The thumb moves: every direction it goes through on the way is added to passed, in order.</summary>
    public void Move(Vector2 to, float time, List<int> passed)
    {
        if (!Held) return;
        while (_trail.Count > 1 && _trail[1].time <= time - QuickSeconds) _trail.RemoveAt(0);
        Vector2 aMomentAgo = _trail[0].at;
        _trail.Add((time, to));

        Vector2 from = Thumb;
        int steps = Mathf.Clamp(Mathf.CeilToInt((to - from).magnitude / (Radius * 0.05f)), 1, 200);
        for (int i = 1; i <= steps; i++)
        {
            Thumb = Vector2.Lerp(from, to, i / (float)steps);
            Vector2 out_ = Thumb - Middle;
            if (out_.magnitude > Radius * Leash) Middle = Thumb - out_.normalized * Radius * Leash;
            int now = DirectionOf((Thumb - Middle) / Radius, Direction);
            if (now >= 7 && time - _rolled < NoJumpSeconds)
            {
                Middle = new Vector2(Middle.x, Thumb.y - Mathf.Abs(Thumb.x - Middle.x) * SteepestAfterRoll);
                now = _rolledTo;
            }
            if (now == Direction) continue;

            float away = (Thumb - Middle).magnitude;
            if (Direction == 2)
            {
                if ((now == 1 || now == 3) && time - _since > HeldSeconds && (Thumb - aMomentAgo).magnitude >= QuickWay * away)
                {
                    passed?.Add(5);
                    passed?.Add(2);
                }
                _leftDown = time;
            }
            if ((now == 4 || now == 6) && Direction == now - 3 && time - _leftDown <= RollSeconds && away >= RolledFrom * Radius)
            {
                _rolled = time;
                _rolledTo = now;
            }
            Direction = now;
            _since = time;
            passed?.Add(now);
        }
    }

    public void End()
    {
        Held = false;
        Direction = 5;
        Middle = Thumb = Home;
    }

    /// <summary>The direction of a thumb this far from the middle (1 = the radius), coming from another direction.</summary>
    public static int DirectionOf(Vector2 offset, int before = 5)
    {
        float distance = offset.magnitude;
        if (distance < DeadZone) return 5;
        float above = Mathf.Atan2(offset.y, Mathf.Abs(offset.x)) * Mathf.Rad2Deg; // -90 = down, 0 = to the side, 90 = up
        int side = offset.x < 0f ? -1 : 1;

        int height; // -2 down, -1 diagonal down, 0 side, 1 diagonal up, 2 up
        if (above < -DownBegins) height = -2;
        else if (above < -SideEndsBelow) height = -1;
        else if (above <= SideEndsAbove) height = 0;
        else if (above <= UpBegins) height = 1;
        else height = 2;

        // Just past the edge of the direction he comes from: still that direction.
        if (before != 5)
        {
            int beforeX = (before - 1) % 3 - 1, beforeY = (before - 1) / 3 - 1;
            if (beforeX == 0 || beforeX == side)
            {
                int beforeHeight = beforeX == 0 ? 2 * beforeY : beforeY;
                float low = beforeHeight == -2 ? -91f : beforeHeight == -1 ? -DownBegins : beforeHeight == 0 ? -SideEndsBelow : beforeHeight == 1 ? SideEndsAbove : UpBegins;
                float high = beforeHeight == -2 ? -DownBegins : beforeHeight == -1 ? -SideEndsBelow : beforeHeight == 0 ? SideEndsAbove : beforeHeight == 1 ? UpBegins : 91f;
                if (above >= low - Hysteresis && above <= high + (beforeHeight < 0 ? HysteresisInMotion : Hysteresis)) height = beforeHeight;
            }
        }
        if (height > 0 && distance < DeadZoneUp) return 5;
        int x = height == -2 || height == 2 ? 0 : side;
        int y = height < 0 ? -1 : height > 0 ? 1 : 0;
        return 5 + x + 3 * y;
    }
}
