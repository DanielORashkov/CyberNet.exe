using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The fight's picture on a phone: the floor lies right above the controls, so no thumb is ever on a fighter, and both
/// fighters always fit between the sides and below the bars. It takes over from the game's camera (LaunchCamera, the group
/// framing) only while the touch screen is in use; on a computer it does nothing.
///
/// It comes closer when the fighters are close (on narrow screens; a phone on its side always sees all of the arena), and
/// goes back while one of them is launched higher than the picture. The shakes and the small zooms at a throw or a knockout
/// stay as they are.
/// </summary>
public class TouchFightCamera : CinemachineExtension
{
    /// <summary>Half a fighter, and a little free space (battle units): as much is kept free beside both.</summary>
    private const float SideRoom = 24f;
    /// <summary>He is seen this far beyond the walls when the picture follows him (battle units).</summary>
    private const float BeyondWall = 22f;
    private const float FollowSeconds = 0.12f, ZoomSeconds = 0.35f, LaunchSeconds = 0.1f;
    /// <summary>How far the stage's upper edge is drawn on upwards (battle units).</summary>
    private const float DrawnOn = 400f;
    /// <summary>The letters above a fighter's head are at least this big (points).</summary>
    private const float SmallestText = 11f;

    private float _floor, _fighterTop;
    private Transform _stage;
    private Camera _effects;
    private float _effectsSize;
    private readonly List<GameObject> _edges = new List<GameObject>();
    private readonly List<SpriteRenderer> _turned = new List<SpriteRenderer>();
    private FighterSkin[] _skins = new FighterSkin[0];
    private float _x, _xSpeed, _scale, _scaleSpeed;
    private bool _framing;
    private Vector3 _beforeShake, _usualPlace;
    private Quaternion _usualLook;

    /// <summary>Points per battle unit right now (0 = the computer's camera is on).</summary>
    public float ScaleNow => _framing ? _scale : 0f;

    /// <param name="floor">Where the fighters' feet are (battle units).</param>
    /// <param name="fighterTop">Height of a fighter with the label above his head.</param>
    /// <param name="stage">The background and the floor.</param>
    public void Init(float floor, float fighterTop, Transform stage)
    {
        _floor = floor;
        _fighterTop = fighterTop;
        _stage = stage;
    }

    /// <summary>
    /// The computer's camera goes on under this one from where it would be itself, not from where this one is. So it is in its
    /// place at once when the touch screen is put away.
    /// </summary>
    public override void PrePipelineMutateCameraStateCallback(CinemachineVirtualCameraBase vcam, ref CameraState state, float deltaTime)
    {
        if (!_framing) return;
        state.RawPosition = _usualPlace;
        state.RawOrientation = _usualLook;
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        // What moves the picture up to here (the confiner, LaunchCamera) is for a computer's screen. Only the shake comes after it.
        if (stage == CinemachineCore.Stage.Body || stage == CinemachineCore.Stage.Aim) _beforeShake = state.PositionCorrection;
        if (stage != CinemachineCore.Stage.Finalize) return;
        TouchControls controls = TouchControls.Instance;
        PlayerNetwork[] fighters = GameSimulation._players;
        if (!TouchControls.InUse || controls == null || controls.Layout == null || controls.Scene == TouchScene.Platformer
            || fighters == null || fighters.Length < 2 || fighters[0] == null || fighters[1] == null)
        {
            Stop();
            return;
        }
        Vector3 shake = state.PositionCorrection - _beforeShake;
        TouchLayout layout = controls.Layout;
        if (!_framing)
        {
            Begin(vcam);
            deltaTime = -1f;
        }

        _usualPlace = state.RawPosition;
        _usualLook = state.RawOrientation;
        float slope = Mathf.Tan(state.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        Frame(fighters, layout, -state.RawPosition.z * slope, deltaTime);
        float height = layout.Height / _scale;
        var place = new Vector3(_x, _floor - layout.FloorLine / _scale + height * 0.5f, -height * 0.5f / slope);
        state.RawPosition = place;
        state.PositionCorrection = shake;
        state.RawOrientation = Quaternion.identity; // it may have looked a little up or down
        state.OrientationCorrection = Quaternion.identity;
        if (_effects != null) _effects.orthographicSize = height * 0.5f; // the layer of effects drawn over the fighters
        foreach (FighterSkin skin in _skins)
            if (skin != null) skin.SmallestLabel = SmallestText / _scale;
    }

    /// <summary>Works out where the middle of the picture is (_x) and how big it is drawn (_scale).</summary>
    /// <param name="usual">Half the height the game's own camera sees: a zoom is a share of it.</param>
    private void Frame(PlayerNetwork[] fighters, TouchLayout layout, float usual, float deltaTime)
    {
        Vector2 one = fighters[0].DrawnPosition, two = fighters[1].DrawnPosition;
        float apart = Mathf.Abs(one.x - two.x) + 2f * SideRoom;
        float wanted = Mathf.Clamp(layout.Width / apart, layout.FarScale, layout.CloseScale);
        float zoom = CameraShake.Instance != null ? CameraShake.Instance.ZoomNow : 0f;
        if (zoom != 0f && usual > 1f)
        {
            // Closer at a throw or a knockout, as far as both still fit. (The zoom is measured as a distance to the camera.)
            float distance = usual / Mathf.Tan(20f * Mathf.Deg2Rad);
            wanted = Mathf.Max(wanted, Mathf.Min(wanted / Mathf.Max(0.5f, 1f - zoom / distance), layout.Width / apart));
        }
        // Launched higher than the picture: back until his head is below the bars.
        float high = Mathf.Max(LaunchCamera.Highest(fighters[0]), LaunchCamera.Highest(fighters[1])) + _fighterTop - _floor;
        float highest = (layout.BarsBottom - layout.FloorLine) / Mathf.Max(1f, high);
        bool launched = highest < wanted;
        if (launched) wanted = highest;

        if (deltaTime < 0f) _scale = wanted;
        else
        {
            _scale = Mathf.SmoothDamp(_scale, wanted, ref _scaleSpeed, launched ? LaunchSeconds : ZoomSeconds, float.MaxValue, Mathf.Max(0.0001f, deltaTime));
            _scale = Mathf.Min(_scale, Mathf.Max(layout.Width / apart, layout.FarScale)); // never so close that one is cut off
        }

        float half = layout.Width * 0.5f / _scale, wall = (float)DemonicsPhysics.ARENA_HALF_WIDTH + BeyondWall;
        float middle = (one.x + two.x) * 0.5f, most = Mathf.Max(0f, wall - half);
        middle = Mathf.Clamp(middle, -most, most);
        _x = deltaTime < 0f ? middle : Mathf.SmoothDamp(_x, middle, ref _xSpeed, FollowSeconds, float.MaxValue, Mathf.Max(0.0001f, deltaTime));
        // Whatever the smoothing says: both of them are in the picture.
        float right = Mathf.Max(one.x, two.x) + SideRoom * 0.5f - half, left = Mathf.Min(one.x, two.x) - SideRoom * 0.5f + half;
        if (right <= left) _x = Mathf.Clamp(_x, right, left);
    }

    private void Begin(CinemachineVirtualCameraBase vcam)
    {
        _framing = true;
        _xSpeed = _scaleSpeed = 0f;
        foreach (Camera camera in Camera.allCameras)
            if (camera.orthographic && camera.gameObject.scene == vcam.gameObject.scene && camera.cullingMask != 0 && camera.GetComponentInParent<CinemachineBrain>() != null)
                _effects = camera;
        if (_effects != null) _effectsSize = _effects.orthographicSize;
        _skins = FindObjectsByType<FighterSkin>(FindObjectsSortMode.None);
        DrawEdges();
    }

    private void Stop()
    {
        if (!_framing) return;
        _framing = false;
        if (_effects != null) _effects.orthographicSize = _effectsSize;
        foreach (GameObject edge in _edges)
            if (edge != null) Destroy(edge);
        _edges.Clear();
        foreach (SpriteRenderer piece in _turned)
            if (piece != null) piece.flipX = !piece.flipX;
        _turned.Clear();
        foreach (FighterSkin skin in _skins)
            if (skin != null) skin.SmallestLabel = 0f;
        _skins = new FighterSkin[0];
    }

    /// <summary>
    /// A phone shows more of the stage than a computer. Above it its topmost row of pixels is drawn on. Below it the wall under
    /// the floor goes on, mirrored, and gets lost in the dark behind the controls. And to the sides the copies of the wall take
    /// turns with mirrored ones, so there is no seam between them.
    /// </summary>
    private void DrawEdges()
    {
        if (_stage == null) return;
        SpriteRenderer[] pieces = _stage.GetComponentsInChildren<SpriteRenderer>();
        float top = float.MinValue, bottom = float.MaxValue;
        foreach (SpriteRenderer piece in pieces)
        {
            top = Mathf.Max(top, piece.bounds.max.y);
            bottom = Mathf.Min(bottom, piece.bounds.min.y);
        }
        Bounds wall = default;
        SpriteRenderer aWall = null;
        foreach (SpriteRenderer piece in pieces)
        {
            if (piece.sprite == null) continue;
            Bounds drawn = piece.bounds;
            if (drawn.max.y >= top - 1f) _edges.Add(TouchEdge.Up(piece, DrawnOn));
            if (drawn.min.y > bottom + 1f) continue;

            int copy = piece.name.IndexOf("_loop");
            if (copy >= 0 && (piece.name[piece.name.Length - 1] - '0') % 2 == 1)
            {
                piece.flipX = !piece.flipX;
                _turned.Add(piece);
            }
            _edges.Add(TouchEdge.Down(piece));
            if (aWall == null) wall = drawn;
            else wall.Encapsulate(drawn);
            aWall = piece;
        }
        if (aWall == null) return;
        float low = wall.min.y - wall.size.y; // from the lower half of the wall to where its mirrored copy ends
        _edges.Add(TouchEdge.Shade(aWall, new Rect(wall.min.x, low, wall.size.x, wall.min.y + wall.size.y * 0.4f - low)));
    }
}
