using UnityEngine;

/// <summary>
/// The CyberNet characters are single drawings without knockdown art, so this draws a short knockdown
/// (AttackSO.knockdownFrames) for them: he tips over backwards during the pop, lies flat on his back and gets up.
/// (FighterPose does the same for the other knockdowns, with the angles from here.)
/// After a big launch (AttackSO.bigLaunch) he also turns over once in the air and leaves a trail on the way up.
/// Only looks: it follows the Darklings simulation (so it also freezes in hitstop). It always turns on from the
/// angle he is at, so nothing that interrupts the fall (another hit, a new round) makes the drawing jump.
/// </summary>
[DefaultExecutionOrder(110)] // after FighterSkin has followed the fighter this frame
public class KnockdownPose : MonoBehaviour
{
    private const float FlatDegrees = 90f;
    /// <summary>How far the hit itself already rocks him back.</summary>
    private const float ImpactDegrees = 14f;
    /// <summary>Per fight frame.</summary>
    public const float MaxDegreesPerFrame = 15f;
    /// <summary>Lying down he is drawn this much flatter than his standing width.</summary>
    private const float Flatten = 0.4f;
    private const float LandingSquash = 0.2f;
    private const int LandingSquashFrames = 6;
    /// <summary>How far he crouches halfway through getting up.</summary>
    private const float GetUpCrouch = 0.18f;
    private const float FullTurn = 360f;
    /// <summary>The harder landing after a big launch.</summary>
    private const float BigLandingSquash = 0.38f;
    private const int BigLandingSquashFrames = 10, TrailEveryFrames = 2;
    private static readonly Color TrailColor = new Color(1f, 0.75f, 0.2f, 0.4f);

    private FighterSkin _skin;
    private int _trailFrame = -1;

    /// <summary>How far he is tipped over backwards: 0 = standing, 90 = flat on his back.</summary>
    public float Degrees { get; private set; }
    /// <summary>How far he has turned over on top of that in a big launch: a full turn by the time he lands, then 0 again.</summary>
    public float Spin { get; private set; }

    public void Init(FighterSkin skin) => _skin = skin;

    private void LateUpdate()
    {
        PlayerNetwork me = _skin.SimPlayer;
        if (me == null) return;
        Vector2 stretch = Vector2.one;
        float target = me.attackHurtNetwork.IsShortKnockdown ? Target(me, Degrees, out stretch) : 0f;
        Degrees = Mathf.MoveTowards(Degrees, target, MaxDegreesPerFrame * FightClock.Main.Frames);
        Turn(me);
        if (Degrees <= 0f && Spin <= 0f) return;
        _skin.SetFallPose(Degrees + Spin, Flattened(stretch, Degrees));
        Trail(me);
    }

    /// <summary>Lying down he is drawn flatter.</summary>
    public static Vector2 Flattened(Vector2 stretch, float degrees) => new Vector2(stretch.x * (1f - Flatten * degrees / FlatDegrees), stretch.y);

    private void Turn(PlayerNetwork me)
    {
        float most = MaxDegreesPerFrame * FightClock.Main.Frames;
        bool falling = me.state == "Airborne" && me.attackHurtNetwork.IsShortKnockdown;
        if (falling && me.attackHurtNetwork.IsBigLaunch)
            Spin = Mathf.Max(Spin, Mathf.MoveTowards(Spin, FullTurn * Fall(me), most));
        else if (Spin > 0f)
            // Interrupted: finish the turn, or go back if it has only just begun.
            Spin = Mathf.MoveTowards(Spin, falling || Spin > FullTurn / 2f ? FullTurn : 0f, most);
        if (Spin >= FullTurn && !(falling && me.attackHurtNetwork.IsBigLaunch)) Spin = 0f;
    }

    private void Trail(PlayerNetwork me)
    {
        bool rising = me.state == "Airborne" && me.attackHurtNetwork.IsBigLaunch && !me.hitstop && me.knockback > 1 && Fall(me) < 0.5f;
        if (!rising || me.knockback == _trailFrame) return;
        _trailFrame = me.knockback;
        if (me.knockback % TrailEveryFrames == 0) Afterimage.Spawn(_skin.Renderer, TrailColor);
    }

    /// <summary>How much of the flight is over (0 = just hit, 1 = landed).</summary>
    private static float Fall(PlayerNetwork me) => Mathf.Clamp01(me.knockback / (float)Mathf.Max(1, me.attackHurtNetwork.knockbackDuration));

    /// <summary>How far he should be tipped over now, if he is at this angle, and how much he is squashed by the landing.</summary>
    public static float Target(PlayerNetwork me, float degrees, out Vector2 stretch)
    {
        stretch = Vector2.one;
        switch (me.state)
        {
            case "Airborne":
                // Never back up again, if he is hit again on the way down.
                return Mathf.Max(degrees, Mathf.Lerp(ImpactDegrees, FlatDegrees, Mathf.SmoothStep(0f, 1f, Fall(me))));
            case "HardKnockdown":
            case "SoftKnockdown":
                bool big = me.attackHurtNetwork.IsBigLaunch;
                float landed = Mathf.Clamp01(me.animationFrames / (float)(big ? BigLandingSquashFrames : LandingSquashFrames));
                stretch.x = 1f - (big ? BigLandingSquash : LandingSquash) * Mathf.Sin(landed * Mathf.PI);
                return FlatDegrees;
            case "Death":
            case "GiveUp":
                return FlatDegrees;
            case "WakeUp":
                float up = Mathf.Clamp01(me.animationFrames / (float)Mathf.Max(1, WakeUpState.GetUpFrames(me)));
                stretch.y = 1f - GetUpCrouch * Mathf.Sin(up * Mathf.PI);
                return FlatDegrees * (1f - Mathf.SmoothStep(0f, 1f, up));
            default:
                return 0f;
        }
    }
}
