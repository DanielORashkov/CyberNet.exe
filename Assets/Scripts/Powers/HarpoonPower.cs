using System;
using UnityEngine;

/// <summary>
/// The harpoon: forward (towards the opponent) held, and M (on a phone the stick and AI). It flies across almost the whole stage, can't be blocked, hooks
/// the opponent and drags him close, where he hangs for a moment and can't block (HarpoonState, HookedState).
/// It is paid with a share of the health he has at that moment, hit or miss: the less he has left, the less it costs, and it
/// never knocks him out. If he really can't pay (one single point left), nothing happens but a sign why (PowerUser.OnPowerRefused).
/// The same opponent can't be hooked again until he has been free for a while, so one harpoon can't lead into the next.
/// In flight and in the pull it cuts through the opponent's fireballs (Fireball.CutByHarpoon); in the wind-up they stop him like any hit.
/// Only the player throws it; the CPU can jump over it (HarpoonDodge).
/// </summary>
[CreateAssetMenu(fileName = "Harpoon", menuName = "CyberNet/Powers/Harpoon")]
public class HarpoonPower : PowerItem
{
    /// <summary>How it is drawn.</summary>
    [Serializable]
    public class Looks
    {
        [Tooltip("The glow along the chain, behind the harpoon and of the impact.")]
        public Color glow = new Color(1f, 0.16f, 0.12f);
        [Tooltip("How dark the stage gets during the impact freeze. 0 = not at all.")]
        [Range(0f, 1f)] public float stageDim = 0.45f;
        [Tooltip("The letters above his head when he can't throw it.")]
        public Color refused = new Color(1f, 0.3f, 0.25f);
    }

    public const string NotEnoughHealth = "NOT ENOUGH HEALTH", TooSoon = "HARPOON NOT READY";

    private static readonly string[] NeutralStates = { "Idle", "Walk", "Crouch", "Run" };

    [Header("Cost")]
    [Tooltip("Share of the health he has left that it costs. It never knocks him out.")]
    [Range(0f, 0.9f)][SerializeField] private float _healthCost = 0.15f;
    [SerializeField] private HarpoonMove _move = new HarpoonMove();
    [SerializeField] private Looks _looks = new Looks();

    public HarpoonMove Move => _move;
    public Looks Look => _looks;

    /// <summary>What it costs a fighter who has this much health left (at least one point).</summary>
    public int CostAt(int health) => Mathf.Max(1, Mathf.RoundToInt(health * _healthCost));

    /// <summary>He has more health than it costs.</summary>
    public bool CanPay(PlayerNetwork me) => me != null && me.health > CostAt(me.health);

    public override bool Uses(AttackButton button) => button == AttackButton.Harpoon;

    public override bool IsReady(PowerUser user, AttackButton button)
    {
        PlayerNetwork me = user.SimPlayer;
        return CanPay(me) && me.otherPlayer.hookGuard <= 0;
    }

    public override string WhyNot(PowerUser user, AttackButton button)
    {
        PlayerNetwork me = user.SimPlayer;
        if (me == null || !GameSimulation.Run || me.state == HarpoonState.Name) return null;
        if (!CanPay(me)) return NotEnoughHealth;
        // Busy with something else, the press waits a moment for him to be free; that is no refusal.
        return user.CanAct() && (!IsReady(user, button) || user.CooldownLeft(this, Time.time) > 0f) ? TooSoon : null;
    }

    public override bool TryActivate(PowerUser user, AttackButton button)
    {
        PlayerNetwork me = user.SimPlayer;
        if (me == null || !GameSimulation.Run || Array.IndexOf(NeutralStates, me.state) < 0 || !IsReady(user, button)) return false;
        int cost = CostAt(me.health);
        me.health -= cost;
        me.healthRecoverable = Mathf.Max(me.health, me.healthRecoverable - cost);
        me.player.PlayerUI.Damaged();
        me.player.PlayerUI.UpdateHealthDamaged(me.healthRecoverable);

        me.harpoon = new HarpoonThrow { move = _move };
        me.CurrentState.EnterState(me, HarpoonState.Name);
        HarpoonLine.Spawn(user, this, me.harpoon);
        return true;
    }
}
