using System.Collections.Generic;

/// <summary>
/// Hits that come from outside the Darklings simulation (CyberNet powers such as the fireball).
/// A queued hit is picked up by the target's next collision check (State.IsColliding), so damage,
/// hitstun, blocking and KO all go through the normal Darklings hurt/block states.
/// A hit the target never checks for (e.g. while knocked down) expires after a few frames.
/// </summary>
public static class ExternalHits
{
    public const int ExpireFrames = 10;

    private struct PendingHit
    {
        public PlayerNetwork target;
        public AttackNetwork attack;
        public DemonVector2 position;
        public int frame;
    }

    private static readonly List<PendingHit> Pending = new List<PendingHit>();
    /// <summary>Simulation frame each target last took an external hit (for showing it, e.g. red hurtboxes).</summary>
    private static readonly Dictionary<PlayerNetwork, int> LastHitFrame = new Dictionary<PlayerNetwork, int>();

    public static void Queue(PlayerNetwork target, AttackNetwork attack, DemonVector2 hitPosition)
    {
        if (target == null) return;
        Pending.Add(new PendingHit { target = target, attack = attack, position = hitPosition, frame = GameSimulation.FramesStatic });
    }

    public static bool HasPending(PlayerNetwork target)
    {
        foreach (PendingHit hit in Pending)
            if (hit.target == target) return true;
        return false;
    }

    /// <summary>Drops the target's pending hits without taking them (e.g. while invulnerable).</summary>
    public static void Discard(PlayerNetwork target)
    {
        Pending.RemoveAll(hit => hit.target == target);
    }

    public static void Clear()
    {
        Pending.Clear();
        LastHitFrame.Clear();
    }

    /// <summary>The target took an external hit within the last few simulation frames.</summary>
    public static bool WasHitRecently(PlayerNetwork target, int frames = 2)
    {
        if (target == null || !LastHitFrame.TryGetValue(target, out int frame))
            return false;
        int age = GameSimulation.FramesStatic - frame;
        return age >= 0 && age <= frames;
    }

    public static bool TryTake(PlayerNetwork target, out AttackNetwork attack, out DemonVector2 position)
    {
        for (int i = Pending.Count - 1; i >= 0; i--)
            if (Pending[i].target == null || GameSimulation.FramesStatic - Pending[i].frame > ExpireFrames || GameSimulation.FramesStatic < Pending[i].frame)
                Pending.RemoveAt(i);
        for (int i = 0; i < Pending.Count; i++)
        {
            if (Pending[i].target != target) continue;
            attack = Pending[i].attack;
            position = Pending[i].position;
            Pending.RemoveAt(i);
            LastHitFrame[target] = GameSimulation.FramesStatic;
            return true;
        }
        attack = default;
        position = default;
        return false;
    }
}
