using UnityEngine;

/// <summary>
/// The CyberNet characters are single drawings without knockdown art, so this draws a short knockdown
/// (AttackSO.knockdownFrames) for them: he tips over backwards during the pop, lies flat on his back and gets up.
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
    private const float MaxDegreesPerFrame = 15f;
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

    private Player _player;
    private FighterSkin _skin;
    private bool _facingRight;
    private int _trailFrame = -1;

    /// <summary>How far he is tipped over backwards: 0 = standing, 90 = flat on his back.</summary>
    public float Degrees { get; private set; }
    /// <summary>How far he has turned over on top of that in a big launch: a full turn by the time he lands, then 0 again.</summary>
    public float Spin { get; private set; }

    public void Init(Player player, FighterSkin skin)
    {
        _player = player;
        _skin = skin;
    }

    private void LateUpdate()
    {
        PlayerNetwork me = SimPlayer();
        if (me == null) return;
        bool wasStanding = Degrees <= 0f && Spin <= 0f;
        float target = Target(me, out Vector2 stretch);
        if (wasStanding && target <= 0f) return;
        // Keep facing the same way until he stands again, even if the opponent walks or jumps past him.
        if (wasStanding) _facingRight = _player.transform.localScale.x >= 0f;
        Degrees = Mathf.MoveTowards(Degrees, target, MaxDegreesPerFrame);
        Turn(me);
        if (Degrees <= 0f && Spin <= 0f)
        {
            _skin.ClearPose();
            return;
        }
        stretch.x *= 1f - Flatten * Degrees / FlatDegrees;
        _skin.SetFallPose(Degrees + Spin, stretch, _facingRight);
        Trail(me);
    }

    private void Turn(PlayerNetwork me)
    {
        bool falling = me.state == "Airborne" && me.attackHurtNetwork.IsShortKnockdown;
        if (falling && me.attackHurtNetwork.IsBigLaunch)
            Spin = Mathf.Max(Spin, Mathf.MoveTowards(Spin, FullTurn * Fall(me), MaxDegreesPerFrame));
        else if (Spin > 0f)
            // Interrupted: finish the turn, or go back if it has only just begun.
            Spin = Mathf.MoveTowards(Spin, falling || Spin > FullTurn / 2f ? FullTurn : 0f, MaxDegreesPerFrame);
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

    private float Target(PlayerNetwork me, out Vector2 stretch)
    {
        stretch = Vector2.one;
        if (!me.attackHurtNetwork.IsShortKnockdown) return 0f;
        switch (me.state)
        {
            case "Airborne":
                // Never back up again, if he is hit again on the way down.
                return Mathf.Max(Degrees, Mathf.Lerp(ImpactDegrees, FlatDegrees, Mathf.SmoothStep(0f, 1f, Fall(me))));
            case "HardKnockdown":
                bool big = me.attackHurtNetwork.IsBigLaunch;
                float landed = Mathf.Clamp01(me.animationFrames / (float)(big ? BigLandingSquashFrames : LandingSquashFrames));
                stretch.x = 1f - (big ? BigLandingSquash : LandingSquash) * Mathf.Sin(landed * Mathf.PI);
                return FlatDegrees;
            case "Death":
                return FlatDegrees;
            case "WakeUp":
                float up = Mathf.Clamp01(me.animationFrames / (float)Mathf.Max(1, WakeUpState.GetUpFrames(me)));
                stretch.y = 1f - GetUpCrouch * Mathf.Sin(up * Mathf.PI);
                return FlatDegrees * (1f - Mathf.SmoothStep(0f, 1f, up));
            default:
                return 0f;
        }
    }

    private PlayerNetwork SimPlayer()
    {
        PlayerNetwork[] sim = GameSimulation._players;
        if (_player == null || sim == null) return null;
        int index = _player.IsPlayerOne ? 0 : 1;
        return index < sim.Length ? sim[index] : null;
    }
}
