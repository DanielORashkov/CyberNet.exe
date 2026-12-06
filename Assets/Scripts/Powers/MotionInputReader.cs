using System.Collections.Generic;

/// <summary>
/// Remembers recent stick directions (numpad notation, relative to facing: 4 = back, 6 = forward,
/// 2 = down, 1 = down-back ...) and checks whether a motion was just performed.
/// Pure C# so it can be tested without a keyboard.
/// </summary>
public class MotionInputReader
{
    private struct Entry { public int dir; public float time; }

    /// <summary>The whole motion must fit in this many seconds.</summary>
    public float MotionWindow = 0.45f;
    /// <summary>The button must come at most this long after the motion's last direction.</summary>
    public float ButtonWindow = 0.25f;

    private readonly List<Entry> _history = new List<Entry>();
    private int _current = 5;

    public int CurrentDirection => _current;

    /// <summary>x/y in -1..1 (screen), facingRight = which way the fighter looks.</summary>
    public static int ToNumpad(int x, int y, bool facingRight)
    {
        int relX = facingRight ? x : -x;
        return 5 + relX + 3 * y;
    }

    public void Feed(int numpadDirection, float time)
    {
        if (numpadDirection == _current) return;
        _current = numpadDirection;
        _history.Add(new Entry { dir = numpadDirection, time = time });
        // Forget anything older than a motion can take.
        while (_history.Count > 0 && time - _history[0].time > MotionWindow + ButtonWindow + 0.5f)
            _history.RemoveAt(0);
    }

    public bool Performed(MotionInput motion, float time)
    {
        switch (motion)
        {
            case MotionInput.QuarterCircleBack: return Sequence(time, 2, 1, 4);
            default: return false;
        }
    }

    /// <summary>The given directions happened in this order, recently enough, and the last one just now.</summary>
    private bool Sequence(float time, params int[] dirs)
    {
        int need = dirs.Length - 1;
        float lastTime = -1f;
        for (int i = _history.Count - 1; i >= 0 && need >= 0; i--)
        {
            Entry e = _history[i];
            if (time - e.time > MotionWindow + ButtonWindow) break;
            if (e.dir == dirs[need])
            {
                if (need == dirs.Length - 1)
                {
                    if (time - e.time > ButtonWindow) return false;
                    lastTime = e.time;
                }
                // The whole motion (first to last direction) must fit in the motion window.
                if (lastTime - e.time > MotionWindow) return false;
                need--;
            }
        }
        return need < 0;
    }

    public void Clear()
    {
        _history.Clear();
        _current = 5;
    }
}
