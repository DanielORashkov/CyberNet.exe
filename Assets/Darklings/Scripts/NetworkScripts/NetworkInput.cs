using UnityEngine;

public class NetworkInput
{
    public const int SKIP_BYTE = (1 << 0);
    public const int UP_BYTE = (1 << 1);
    public const int DOWN_BYTE = (1 << 2);
    public const int LEFT_BYTE = (1 << 3);
    public const int RIGHT_BYTE = (1 << 4);
    public const int LIGHT_BYTE = (1 << 5);
    public const int MEDIUM_BYTE = (1 << 6);
    public const int HEAVY_BYTE = (1 << 7);
    public const int ARCANA_BYTE = (1 << 8);
    public const int GRAB_BYTE = (1 << 9);
    public const int SHADOW_BYTE = (1 << 10);
    public const int BLUE_FRENZY_BYTE = (1 << 11);
    public const int RED_FRENZY_BYTE = (1 << 12);
    public const int DASH_FORWARD_BYTE = (1 << 13);
    public const int DASH_BACKWARD_BYTE = (1 << 14);
    public const int NEUTRAL_BYTE = (1 << 15);
    public const int UP_RIGHT_BYTE = (1 << 16);
    public const int UP_LEFT_BYTE = (1 << 17);
    public const int DOWN_RIGHT_BYTE = (1 << 18);
    public const int DOWN_LEFT_BYTE = (1 << 19);
    /// <summary>CyberNet: in what a fight frame reads, the presses since the last one are this many bits above what is held.</summary>
    public const int PRESS_SHIFT = 20;

    // CyberNet: the flags below only say what is held right now. A quick tap can begin and end between two fight
    // frames, so every press also waits here until a fight frame has read it.
    private static readonly int[] _presses = new int[2];
    /// <summary>Any key went down since the last fight frame (skips the intro).</summary>
    public static bool SKIP_INPUT;

    public static void Press(bool playerOne, int bits) => _presses[playerOne ? 0 : 1] |= bits;

    /// <summary>Takes a press back that something else has used up.</summary>
    public static void Unpress(bool playerOne, int bits) => _presses[playerOne ? 0 : 1] &= ~bits;

    public static int TakePresses(int id)
    {
        int presses = _presses[id];
        _presses[id] = 0;
        return presses;
    }

    public static void ForgetPresses() => _presses[0] = _presses[1] = 0;

    /// <summary>The fighter holds exactly this direction now (zero = none).</summary>
    public static void HoldDirection(bool playerOne, Vector2Int direction)
    {
        int x = direction.x, y = direction.y, bits = 0;
        void Hold(ref bool one, ref bool two, bool hold, int bit)
        {
            ref bool held = ref two;
            if (playerOne) held = ref one;
            if (hold && !held) bits |= bit;
            held = hold;
        }
        Hold(ref ONE_NEUTRAL_INPUT, ref TWO_NEUTRAL_INPUT, x == 0 && y == 0, NEUTRAL_BYTE);
        Hold(ref ONE_UP_INPUT, ref TWO_UP_INPUT, x == 0 && y > 0, UP_BYTE);
        Hold(ref ONE_DOWN_INPUT, ref TWO_DOWN_INPUT, x == 0 && y < 0, DOWN_BYTE);
        Hold(ref ONE_LEFT_INPUT, ref TWO_LEFT_INPUT, x < 0 && y == 0, LEFT_BYTE);
        Hold(ref ONE_RIGHT_INPUT, ref TWO_RIGHT_INPUT, x > 0 && y == 0, RIGHT_BYTE);
        Hold(ref ONE_UP_RIGHT_INPUT, ref TWO_UP_RIGHT_INPUT, x > 0 && y > 0, UP_RIGHT_BYTE);
        Hold(ref ONE_UP_LEFT_INPUT, ref TWO_UP_LEFT_INPUT, x < 0 && y > 0, UP_LEFT_BYTE);
        Hold(ref ONE_DOWN_RIGHT_INPUT, ref TWO_DOWN_RIGHT_INPUT, x > 0 && y < 0, DOWN_RIGHT_BYTE);
        Hold(ref ONE_DOWN_LEFT_INPUT, ref TWO_DOWN_LEFT_INPUT, x < 0 && y < 0, DOWN_LEFT_BYTE);
        Press(playerOne, bits);
    }

    public static bool IS_LOCAL = true;
    public static bool ONE_UP_INPUT;
    public static bool ONE_DOWN_INPUT;
    public static bool ONE_LEFT_INPUT;
    public static bool ONE_RIGHT_INPUT;
    public static bool ONE_UP_RIGHT_INPUT;
    public static bool ONE_UP_LEFT_INPUT;
    public static bool ONE_DOWN_RIGHT_INPUT;
    public static bool ONE_DOWN_LEFT_INPUT;
    public static bool ONE_NEUTRAL_INPUT;
    public static bool ONE_LIGHT_INPUT;
    public static bool ONE_MEDIUM_INPUT;
    public static bool ONE_HEAVY_INPUT;
    public static bool ONE_ARCANA_INPUT;
    public static bool ONE_GRAB_INPUT;
    public static bool ONE_SHADOW_INPUT;
    public static bool ONE_BLUE_FRENZY_INPUT;
    public static bool ONE_RED_FRENZY_INPUT;
    public static bool ONE_DASH_FORWARD_INPUT;
    public static bool ONE_DASH_BACKWARD_INPUT;

    public static bool TWO_UP_INPUT;
    public static bool TWO_DOWN_INPUT;
    public static bool TWO_LEFT_INPUT;
    public static bool TWO_RIGHT_INPUT;
    public static bool TWO_UP_RIGHT_INPUT;
    public static bool TWO_UP_LEFT_INPUT;
    public static bool TWO_DOWN_RIGHT_INPUT;
    public static bool TWO_DOWN_LEFT_INPUT;
    public static bool TWO_NEUTRAL_INPUT;
    public static bool TWO_LIGHT_INPUT;
    public static bool TWO_MEDIUM_INPUT;
    public static bool TWO_HEAVY_INPUT;
    public static bool TWO_ARCANA_INPUT;
    public static bool TWO_GRAB_INPUT;
    public static bool TWO_SHADOW_INPUT;
    public static bool TWO_BLUE_FRENZY_INPUT;
    public static bool TWO_RED_FRENZY_INPUT;
    public static bool TWO_DASH_FORWARD_INPUT;
    public static bool TWO_DASH_BACKWARD_INPUT;

}
