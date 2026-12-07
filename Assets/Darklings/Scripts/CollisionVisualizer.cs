using UnityEngine;

public class CollisionVisualizer : MonoBehaviour
{
    public static readonly Color HurtboxColor = new Color(0f, 1f, 0f, 1f);        // bright green
    public static readonly Color HurtboxHitColor = new Color(1f, 0.1f, 0.1f, 1f);  // red
    public static readonly Color AttackboxColor = new Color(1f, 0.9f, 0f, 1f);     // yellow
    /// <summary>How long the box stays red after an attack stopped overlapping it, so 1-frame hits are visible.</summary>
    public const float HitHoldSeconds = 0.25f;
    private const float FillAlpha = 0.3f;
    private const int SortingOrderOnTop = 1000;

    [SerializeField] private SpriteRenderer _spriteRenderer = default;
    private SpriteRenderer _fill;
    private float _redUntil = -1f;
    private static Sprite _fillSprite;
    private int _visibleLayer = -1;
    /// <summary>Layer CyberNet hides Darklings art on (FighterSkin.HiddenLayer).</summary>
    private const int HiddenLayer = 31;

    public SpriteRenderer Outline => _spriteRenderer;
    public bool IsShowingHit { get; private set; }

    /// <summary>
    /// Draws a hurtbox exactly where the simulation has it (no rounding): a green outline with a light fill,
    /// red while underAttack is true and for a moment after.
    /// </summary>
    public void ShowHurtbox(ColliderNetwork collider, bool underAttack)
    {
        if (underAttack)
            _redUntil = Time.time + HitHoldSeconds;
        IsShowingHit = Time.time < _redUntil;
        Draw(collider, IsShowingHit ? HurtboxHitColor : HurtboxColor, SortingOrderOnTop);
    }

    /// <summary>Draws an attack's hitbox (yellow), exactly where the simulation has it, above the hurtboxes.</summary>
    public void ShowAttackBox(ColliderNetwork collider)
    {
        IsShowingHit = false;
        Draw(collider, AttackboxColor, SortingOrderOnTop + 10);
    }

    /// <summary>
    /// Builds a visualizer at runtime (for attacks that have none in their prefab, e.g. CyberNet powers),
    /// using the same outline sprite as an existing one.
    /// </summary>
    public static CollisionVisualizer Create(string name, CollisionVisualizer template, UnityEngine.SceneManagement.Scene scene)
    {
        var go = new GameObject(name);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        var outline = go.AddComponent<SpriteRenderer>();
        if (template != null && template._spriteRenderer != null)
        {
            go.layer = template.gameObject.layer;
            outline.sprite = template._spriteRenderer.sprite;
            outline.drawMode = template._spriteRenderer.drawMode;
            outline.sharedMaterial = template._spriteRenderer.sharedMaterial;
            outline.sortingLayerID = template._spriteRenderer.sortingLayerID;
        }
        outline.enabled = false;
        var visualizer = go.AddComponent<CollisionVisualizer>();
        visualizer._spriteRenderer = outline;
        return visualizer;
    }

    private void Draw(ColliderNetwork collider, Color color, int sortingOrder)
    {
        // Darklings hides attack art on an unrendered layer; the boxes must stay on a drawn one.
        if (_visibleLayer < 0)
            _visibleLayer = gameObject.layer == HiddenLayer ? LayerMask.NameToLayer("Player") : gameObject.layer;
        if (gameObject.layer != _visibleLayer)
            gameObject.layer = _visibleLayer;
        // Collisions are axis-aligned, so the box is too (assists rotate their object).
        transform.SetPositionAndRotation(new Vector3((float)collider.position.x, (float)collider.position.y, transform.position.z), Quaternion.identity);
        // Sizes are in this object's local units: undo any parent scale so the box is exact in the world.
        Vector3 worldScale = transform.lossyScale;
        Vector2 size = new Vector2((float)collider.size.x / Mathf.Max(0.0001f, Mathf.Abs(worldScale.x)),
            (float)collider.size.y / Mathf.Max(0.0001f, Mathf.Abs(worldScale.y)));
        _spriteRenderer.size = size;
        _spriteRenderer.color = color;
        _spriteRenderer.sortingOrder = sortingOrder + 1;
        _spriteRenderer.enabled = collider.active;

        SpriteRenderer fill = Fill();
        if (fill.gameObject.layer != _visibleLayer)
            fill.gameObject.layer = _visibleLayer;
        // Same local space as the outline's size: a 1-unit square scaled to the box.
        fill.transform.localScale = new Vector3(size.x, size.y, 1f);
        fill.color = new Color(color.r, color.g, color.b, FillAlpha);
        fill.sortingOrder = sortingOrder;
        fill.enabled = collider.active;
    }

    /// <summary>Hides the hurtbox drawing (outline and fill).</summary>
    public void HideHurtbox()
    {
        _spriteRenderer.enabled = false;
        if (_fill != null)
            _fill.enabled = false;
        IsShowingHit = false;
    }

    private SpriteRenderer Fill()
    {
        if (_fill != null)
            return _fill;
        if (_fillSprite == null)
        {
            var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            _fillSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f); // 1 unit square
        }
        var go = new GameObject("HurtboxFill");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        _fill = go.AddComponent<SpriteRenderer>();
        _fill.sprite = _fillSprite;
        _fill.sortingLayerID = _spriteRenderer.sortingLayerID;
        _fill.sortingOrder = SortingOrderOnTop;
        return _fill;
    }


    public void ShowBox(ColliderNetwork collider)
    {
        if (TrainingSettings.ShowHitboxes)
        {
            Vector2 fixedPosition = new Vector2Int(Mathf.FloorToInt((float)collider.position.x * 1) / 1, Mathf.FloorToInt((float)collider.position.y * 1) / 1);
            transform.position = fixedPosition;
            _spriteRenderer.size = new Vector2((float)collider.size.x, (float)collider.size.y);
            _spriteRenderer.enabled = collider.active;
        }
        else
        {
            _spriteRenderer.enabled = false;
        }
    }
}

