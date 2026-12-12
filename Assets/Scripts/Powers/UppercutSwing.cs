using UnityEngine;

/// <summary>
/// What the uppercut looks like: the villain ducks, springs up with the punch and settles again, and a
/// swing sweeps up through the hitbox. The super uppercut's swing also has a bright core, he leaves a trail
/// while he leaps, and the stage goes dark when it hits (UppercutPower.Looks). The boosted one has a core too, and
/// leaves a trail while nothing can hit him. Only looks: it follows the attack
/// in the Darklings simulation (so it also freezes in hitstop) and disappears as soon as that ends or is interrupted.
/// </summary>
[DefaultExecutionOrder(100)] // after FighterSkin has followed the fighter this frame
public class UppercutSwing : MonoBehaviour
{
    /// <summary>The swing's arc in front of him (degrees, 0 = straight ahead): from the floor to over his head.</summary>
    private const float TailDegrees = -15f, TopDegrees = 85f;
    private const int StepCount = 5, FadeFrames = 10;
    private const int TrailEveryFrames = 2;
    /// <summary>Frames from the duck to fully stretched. The first one comes before he can hit, the second one can.</summary>
    private const int SpringFrames = 3;
    private const float CoreSize = 0.82f, DimFadeSeconds = 0.35f;

    private static Sprite[] _steps;

    private PowerUser _user;
    private AttackSO _attack;
    private UppercutPower.Looks _looks;
    private UppercutPower.Timing _timing;
    private string _label;
    private int _lastFrame = -1;
    private float _poseFrame;
    private bool _dust, _connected;
    private float _offsetY;
    private SpriteRenderer _renderer, _core;

    public SpriteRenderer Renderer => _renderer;
    /// <summary>The bright inside of the super uppercut's swing (null for the normal one).</summary>
    public SpriteRenderer Core => _core;

    public static UppercutSwing Spawn(PowerUser owner, AttackSO attack, UppercutPower.Looks looks, UppercutPower.Timing timing, string label)
    {
        var go = new GameObject($"{attack.name}_swing");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
        var swing = go.AddComponent<UppercutSwing>();
        swing._user = owner;
        swing._attack = attack;
        swing._looks = looks;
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
        if (looks.glowColor.a > 0f)
        {
            var core = new GameObject("core") { layer = go.layer };
            core.transform.SetParent(go.transform, false);
            core.transform.localScale = new Vector3(CoreSize, CoreSize, 1f);
            swing._core = core.AddComponent<SpriteRenderer>();
            swing._core.enabled = false;
            swing._core.sortingLayerID = swing._renderer.sortingLayerID;
            swing._core.sortingOrder = swing._renderer.sortingOrder + 1;
        }
        return swing;
    }

    private void LateUpdate()
    {
        PlayerNetwork me = _user != null ? _user.SimPlayer : null;
        // Over, interrupted (hit out of it) or already the next uppercut.
        if (me == null || me.state != "Attack" || me.attackNetwork.name != _attack.name || me.animationFrames < _lastFrame)
        {
            Destroy(gameObject);
            return;
        }
        int frame = me.animationFrames;
        bool moved = frame != _lastFrame; // not during the impact freeze
        _lastFrame = frame;
        if (_user.Skin != null)
        {
            _user.Skin.ShowAction(_label, 0.1f);
            // One frame at a time, also when the screen shows more pictures than that.
            _poseFrame = Mathf.MoveTowards(_poseFrame, frame, FightClock.Main.Frames);
            Pose(_poseFrame);
        }
        if (frame >= _timing.startup) Swing(me, frame - _timing.startup);
        if (moved) Trail(me, frame);
        if (!_connected) Connect(me);
    }

    /// <summary>Copies of him that stay behind while he leaps, and while nothing can hit him (the boosted uppercut).</summary>
    private void Trail(PlayerNetwork me, int frame)
    {
        if (_looks.glowColor.a <= 0f || _user.Skin == null || frame % TrailEveryFrames != 0) return;
        int leap = frame - _timing.startup;
        bool leaping = leap >= 0 && leap <= _attack.leapFrames * 2 / 3;
        if (!leaping && frame >= _attack.invulnerableFrames) return;
        Color color = _looks.swingColor;
        color.a = 0.5f;
        Afterimage.Spawn(_user.Skin.Renderer, color);
    }

    /// <summary>The moment it hits (not when it is blocked).</summary>
    private void Connect(PlayerNetwork me)
    {
        PlayerNetwork foe = me.otherPlayer;
        if (foe == null || foe.state != "Airborne" || foe.attackHurtNetwork.name != _attack.name || foe.knockback > 1) return;
        _connected = true;
        if (!string.IsNullOrEmpty(_looks.hitSound)) me.sound = _looks.hitSound;
        if (_looks.stageDim > 0f)
            StageDim.Play(gameObject.scene, _looks.stageDim, DimFadeSeconds, () => foe.hitstop);
    }

    private void Pose(float frame)
    {
        float height, lean;
        float ducked = _timing.startup - 2f; // he springs up from this frame on
        if (frame < ducked)
        {
            float t = Mathf.SmoothStep(0f, 1f, (frame + 1f) / (ducked + 1f));
            height = 1f - _looks.windUpSquash * t;
            lean = _looks.lean * t;
        }
        else if (frame < _timing.startup + _timing.active)
        {
            float t = Mathf.Clamp01((frame - ducked) / SpringFrames);
            height = Mathf.Lerp(1f - _looks.windUpSquash, 1f + _looks.riseStretch, t);
            lean = Mathf.Lerp(_looks.lean, -_looks.lean, t);
        }
        else
        {
            float t = (frame - _timing.startup - _timing.active + 1f) / Mathf.Max(1, _timing.recovery);
            float left = 1f - Mathf.SmoothStep(0f, 1f, t);
            height = 1f + _looks.riseStretch * left;
            lean = -_looks.lean * left;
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
        transform.position = me.DrawnPosition + new Vector2(0f, _offsetY);
        int step = Mathf.CeilToInt(StepCount * (frame + 1f) / _timing.active) - 1;
        _renderer.sprite = SwingSteps()[Mathf.Clamp(step, 0, StepCount - 1)];
        float fade = 1f - Mathf.Clamp01((frame - _timing.active) / (float)FadeFrames);
        Color color = _looks.swingColor;
        color.a *= fade;
        _renderer.color = color;
        if (_core == null) return;
        _core.enabled = _renderer.enabled;
        _core.sprite = _renderer.sprite;
        color = _looks.glowColor;
        color.a *= fade * fade; // the core burns out first
        _core.color = color;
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
