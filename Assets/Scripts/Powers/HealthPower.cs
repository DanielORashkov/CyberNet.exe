using System;
using UnityEngine;

/// <summary>
/// An attack on M (on a phone AI): it is paid with his own health, at the moment he uses it, hit or miss. Which one comes out
/// is the direction he holds then (Motion: none, towards the opponent or away from him), so no two of them share a press.
/// He needs more health than it costs, so paying never knocks him out. If it can't be used, nothing happens but a sign why
/// (PowerUser.OnPowerRefused). Only the player uses them.
/// </summary>
public abstract class HealthPower : PowerItem
{
    public const string NotEnoughHealth = "NOT ENOUGH HEALTH";

    /// <summary>What its cost is a share of.</summary>
    public enum CostOf { TheHealthHeHas, HisFullHealth }

    private static readonly string[] NeutralStates = { "Idle", "Walk", "Crouch", "Run" };
    /// <summary>The same red for all of them: what it cost, and the letters when he can't use it.</summary>
    public static readonly Color Red = new Color(1f, 0.16f, 0.12f), RefusedRed = new Color(1f, 0.3f, 0.25f);

    [Header("Cost")]
    [Tooltip("Share of his health it costs. It never knocks him out.")]
    [Range(0f, 0.9f)][SerializeField] private float _healthCost = 0.15f;
    [Tooltip("Whether that is a share of the health he has left, or of his full health.")]
    [SerializeField] private CostOf _costOf = CostOf.TheHealthHeHas;
    [Tooltip("But never more than this share of the health he has left. So he can still use it when he is nearly beaten, and pays less then.")]
    [Range(0.01f, 1f)][SerializeField] private float _atMostOfWhatHeHas = 1f;

    /// <summary>What he is told while it can't be used yet.</summary>
    public abstract string NotReady { get; }

    /// <summary>What it costs him now (at least one point).</summary>
    public int CostFor(PlayerNetwork me)
    {
        float cost = (_costOf == CostOf.HisFullHealth ? me.playerStats.maxHealth : me.health) * _healthCost;
        return Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(cost, me.health * _atMostOfWhatHeHas)));
    }

    public bool CanPay(PlayerNetwork me) => me != null && me.health > CostFor(me);

    /// <summary>Has the opponent been free long enough since it caught him last?</summary>
    protected virtual bool CanCatch(PlayerNetwork foe) => true;

    /// <summary>He starts it; it is paid already.</summary>
    protected abstract void Begin(PowerUser user, PlayerNetwork me);

    public override bool Uses(AttackButton button) => button == AttackButton.Harpoon;

    public override bool IsReady(PowerUser user, AttackButton button)
    {
        PlayerNetwork me = user.SimPlayer;
        return CanPay(me) && CanCatch(me.otherPlayer);
    }

    public override bool CanStart(PowerUser user) =>
        GameSimulation.Run && user.CanAct() && Array.IndexOf(NeutralStates, user.SimPlayer.state) >= 0;

    public override string WhyNot(PowerUser user, AttackButton button)
    {
        PlayerNetwork me = user.SimPlayer;
        if (me == null || !GameSimulation.Run) return null;
        bool free = CanStart(user);
        if (!free && CastState.IsMAttack(me.state)) return null; // he only presses it again and again
        if (!CanPay(me)) return NotEnoughHealth;
        // Busy with something else, the press waits a moment for him to be free; that is no refusal.
        return free && (!IsReady(user, button) || user.CooldownLeft(this, Time.time) > 0f) ? NotReady : null;
    }

    public override bool TryActivate(PowerUser user, AttackButton button)
    {
        if (!CanStart(user) || !IsReady(user, button)) return false;
        PlayerNetwork me = user.SimPlayer;
        int cost = CostFor(me);
        me.health -= cost;
        me.healthRecoverable = Mathf.Max(me.health, me.healthRecoverable - cost);
        me.player.PlayerUI.Damaged();
        me.player.PlayerUI.UpdateHealthDamaged(me.healthRecoverable);
        Begin(user, me);
        return true;
    }
}
