using System;
using UnityEngine;

/// <summary>
/// The harpoon: forward (towards the opponent) held, and M (on a phone the stick and AI). It flies across almost the whole stage, can't be blocked, hooks
/// the opponent and drags him close, where he hangs for a moment and can't block (HarpoonState, HookedState).
/// It costs a share of the health he has at that moment (HealthPower): the less he has left, the less it costs.
/// The same opponent can't be hooked again until he has been free for a while, so one harpoon can't lead into the next.
/// In flight and in the pull it cuts through the opponent's fireballs (Fireball.CutByHarpoon); in the wind-up they stop him like any hit.
/// Only the player throws it; the CPU can jump over it (HarpoonDodge).
/// </summary>
[CreateAssetMenu(fileName = "Harpoon", menuName = "CyberNet/Powers/Harpoon")]
public class HarpoonPower : HealthPower
{
    /// <summary>How it is drawn.</summary>
    [Serializable]
    public class Looks
    {
        [Tooltip("The glow along the chain, behind the harpoon and of the impact.")]
        public Color glow = Red;
        [Tooltip("How dark the stage gets during the impact freeze. 0 = not at all.")]
        [Range(0f, 1f)] public float stageDim = 0.45f;
    }

    public const string TooSoon = "HARPOON NOT READY";

    [SerializeField] private HarpoonMove _move = new HarpoonMove();
    [SerializeField] private Looks _looks = new Looks();

    public HarpoonMove Move => _move;
    public Looks Look => _looks;
    public override string NotReady => TooSoon;

    protected override bool CanCatch(PlayerNetwork foe) => foe.hookGuard <= 0;

    protected override void Begin(PowerUser user, PlayerNetwork me)
    {
        me.harpoon = new HarpoonThrow { move = _move };
        me.CurrentState.EnterState(me, HarpoonState.Name);
        HarpoonLine.Spawn(user, this, me.harpoon);
    }
}
