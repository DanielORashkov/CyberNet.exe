using System;
using UnityEngine;

/// <summary>
/// One CyberNet character's frames, sliced from his sprite strips, grouped into the moves the fight shows
/// (FighterAnimation picks the frame). All frames share one pivot, between his feet, so he stays in place from one
/// frame to the next; the first idle frame is how big he is (his standing hurtbox is fitted to it).
/// Every attack has its own clip under Moves, by the name of the move; the clips under "Attacks without a clip of their
/// own" only stand in for a move that has none.
/// </summary>
[CreateAssetMenu(fileName = "FighterSheet", menuName = "CyberNet/Fighter Sheet")]
public class FighterSheet : ScriptableObject
{
    [Serializable]
    public class Clip
    {
        public Sprite[] frames = Array.Empty<Sprite>();
        [Tooltip("Attacks: the frame that shows the strike. It is on screen while the attack's hitbox is out; the frames before it " +
                 "share the startup, the ones after it the recovery. -1 = no hitbox: a move with a known length (the throw, the burst) " +
                 "is spread over it, anything else plays at Frames Per Second.")]
        public int hitFrame = -1;
        [Tooltip("How long each frame stays compared with the others (empty or 0: 1). An attack shares out its startup and its " +
                 "recovery by these; played at Frames Per Second, a frame stays this many frames' time.")]
        public int[] holds = Array.Empty<int>();
        [Min(0.1f)] public float framesPerSecond = 10f;
        [Tooltip("Starts again after the last frame; otherwise the last frame stays.")]
        public bool loop = true;

        public bool IsEmpty => frames == null || frames.Length == 0;
        /// <summary>How long frame i stays compared with the others.</summary>
        public int Hold(int i) => holds != null && i >= 0 && i < holds.Length && holds[i] > 0 ? holds[i] : 1;
    }

    /// <summary>The clip of one move.</summary>
    [Serializable]
    public class Move
    {
        [Tooltip("The move's animation in the moveset (5L, 2L, JL, 5M, 2M, JM, 6M, 5H, 2H, JH, 6H, 8H, 9H, Grab, Throw) or a " +
                 "CyberNet move: " + PsychicBurst + ", " + Fireball + ", " + SuperFireball + ", " + BoostedFireball + ", " + Harpoon + ", " + Vines + ", " + Truck + ".")]
        public string name = "";
        public Clip clip = new Clip();
    }

    /// <summary>The names of the CyberNet moves that are not animations of the moveset.</summary>
    public const string PsychicBurst = "PsychicBurst", Fireball = "Fireball", SuperFireball = "SuperFireball", BoostedFireball = "BoostedFireball",
        Harpoon = "Harpoon", Vines = "Vines", Truck = "Truck";

    [Tooltip("The frames are drawn looking right.")]
    public bool facesRight = true;

    [Header("Moving")]
    public Clip idle = new Clip();
    [Tooltip("Walking. Backwards it plays in reverse.")]
    public Clip walk = new Clip();
    public Clip run = new Clip();
    [Tooltip("In the air: the first half going up, the second half coming down.")]
    public Clip jump = new Clip();

    [Header("Attacks: one clip per move")]
    public Move[] moves = Array.Empty<Move>();

    [Header("Attacks without a clip of their own")]
    [Tooltip("J")]
    public Clip light = new Clip();
    [Tooltip("K")]
    public Clip medium = new Clip();
    [Tooltip("L, and the uppercuts.")]
    public Clip heavy = new Clip();
    [Tooltip("Forward + K.")]
    public Clip overhead = new Clip();
    [Tooltip("Any attack in the air.")]
    public Clip air = new Clip();
    [Tooltip("Grab and throw.")]
    public Clip grab = new Clip();
    [Tooltip("Shooting a fireball.")]
    public Clip cast = new Clip();
    [Tooltip("The Psychic Burst.")]
    public Clip burst = new Clip();

    [Header("Getting hit")]
    [Tooltip("Hit or blocking. Not looped: the first frame can be a flash.")]
    public Clip hurt = new Clip();
    [Tooltip("Knocked down, thrown, lying on the floor, getting up, KO. FighterPose turns this drawing over.")]
    public Clip down = new Clip();

    /// <summary>The drawing he is measured by.</summary>
    public Sprite Standing => idle.IsEmpty ? null : idle.frames[0];

    /// <summary>This move's own clip, or null if it has none.</summary>
    public Clip ClipOf(string move)
    {
        if (moves == null || string.IsNullOrEmpty(move)) return null;
        foreach (Move m in moves)
            if (m != null && m.name == move && m.clip != null && !m.clip.IsEmpty) return m.clip;
        return null;
    }
}
