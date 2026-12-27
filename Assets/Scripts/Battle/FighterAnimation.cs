using UnityEngine;

/// <summary>
/// Shows the frame of the CyberNet character (FighterSheet) that goes with what his Darklings fighter is doing now.
/// Every attack shows its own clip, found by the name of the move (FighterSheet.ClipOf); a move without one falls back
/// to the clip for its button. Attacks are timed by the attack's own frames in the moveset: the wind-up over its startup,
/// the strike exactly while its hitbox is out, the rest over its recovery. A move without a hitbox but with a known
/// length (the throw, the burst) is spread over that length. Everything else plays at its own speed, in fight frames, so
/// it stops in the impact freeze and keeps pace when the fight runs slower. Nothing here waits for a clip to end: the
/// clip always follows the fighter's state, so a hit, a knockout or the next attack takes over at once.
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
    /// <summary>Fight frames his current animation lasts in the moveset (0 = it has none).</summary>
    private int _length;
    private FighterSheet.Clip _cast;
    private string _castName = "";
    private float _castTime, _castLeft;

    public FighterSheet Sheet => _sheet;
    /// <summary>The move shown now (its name, or that of the clip standing in for it) and its frame (for tests and debugging).</summary>
    public string ClipName { get; private set; } = "";
    public int FrameIndex { get; private set; }
    /// <summary>The clip shown now.</summary>
    public FighterSheet.Clip ShownClip { get; private set; }

    public void Init(FighterSkin skin, FighterSheet sheet)
    {
        _skin = skin;
        _sheet = sheet;
        Show(_sheet.idle, "idle", 0);
    }

    /// <summary>
    /// He throws a fireball with this button: its cast (plain, super or boosted) is shown over whatever he does in neutral
    /// until it is over or something else happens. The fireball is out at once, so the cast starts with the throw itself.
    /// </summary>
    public void Cast(AttackButton button = AttackButton.Heavy)
    {
        if (_sheet == null) return;
        string move = PowerItem.IsSuperButton(button) ? FighterSheet.SuperFireball
            : PowerItem.IsBoostButton(button) ? FighterSheet.BoostedFireball : FighterSheet.Fireball;
        (_cast, _castName) = Own(move, _sheet.cast, "cast");
        if (_cast == null || _cast.IsEmpty) return;
        _castTime = 0f;
        _castLeft = Length(_cast) / _cast.framesPerSecond * FightFramesPerSecond;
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
            AnimationSO moveset = me.playerStats._animation;
            _hasTiming = UppercutPower.Timing.TryRead(moveset, me.animation, out _timing);
            _length = LengthOf(moveset, me.animation);
        }

        if (_castLeft > 0f && !IsNeutral(me.state)) _castLeft = 0f; // hit, jumped or attacked out of it
        if (_castLeft > 0f && !me.hitstop)
        {
            _castTime += frames;
            _castLeft -= frames;
        }
        if (_castLeft > 0f)
        {
            Show(_cast, _castName, Played(_cast, _castTime));
            return;
        }

        FighterSheet.Clip clip;
        string name;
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
                (clip, name) = AttackFor(me);
                Show(clip, name, Struck(clip, me.animationFrames, _length));
                break;
            case "Grab": case "Throw": // the grab has a hitbox; the throw is spread over its frames
                (clip, name) = Own(me.animation, _sheet.grab, "grab");
                Show(clip, name, Struck(clip, me.animationFrames, _length));
                break;
            case "PsychicBurst":
                (clip, name) = Own(FighterSheet.PsychicBurst, _sheet.burst, "burst");
                Show(clip, name, name == "burst" ? Played(clip, _time)
                    : Spread(clip, 0, clip.frames.Length, me.animationFrames, PsychicBurstState.DurationFrames));
                break;
            case HarpoonState.Name:
                (clip, name) = Own(FighterSheet.Harpoon, _sheet.cast, "cast");
                Show(clip, name, Thrown(clip, me.harpoon));
                break;
            case VinesState.Name: case TruckState.Name:
                (clip, name) = Own(me.state == VinesState.Name ? FighterSheet.Vines : FighterSheet.Truck, _sheet.cast, "cast");
                Show(clip, name, Casting(clip, me.cast));
                break;
            case "Hurt": case "HurtAir": case HookedState.Name: case RootedState.Name:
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

    /// <summary>The move's own clip, or else the one that stands in for it.</summary>
    private (FighterSheet.Clip, string) Own(string move, FighterSheet.Clip standIn, string standInName)
    {
        FighterSheet.Clip own = _sheet.ClipOf(move);
        return own != null ? (own, move) : (standIn, standInName);
    }

    private (FighterSheet.Clip, string) AttackFor(PlayerNetwork me)
    {
        FighterSheet.Clip own = _sheet.ClipOf(me.animation);
        if (own != null) return (own, me.animation);
        if (me.isAir) return (_sheet.air, "air");
        if (me.attackNetwork.attackType == AttackTypeEnum.Overhead && !me.isCrouch) return (_sheet.overhead, "overhead");
        if (me.attackInput == InputEnum.Heavy) return (_sheet.heavy, "heavy");
        if (me.attackInput == InputEnum.Medium) return (_sheet.medium, "medium");
        return (_sheet.light, "light");
    }

    /// <summary>Fight frames the moveset's animation of this name lasts; 0 if the moveset has none.</summary>
    private static int LengthOf(AnimationSO moveset, string name)
    {
        if (moveset == null || string.IsNullOrEmpty(name)) return 0;
        return moveset.GetGroup(moveset.GetGroupId(name)).celName == name ? DemonicsAnimator.GetMaxAnimationFrames(moveset, name) : 0;
    }

    /// <summary>All of a clip's frames' time (in frames, before Frames Per Second).</summary>
    private static int Length(FighterSheet.Clip clip)
    {
        int length = 0;
        for (int i = 0; i < clip.frames.Length; i++) length += clip.Hold(i);
        return length;
    }

    /// <summary>A clip at its own speed, each frame staying for its hold.</summary>
    private static int Played(FighterSheet.Clip clip, float time, bool backwards = false)
    {
        int count = clip.frames.Length;
        if (count == 0) return 0;
        float gone = time / FightFramesPerSecond * clip.framesPerSecond;
        int length = Length(clip);
        if (clip.loop) gone %= length;
        else if (gone >= length) return backwards ? 0 : count - 1;
        int index = count - 1;
        for (int i = 0; i < count; i++)
        {
            gone -= clip.Hold(i);
            if (gone < 0f)
            {
                index = i;
                break;
            }
        }
        return backwards ? count - 1 - index : index;
    }

    /// <summary>
    /// An attack by its own timing: the wind-up over the startup, the strike while it can hit, the rest over the recovery.
    /// Without a hitbox: spread over the move's length if it has one, else once through at its own speed.
    /// </summary>
    private int Struck(FighterSheet.Clip clip, float frame, int length)
    {
        int count = clip.frames.Length;
        if (count == 0) return 0;
        if (clip.hitFrame < 0 || !_hasTiming)
            return length > 0 ? Spread(clip, 0, count, frame, length) : Played(clip, frame);
        int hit = Mathf.Clamp(clip.hitFrame, 0, count - 1);
        int startup = Mathf.Max(1, _timing.startup);
        if (frame < startup) return hit == 0 ? 0 : Spread(clip, 0, hit, frame, startup);
        if (frame < startup + _timing.active) return hit;
        if (hit == count - 1) return hit;
        return Spread(clip, hit + 1, count, frame - startup - _timing.active, Mathf.Max(1, _timing.recovery));
    }

    /// <summary>
    /// The harpoon has its own timing (HarpoonMove): the frames before the strike over the wind-up, the strike while it flies
    /// and in the impact freeze, the rest over the pull, or until the chain is back.
    /// </summary>
    private static int Thrown(FighterSheet.Clip clip, HarpoonThrow harpoon)
    {
        int count = clip.frames.Length, hit = Mathf.Clamp(clip.hitFrame, 0, Mathf.Max(0, count - 1));
        if (count == 0 || harpoon == null) return 0;
        if (harpoon.phase == HarpoonPhase.WindUp) return hit == 0 ? 0 : Spread(clip, 0, hit, harpoon.frame, harpoon.move.windUp);
        if (harpoon.phase == HarpoonPhase.Flying || harpoon.frame == 0 || hit == count - 1) return hit;
        int length = harpoon.phase == HarpoonPhase.Pulling ? harpoon.pullFrames + harpoon.move.recovery : harpoon.move.missRecovery;
        return Spread(clip, hit + 1, count, harpoon.frame, length);
    }

    /// <summary>Vines and truck: the frames before the strike over the cast, the strike and the rest over his recovery.</summary>
    private static int Casting(FighterSheet.Clip clip, CastState.Cast cast)
    {
        int count = clip.frames.Length, hit = Mathf.Clamp(clip.hitFrame, 0, Mathf.Max(0, count - 1));
        if (count == 0 || cast == null) return 0;
        if (cast.released) return Spread(clip, hit, count, cast.frame, cast.recovery);
        return hit == 0 ? 0 : Spread(clip, 0, hit, cast.frame, cast.windUp);
    }

    /// <summary>
    /// Which of the frames from 'from' up to (not including) 'to' is up 'time' fight frames into a stretch of 'length' of
    /// them, each frame taking its share of the stretch by its hold. After the stretch the last one stays.
    /// </summary>
    private static int Spread(FighterSheet.Clip clip, int from, int to, float time, float length)
    {
        float total = 0f;
        for (int i = from; i < to; i++) total += clip.Hold(i);
        float at = Mathf.Max(0f, time) / Mathf.Max(1f, length) * total;
        for (int i = from; i < to; i++)
        {
            at -= clip.Hold(i);
            if (at < 0f) return i;
        }
        return to - 1;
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
        ShownClip = clip;
        _skin.SetFrame(clip.frames[index]);
    }
}
