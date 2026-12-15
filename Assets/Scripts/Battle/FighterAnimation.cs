using UnityEngine;

/// <summary>
/// Shows the frame of the CyberNet character (FighterSheet) that goes with what his Darklings fighter is doing now.
/// Attacks are timed by the attack's own frames: the strike is drawn exactly while its hitbox is out. Everything else
/// plays at its own speed, in fight frames, so it stops in the impact freeze and keeps pace when the fight runs slower.
/// FighterPose still leans, squashes and turns the drawing on top of this (also when he falls over), and his size and
/// hurtbox come from the first idle frame, so changing frames never moves his feet.
/// </summary>
[DefaultExecutionOrder(110)] // before FighterPose draws him
public class FighterAnimation : MonoBehaviour
{
    private const float FightFramesPerSecond = 60f;
    /// <summary>Vertical speed (Darklings units) at which the first / last jump frame is shown.</summary>
    private const float JumpSpeed = 4f;

    private FighterSkin _skin;
    private FighterSheet _sheet;
    private int _entered = -1;
    /// <summary>Fight frames since he went into his state, not counting the impact freeze.</summary>
    private float _time;
    private string _timingFor;
    private UppercutPower.Timing _timing;
    private bool _hasTiming;
    private float _castTime, _castLeft;

    public FighterSheet Sheet => _sheet;
    /// <summary>The move shown now and its frame (for tests and debugging).</summary>
    public string ClipName { get; private set; } = "";
    public int FrameIndex { get; private set; }

    public void Init(FighterSkin skin, FighterSheet sheet)
    {
        _skin = skin;
        _sheet = sheet;
        Show(_sheet.idle, "idle", 0);
    }

    /// <summary>He throws a fireball: the cast is shown over whatever he does in neutral until it is over or something else happens.</summary>
    public void Cast()
    {
        if (_sheet == null || _sheet.cast.IsEmpty) return;
        _castTime = 0f;
        _castLeft = _sheet.cast.frames.Length / _sheet.cast.framesPerSecond * FightFramesPerSecond;
    }

    private void LateUpdate()
    {
        if (_skin == null || _sheet == null) return;
        PlayerNetwork me = _skin.SimPlayer;
        if (me == null) return;
        float frames = FightClock.Main.Frames;

        if (me.statesEntered != _entered)
        {
            _entered = me.statesEntered;
            _time = 0f;
        }
        else if (!me.hitstop) _time += frames;
        if (me.animation != _timingFor)
        {
            _timingFor = me.animation;
            _hasTiming = UppercutPower.Timing.TryRead(me.playerStats._animation, me.animation, out _timing);
        }

        if (_castLeft > 0f && !IsNeutral(me.state)) _castLeft = 0f; // hit, jumped or attacked out of it
        if (_castLeft > 0f && !me.hitstop)
        {
            _castTime += frames;
            _castLeft -= frames;
        }
        if (_castLeft > 0f)
        {
            Show(_sheet.cast, "cast", Played(_sheet.cast, _castTime));
            return;
        }

        switch (me.state)
        {
            case "Idle": case "Crouch": case "PreJump": case "Taunt":
                Show(_sheet.idle, "idle", Played(_sheet.idle, _time));
                break;
            case "Walk":
                Show(_sheet.walk, "walk", Played(_sheet.walk, _time, me.animation != "WalkForward"));
                break;
            case "Run": case "Dash":
                Show(_sheet.run, "run", Played(_sheet.run, _time));
                break;
            case "Jump": case "JumpForward": case "Fall": case "DashAir":
                Show(_sheet.jump, "jump", InTheAir(_sheet.jump, (float)me.velocity.y));
                break;
            case "Attack":
                (FighterSheet.Clip attack, string name) = AttackFor(me);
                Show(attack, name, Struck(attack, me.animationFrames));
                break;
            case "Grab": case "Throw":
                Show(_sheet.grab, "grab", Struck(_sheet.grab, me.animationFrames));
                break;
            case "PsychicBurst":
                Show(_sheet.burst, "burst", Played(_sheet.burst, _time));
                break;
            case "Hurt": case "HurtAir":
                Show(_sheet.hurt, "hurt", Played(_sheet.hurt, _time));
                break;
            case "Block": case "BlockLow": case "BlockAir": // braced, without the flash of a hit
                Show(_sheet.hurt, "block", _sheet.hurt.frames.Length - 1);
                break;
            default: // knocked down, thrown, getting up, KO
                Show(_sheet.down, "down", Played(_sheet.down, _time));
                break;
        }
    }

    private static bool IsNeutral(string state) => state is "Idle" or "Walk" or "Crouch" or "Run" or "Taunt";

    private (FighterSheet.Clip, string) AttackFor(PlayerNetwork me)
    {
        if (me.isAir) return (_sheet.air, "air");
        if (me.attackNetwork.attackType == AttackTypeEnum.Overhead && !me.isCrouch) return (_sheet.overhead, "overhead");
        if (me.attackInput == InputEnum.Heavy) return (_sheet.heavy, "heavy");
        if (me.attackInput == InputEnum.Medium) return (_sheet.medium, "medium");
        return (_sheet.light, "light");
    }

    /// <summary>A clip at its own speed.</summary>
    private static int Played(FighterSheet.Clip clip, float time, bool backwards = false)
    {
        int count = clip.frames.Length;
        if (count == 0) return 0;
        int index = Mathf.FloorToInt(time / FightFramesPerSecond * clip.framesPerSecond);
        index = clip.loop ? index % count : Mathf.Min(index, count - 1);
        return backwards ? count - 1 - index : index;
    }

    /// <summary>The wind-up over the attack's startup, the strike while it can hit, the rest over its recovery.</summary>
    private int Struck(FighterSheet.Clip clip, float frame)
    {
        int count = clip.frames.Length;
        if (count == 0) return 0;
        if (clip.hitFrame < 0 || !_hasTiming) // once through at its own speed
            return Mathf.Min(count - 1, Mathf.FloorToInt(frame / FightFramesPerSecond * clip.framesPerSecond));
        int hit = Mathf.Clamp(clip.hitFrame, 0, count - 1);
        int startup = Mathf.Max(1, _timing.startup);
        if (frame < startup) return Mathf.Min(hit, Mathf.FloorToInt(frame / startup * hit));
        if (frame < startup + _timing.active) return hit;
        int after = count - 1 - hit;
        if (after == 0) return hit;
        float recovered = (frame - startup - _timing.active) / Mathf.Max(1, _timing.recovery);
        return Mathf.Min(count - 1, hit + 1 + Mathf.FloorToInt(recovered * after));
    }

    /// <summary>Going up fast: the first frame; coming down fast: the last.</summary>
    private static int InTheAir(FighterSheet.Clip clip, float upSpeed)
    {
        int count = clip.frames.Length;
        if (count == 0) return 0;
        float fallen = Mathf.InverseLerp(JumpSpeed, -JumpSpeed, upSpeed);
        return Mathf.Min(count - 1, Mathf.FloorToInt(fallen * count));
    }

    private void Show(FighterSheet.Clip clip, string name, int index)
    {
        if (clip == null || clip.IsEmpty) { clip = _sheet.idle; name = "idle"; index = 0; }
        if (clip.IsEmpty) return;
        index = Mathf.Clamp(index, 0, clip.frames.Length - 1);
        ClipName = name;
        FrameIndex = index;
        _skin.SetFrame(clip.frames[index]);
    }
}
