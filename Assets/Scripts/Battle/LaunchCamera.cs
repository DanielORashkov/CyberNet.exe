using Cinemachine;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps both fighters in the picture, below the health bars and the round clock, while one of them flies through a big launch
/// (AttackSO.bigLaunch). The Darklings camera follows the middle of the two, so on its own it leaves the one on the
/// ground behind from a height of about 60. This shifts it and pulls it back just as far as needed, and never
/// so far that the top of the background shows. Every other move keeps the camera exactly as it was, except for the
/// small zoom at a throw, a knockout and a wall bounce (CameraShake.Zoom).
/// </summary>
public class LaunchCamera : CinemachineExtension
{
    /// <summary>Free space below the lower fighter's feet and below the HUD (share of the screen).</summary>
    private const float BottomMargin = 0.03f, HudMargin = 0.005f;
    /// <summary>Half a fighter (battle units): a zoom never cuts one off at the side.</summary>
    private const float SideMargin = 20f;
    private const float BlendInSeconds = 0.12f, BlendOutSeconds = 0.3f;
    /// <summary>It looks this many frames ahead on the way up, so he does not outrun the picture.</summary>
    private const int FramesAhead = 2;

    private float _fighterTop = 36f, _backgroundTop = float.MaxValue;
    private Image[] _hud = System.Array.Empty<Image>();
    private PlayerNetwork _launched;
    private Vector3 _offset;
    private float _weight;
    private readonly Vector3[] _corners = new Vector3[4];

    /// <summary>Where the HUD at the top ends, as a share of the screen height. Set it to frame for another screen shape (tests).</summary>
    public float? HudBottomOverride { get; set; }
    /// <summary>It is moving the camera right now.</summary>
    public bool IsFraming => _launched != null;

    /// <param name="fighterTop">Height of a fighter with the label above his head.</param>
    /// <param name="backgroundTop">Where the background art ends (battle units).</param>
    /// <param name="hud">What is at the top of the screen: the fighters stay below all of it.</param>
    public void Init(float fighterTop, float backgroundTop, params Image[] hud)
    {
        _fighterTop = fighterTop;
        _backgroundTop = backgroundTop;
        _hud = hud;
    }

    /// <summary>Where the lowest of the HUD at the top of the screen ends, as a share of the screen height.</summary>
    public float HudBottom()
    {
        if (HudBottomOverride.HasValue) return HudBottomOverride.Value;
        float bottom = 1f;
        foreach (Image piece in _hud)
            if (piece != null && piece.canvas != null) bottom = Mathf.Min(bottom, Bottom(piece));
        return Mathf.Max(bottom, 0.6f);
    }

    private float Bottom(Image piece)
    {
        piece.rectTransform.GetWorldCorners(_corners);
        Vector3 bottom = _corners[0], top = _corners[1];
        // The round clock's picture is much bigger than the clock: leave out the transparent part.
        if (piece.sprite != null && piece.type == Image.Type.Simple)
            bottom = Vector3.Lerp(bottom, top, UnityEngine.Sprites.DataUtility.GetPadding(piece.sprite).y / piece.sprite.rect.height);
        Canvas canvas = piece.canvas.rootCanvas;
        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay || canvas.worldCamera == null) return bottom.y / Mathf.Max(1, Screen.height); // pixels
        return canvas.worldCamera.WorldToViewportPoint(bottom).y;
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Body) return; // after the follow and the confiner, before the shake
        PlayerNetwork[] fighters = GameSimulation._players;
        if (fighters == null || fighters.Length < 2 || fighters[0] == null || fighters[1] == null) return;

        float zoom = CameraShake.Instance != null ? CameraShake.Instance.ZoomNow : 0f;
        if (zoom != 0f) state.PositionCorrection += new Vector3(0f, 0f, Mathf.Min(zoom, Room(fighters, state)));

        foreach (PlayerNetwork fighter in fighters)
            if (fighter.state == "Airborne" && fighter.attackHurtNetwork.IsBigLaunch) _launched = fighter;
        // Until he is down again, also if something else hits him on the way.
        if (_launched != null && (System.Array.IndexOf(fighters, _launched) < 0 || (_launched.state != "Airborne" && _launched.state != "HurtAir")))
            _launched = null;

        if (deltaTime < 0f) _weight = _launched != null ? 1f : 0f;
        else _weight = Mathf.MoveTowards(_weight, _launched != null ? 1f : 0f, deltaTime / (_launched != null ? BlendInSeconds : BlendOutSeconds));
        if (_weight <= 0f) return;
        if (_launched != null) _offset = Frame(fighters, state);
        state.PositionCorrection += _offset * Mathf.SmoothStep(0f, 1f, _weight);
    }

    /// <summary>How much closer the camera can go with both fighters still in the picture from side to side.</summary>
    private static float Room(PlayerNetwork[] fighters, CameraState state)
    {
        Vector3 camera = state.CorrectedPosition; // the fighters are at z = 0
        float wide = Mathf.Max(Mathf.Abs(fighters[0].DrawnPosition.x - camera.x), Mathf.Abs(fighters[1].DrawnPosition.x - camera.x)) + SideMargin;
        return Mathf.Max(0f, -camera.z - wide / (Mathf.Tan(state.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(0.1f, state.Lens.Aspect)));
    }

    /// <summary>The highest he gets in the next few frames (the arc in HurtAirborneState.Knockback).</summary>
    private static float Highest(PlayerNetwork fighter)
    {
        float highest = fighter.DrawnPosition.y;
        if (fighter.state != "Airborne" || !fighter.attackHurtNetwork.IsBigLaunch) return highest;
        float frames = Mathf.Max(1, fighter.attackHurtNetwork.knockbackDuration);
        for (int i = 0; i <= FramesAhead; i++)
        {
            // On a fast screen he is drawn part of the way to the latest fight frame.
            float t = Mathf.Clamp01((fighter.knockback - 1f + GameSimulation.DrawAlpha + i) / frames);
            float arc = 4f * fighter.attackHurtNetwork.knockbackArc * t * (1f - t);
            highest = Mathf.Max(highest, Mathf.Lerp((float)fighter.pushbackStart.y, (float)fighter.pushbackEnd.y, t) + arc);
        }
        return highest;
    }

    private Vector3 Frame(PlayerNetwork[] fighters, CameraState state)
    {
        Vector3 camera = state.CorrectedPosition; // the fighters are at z = 0
        float slope = Mathf.Tan(state.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector3 forward = state.CorrectedOrientation * Vector3.forward;
        float tilt = forward.y / Mathf.Max(0.01f, forward.z); // it may look a little up or down
        float half = -camera.z * slope;
        float low = Mathf.Min(fighters[0].DrawnPosition.y, fighters[1].DrawnPosition.y);
        float high = Mathf.Max(Highest(fighters[0]), Highest(fighters[1])) + _fighterTop;
        float top = HudBottom() - HudMargin;

        // Far enough away for both, but not past the end of the background.
        float wanted = Mathf.Max(half, (high - low) / (top - BottomMargin) / 2f);
        if (_backgroundTop < float.MaxValue)
            wanted = Mathf.Min(wanted, Mathf.Max(half, (_backgroundTop - low) / (1f - BottomMargin) / 2f));

        // Then only as far up or down as needed. If there is no room for both margins, the feet stay in.
        float middle = camera.y - camera.z * tilt, y = middle;
        y = Mathf.Max(y, high + wanted - 2f * wanted * top);
        y = Mathf.Min(y, _backgroundTop - wanted);
        y = Mathf.Min(y, low + wanted - 2f * wanted * BottomMargin);
        float back = (wanted - half) / slope;
        return new Vector3(0f, y - middle - back * tilt, -back);
    }
}
