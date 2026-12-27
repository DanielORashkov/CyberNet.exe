using UnityEngine;

/// <summary>
/// The CyberNet characters are single drawings, so this gives them their motion: for every state of the fighter in the
/// Darklings simulation it leans, squashes, stretches and turns the drawing, in time with the move's own frames. It
/// always goes on from what was drawn last, so no transition jumps, whatever interrupts what. The uppercuts and the
/// short knockdowns bring their own poses (UppercutSwing, KnockdownPose), which are blended in the same way.
/// Only looks: hits, hurtboxes and the hurtbox view (key 5) know nothing about it.
/// How long the transitions take: FightTiming. How far each pose goes: the numbers in here.
/// </summary>
[DefaultExecutionOrder(120)] // after UppercutSwing and KnockdownPose
public class FighterPose : MonoBehaviour
{
    /// <summary>Crouching he is this tall (share of his height), about as tall as his hurtbox then.</summary>
    private const float CrouchHeight = 0.82f;
    private const float FlatDegrees = 90f;
    /// <summary>How fast a knockout that starts standing tips him over (degrees per frame).</summary>
    private const float CollapseSpeed = 5f;
    private const float LandingSquash = 0.13f;
    private const int LandingFrames = 9;
    /// <summary>A jump this high (battle units) gets the whole landing squash, a lower hop less.</summary>
    private const float FullLandingHeight = 40f;

    /// <summary>How far an attack swings: degrees back for the wind-up, degrees forward for the strike, and the frames from one to the other.</summary>
    private struct Swing { public float windUp, strike; public int frames; }
    private static readonly Swing Light = new Swing { windUp = 3f, strike = 9f, frames = 2 };
    private static readonly Swing Medium = new Swing { windUp = 6f, strike = 14f, frames = 3 };
    private static readonly Swing Heavy = new Swing { windUp = 11f, strike = 20f, frames = 3 };
    /// <summary>A standing overhead: he rears up and back, then chops down over the opponent's guard.</summary>
    private static readonly Swing Overhead = new Swing { windUp = 12f, strike = 26f, frames = 4 };
    /// <summary>How much taller he gets in the overhead's wind-up, and how much he squashes with the chop.</summary>
    private const float OverheadRise = 0.1f, OverheadSquash = 0.08f;

    // Leaning forward (degrees) while he pulls the opponent over himself and slams him down, by the frame of the throw.
    private static readonly AnimationCurve ThrowLean = new AnimationCurve(
        new Keyframe(0f, 6f), new Keyframe(6f, -3f), new Keyframe(13f, -12f), new Keyframe(17f, -8f), new Keyframe(21f, 15f), new Keyframe(24f, 15f));
    // Height while the burst goes off: ducks, then everything out.
    private static readonly AnimationCurve BurstHeight = new AnimationCurve(
        new Keyframe(0f, 0.88f), new Keyframe(4f, 0.86f), new Keyframe(9f, 1.13f), new Keyframe(22f, 1.08f), new Keyframe(50f, 1f));

    private FighterSkin _skin;
    private int _entered = -1;
    private bool _hadOwnPose;
    /// <summary>Fight frames since he went into his state (stands still in the impact freeze), and his animation's frame.</summary>
    private float _time, _frame;
    private UppercutPower.Timing _timing;
    /// <summary>What is drawn now, and how far that still is from the pose he is going into.</summary>
    private FighterSkin.Pose _drawn, _offset;
    private float _blend, _blendLeft;
    private float _facing = 1f;
    private bool _down, _downFacingRight;
    private float _fallen;
    private float _highest, _landing = LandingFrames, _landingSize;

    /// <summary>What is drawn now. Angle: degrees turned backwards. Facing: 1 = right, -1 = left, in between he is turning around.</summary>
    public FighterSkin.Pose Drawn => _drawn;
    public float Facing => _facing;

    public void Init(FighterSkin skin)
    {
        _skin = skin;
        _drawn = Upright(1f);
        _facing = skin.FacingRight ? 1f : -1f;
        _skin.Draw(_drawn, _facing);
    }

    private void LateUpdate()
    {
        PlayerNetwork me = _skin.SimPlayer;
        if (me == null) return;
        float frames = FightClock.Main.Frames;

        bool entered = me.statesEntered != _entered;
        if (entered) Enter(me);
        else if (!me.hitstop) _time += frames;
        // His animation goes on one frame at a time, also when the screen shows more pictures than that.
        _frame = entered || me.animationFrames < _frame ? me.animationFrames : Mathf.MoveTowards(_frame, me.animationFrames, frames);
        Land(me, frames);

        bool hasOwnPose = _skin.TryGetOwnPose(out FighterSkin.Pose pose);
        if (!hasOwnPose) pose = PoseFor(me, frames);
        if (entered || hasOwnPose != _hadOwnPose)
        {
            _offset = _drawn - pose;
            _offset.Angle = Mathf.DeltaAngle(pose.Angle, _drawn.Angle); // after a full turn in the air
            _blend = _blendLeft = Mathf.Max(BlendFrames(me), Mathf.Abs(_offset.Angle) / FightTiming.PoseTurn);
        }
        _hadOwnPose = hasOwnPose;
        _blendLeft = Mathf.Max(0f, _blendLeft - frames);
        _drawn = _blendLeft <= 0f ? pose : pose + _offset * Mathf.SmoothStep(0f, 1f, _blendLeft / _blend);

        // On the ground he keeps facing the same way until he stands again, even if the opponent walks or jumps past him.
        bool right = _down || Mathf.Abs(_drawn.Angle) > 30f ? _downFacingRight : _skin.FacingRight;
        _facing = Mathf.MoveTowards(_facing, right ? 1f : -1f, 2f / FightTiming.TurnAround * frames);
        _skin.Draw(_drawn, _facing);
    }

    private void Enter(PlayerNetwork me)
    {
        _entered = me.statesEntered;
        _time = 0f;
        _fallen = Mathf.Max(0f, Mathf.DeltaAngle(0f, _drawn.Angle));
        if (!UppercutPower.Timing.TryRead(me.playerStats._animation, me.animation, out _timing))
            _timing = new UppercutPower.Timing { startup = 1, recovery = 1 };
        bool down = me.state is "Airborne" or "WallSplat" or "HardKnockdown" or "SoftKnockdown" or "WakeUp" or "Death" or "GiveUp" or "Grabbed" or "Knockback";
        if (!_down) _downFacingRight = _skin.FacingRight;
        _down = down;
    }

    private static float BlendFrames(PlayerNetwork me)
    {
        switch (me.state)
        {
            case "Attack": case "Grab": case "Throw": case "PsychicBurst": case "Dash": case "DashAir": case HarpoonState.Name: case VinesState.Name: case TruckState.Name:
                return FightTiming.AttackBlend;
            case "Hurt": case "HurtAir": case "Airborne": case "Knockback": case "WallSplat": case "Grabbed": case HookedState.Name: case RootedState.Name:
            case "Block": case "BlockLow": case "BlockAir":
                return FightTiming.HurtBlend;
            default:
                return FightTiming.PoseBlend;
        }
    }

    // ---------------------------------------------------------------- the poses

    private FighterSkin.Pose PoseFor(PlayerNetwork me, float frames)
    {
        switch (me.state)
        {
            case "Idle": // breathes
                return Upright(1f + 0.012f * Wave(_time, 100f));
            case "Walk":
                bool forward = me.animation == "WalkForward";
                return Lean((forward ? 4f : -4f) + 1.5f * Wave(_time, 28f), 0.985f - 0.015f * Mathf.Cos(Turns(_time, 14f)));
            case "Run":
                return Lean(13f, 0.965f - 0.025f * Mathf.Cos(Turns(_time, 10f)));
            case "Dash":
                return me.dashDirection * me.flip > 0 ? Lean(16f, 0.94f) : Lean(-9f, 0.94f);
            case "DashAir":
                return InAir(me.dashDirection * me.flip > 0 ? 16f : -12f, 0.95f);
            case "Crouch":
                return Upright(CrouchHeight + 0.006f * Wave(_time, 100f));
            case "PreJump": // too short to get all the way down
                return Upright(0.76f);
            case "Jump": case "JumpForward": case "Fall":
                // Long while he flies up or down fast, pulled together at the top.
                return InAir(Mathf.Clamp((float)me.velocity.x * me.flip * 4f, -9f, 9f), 0.95f + 0.12f * Mathf.Clamp01(Mathf.Abs((float)me.velocity.y) / 4f));
            case "Attack":
                if (me.attackNetwork.attackType == AttackTypeEnum.Overhead && !me.isAir && !me.isCrouch)
                    return OverheadAttack();
                return Attack(me.attackInput == InputEnum.Heavy ? Heavy : me.attackInput == InputEnum.Medium ? Medium : Light, me.isAir, me.isCrouch);
            case "Grab": // reaches for him (attackInput, isAir and isCrouch are still those of the last attack here)
                return Attack(Light, false, false);
            case "Throw":
                return Lean(ThrowLean.Evaluate(_frame), 1f);
            case "Grabbed": // lifted over the other one's head and turned on his back before the slam
                return Fall(FlatDegrees * Smooth(_frame / 20f), Vector2.one);
            case "Hurt":
                return Recoil(me);
            case "HurtAir":
                return InAir(-Mathf.Lerp(18f, 36f, Smooth(_time / 18f)), 0.97f);
            case "Knockback": // thrown back by a burst: this always ends on the floor
                return Fall(Mathf.Lerp(18f, FlatDegrees, Smooth(_time / 24f)), Vector2.one);
            case "Block":
                return Lean(-Mathf.Lerp(8f, 4f, Smooth(_time / 12f)), 0.97f);
            case "BlockLow":
                return Lean(-Mathf.Lerp(6f, 3f, Smooth(_time / 12f)), CrouchHeight + 0.02f);
            case "BlockAir":
                return InAir(-Mathf.Lerp(12f, 7f, Smooth(_time / 12f)), 0.95f);
            case "WallSplat": // flat against the wall
                return new FighterSkin.Pose { Angle = 6f, Stretch = new Vector2(0.75f, 1.04f) };
            case "Airborne": case "HardKnockdown": case "SoftKnockdown": case "WakeUp": case "Death": case "GiveUp":
                float target = KnockdownPose.Target(me, _fallen, out Vector2 stretch);
                _fallen = Mathf.MoveTowards(_fallen, target, frames * (me.state is "Death" or "GiveUp" ? CollapseSpeed : KnockdownPose.MaxDegreesPerFrame));
                return Fall(_fallen, stretch);
            case "PsychicBurst":
                return Upright(BurstHeight.Evaluate(_time));
            case HarpoonState.Name:
                return Harpoon(me.harpoon);
            case VinesState.Name: // up with both fists, then down on the floor with all his weight
                return Cast(me.cast, 3, up: 1.07f, back: -7f, down: 0.8f, forward: 15f);
            case TruckState.Name: // calls it from above and tears it down
                return Cast(me.cast, 4, up: 1.1f, back: -11f, down: 0.88f, forward: 13f);
            case RootedState.Name: // pulled down into the floor, he tugs at the vines
                return me.animation == "HurtAir" ? Lean(-10f, 0.95f) : Lean(4f * Wave(_time, 11f), 0.88f + 0.015f * Wave(_time, 7f));
            case HookedState.Name: // the hook drags him by his chest; then he hangs on it, dazed
                return me.hook != null && me.animationFrames <= me.hook.pullFrames && me.animation == "HurtAir"
                    ? Lean(Mathf.Lerp(-14f, 24f, Smooth(me.animationFrames / 5f)), 0.96f)
                    : Lean(5f + 5f * Wave(_time, 34f), 0.95f);
            case "Taunt":
                return Lean(3f * Wave(_time, 50f), 1f + 0.025f * Wave(_time, 25f));
            default:
                return Upright(1f);
        }
    }

    /// <summary>Back, through to the strike, which is there on the first frame that can hit, and home again during the recovery.</summary>
    private FighterSkin.Pose Attack(Swing swing, bool air, bool crouch)
    {
        (float wound, float struck) = Phase(swing);
        float lean = swing.strike * struck - swing.windUp * wound;
        if (air) return InAir(lean * 1.2f, 1f - 0.05f * wound);
        if (!crouch) return Lean(lean, 1f - 0.06f * wound + 0.02f * struck);
        // Crouching heavy: launches the opponent, so he comes up with it.
        if (swing.strike == Heavy.strike) return Lean(6f * wound - 8f * struck, Mathf.Lerp(CrouchHeight, 1.1f, struck) - 0.08f * wound);
        return Lean(lean * 0.7f, CrouchHeight - 0.03f * wound - 0.02f * struck);
    }

    /// <summary>How much of the wind-up and of the strike is in the pose now (0 to 1 each).</summary>
    private (float wound, float struck) Phase(Swing swing)
    {
        float swingAt = Mathf.Max(0f, _timing.startup - swing.frames), over = _timing.startup + _timing.active;
        if (_frame < swingAt) return (Smooth(_frame / swingAt), 0f);
        if (_frame < _timing.startup)
        {
            float struck = Smooth((_frame - swingAt) / (_timing.startup - swingAt));
            return (1f - struck, struck);
        }
        return (0f, 1f - Smooth((_frame - over) / Mathf.Max(1, _timing.recovery)));
    }

    /// <summary>Stretches up and back over the cast, comes down with the release, and straightens up again.</summary>
    private FighterSkin.Pose Cast(CastState.Cast cast, int strike, float up, float back, float down, float forward)
    {
        if (cast == null) return Upright(1f);
        if (cast.released)
        {
            float left = 1f - Smooth(cast.frame / Mathf.Max(1f, cast.recovery));
            return Lean(forward * left, Mathf.Lerp(1f, down, left));
        }
        float windUp = Mathf.Max(1f, cast.windUp - strike), rise = Smooth(cast.frame / windUp);
        if (cast.frame <= windUp) return Lean(back * rise, Mathf.Lerp(1f, up, rise));
        float fall = Smooth((cast.frame - windUp) / strike);
        return Lean(Mathf.Lerp(back, forward, fall), Mathf.Lerp(up, down, fall));
    }

    /// <summary>Far back with it, all his weight into the throw, and back again with the chain when it has caught someone.</summary>
    private FighterSkin.Pose Harpoon(HarpoonThrow harpoon)
    {
        const float back = -16f, forward = 21f, pull = -19f;
        const int throwFrames = 4;
        if (harpoon == null) return Upright(1f);
        float frame = harpoon.frame, windUp = Mathf.Max(1f, harpoon.move.windUp - throwFrames);
        switch (harpoon.phase)
        {
            case HarpoonPhase.WindUp:
                return frame <= windUp ? Lean(back * Smooth(frame / windUp), 1f - 0.06f * Smooth(frame / windUp))
                    : Lean(Mathf.Lerp(back, forward, Smooth((frame - windUp) / throwFrames)), 0.96f);
            case HarpoonPhase.Pulling:
                float time = frame / Mathf.Max(1f, harpoon.pullFrames + harpoon.move.recovery);
                return Lean(time < 0.4f ? Mathf.Lerp(forward, pull, Smooth(time / 0.4f)) : pull * (1f - Smooth((time - 0.4f) / 0.6f)), 0.96f);
            case HarpoonPhase.Returning:
                return Lean(forward * (1f - Smooth(frame / harpoon.move.missRecovery)), 0.97f);
            default:
                return Lean(forward, 0.96f);
        }
    }

    /// <summary>The standing overhead: up and back on his toes for a long wind-up, then a chop forward and down.</summary>
    private FighterSkin.Pose OverheadAttack()
    {
        (float wound, float struck) = Phase(Overhead);
        return Lean(Overhead.strike * struck - Overhead.windUp * wound, 1f + OverheadRise * wound - OverheadSquash * struck);
    }

    /// <summary>The hit throws him back, further the harder it was; he is upright again when he can act (not after a knockout).</summary>
    private FighterSkin.Pose Recoil(PlayerNetwork me)
    {
        float stun = Mathf.Max(1, me.attackHurtNetwork.hitStun);
        float left = me.health <= 0 ? 1f : 1f - Smooth(_time / stun);
        return Lean(-Mathf.Lerp(9f, 18f, Mathf.InverseLerp(16f, 32f, stun)) * left, 1f - 0.05f * left);
    }

    /// <summary>Down for a moment when he comes back to the ground, on top of whatever he does there.</summary>
    private void Land(PlayerNetwork me, float frames)
    {
        float height = (float)(me.position.y - DemonicsPhysics.GROUND_POINT);
        _landing = Mathf.Min(LandingFrames, _landing + frames);
        if (height > 0f) _highest = Mathf.Max(_highest, height);
        else if (_highest > 0f)
        {
            _landing = 0f;
            _landingSize = LandingSquash * Mathf.Clamp01(_highest / FullLandingHeight);
            _highest = 0f;
        }
    }

    private static float Wave(float time, float period) => Mathf.Sin(Turns(time, period));
    private static float Turns(float time, float period) => 2f * Mathf.PI * time / period;
    private static float Smooth(float share) => Mathf.SmoothStep(0f, 1f, share);

    /// <summary>Wider when he ducks, slimmer when he stretches.</summary>
    private static Vector2 Tall(float height) => new Vector2(1f + (1f - height) * 0.6f, height);

    private FighterSkin.Pose Upright(float height) => Lean(0f, height);
    /// <summary>On his feet, leaning forward (degrees).</summary>
    private FighterSkin.Pose Lean(float forward, float height) =>
        _skin.Lean(Tall(height - _landingSize * Mathf.Sin(Mathf.PI * _landing / LandingFrames)), forward);
    /// <summary>In the air he turns around his middle instead of his feet.</summary>
    private static FighterSkin.Pose InAir(float forward, float height) => new FighterSkin.Pose { Angle = -forward, Stretch = Tall(height) };
    private static FighterSkin.Pose Fall(float degrees, Vector2 stretch) => new FighterSkin.Pose { Angle = degrees, Stretch = KnockdownPose.Flattened(stretch, degrees) };
}
