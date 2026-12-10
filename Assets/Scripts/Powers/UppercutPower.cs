using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Uppercut: down, forward + heavy (L). A rising punch that only reaches an opponent right in front of the
/// villain and launches him away into a knockdown.
/// It is a normal Darklings attack (an AttackSO plus the animation of the same name), so the hit detection,
/// blocking, damage, hit effects, KO and the hitbox view (key 5) are the same as for every other attack.
/// Damage, knockback, stun and sounds: the attack asset (6H). Timing and hitbox: the "6H" cels of the
/// fighter's AnimationSO. Motion, cooldown and looks: this asset.
/// </summary>
[CreateAssetMenu(fileName = "Uppercut", menuName = "CyberNet/Powers/Uppercut")]
public class UppercutPower : PowerItem
{
    private static readonly string[] NeutralStates = { "Idle", "Walk", "Crouch" };

    [Tooltip("The attack's values (damage, knockback, stun, sounds). The fighter's AnimationSO needs an animation with the same name: its cels are the timing and the hitbox.")]
    [SerializeField] private AttackSO _attack = default;

    [Header("Looks")]
    [Tooltip("Colour of the swing drawn in front of the fist.")]
    [SerializeField] private Color _swingColor = Color.red;
    [Tooltip("How far the villain ducks before the punch (share of his height).")]
    [Range(0f, 0.5f)][SerializeField] private float _windUpSquash = 0.2f;
    [Tooltip("How far he stretches up with the punch (share of his height).")]
    [Range(0f, 0.5f)][SerializeField] private float _riseStretch = 0.16f;
    [Tooltip("Degrees he leans into the wind-up; he leans back as far with the punch.")]
    [Range(0f, 45f)][SerializeField] private float _lean = 12f;

    public AttackSO Attack => _attack;
    public Color SwingColor => _swingColor;
    public float WindUpSquash => _windUpSquash;
    public float RiseStretch => _riseStretch;
    public float Lean => _lean;

    /// <summary>Only the heavy button. K + L together (O) counts as heavy, like it does for the normal attacks.</summary>
    public static bool UsesButton(AttackButton button) => button == AttackButton.Heavy || button == AttackButton.MediumHeavy;

    public override bool TryActivate(PowerUser user, AttackButton button)
    {
        if (_attack == null || !UsesButton(button)) return false;
        PlayerNetwork me = user.SimPlayer;
        // The simulation has the last word: not while being hit, not before the round starts or after a KO.
        if (me == null || !GameSimulation.Run || System.Array.IndexOf(NeutralStates, me.state) < 0) return false;
        if (!Timing.TryRead(me.playerStats._animation, _attack.name, out Timing timing))
        {
            Debug.LogWarning($"[CyberNet] {me.playerStats.name} has no '{_attack.name}' animation with a hitbox, so he can't use {DisplayName}.");
            return false;
        }

        // The same steps as State.Attack, with this power's attack instead of the standing / crouching normal.
        me.pushbackDuration = 0;
        me.attackInput = InputEnum.Heavy;
        me.isCrouch = false;
        me.isAir = false;
        me.CurrentState.CheckFlip(me);
        me.attackNetwork = State.SetAttack(InputEnum.Heavy, _attack);
        me.CurrentState.EnterState(me, "Attack");
        UppercutSwing.Spawn(user, this, timing, $"{DisplayName} ({button})");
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
