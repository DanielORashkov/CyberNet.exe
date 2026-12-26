using UnityEngine;

/// <summary>
/// What the harpoon looks like: steel with barbs on a chain, drawn in pixels as big as the fighters'. He holds it back while
/// he winds up (it glints just before he throws), it flies out with the chain behind it, sticks in the one it hits with a
/// flash, and stays in him until he is off the hook. After a miss the chain pulls it back.
/// Only looks: it follows the harpoon in the Darklings simulation (HarpoonThrow), and fades as soon as nobody holds it and
/// nobody hangs on it, whatever ended it.
/// </summary>
[DefaultExecutionOrder(130)] // after both fighters are drawn
public class HarpoonLine : MonoBehaviour
{
    private const int FadeFrames = 10, GlintFrames = 7, FlashFrames = 13, TrailEveryFrames = 2, DustEveryFrames = 4;
    private const float DimFadeSeconds = 0.35f;

    // k = black, w s d = light to dark steel, r R = red. Drawn pointing right.
    private static readonly string[] HeadPixels =
    {
        "...........kkk..........",
        "...........kwwkk........",
        ".kkk........kswwkkk.....",
        "kwssk.kkkkkkkkswwwwkkk..",
        "kskkrRRRRrrrrrsssswwwwkk",
        "kdddk.kkkkkkkkdddssskkk.",
        ".kkk........kdsskkk.....",
        "...........kddkk........",
        "...........kkk..........",
    };
    private static readonly string[] ChainPixels =
    {
        ".kkkkk..",
        "kswwsdkk",
        "kd...dsw",
        "ksssddkk",
        ".kkkkk..",
    };
    private static Sprite _headSprite, _chainSprite, _flashSprite, _glowSprite;

    private PowerUser _user;
    private HarpoonPower _power;
    private HarpoonThrow _harpoon;
    private SpriteRenderer _head, _chain, _glow, _flash;
    /// <summary>The size of one of the fighter's pixels in battle units.</summary>
    private float _pixel = 0.8f;
    private float _reach, _back, _fade, _flashTime = FlashFrames, _trail, _dust;
    private bool _hooked, _over;
    private Vector2 _hand, _point;

    /// <summary>For tests: the harpoon itself, its chain, and where its point is drawn.</summary>
    public SpriteRenderer Head => _head;
    public SpriteRenderer Chain => _chain;
    public Vector2 Point => _point;
    public HarpoonThrow Harpoon => _harpoon;
    /// <summary>Nobody has it any more: it is only fading.</summary>
    public bool Over => _over;

    public static HarpoonLine Spawn(PowerUser owner, HarpoonPower power, HarpoonThrow harpoon)
    {
        var go = new GameObject("Harpoon");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
        var line = go.AddComponent<HarpoonLine>();
        line._user = owner;
        line._power = power;
        line._harpoon = harpoon;
        SpriteRenderer skin = owner.Skin != null ? owner.Skin.Renderer : null;
        if (skin != null && skin.sprite != null)
        {
            go.layer = skin.gameObject.layer; // the camera that draws the fighters
            line._pixel = Mathf.Abs(skin.transform.lossyScale.y) / skin.sprite.pixelsPerUnit;
        }
        line._glow = line.Part("Glow", GlowSprite(), skin, 3);
        line._chain = line.Part("Chain", ChainSprite(), skin, 4);
        line._chain.drawMode = SpriteDrawMode.Tiled;
        line._head = line.Part("Head", HeadSprite(), skin, 5);
        line._flash = line.Part("Flash", FlashSprite(), skin, 6);
        line.LateUpdate();
        return line;
    }

    private SpriteRenderer Part(string partName, Sprite sprite, SpriteRenderer skin, int order)
    {
        var go = new GameObject(partName) { layer = gameObject.layer };
        go.transform.SetParent(transform, false);
        var part = go.AddComponent<SpriteRenderer>();
        part.sprite = sprite;
        part.sortingLayerID = skin != null ? skin.sortingLayerID : 0;
        part.sortingOrder = (skin != null ? skin.sortingOrder : 100) + order;
        part.enabled = false;
        return part;
    }

    private void LateUpdate()
    {
        PlayerNetwork me = _user != null ? _user.SimPlayer : null, foe = me?.otherPlayer;
        if (foe == null)
        {
            Destroy(gameObject);
            return;
        }
        float frames = FightClock.Main.Frames;
        bool throwing = me.state == HarpoonState.Name && me.harpoon == _harpoon;
        bool hanging = foe.state == HookedState.Name && foe.hook == _harpoon;
        if (!hanging && (_hooked || !throwing)) _over = true;
        if (_over)
        {
            _fade += frames;
            if (_fade >= FadeFrames)
            {
                Destroy(gameObject);
                return;
            }
            _point += Vector2.down * (_fade * 0.12f * frames); // it drops
        }
        else
        {
            if (throwing && _user.Skin != null) _user.Skin.ShowAction(_power.DisplayName, 0.1f);
            _hand = me.DrawnPosition + HandNow(me);
            if (hanging)
            {
                if (!_hooked) Impact(me, foe);
                Hang(foe, frames);
            }
            else if (_harpoon.phase == HarpoonPhase.WindUp) Hold(me);
            else if (_harpoon.phase == HarpoonPhase.Flying) Fly(me, frames);
            else Return(frames);
        }
        Draw();
        Flash(frames);
    }

    /// <summary>
    /// Where he holds the chain: in front of him as he throws, and back at his chest when he yanks it, as his drawing does.
    /// </summary>
    private Vector2 HandNow(PlayerNetwork me)
    {
        Vector2 thrown = _power.Move.hand, pulled = new Vector2(1f, thrown.y - 4f);
        float back = 0f;
        if (_harpoon.phase == HarpoonPhase.Pulling)
        {
            float time = _harpoon.frame / Mathf.Max(1f, _harpoon.pullFrames);
            back = me.state == HarpoonState.Name ? Mathf.SmoothStep(0f, 1f, time / 0.3f) : 0.5f;
        }
        Vector2 hand = Vector2.Lerp(thrown, pulled, back);
        return new Vector2(hand.x * _harpoon.direction, hand.y);
    }

    /// <summary>In his fist, drawn further and further back.</summary>
    private void Hold(PlayerNetwork me)
    {
        float wound = Mathf.SmoothStep(0f, 1f, _harpoon.frame / Mathf.Max(1f, _power.Move.windUp * 0.7f));
        _point = me.DrawnPosition + new Vector2(Mathf.Lerp(12f, -1f, wound) * _harpoon.direction, _power.Move.hand.y - 3f * wound);
        _hand = _point + Vector2.left * (HeadLength * _harpoon.direction); // no chain yet
        int left = _power.Move.windUp - _harpoon.frame;
        if (left > GlintFrames) return;
        _flash.enabled = true; // it glints: now it comes
        _flash.transform.position = _point;
        _flash.transform.localScale = Vector3.one * (9f * Mathf.Sin(Mathf.PI * (1f - left / (GlintFrames + 1f))));
        _flash.transform.rotation = Quaternion.Euler(0f, 0f, 12f * left);
        _flash.color = Color.white;
    }

    private void Fly(PlayerNetwork me, float frames)
    {
        _reach = Mathf.Max(_reach, _power.Move.hand.x);
        // One frame at a time, also when the screen shows more pictures than that. (A little faster than it flies, to keep up.)
        _reach = Mathf.MoveTowards(_reach, (float)_harpoon.reach, _power.Move.speed / FightTiming.FramesPerSecond * frames * 1.3f);
        _point = me.DrawnPosition + new Vector2(_reach * _harpoon.direction, _power.Move.hand.y);
        _back = _reach;
        _trail += frames;
        if (_trail < TrailEveryFrames) return;
        _trail = 0f;
        Color glow = _power.Look.glow;
        glow.a = 0.55f;
        Afterimage.Spawn(_head, glow, 0.14f);
    }

    /// <summary>The chain takes it back before he is ready again.</summary>
    private void Return(float frames)
    {
        float time = Mathf.Clamp01(_harpoon.frame / (_power.Move.missRecovery * 0.8f));
        float reach = Mathf.Lerp(_back, 0f, time * time);
        _point = new Vector2(_hand.x + Mathf.Max(0f, reach - _power.Move.hand.x) * _harpoon.direction, _hand.y);
        if (time >= 1f) _fade = Mathf.Min(FadeFrames - 1f, _fade + frames);
    }

    /// <summary>Its point sticks in his chest, and goes where he goes.</summary>
    private void Hang(PlayerNetwork foe, float frames)
    {
        Vector2 body = foe.DrawnPosition;
        _point = body + new Vector2(0f, Mathf.Min(_power.Move.hand.y, (float)foe.hurtbox.size.y * 0.6f));
        if (foe.hitstop) return;
        bool fast = _harpoon.phase == HarpoonPhase.Pulling && _harpoon.frame > 1 && _harpoon.frame < _harpoon.pullFrames - 1;
        _dust += frames;
        if (!fast || _dust < DustEveryFrames) return;
        _dust = 0f; // he is dragged over the floor
        foe.SetParticle("Dash", new DemonVector2(foe.position.x, DemonicsPhysics.GROUND_POINT), new Vector2(-90, -90 * _harpoon.direction));
        FighterSkin skin = SkinOf(foe);
        if (skin == null) return;
        Color glow = _power.Look.glow;
        glow.a = 0.35f;
        Afterimage.Spawn(skin.Renderer, glow);
    }

    private FighterSkin _foeSkin;

    private FighterSkin SkinOf(PlayerNetwork fighter)
    {
        if (_foeSkin == null)
            foreach (FighterSkin skin in FindObjectsByType<FighterSkin>(FindObjectsSortMode.None))
                if (skin.SimPlayer == fighter) _foeSkin = skin;
        return _foeSkin;
    }

    private void Impact(PlayerNetwork me, PlayerNetwork foe)
    {
        _hooked = true;
        _flashTime = 0f;
        _flash.transform.position = new Vector2((float)foe.hurtPosition.x, (float)foe.hurtPosition.y);
        if (_power.Look.stageDim > 0f)
            StageDim.Play(gameObject.scene, _power.Look.stageDim, DimFadeSeconds, () => foe.hitstop && foe.state == HookedState.Name);
    }

    /// <summary>The flash of the hit goes on during the impact freeze: it is what the freeze is there for.</summary>
    private void Flash(float frames)
    {
        if (_flashTime >= FlashFrames)
        {
            if (_harpoon.phase != HarpoonPhase.WindUp || _over) _flash.enabled = false;
            return;
        }
        float time = _flashTime / FlashFrames;
        _flash.enabled = true;
        _flash.transform.localScale = Vector3.one * Mathf.Lerp(26f, 46f, Mathf.Sqrt(time));
        _flash.transform.rotation = Quaternion.Euler(0f, 0f, 22f * time);
        Color color = Color.Lerp(Color.white, _power.Look.glow, time * 1.6f);
        color.a = 1f - time * time;
        _flash.color = color;
        _flashTime += frames;
    }

    private float HeadLength => HeadPixels[0].Length * _pixel;

    /// <summary>The harpoon with its point at _point, and the chain from his hand to its end.</summary>
    private void Draw()
    {
        float alpha = 1f - _fade / FadeFrames;
        Vector2 along = _point - _hand;
        // Too close together to tell a direction from: straight ahead.
        Vector2 ahead = along.magnitude > HeadLength ? along.normalized : new Vector2(_harpoon.direction, 0f);
        Quaternion turned = Quaternion.Euler(0f, 0f, Mathf.Atan2(ahead.y, ahead.x) * Mathf.Rad2Deg);
        _head.enabled = true;
        _head.flipY = ahead.x < 0f; // the light always comes from above
        _head.color = new Color(1f, 1f, 1f, alpha);
        _head.transform.SetPositionAndRotation(_point - ahead * (HeadLength * 0.5f), turned);
        _head.transform.localScale = Vector3.one * _pixel;

        float length = Vector2.Dot(along, ahead) - HeadLength + 2f * _pixel;
        _chain.enabled = _glow.enabled = length > _pixel;
        if (!_chain.enabled) return;
        Vector2 middle = _hand + ahead * (length * 0.5f);
        _chain.color = new Color(1f, 1f, 1f, alpha);
        _chain.transform.SetPositionAndRotation(middle, turned);
        _chain.transform.localScale = Vector3.one * _pixel;
        _chain.size = new Vector2(length / _pixel, ChainPixels.Length);
        Color glow = _power.Look.glow;
        glow.a = 0.7f * alpha;
        _glow.color = glow;
        _glow.transform.SetPositionAndRotation(middle, turned);
        _glow.transform.localScale = new Vector3(length, (ChainPixels.Length + 8) * _pixel, 1f);
    }

    // ---------------------------------------------------------------- the drawings

    private static Sprite HeadSprite() => _headSprite != null ? _headSprite : _headSprite = Pixels(HeadPixels);
    private static Sprite ChainSprite() => _chainSprite != null ? _chainSprite : _chainSprite = Pixels(ChainPixels);

    /// <summary>One pixel of the drawing is one unit; what draws it scales it to the fighter's pixels.</summary>
    private static Sprite Pixels(string[] rows)
    {
        int width = rows[0].Length, height = rows.Length;
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                tex.SetPixel(x, height - 1 - y, ColorOf(rows[y][x]));
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
    }

    private static Color ColorOf(char pixel)
    {
        switch (pixel)
        {
            case 'k': return new Color32(16, 12, 24, 255);
            case 'w': return new Color32(236, 242, 250, 255);
            case 's': return new Color32(160, 176, 200, 255);
            case 'd': return new Color32(92, 104, 134, 255);
            case 'r': return new Color32(190, 30, 44, 255);
            case 'R': return new Color32(255, 92, 72, 255);
            default: return Color.clear;
        }
    }

    /// <summary>One unit wide and high: bright in the middle, nothing left at the upper and lower edge.</summary>
    private static Sprite GlowSprite()
    {
        if (_glowSprite != null) return _glowSprite;
        const int height = 13;
        var tex = new Texture2D(height, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < height; y++)
        {
            float edge = 1f - Mathf.Abs(y - (height - 1) / 2f) / (height / 2f);
            for (int x = 0; x < height; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge * edge));
        }
        tex.Apply();
        return _glowSprite = Sprite.Create(tex, new Rect(0, 0, height, height), new Vector2(0.5f, 0.5f), height, 0, SpriteMeshType.FullRect);
    }

    /// <summary>A star of eight long and short points, one unit across.</summary>
    private static Sprite FlashSprite()
    {
        if (_flashSprite != null) return _flashSprite;
        const int size = 48;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float c = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float turn = Mathf.Atan2(dy, dx) / (Mathf.PI / 4f), off = Mathf.Abs(turn - Mathf.Round(turn)) * 2f;
                bool longOne = (Mathf.RoundToInt(turn) & 1) == 0;
                float edge = Mathf.Lerp(longOne ? 1f : 0.62f, 0.24f, Mathf.Pow(off, 0.55f));
                tex.SetPixel(x, y, Mathf.Sqrt(dx * dx + dy * dy) <= edge ? Color.white : Color.clear);
            }
        tex.Apply();
        return _flashSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
