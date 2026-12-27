using System;
using UnityEngine;

/// <summary>
/// CyberNet: everything about how the vine trap plays (VinesState casts it, RootedState is the one it holds). It is set in the
/// Inspector, on Assets/Powers/VineTrap. Fight frames: 60 a second. Battle units: a fighter is 28 tall.
/// </summary>
[Serializable]
public class VineMove
{
    [Header("Casting it")]
    [Tooltip("Fight frames from the button until the vines shoot up under him. The uppercut hits on frame 8. The first 3 he only waits whether a direction still comes (PowerUser.LateDirection).")]
    [Min(1)] public int cast = 12;
    [Tooltip("Battle units above the floor the vines reach. Someone who is higher up in the air escapes them.")]
    [Min(1f)] public float reach = 34f;
    [Tooltip("Fight frames after they have caught him until the caster can act.")]
    [Min(1)] public int recovery = 14;
    [Tooltip("The same if they were blocked, or caught nobody.")]
    [Min(1)] public int missRecovery = 28;

    [Header("When they catch him")]
    [Tooltip("Fight frames he is held, from the moment he is on the floor: 90 = 1.5 seconds. The first hit he takes tears the vines.")]
    [Min(1)] public int stun = 90;
    [Tooltip("Fight frames in which they drag him down if he was in the air.")]
    [Min(1)] public int dragDown = 5;
    [Tooltip("Fight frames both stand still at the impact (they are part of the stun).")]
    [Min(0)] public int hitstop = 9;
    [Tooltip("Camera shake at the impact: x = how strong, y = seconds.")]
    public Vector2 shake = new Vector2(24f, 0.18f);
    [Tooltip("Fight frames after he is free again (and out of the combo) before vines can catch him again.")]
    [Min(0)] public int againAfter = 180;

    [Header("When he blocks them")]
    [Tooltip("Fight frames he stays in his block. No stun, no damage.")]
    [Min(1)] public int blockStun = 14;
}

/// <summary>What a vine trap is doing. Growing = under him, still following him.</summary>
public enum VinePhase { Growing, Holding, Blocked, Missed }

/// <summary>CyberNet: one vine trap. The caster and the one it holds share it; the drawing follows it.</summary>
public class VineTrap
{
    public VineMove move;
    public VinePhase phase;
    /// <summary>Where it is on the floor.</summary>
    public DemonFloat x;
}
