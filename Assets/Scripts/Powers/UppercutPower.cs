using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Uppercut: down, forward + heavy (L). A rising punch that only reaches an opponent right in front of the
/// villain and knocks him onto his back: a small pop up and back, then a short knockdown.
/// Down, forward + K and L together (O): the super uppercut. Faster and stronger, the villain leaps with it and it
/// launches the opponent almost to the top of the screen. It costs super meter; without enough meter O is just the
/// heavy attack, like with the super fireball.
/// Down, forward + J and K together (U): the boosted uppercut, for a quarter of a bar. It comes out faster and hits harder,
/// and nothing can hit or throw him at its start (AttackSO.invulnerableFrames): a way out of pressure. Without enough
/// meter U is just the medium attack.
/// Once the uppercut or the boosted one has hit or been blocked, a super (O) can cancel the rest of it (PowerUser).
/// All of them are normal Darklings attacks (an AttackSO plus the animation of the same name), so the hit detection,
/// blocking, damage, hit effects, KO and the hitbox view (key 5) are the same as for every other attack.
/// Damage, knockback, stun, leap and sounds: the attack assets (6H and 8H). Timing and hitbox: the cels with the
/// same name in the fighter's AnimationSO. Motion, cooldown, meter cost and looks: this asset.
/// </summary>
[CreateAssetMenu(fileName = "Uppercut", menuName = "CyberNet/Powers/Uppercut")]
public class UppercutPower : PowerItem
{
    /// <summary>How the punch is drawn.</summary>
    [Serializable]
    public class Looks
    {
        [Tooltip("Colour of the swing drawn in front of the fist.")]
        public Color swingColor = Color.red;
        [Tooltip("How far the villain ducks before the punch (share of his height).")]
        [Range(0f, 0.5f)] public float windUpSquash = 0.2f;
        [Tooltip("How far he stretches up with the punch (share of his height).")]
        [Range(0f, 0.5f)] public float riseStretch = 0.16f;
        [Tooltip("Degrees he leans into the wind-up; he leans back as far with the punch.")]
        [Range(0f, 45f)] public float lean = 12f;
        [Tooltip("Bright core of the swing and the trail behind him. Alpha 0 = none.")]
        public Color glowColor = Color.clear;
        [Tooltip("How dark the stage gets during the impact freeze. 0 = not at all.")]
        [Range(0f, 1f)] public float stageDim = 0f;
        [Tooltip("Extra sound when it hits (one of the fighter's Darklings sounds). Empty = none.")]
        public string hitSound = "";
    }

    private static readonly string[] NeutralStates = { "Idle", "Walk", "Crouch", "Run" };

    [Tooltip("The attack's values (damage, knockback, stun, sounds). The fighter's AnimationSO needs an animation with the same name: its cels are the timing and the hitbox.")]
    [SerializeField] private AttackSO _attack = default;
    [SerializeField] private Looks _looks = new Looks();

    [Header("Medium + Heavy (O): super uppercut")]
    [Tooltip("The super uppercut's values. Left empty, O is the normal uppercut.")]
    [SerializeField] private AttackSO _superAttack = default;
    [Tooltip("Super meter the O uppercut costs. One stock = 1000; a fighter holds up to 3 stocks.")]
    [Min(0)][SerializeField] private int _superCost = PlayerStatsSO.ARCANA_MULTIPLIER;
    [SerializeField] private Looks _superLooks = new Looks();

    [Header("Light + Medium (U): boosted uppercut")]
    [Tooltip("The boosted uppercut's values; its Invulnerable Frames make it a way out of pressure. Left empty, U is no uppercut.")]
    [SerializeField] private AttackSO _boostAttack = default;
    [Tooltip("Super meter the U uppercut costs. One stock = 1000.")]
    [Min(0)][SerializeField] private int _boostCost = PlayerStatsSO.ARCANA_MULTIPLIER / 4;
    [SerializeField] private Looks _boostLooks = new Looks();

    public AttackSO Attack => _attack;
    public AttackSO SuperAttack => _superAttack;
    public AttackSO BoostAttack => _boostAttack;
    /// <summary>Super meter one super (O) uppercut costs.</summary>
    public int SuperCost => _superCost;
    /// <summary>Super meter one boosted (U) uppercut costs.</summary>
    public int BoostCost => _boostCost;

    /// <summary>Medium + Heavy together (O) is the super uppercut.</summary>
    public bool IsSuper(AttackButton button) => button == AttackButton.MediumHeavy && _superAttack != null;
    /// <summary>Light + Medium together (U) is the boosted uppercut.</summary>
    public bool IsBoost(AttackButton button) => IsBoostButton(button) && _boostAttack != null;
    public AttackSO AttackFor(AttackButton button) => IsSuper(button) ? _superAttack : IsBoostButton(button) ? _boostAttack : _attack;
    public Looks LooksFor(AttackButton button) => IsSuper(button) ? _superLooks : IsBoost(button) ? _boostLooks : _looks;
    /// <summary>What this button's uppercut costs in super meter (only the super and the boosted uppercut cost any).</summary>
    public override int MeterCostFor(AttackButton button) => IsSuper(button) ? _superCost : IsBoost(button) ? _boostCost : 0;

    /// <summary>Only the heavy button, alone or together with medium (O); and light with medium (U).</summary>
    public static bool UsesButton(AttackButton button) =>
        button == AttackButton.Heavy || button == AttackButton.MediumHeavy || button == AttackButton.LightMedium;

    public override bool IsReady(PowerUser user, AttackButton button) =>
        AttackFor(button) != null && UsesButton(button) && user.SuperMeter >= MeterCostFor(button);

    /// <summary>Once it has hit or been blocked, until it is over. A miss can't be saved.</summary>
    public override bool CanSuperCancel(int frames, bool inIt, bool connected) => inIt && connected;

    public override bool TryActivate(PowerUser user, AttackButton button)
    {
        if (!IsReady(user, button)) return false;
        AttackSO attack = AttackFor(button);
        PlayerNetwork me = user.SimPlayer;
        // The simulation has the last word: not while being hit, not before the round starts or after a KO.
        // Out of neutral, or as a super that cancels the uppercut (or another special) he is in.
        bool cancels = user.CancellingFrom != null && me != null && me.state == "Attack" && !me.isAir;
        if (me == null || !GameSimulation.Run || Array.IndexOf(NeutralStates, me.state) < 0 && !cancels) return false;
        if (!Timing.TryRead(me.playerStats._animation, attack.name, out Timing timing))
        {
            Debug.LogWarning($"[CyberNet] {me.playerStats.name} has no '{attack.name}' animation with a hitbox, so he can't use {DisplayName}.");
            return false;
        }
        me.arcanaGauge -= MeterCostFor(button);

        // The same steps as State.Attack, with this power's attack instead of the standing / crouching normal.
        me.pushbackDuration = 0;
        me.attackInput = InputEnum.Heavy;
        me.isCrouch = false;
        me.isAir = false;
        me.CurrentState.CheckFlip(me);
        me.attackNetwork = State.SetAttack(InputEnum.Heavy, attack);
        me.attackNetwork.leapStart = timing.startup; // if he leaps, then with the punch
        me.CurrentState.EnterState(me, "Attack");
        UppercutSwing.Spawn(user, attack, LooksFor(button), timing, $"{DisplayName} ({button})");
        return true;
    }

    /// <summary>An attack animation's phases in simulation frames (60 per second), read from its cels.</summary>
    public struct Timing
    {
        public int startup, active, recovery;
        public int Total => startup + active + recovery;

        /// <summary>False if there is no such animation or it never has a hitbox.</summary>
        public static bool TryRead(AnimationSO animation, string name, out Timing timing)
        {
            timing = default;
            if (animation == null) return false;
            int group = animation.GetGroupId(name); // 0 if there is none
            if (animation.GetGroup(group).celName != name) return false;
            List<AnimationCel> cels = animation.GetGroup(group).animationCel;
            foreach (AnimationCel cel in cels)
            {
                if (cel.hitboxes != null && cel.hitboxes.Count > 0) timing.active += cel.frames;
                else if (timing.active == 0) timing.startup += cel.frames;
                else timing.recovery += cel.frames;
            }
            return timing.active > 0;
        }
    }
}
