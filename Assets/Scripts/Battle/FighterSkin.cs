using TMPro;
using UnityEngine;

/// <summary>
/// Draws a CyberNet character sprite on top of a Darklings fighter instead of the Darklings art,
/// plus a text label above the head with the current animation name (placeholder until real
/// animations exist). Hitboxes, physics and effects still come from the Darklings fighter.
/// </summary>
public class FighterSkin : MonoBehaviour
{
    /// <summary>Unused layer that none of the Darklings cameras render.</summary>
    public const int HiddenLayer = 31;

    private Player _player;
    private PlayerAnimator _animator;
    private SpriteRenderer _darklingsRenderer;
    private SpriteRenderer _skinRenderer;
    private TextMeshPro _label;
    private Shadow _shadow;
    private string _actionText = "";
    private float _actionUntil = -1f;
    private bool _spriteFacesRight;
    private float _height;
    private float _labelGap;
    private Vector3 _spriteScale = Vector3.one;
    private Vector3 _spritePosition;
    private Vector2 _spriteCenter;
    private Vector2[] _outline = System.Array.Empty<Vector2>();

    public static FighterSkin Create(Player player, Sprite sprite, Material material, bool spriteFacesRight,
        float worldHeight, float labelFontSize, Color labelColor)
    {
        var go = new GameObject($"{player.name}_CyberNetSkin");
        // Live in the same scene as the fighter so it unloads with the battle.
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, player.gameObject.scene);
        var skin = go.AddComponent<FighterSkin>();
        skin.Init(player, sprite, material, spriteFacesRight, worldHeight, labelFontSize, labelColor);
        return skin;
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
            Bounds b = sprite.bounds;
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
        _label.color = labelColor;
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

        gameObject.AddComponent<KnockdownPose>().Init(player, this);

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

    /// <summary>The fighter with the label above his head, in battle units.</summary>
    public float TotalHeight => _height + 3f * _labelGap;

    /// <summary>
    /// Tight box around the character's visible pixels, relative to the feet, as drawn when facing right.
    /// </summary>
    public Rect BodyRectFacingRight()
    {
        Sprite sprite = _skinRenderer != null ? _skinRenderer.sprite : null;
        if (sprite == null || sprite.vertices.Length == 0) return new Rect(-_height * 0.25f, 0f, _height * 0.5f, _height);
        Vector2 min = sprite.vertices[0], max = sprite.vertices[0];
        foreach (Vector2 v in sprite.vertices) { min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
        Transform t = _skinRenderer.transform;
        float s = t.localScale.x;
        Vector3 p = t.localPosition;
        // flipX mirrors the sprite around its own origin.
        bool flippedWhenFacingRight = !_spriteFacesRight;
        float x0 = flippedWhenFacingRight ? -max.x : min.x;
        float x1 = flippedWhenFacingRight ? -min.x : max.x;
        return Rect.MinMaxRect(p.x + x0 * s, p.y + min.y * s, p.x + x1 * s, p.y + max.y * s);
    }
    public string LabelText => _label != null ? _label.text : "";

    /// <summary>Show an action name (e.g. a power) above the head instead of the animation for a moment.</summary>
    public void ShowAction(string text, float seconds)
    {
        _actionText = text;
        _actionUntil = Time.time + seconds;
    }

    /// <summary>
    /// Squash / stretch and lean the drawn character around his feet (degrees, positive = towards where he
    /// faces) for moves that have no animation of their own. Only looks; ClearPose stands him up again.
    /// </summary>
    public void SetPose(Vector2 stretch, float lean)
    {
        if (_skinRenderer == null) return;
        bool facingRight = _player == null || _player.transform.localScale.x >= 0f;
        Quaternion rotation = Quaternion.Euler(0f, 0f, facingRight ? -lean : lean);
        Transform t = _skinRenderer.transform;
        t.localScale = new Vector3(_spriteScale.x * stretch.x, _spriteScale.y * stretch.y, _spriteScale.z);
        t.localPosition = rotation * new Vector3(_spritePosition.x * stretch.x, _spritePosition.y * stretch.y, _spritePosition.z);
        t.localRotation = rotation;
    }

    public void ClearPose() => SetPose(Vector2.one, 0f);

    /// <summary>
    /// Draw him falling over backwards: turned this far around the middle of his body (0 = standing, 90 = flat on
    /// his back, head away from where he faces), always with his lowest point exactly at the fighter's feet, so he
    /// neither hovers nor sinks into the floor. Stretch is along his own width and height.
    /// </summary>
    public void SetFallPose(float degrees, Vector2 stretch, bool facingRight)
    {
        if (_skinRenderer == null || _outline.Length == 0) return;
        _skinRenderer.flipX = facingRight != _spriteFacesRight;
        Quaternion rotation = Quaternion.Euler(0f, 0f, facingRight ? degrees : -degrees);
        float mirror = _skinRenderer.flipX ? -1f : 1f;
        Vector2 scale = new Vector2(_spriteScale.x * stretch.x, _spriteScale.y * stretch.y);
        float lowest = float.MaxValue;
        foreach (Vector2 v in _outline)
            lowest = Mathf.Min(lowest, (rotation * new Vector3(v.x * mirror * scale.x, v.y * scale.y)).y);
        Vector3 center = rotation * new Vector3(_spriteCenter.x * scale.x, _spriteCenter.y * scale.y);
        Transform t = _skinRenderer.transform;
        t.localScale = new Vector3(scale.x, scale.y, _spriteScale.z);
        t.localRotation = rotation;
        t.localPosition = new Vector3(-center.x, -lowest, _spritePosition.z);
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

        bool facingRight = _player.transform.localScale.x >= 0f;
        _skinRenderer.flipX = facingRight != _spriteFacesRight;

        // Hidden when the fighter is hidden (e.g. between rounds / during some supers).
        bool visible = _player.gameObject.activeInHierarchy && (_darklingsRenderer == null || _darklingsRenderer.enabled);
        _skinRenderer.enabled = visible;
        _label.enabled = visible;

        string anim = Time.time < _actionUntil ? _actionText : (_animator != null ? _animator.CurrentAnimationName : "");
        if (_label.text != anim)
            _label.text = anim;
    }
}
