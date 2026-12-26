using TMPro;
using UnityEngine;

/// <summary>
/// Draws a CyberNet character sprite on top of a Darklings fighter instead of the Darklings art,
/// plus a text label above the head with the current animation name. Hitboxes, physics and effects
/// still come from the Darklings fighter.
/// With a FighterSheet he has real frames (FighterAnimation picks them); without one he is a single drawing.
/// How the drawing moves: FighterPose.
/// </summary>
public class FighterSkin : MonoBehaviour
{
    /// <summary>Unused layer that none of the Darklings cameras render.</summary>
    public const int HiddenLayer = 31;
    /// <summary>The width he keeps in the middle of turning around.</summary>
    private const float NarrowestTurn = 0.3f;

    private Player _player;
    private PlayerAnimator _animator;
    private SpriteRenderer _darklingsRenderer;
    private SpriteRenderer _skinRenderer;
    private TextMeshPro _label;
    private Shadow _shadow;
    private string _actionText = "";
    private float _actionUntil = -1f;
    private Color _labelColor, _actionColor;
    private float _actionSize = 1f;
    private bool _spriteFacesRight;
    private float _height;
    private float _labelGap;
    private Vector3 _spriteScale = Vector3.one;
    private Vector3 _spritePosition;
    private Vector2 _spriteCenter;
    private Vector2[] _outline = System.Array.Empty<Vector2>();
    private Pose _ownPose;
    private int _ownPoseFrame = -1;

    /// <summary>One way to hold the drawing. All of it can be blended into another one.</summary>
    public struct Pose
    {
        /// <summary>Degrees he is turned backwards: below 0 = leaning forward, 90 = flat on his back.</summary>
        public float Angle;
        /// <summary>Along his own width and height (1 = as drawn).</summary>
        public Vector2 Stretch;
        /// <summary>How far the middle of his body is in front of where he stands (battle units).</summary>
        public float Ahead;

        public static Pose operator +(Pose a, Pose b) => new Pose { Angle = a.Angle + b.Angle, Stretch = a.Stretch + b.Stretch, Ahead = a.Ahead + b.Ahead };
        public static Pose operator -(Pose a, Pose b) => a + b * -1f;
        public static Pose operator *(Pose a, float share) => new Pose { Angle = a.Angle * share, Stretch = a.Stretch * share, Ahead = a.Ahead * share };
    }

    /// <param name="sheet">His frames. Given, its first idle frame and its facing replace sprite and spriteFacesRight.</param>
    public static FighterSkin Create(Player player, Sprite sprite, Material material, bool spriteFacesRight,
        float worldHeight, float labelFontSize, Color labelColor, FighterSheet sheet = null)
    {
        if (sheet != null && sheet.Standing != null)
        {
            sprite = sheet.Standing;
            spriteFacesRight = sheet.facesRight;
        }
        else sheet = null;
        var go = new GameObject($"{player.name}_CyberNetSkin");
        // Live in the same scene as the fighter so it unloads with the battle.
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, player.gameObject.scene);
        var skin = go.AddComponent<FighterSkin>();
        skin.Init(player, sprite, material, spriteFacesRight, worldHeight, labelFontSize, labelColor);
        if (sheet != null) go.AddComponent<FighterAnimation>().Init(skin, sheet);
        return skin;
    }

    /// <summary>How many of its own pixels tall the visible part of a drawing is.</summary>
    public static float PixelHeight(Sprite sprite) => sprite == null ? 0f : OutlineBounds(sprite).size.y * sprite.pixelsPerUnit;

    /// <summary>Tight box around the drawing's visible pixels (its outline), relative to its pivot.</summary>
    private static Bounds OutlineBounds(Sprite sprite)
    {
        Vector2[] outline = sprite.vertices;
        if (outline.Length == 0) return sprite.bounds;
        Vector2 min = outline[0], max = outline[0];
        foreach (Vector2 v in outline) { min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
        return new Bounds((min + max) * 0.5f, max - min);
    }

    private void Init(Player player, Sprite sprite, Material material, bool spriteFacesRight,
        float worldHeight, float labelFontSize, Color labelColor)
    {
        _player = player;
        _animator = player.PlayerAnimator;
        _darklingsRenderer = _animator != null ? _animator.SpriteRenderer : null;
        _spriteFacesRight = spriteFacesRight;
        _height = worldHeight;

        int layer = _darklingsRenderer != null ? _darklingsRenderer.gameObject.layer : player.gameObject.layer;
        gameObject.layer = layer;

        // Sprite, scaled so it is worldHeight tall, feet on the fighter's position.
        var spriteGo = new GameObject("Sprite");
        spriteGo.layer = layer;
        spriteGo.transform.SetParent(transform, false);
        _skinRenderer = spriteGo.AddComponent<SpriteRenderer>();
        _skinRenderer.sprite = sprite;
        if (material != null) _skinRenderer.sharedMaterial = material;
        if (_darklingsRenderer != null)
        {
            _skinRenderer.sortingLayerID = _darklingsRenderer.sortingLayerID;
            _skinRenderer.sortingOrder = _darklingsRenderer.sortingOrder;
        }
        if (sprite != null)
        {
            Bounds b = OutlineBounds(sprite);
            float scale = worldHeight / Mathf.Max(0.0001f, b.size.y);
            spriteGo.transform.localScale = Vector3.one * scale;
            // Put the bottom of the sprite at our origin (the fighter's feet).
            spriteGo.transform.localPosition = new Vector3(-b.center.x * scale, -b.min.y * scale, 0f);
            _spriteCenter = b.center;
            _outline = sprite.vertices;
        }
        _spriteScale = spriteGo.transform.localScale;
        _spritePosition = spriteGo.transform.localPosition;

        // Animation-name label above the head.
        var labelGo = new GameObject("AnimationLabel");
        labelGo.layer = layer;
        labelGo.transform.SetParent(transform, false);
        _label = labelGo.AddComponent<TextMeshPro>();
        _label.alignment = TextAlignmentOptions.Bottom;
        _label.fontSize = labelFontSize;
        _label.color = _labelColor = labelColor;
        _label.outlineWidth = 0.2f;
        _label.outlineColor = Color.black;
        _label.textWrappingMode = TextWrappingModes.NoWrap;
        _label.rectTransform.sizeDelta = new Vector2(worldHeight * 3f, labelFontSize * 0.2f);
        _label.rectTransform.pivot = new Vector2(0.5f, 0f);
        var labelRenderer = _label.GetComponent<MeshRenderer>();
        if (_darklingsRenderer != null)
        {
            labelRenderer.sortingLayerID = _darklingsRenderer.sortingLayerID;
            labelRenderer.sortingOrder = _darklingsRenderer.sortingOrder + 10;
        }
        _labelGap = worldHeight * 0.08f;
        labelGo.transform.localPosition = new Vector3(0f, worldHeight + _labelGap, 0f);

        gameObject.AddComponent<KnockdownPose>().Init(this);
        gameObject.AddComponent<FighterPose>().Init(this);

        HideDarklingsArt();
        LateUpdate();
    }

    private void HideDarklingsArt()
    {
        // The Darklings sprite still animates (its frames drive hitboxes); it just moves to a layer no
        // camera draws. Its enabled flag/color are left to Darklings (enabled=false hides the fighter).
        if (_darklingsRenderer != null)
            _darklingsRenderer.gameObject.layer = HiddenLayer;
    }

    public SpriteRenderer Renderer => _skinRenderer;
    /// <summary>The letters above his head are drawn at least this high (battle units; 0 = as they are). A phone's picture is small.</summary>
    public float SmallestLabel { get; set; }

    /// <summary>
    /// Shows another frame of his. It is placed by the first drawing's outline, so a frame that shares its pivot keeps
    /// his feet where they were; size, turning point and hurtbox stay those of the first drawing.
    /// </summary>
    public void SetFrame(Sprite frame)
    {
        if (_skinRenderer != null && frame != null && _skinRenderer.sprite != frame)
            _skinRenderer.sprite = frame;
    }

    /// <summary>This fighter in the Darklings simulation (null before the battle runs).</summary>
    public PlayerNetwork SimPlayer
    {
        get
        {
            PlayerNetwork[] sim = GameSimulation._players;
            int index = _player != null && !_player.IsPlayerOne ? 1 : 0;
            return _player != null && sim != null && index < sim.Length ? sim[index] : null;
        }
    }

    public bool FacingRight => _player == null || _player.transform.localScale.x >= 0f;

    /// <summary>The fighter with the label above his head, in battle units.</summary>
    public float TotalHeight => _height + 3f * _labelGap;

    /// <summary>
    /// Tight box around the character's visible pixels, relative to the feet, when he just stands there facing right.
    /// </summary>
    public Rect BodyRectFacingRight()
    {
        // The first drawing, not the frame on screen now: he is measured standing.
        if (_outline.Length == 0) return new Rect(-_height * 0.25f, 0f, _height * 0.5f, _height);
        Vector2 min = _outline[0], max = _outline[0];
        foreach (Vector2 v in _outline) { min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
        float s = _spriteScale.x;
        Vector3 p = _spritePosition;
        // flipX mirrors the sprite around its own origin.
        bool flippedWhenFacingRight = !_spriteFacesRight;
        float x0 = flippedWhenFacingRight ? -max.x : min.x;
        float x1 = flippedWhenFacingRight ? -min.x : max.x;
        return Rect.MinMaxRect(p.x + x0 * s, p.y + min.y * s, p.x + x1 * s, p.y + max.y * s);
    }
    public string LabelText => _label != null ? _label.text : "";

    /// <summary>Show an action name (e.g. a power) above the head instead of the animation for a moment.</summary>
    public void ShowAction(string text, float seconds) => ShowAction(text, seconds, _labelColor);

    /// <summary>The same in another colour, and this many times as big.</summary>
    public void ShowAction(string text, float seconds, Color color, float size = 1f)
    {
        _actionSize = size;
        _actionColor = color;
        _actionText = text;
        _actionUntil = Time.time + seconds;
    }

    /// <summary>
    /// Squash / stretch and lean the drawn character around his feet (degrees, positive = towards where he
    /// faces) for a move that has its own pose. Call it in LateUpdate for as long as it lasts; FighterPose blends it
    /// with what comes before and after.
    /// </summary>
    public void SetPose(Vector2 stretch, float lean) => SetPose(Lean(stretch, lean));

    /// <summary>
    /// The same for falling over backwards: turned this far around the middle of his body (0 = standing, 90 = flat on
    /// his back, head away from where he faces). Stretch is along his own width and height.
    /// </summary>
    public void SetFallPose(float degrees, Vector2 stretch) => SetPose(new Pose { Angle = degrees, Stretch = stretch });

    private void SetPose(Pose pose)
    {
        _ownPose = pose;
        _ownPoseFrame = Time.frameCount;
    }

    /// <summary>A move has set its own pose during this drawn frame.</summary>
    public bool TryGetOwnPose(out Pose pose)
    {
        pose = _ownPose;
        return _ownPoseFrame == Time.frameCount;
    }

    /// <summary>Leaning over his feet: the middle of his body goes with it.</summary>
    public Pose Lean(Vector2 stretch, float degrees) => new Pose
    {
        Angle = -degrees,
        Stretch = stretch,
        Ahead = Mathf.Sin(degrees * Mathf.Deg2Rad) * _height * 0.5f * stretch.y,
    };

    /// <summary>
    /// Draws him like this. His lowest point is always exactly at the fighter's feet, so he neither hovers nor sinks
    /// into the floor. Facing: 1 = right, -1 = left, in between he is just turning around.
    /// </summary>
    public void Draw(Pose pose, float facing)
    {
        if (_skinRenderer == null) return;
        bool facingRight = facing >= 0f;
        _skinRenderer.flipX = facingRight != _spriteFacesRight;
        float mirror = _skinRenderer.flipX ? -1f : 1f;
        float width = Mathf.Max(NarrowestTurn, Mathf.Abs(facing)); // seen from the side while he turns
        Vector2 scale = new Vector2(_spriteScale.x * pose.Stretch.x * width, _spriteScale.y * pose.Stretch.y);
        Quaternion rotation = Quaternion.Euler(0f, 0f, pose.Angle * facing);
        float lowest = _outline.Length == 0 ? 0f : float.MaxValue;
        foreach (Vector2 v in _outline)
            lowest = Mathf.Min(lowest, (rotation * new Vector3(v.x * mirror * scale.x, v.y * scale.y)).y);
        // flipX mirrors the drawing around its pivot, and its middle with it.
        Vector3 center = rotation * new Vector3(_spriteCenter.x * mirror * scale.x, _spriteCenter.y * scale.y);
        Transform t = _skinRenderer.transform;
        t.localScale = new Vector3(scale.x, scale.y, _spriteScale.z);
        t.localRotation = rotation;
        t.localPosition = new Vector3(pose.Ahead * facing - center.x, -lowest, _spritePosition.z);
    }

    private void LateUpdate()
    {
        if (_player == null)
        {
            Destroy(gameObject);
            return;
        }
        if (_darklingsRenderer != null && _darklingsRenderer.gameObject.layer != HiddenLayer)
            HideDarklingsArt();
        // The Darklings ground shadow is a copy of the Darklings sprite, so hide it as well.
        if (_shadow == null && _darklingsRenderer != null)
            _shadow = _darklingsRenderer.GetComponent<Shadow>();
        if (_shadow != null && _shadow.ShadowRenderer != null && _shadow.ShadowRenderer.gameObject.layer != HiddenLayer)
            _shadow.ShadowRenderer.gameObject.layer = HiddenLayer;

        transform.position = new Vector3(_player.transform.position.x, _player.transform.position.y, _player.transform.position.z);

        // Hidden when the fighter is hidden (e.g. between rounds / during some supers).
        bool visible = _player.gameObject.activeInHierarchy && (_darklingsRenderer == null || _darklingsRenderer.enabled);
        _skinRenderer.enabled = visible;
        _label.enabled = visible;
        bool action = Time.time < _actionUntil;
        _label.transform.localScale = Vector3.one * (Mathf.Max(1f, SmallestLabel / (_label.fontSize * 0.1f)) * (action ? _actionSize : 1f)); // font size 10 = 1 unit

        string anim = action ? _actionText : (_animator != null ? _animator.CurrentAnimationName : "");
        Color letters = action ? _actionColor : _labelColor;
        if (_label.color != letters)
            _label.color = letters;
        if (_label.text != anim)
            _label.text = anim;
    }
}
