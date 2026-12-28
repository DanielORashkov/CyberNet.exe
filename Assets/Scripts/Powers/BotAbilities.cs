using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The CPU opponent's powers and throw breaks. Its powers go through exactly what the player's keys go through: the motion
/// into its PowerUser's Motion, then PowerUser.HandleButton. So the same rules hold for it: a power only out of neutral, each
/// power's cooldown, the super meter a super (O) or boosted version costs, and one fireball of its own on screen at a time
/// (FireballPower / UppercutPower.IsReady). The CPU asks it first in every fight frame (CpuController.Abilities).
///
/// It looks at its powers now and then (ThinkEvery) and uses one only when one fits:
/// - close: the uppercut, when its hitbox would reach the player right now and he can't block it, because he is in the air,
///   in the middle of an attack, a dash or a missed throw, or still stuck in a hit. With a bar of meter it is the super
///   uppercut (O), against an attack the boosted one (U: nothing hits him at its start), otherwise the plain one;
/// - far (FireballMinDistance or more) and the player on the ground: a fireball, the shortest that reaches him. The super
///   (O, knocks down) or boosted (U, flies further) one only with meter to spare: SpareMeter must be left after paying;
/// - anything else: nothing, the CPU walks and uses its normals as before.
/// Grabbed, it breaks the throw at the rate ThrowBreakChance, pressing throw a few frames in (inside GrabbedState.BreakWindow).
/// A fireball flying at it, it blocks or jumps over, if the fight's BotLevel wants that (Fireballs). The harpoon it can only
/// jump over (Harpoons), the vines it can block and the truck it can dash away from (Casts). It has all of these in its inventory
/// too, but never uses one: the attacks on M are the player's own.
/// </summary>
public class BotAbilities : MonoBehaviour
{
    [Header("Throws")]
    [Tooltip("Share of the player's throws it breaks.")]
    [SerializeField, Range(0f, 1f)] private float _throwBreakChance = 1f / 3f;
    [Tooltip("Fight frames after the grab before it presses throw (at random per throw, from x to y). Kept inside the break window.")]
    [SerializeField] private Vector2Int _throwBreakReaction = new Vector2Int(2, 5);

    [Header("Powers")]
    [Tooltip("Seconds between two looks at its powers (at random in this range).")]
    [SerializeField] private Vector2 _thinkEvery = new Vector2(0.3f, 0.6f);
    [Tooltip("Chance that a look ends in a power when one fits: it does not always take its chance.")]
    [SerializeField, Range(0f, 1f)] private float _useChance = 0.6f;
    [Tooltip("Seconds after the round starts before its first look.")]
    [SerializeField, Min(0f)] private float _firstLook = 0.75f;
    [Tooltip("Battle units between the fighters: closer than this it throws no fireball.")]
    [SerializeField, Min(0f)] private float _fireballMinDistance = 60f;
    [Tooltip("Super meter the super (O) and boosted fireballs must leave over: it keeps a bar for the super uppercut. One bar = 1000.")]
    [SerializeField, Min(0)] private int _spareMeter = PlayerStatsSO.ARCANA_MULTIPLIER;

    /// <summary>States in which a fighter can't block the uppercut: in the air, in a move, or still in a hit.</summary>
    private static readonly string[] OpenStates = { "Attack", "Jump", "JumpForward", "Fall", "PreJump", "Dash", "DashAir", "Run", "Grab", "Hurt", "Taunt", HarpoonState.Name, VinesState.Name, TruckState.Name };
    /// <summary>States in which a fighter takes no hit: down, getting up, thrown, or the round is over.</summary>
    private static readonly string[] OutStates = { "Airborne", "HardKnockdown", "SoftKnockdown", "WakeUp", "Knockback", "Grabbed", "Throw", "Death", "GiveUp", "WallSplat" };
    private static readonly AttackButton[] PlainFireballs = { AttackButton.Light, AttackButton.Medium, AttackButton.Heavy };
    private static readonly int[] QuarterCircleBack = { 2, 1, 4 }, DownForward = { 2, 6 };
    /// <summary>Seconds between two directions of its motions: two fight frames, a quick but human hand.</summary>
    private const float MotionStep = 2f / FightTiming.FramesPerSecond;

    private PowerUser _user;
    private CpuController _cpu;
    private readonly List<AttackButton> _buttons = new List<AttackButton>();
    /// <summary>Fight frames until its next look at the powers; -1 = the round has just started.</summary>
    private int _lookIn = -1;
    private int _grab = -1, _breakAt = -1;
    private bool _pressingThrow;

    /// <summary>What it does about the player's fireballs. As it is here: nothing.</summary>
    public FireballDefense Fireballs { get; } = new FireballDefense();
    /// <summary>What it does about the player's harpoons. As it is here: nothing.</summary>
    public HarpoonDodge Harpoons { get; } = new HarpoonDodge();
    /// <summary>What it does about the player's vines and trucks. As it is here: nothing.</summary>
    public CastDefense Casts { get; } = new CastDefense();
    /// <summary>
    /// How much more likely it is to get away from an attack on M for every other one the player has used shortly before. So one
    /// at the right moment lands, and one after the other is seen coming. 0 = it never expects them.
    /// </summary>
    public float ExpectPerUse { get; set; }
    /// <summary>Seconds until it has forgotten one of them.</summary>
    public const float ForgetsAfter = 4f;
    /// <summary>What is added to its chances now.</summary>
    public float Expects { get; private set; }
    private float _uses;
    private object _lastHarpoon, _lastVines, _lastTruck;
    public PowerUser User => _user;
    public float ThrowBreakChance { get => _throwBreakChance; set => _throwBreakChance = Mathf.Clamp01(value); }
    public float UseChance { get => _useChance; set => _useChance = Mathf.Clamp01(value); }
    /// <summary>Seconds between two looks at the powers (x to y). Zero: every fight frame. A wait under way gets no longer than y.</summary>
    public Vector2 ThinkEvery
    {
        get => _thinkEvery;
        set
        {
            _thinkEvery = value;
            WaitAtMost(Mathf.Max(value.x, value.y));
        }
    }
    /// <summary>Seconds after the round starts before the first look. A wait under way gets no longer than this.</summary>
    public float FirstLook
    {
        get => _firstLook;
        set
        {
            _firstLook = Mathf.Max(0f, value);
            WaitAtMost(_firstLook);
        }
    }
    public float FireballMinDistance => _fireballMinDistance;
    public int SpareMeter { get => _spareMeter; set => _spareMeter = Mathf.Max(0, value); }
    /// <summary>GrabbedState's animation frame its last throw break was pressed for (-1: none yet).</summary>
    public int LastBreakFrame { get; private set; } = -1;

    public void Init(PowerUser user, CpuController cpu)
    {
        _user = user;
        _cpu = cpu;
        if (isActiveAndEnabled && _cpu != null) _cpu.Abilities = Think;
    }

    private void OnEnable()
    {
        if (_cpu != null) _cpu.Abilities = Think;
    }

    private void OnDisable()
    {
        ReleaseThrow();
        StopDefending();
        if (_cpu != null && _cpu.Abilities == (System.Func<bool>)Think) _cpu.Abilities = null;
    }

    /// <summary>
    /// One fight frame of thinking, before the frame runs (the CPU asks it first). True = the frame is taken: it is being
    /// thrown (and may break the throw), it blocks a fireball, jumps over one or over a harpoon, gets away from vines or a truck, or a power went off.
    /// </summary>
    public bool Think()
    {
        ReleaseThrow();
        PlayerNetwork me = _user != null ? _user.SimPlayer : null;
        if (me == null || me.otherPlayer == null) return false;
        if (!GameSimulation.Run)
        {
            _lookIn = -1; // a new round: wait a moment before the first look
            _grab = -1;
            _uses = 0f;
            StopDefending();
            return false;
        }
        Expect(me.otherPlayer);
        if (me.state == "Grabbed")
        {
            StopDefending();
            BreakThrow(me);
            return true;
        }
        if (Harpoons.Think(me) || Casts.Think(me) || Fireballs.Think(me)) return true;
        if (_lookIn < 0) _lookIn = Frames(_firstLook);
        if (_lookIn > 0)
        {
            _lookIn--;
            return false;
        }
        if (!_user.CanAct()) return false; // it looks as soon as it is free again
        _lookIn = Frames(Random.Range(_thinkEvery.x, _thinkEvery.y));
        return Chance(_useChance) && UsePower(me, me.otherPlayer);
    }

    /// <summary>Counts the attacks on M the player has used lately, and tells the defenses. The one that comes now doesn't count yet.</summary>
    private void Expect(PlayerNetwork foe)
    {
        _uses = Mathf.Max(0f, _uses - 1f / (ForgetsAfter * FightTiming.FramesPerSecond));
        if (foe.harpoon != _lastHarpoon && foe.harpoon != null || foe.vines != _lastVines && foe.vines != null || foe.truck != _lastTruck && foe.truck != null)
        {
            Expects = ExpectPerUse * _uses;
            _uses++;
        }
        _lastHarpoon = foe.harpoon;
        _lastVines = foe.vines;
        _lastTruck = foe.truck;
        Harpoons.Expects = Casts.Expects = Expects;
    }

    /// <summary>Once per throw it decides whether to break it, and when. Then it presses throw in time.</summary>
    private void BreakThrow(PlayerNetwork me)
    {
        if (_grab != me.statesEntered)
        {
            _grab = me.statesEntered;
            int from = Mathf.Clamp(_throwBreakReaction.x, 1, GrabbedState.BreakWindow);
            int to = Mathf.Clamp(_throwBreakReaction.y, from, GrabbedState.BreakWindow);
            _breakAt = Chance(_throwBreakChance) ? Random.Range(from, to + 1) : -1;
        }
        // A press now counts in the coming fight frame, in which GrabbedState is one animation frame further.
        if (_breakAt < 0 || me.animationFrames + 1 < _breakAt) return;
        LastBreakFrame = me.animationFrames + 1;
        _breakAt = -1;
        PressThrow(true);
    }

    private bool UsePower(PlayerNetwork me, PlayerNetwork foe)
    {
        if (foe.health <= 0 || System.Array.IndexOf(OutStates, foe.state) >= 0) return false;
        int meter = _user.SuperMeter;
        if (System.Array.IndexOf(OpenStates, foe.state) >= 0)
            foreach (PowerItem item in _user.Inventory.Items)
                if (item is UppercutPower uppercut)
                    foreach (AttackButton button in UppercutButtons(uppercut, foe, meter))
                        if (Reaches(me, foe, uppercut.AttackFor(button)) && Use(uppercut, button)) return true;

        float gap = Mathf.Abs((float)(foe.hurtbox.position.x - me.position.x)) - (float)foe.hurtbox.size.x / 2f;
        if (foe.isAir || Mathf.Abs((float)(foe.position.x - me.position.x)) < _fireballMinDistance) return false;
        foreach (PowerItem item in _user.Inventory.Items)
            if (item is FireballPower fireball)
                foreach (AttackButton button in FireballButtons(fireball, gap, meter))
                    if (Use(fireball, button)) return true;
        return false;
    }

    /// <summary>The uppercuts to try, best first: the super with a bar of meter, the boosted one against an attack, the plain one.</summary>
    private List<AttackButton> UppercutButtons(UppercutPower uppercut, PlayerNetwork foe, int meter)
    {
        _buttons.Clear();
        if (uppercut.SuperAttack != null && meter >= uppercut.SuperCost) _buttons.Add(AttackButton.MediumHeavy);
        if (uppercut.BoostAttack != null && foe.state == "Attack" && meter >= uppercut.BoostCost) _buttons.Add(AttackButton.LightMedium);
        _buttons.Add(AttackButton.Heavy);
        return _buttons;
    }

    /// <summary>
    /// The fireballs to try, best first, of those that reach him: the super and the boosted one only with meter to spare,
    /// then the plain one with the shortest range.
    /// </summary>
    private List<AttackButton> FireballButtons(FireballPower fireball, float gap, int meter)
    {
        _buttons.Clear();
        int spare = meter - _spareMeter;
        if (spare >= fireball.SuperCost && fireball.ReachFor(AttackButton.MediumHeavy) >= gap) _buttons.Add(AttackButton.MediumHeavy);
        if (spare >= fireball.BoostCost && fireball.ReachFor(AttackButton.LightMedium) >= gap) _buttons.Add(AttackButton.LightMedium);
        foreach (AttackButton button in PlainFireballs)
            if (fireball.ReachFor(button) >= gap)
            {
                _buttons.Add(button);
                break;
            }
        return _buttons;
    }

    /// <summary>The motion and the button, the way the keys give them to PowerUser. False if the power did not go off.</summary>
    private bool Use(PowerItem item, AttackButton button)
    {
        float now = Time.time;
        if (_user.CooldownLeft(item, now) > 0f || !item.IsReady(_user, button)) return false;
        int[] motion = item.Motion == MotionInput.QuarterCircleBack ? QuarterCircleBack : DownForward;
        _user.Motion.Clear();
        for (int i = 0; i < motion.Length; i++)
            _user.Motion.Feed(motion[i], now - (motion.Length - i) * MotionStep);
        return _user.HandleButton(button, now);
    }

    /// <summary>Would this attack's hitbox, as it comes out, touch his hurtbox if both stayed where they are now?</summary>
    private static bool Reaches(PlayerNetwork me, PlayerNetwork foe, AttackSO attack)
    {
        if (attack == null || me.playerStats == null || me.playerStats._animation == null) return false;
        AnimationSO animation = me.playerStats._animation;
        AnimationCelsGroup group = animation.GetGroup(animation.GetGroupId(attack.name));
        if (group.celName != attack.name) return false; // his moves have no such attack
        foreach (AnimationCel cel in group.animationCel)
            if (cel.hitboxes != null && cel.hitboxes.Count > 0)
                return DemonicsCollider.Colliding(HitboxAt(me, cel.hitboxes[0], foe), foe.hurtbox);
        return false;
    }

    /// <summary>The box placed the way GameSimulation.PlayerLogic places a hitbox: fitted to the drawn fighter, facing him.</summary>
    private static ColliderNetwork HitboxAt(PlayerNetwork me, AnimationBox box, PlayerNetwork foe)
    {
        float sx = 1f, sy = 1f, dx = 0f, dy = 0f;
        int index = me.player != null && !me.player.IsPlayerOne ? 1 : 0;
        GameSimulation.FighterBoxFit[] fits = GameSimulation.FighterBoxFits;
        if (fits != null && index < fits.Length && fits[index].active)
        {
            sx = (float)fits[index].scale.x;
            sy = (float)fits[index].scale.y;
            dx = (float)fits[index].shift.x;
            dy = (float)fits[index].shift.y;
        }
        int facing = foe.position.x >= me.position.x ? 1 : -1;
        float x = (float)me.position.x + (box.offset.x * sx + dx) * facing;
        float y = (float)me.position.y + box.offset.y * sy + dy;
        return new ColliderNetwork
        {
            position = new DemonVector2((DemonFloat)x, (DemonFloat)y),
            size = new DemonVector2((DemonFloat)(box.size.x * sx), (DemonFloat)(box.size.y * sy)),
            active = true,
        };
    }

    private void StopDefending()
    {
        if (_user == null || _user.Player == null) return;
        Fireballs.Stop(_user.Player.IsPlayerOne);
        Harpoons.Stop(_user.Player.IsPlayerOne);
        Casts.Stop(_user.Player.IsPlayerOne);
    }

    private void PressThrow(bool on)
    {
        if (_user == null || _user.Player == null) return;
        if (_user.Player.IsPlayerOne) NetworkInput.ONE_GRAB_INPUT = on;
        else NetworkInput.TWO_GRAB_INPUT = on;
        _pressingThrow = on;
    }

    /// <summary>A throw pressed for one fight frame is let go of in the next (the CPU lets go of its buttons too).</summary>
    private void ReleaseThrow()
    {
        if (_pressingThrow) PressThrow(false);
    }

    /// <summary>A shorter setting counts at once, not only after the wait that is under way (-1, not started yet, stays).</summary>
    private void WaitAtMost(float seconds) => _lookIn = Mathf.Min(_lookIn, Frames(seconds));

    private static int Frames(float seconds) => Mathf.Max(0, Mathf.RoundToInt(seconds * FightTiming.FramesPerSecond));

    /// <summary>Random.value can be exactly 1: a chance of 1 must always come true.</summary>
    private static bool Chance(float chance) => chance >= 1f || Random.value < chance;
}
