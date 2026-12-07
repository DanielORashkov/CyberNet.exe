using UnityEngine;

public class CollisionVisualizer : MonoBehaviour
{
    public static readonly Color HurtboxColor = new Color(0f, 1f, 0f, 1f);        // bright green
    public static readonly Color HurtboxHitColor = new Color(1f, 0.1f, 0.1f, 1f);  // red
    /// <summary>How long the box stays red after an attack stopped overlapping it, so 1-frame hits are visible.</summary>
    public const float HitHoldSeconds = 0.25f;
    private const float FillAlpha = 0.3f;
    private const int SortingOrderOnTop = 1000;

    [SerializeField] private SpriteRenderer _spriteRenderer = default;
    private SpriteRenderer _fill;
    private float _redUntil = -1f;
    private static Sprite _fillSprite;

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
        Color color = IsShowingHit ? HurtboxHitColor : HurtboxColor;

        transform.position = new Vector3((float)collider.position.x, (float)collider.position.y, transform.position.z);
        Vector2 size = new Vector2((float)collider.size.x, (float)collider.size.y);
        _spriteRenderer.size = size;
        _spriteRenderer.color = color;
        _spriteRenderer.sortingOrder = SortingOrderOnTop + 1;
        _spriteRenderer.enabled = collider.active;

        SpriteRenderer fill = Fill();
        // Same local space as the outline's size: a 1-unit square scaled to the box.
        fill.transform.localScale = new Vector3(size.x, size.y, 1f);
        fill.color = new Color(color.r, color.g, color.b, FillAlpha);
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

