using System;
using UnityEngine;

/// <summary>
/// The vine trap: M (on a phone AI) without any direction. Red vines shoot up under the opponent, wherever he is, and hold him
/// for 1.5 seconds: he can't move, attack, block or burst (VinesState, RootedState). They also catch him out of a dash, out of
/// a low jump, or off the harpoon, and drag him down to the floor. If he blocks there is no stun.
/// He may cast it while he still pulls someone in with the harpoon.
/// The same opponent can't be caught again until he has been free for a while, so there is no endless stun.
/// </summary>
[CreateAssetMenu(fileName = "VineTrap", menuName = "CyberNet/Powers/Vine Trap")]
public class VinePower : HealthPower
{
    /// <summary>How it is drawn.</summary>
    [Serializable]
    public class Looks
    {
        [Tooltip("The vines, one picture beside the other: from the first sprouts to full height.")]
        public Texture2D vines = default;
        [Tooltip("How many pictures there are.")]
        [Min(1)] public int pictures = 8;
        [Tooltip("The circle on the floor and the flash.")]
        public Color glow = Red;
        [Tooltip("How dark the stage gets during the impact freeze. 0 = not at all.")]
        [Range(0f, 1f)] public float stageDim = 0.4f;
    }

    public const string TooSoon = "VINES NOT READY";

    [SerializeField] private VineMove _move = new VineMove();
    [SerializeField] private Looks _looks = new Looks();

    public VineMove Move => _move;
    public Looks Look => _looks;
    public override string NotReady => TooSoon;

    protected override bool CanCatch(PlayerNetwork foe) => foe.vineGuard <= 0;

    /// <summary>Also out of the harpoon, as soon as it has hooked him: he goes on pulling while he casts.</summary>
    public override bool CanStart(PowerUser user)
    {
        PlayerNetwork me = user.SimPlayer;
        return base.CanStart(user) || GameSimulation.Run && me != null && me.state == HarpoonState.Name
            && me.harpoon.phase == HarpoonPhase.Pulling && me.otherPlayer.state == HookedState.Name;
    }

    protected override void Begin(PowerUser user, PlayerNetwork me)
    {
        me.vines = new VineTrap { move = _move, x = me.otherPlayer.position.x };
        me.cast = new CastState.Cast { windUp = Mathf.Max(1, _move.cast - user.WaitedForDirection), recovery = _move.recovery };
        me.CurrentState.EnterState(me, VinesState.Name);
        VineView.Spawn(user, this, me.vines);
    }
}
