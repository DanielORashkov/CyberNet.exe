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

    public static void Clear() => Pending.Clear();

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
            return true;
        }
        attack = default;
        position = default;
        return false;
    }
}
