using System;
using UnityEngine;

/// <summary>
/// CyberNet: everything about how the harpoon plays (HarpoonState throws it, HookedState is the one it catches). It is set in
/// the Inspector, on Assets/Powers/Harpoon. Fight frames: 60 a second. Battle units: a fighter is 28 tall, the stage about 224 wide.
/// </summary>
[Serializable]
public class HarpoonMove
{
    [Header("Throwing it")]
    [Tooltip("Fight frames from the button until the harpoon leaves his hand. Longer = easier to see coming.")]
    [Min(1)] public int windUp = 20;
    [Tooltip("Battle units a second it flies. A fireball does 160.")]
    [Min(1f)] public float speed = 360f;
    [Tooltip("Battle units from him to the farthest point it reaches. The fighters can be at most 220 apart.")]
    [Min(1f)] public float range = 200f;
    [Tooltip("Where it leaves his hand: x = in front of him, y = above the floor. It must stay below 23, or it flies over someone who crouches.")]
    public Vector2 hand = new Vector2(13f, 17f);
    [Tooltip("How thick the harpoon is: half of this above and half below its line can catch the opponent.")]
    [Min(0.1f)] public float thickness = 7f;
    [Tooltip("Fight frames he is open after a miss, while the line comes back.")]
    [Min(1)] public int missRecovery = 34;

    [Header("When it catches him")]
    [Tooltip("Damage, before the opponent's defense. It never knocks him out by itself. J does 250.")]
    [Min(0)] public int damage = 100;
    [Tooltip("Fight frames both stand still at the impact.")]
    [Min(0)] public int hitstop = 11;
    [Tooltip("Camera shake at the impact: x = how strong, y = seconds.")]
    public Vector2 shake = new Vector2(22f, 0.16f);
    [Tooltip("Fight frames the pull takes: x = from right in front, y = over the whole range.")]
    public Vector2Int pullFrames = new Vector2Int(10, 24);
    [Tooltip("Battle units in front of the thrower the pull ends. Someone who is closer already stays there. The two can't be closer than 22, and the uppercut reaches 24.")]
    [Min(0f)] public float pullTo = 24f;
    [Tooltip("Fight frames after the pull until the thrower can act.")]
    [Min(0)] public int recovery = 4;
    [Tooltip("Fight frames the hook holds him after the pull. He can't move, block or burst. The first hit frees him from the hook.")]
    [Min(1)] public int hold = 42;
    [Tooltip("Fight frames after he is free again (and out of the combo) before a harpoon can be thrown at him again.")]
    [Min(0)] public int hookAgainAfter = 120;

    /// <summary>Fight frames a pull over this distance takes.</summary>
    public int PullFramesFor(float distance) =>
        Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(pullFrames.x, pullFrames.y, Mathf.InverseLerp(pullTo, range, distance))));
}

/// <summary>What a harpoon is doing. Returning = it missed, or lost him, and the line comes back.</summary>
public enum HarpoonPhase { WindUp, Flying, Pulling, Returning }

/// <summary>CyberNet: one harpoon that was thrown. The thrower and the one it caught share it; the drawing follows it.</summary>
public class HarpoonThrow
{
    public HarpoonMove move;
    public HarpoonPhase phase;
    /// <summary>Fight frames in this phase, not counting the impact freeze.</summary>
    public int frame;
    /// <summary>1 = to the right, -1 = to the left. It doesn't turn around with him.</summary>
    public int direction;
    /// <summary>How far in front of him its point is.</summary>
    public DemonFloat reach;
    /// <summary>How long this pull takes.</summary>
    public int pullFrames;
}
