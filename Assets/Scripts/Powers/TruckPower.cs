using System;
using UnityEngine;

/// <summary>
/// The truck: back (away from the opponent) held, and M (on a phone the stick and AI). A shadow follows him over the floor, stops, and a red truck
/// drops onto it nose first from above the picture (TruckState, TruckDrop). It takes 30 percent of his full health and throws him on his
/// back. Standing he can block most of it, crouching nothing, and he can dash out from under it while it falls.
/// It is for someone who can't get away: held by the vines, for example.
/// </summary>
[CreateAssetMenu(fileName = "Truck", menuName = "CyberNet/Powers/Truck")]
public class TruckPower : HealthPower
{
    /// <summary>How it is drawn.</summary>
    [Serializable]
    public class Looks
    {
        [Tooltip("The truck, drawn looking right. It falls on its nose, so it is turned by a quarter, and drawn as wide (wheels to roof) as it hits (Width).")]
        public Texture2D truck = default;
        [Tooltip("The warning on the floor, the light from above and the flash.")]
        public Color glow = Red;
        [Tooltip("How dark the stage gets when it hits him. 0 = not at all.")]
        [Range(0f, 1f)] public float stageDim = 0.55f;
    }

    public const string TooSoon = "TRUCK NOT READY";

    [SerializeField] private TruckMove _move = new TruckMove();
    [SerializeField] private Looks _looks = new Looks();

    public TruckMove Move => _move;
    public Looks Look => _looks;
    public override string NotReady => TooSoon;

    /// <summary>One at a time.</summary>
    public override bool IsReady(PowerUser user, AttackButton button) =>
        base.IsReady(user, button) && (user.SimPlayer.truck == null || user.SimPlayer.truck.phase == TruckPhase.Gone);

    protected override void Begin(PowerUser user, PlayerNetwork me)
    {
        me.truck = new TruckDrop { move = _move };
        me.cast = new CastState.Cast { windUp = _move.cast, recovery = _move.recovery };
        me.CurrentState.EnterState(me, TruckState.Name);
        TruckView.Spawn(user, this, me.truck);
    }
}
