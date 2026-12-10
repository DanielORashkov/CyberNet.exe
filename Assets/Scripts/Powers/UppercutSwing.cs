using UnityEngine;

/// <summary>
/// What the uppercut looks like: the villain ducks, springs up with the punch and settles again, and a red
/// swing sweeps up through the hitbox. Only looks: it follows the attack in the Darklings simulation (so it
/// also freezes in hitstop) and disappears as soon as that ends or is interrupted.
/// </summary>
[DefaultExecutionOrder(100)] // after FighterSkin has followed the fighter this frame
public class UppercutSwing : MonoBehaviour
{
    /// <summary>The swing's arc in front of him (degrees, 0 = straight ahead): from the floor to over his head.</summary>
    private const float TailDegrees = -15f, TopDegrees = 85f;
    private const int StepCount = 5, FadeFrames = 10;

    private static Sprite[] _steps;

    private PowerUser _user;
    private UppercutPower _power;
    private UppercutPower.Timing _timing;
    private string _label;
    private int _lastFrame = -1;
    private bool _dust;
    private float _offsetY;
    private SpriteRenderer _renderer;

    public SpriteRenderer Renderer => _renderer;

    public static UppercutSwing Spawn(PowerUser owner, UppercutPower power, UppercutPower.Timing timing, string label)
    {
        var go = new GameObject($"{power.name}_swing");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
        var swing = go.AddComponent<UppercutSwing>();
        swing._user = owner;
        swing._power = power;
        swing._timing = timing;
        swing._label = label;

        swing._renderer = go.AddComponent<SpriteRenderer>();
        swing._renderer.sprite = SwingSteps()[0];
        swing._renderer.enabled = false;
        // Same layer and order as the fireball, so the Darklings player camera draws it over the fighters.
        swing._renderer.sortingOrder = 100;
        SpriteRenderer skin = owner.Skin != null ? owner.Skin.Renderer : null;
        if (skin != null)
        {
            go.layer = skin.gameObject.layer;
            swing._renderer.sortingLayerID = skin.sortingLayerID;
            swing._renderer.sortingOrder = skin.sortingOrder + 5;
        }
        return swing;
    }

    private void LateUpdate()
    {
        PlayerNetwork me = _user != null ? _user.SimPlayer : null;
        // Over, interrupted (hit out of it) or already the next uppercut.
        if (me == null || me.state != "Attack" || me.attackNetwork.name != _power.Attack.name || me.animationFrames < _lastFrame)
        {
            Destroy(gameObject);
            return;
        }
        int frame = _lastFrame = me.animationFrames;
        if (_user.Skin != null)
        {
            _user.Skin.ShowAction(_label, 0.1f);
            Pose(frame);
        }
        if (frame >= _timing.startup) Swing(me, frame - _timing.startup);
    }

    private void Pose(int frame)
    {
        float height, lean;
        if (frame < _timing.startup)
        {
            float t = Mathf.SmoothStep(0f, 1f, (frame + 1f) / _timing.startup);
            height = 1f - _power.WindUpSquash * t;
            lean = _power.Lean * t;
        }
        else if (frame < _timing.startup + _timing.active)
        {
            // Snaps from the duck to fully stretched within two frames.
            float t = Mathf.Clamp01((frame - _timing.startup + 1f) / 2f);
            height = Mathf.Lerp(1f - _power.WindUpSquash, 1f + _power.RiseStretch, t);
            lean = Mathf.Lerp(_power.Lean, -_power.Lean, t);
        }
        else
        {
            float t = (frame - _timing.startup - _timing.active + 1f) / Mathf.Max(1, _timing.recovery);
            float left = 1f - Mathf.SmoothStep(0f, 1f, t);
            height = 1f + _power.RiseStretch * left;
            lean = -_power.Lean * left;
        }
        // Wider when he ducks, slimmer when he stretches.
        _user.Skin.SetPose(new Vector2(1f + (1f - height) * 0.6f, height), lean);
    }

    private void Swing(PlayerNetwork me, int frame)
    {
        // Sized to the attack's hitbox, so it always shows the real reach.
        if (me.hitbox.active)
        {
            float bottom = (float)(me.hitbox.position.y - me.hitbox.size.y / 2);
            float feet = (float)me.position.y;
            float reach = Mathf.Abs((float)(me.hitbox.position.x - me.position.x)) + (float)me.hitbox.size.x / 2f;
            float height = (float)me.hitbox.size.y;
            transform.localScale = new Vector3(2f * reach * me.flip, 2f * height, 1f);
            // The tail hangs a little below the middle: keep it out of the floor.
            _offsetY = Mathf.Max(bottom - feet, height * Mathf.Sin(-TailDegrees * Mathf.Deg2Rad));
            _renderer.enabled = true;
            if (!_dust)
            {
                _dust = true;
                me.SetParticle("Jump", me.position); // he pushes off the ground
            }
        }
        transform.position = new Vector3((float)me.position.x, (float)me.position.y + _offsetY, 0f);
        int step = Mathf.CeilToInt(StepCount * (frame + 1f) / _timing.active) - 1;
        _renderer.sprite = SwingSteps()[Mathf.Clamp(step, 0, StepCount - 1)];
        Color color = _power.SwingColor;
        color.a *= 1f - Mathf.Clamp01((frame - _timing.active) / (float)FadeFrames);
        _renderer.color = color;
    }

    private void OnDestroy()
    {
        if (_user != null && _user.Skin != null) _user.Skin.ClearPose();
    }

    /// <summary>The swing at each step of the way up: a crescent with a thin tail and a thick head, 1 unit across.</summary>
    private static Sprite[] SwingSteps()
    {
        if (_steps != null && _steps[0] != null) return _steps;
        var steps = new Sprite[StepCount];
        for (int i = 0; i < StepCount; i++)
        {
            // Fast out of the crouch, slower at the top.
            float left = 1f - (i + 1f) / StepCount;
            steps[i] = Crescent(Mathf.Lerp(TopDegrees, TailDegrees, left * left));
        }
        return _steps = steps;
    }

    private static Sprite Crescent(float head)
    {
        const int size = 128;
        const float thickness = 0.36f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        float c = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float along = Mathf.InverseLerp(TailDegrees, head, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
                float alpha = 0f;
                if (along > 0f && along < 1f)
                {
                    float width = thickness * Mathf.Sqrt(along) * Mathf.Clamp01((1f - along) * 5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Min(0.97f - r, r - (0.97f - width));
                    alpha = Mathf.Clamp01(edge * c * 0.5f) * Mathf.Lerp(0.15f, 1f, along);
                }
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
