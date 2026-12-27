using UnityEngine;

/// <summary>What the drawings of the attacks on M share: parts on the fighters' layer, simple shapes, and pieces that fly off.</summary>
public static class EffectArt
{
    private static Sprite _star, _square, _glow, _ring, _hoop;

    /// <summary>The skin of this fighter (null if he has none).</summary>
    public static FighterSkin SkinOf(PlayerNetwork fighter)
    {
        foreach (FighterSkin skin in Object.FindObjectsByType<FighterSkin>(FindObjectsSortMode.None))
            if (skin.SimPlayer == fighter) return skin;
        return null;
    }

    /// <summary>The size of one of the fighter's pixels in battle units.</summary>
    public static float PixelOf(FighterSkin skin)
    {
        SpriteRenderer drawn = skin != null ? skin.Renderer : null;
        return drawn != null && drawn.sprite != null ? Mathf.Abs(drawn.transform.lossyScale.x) / drawn.sprite.pixelsPerUnit : 0.8f;
    }

    /// <summary>A new object next to the fighter: in his scene, and on the layer the fight's camera draws.</summary>
    public static T New<T>(string name, PowerUser owner) where T : Component
    {
        var go = new GameObject(name);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
        if (owner.Skin != null && owner.Skin.Renderer != null) go.layer = owner.Skin.Renderer.gameObject.layer;
        return go.AddComponent<T>();
    }

    /// <summary>One drawing of an effect, this many places in front of (or behind) the fighters. Switched off at first.</summary>
    public static SpriteRenderer Part(Component parent, string name, Sprite sprite, FighterSkin skin, int order)
    {
        var go = new GameObject(name) { layer = parent.gameObject.layer };
        go.transform.SetParent(parent.transform, false);
        var part = go.AddComponent<SpriteRenderer>();
        part.sprite = sprite;
        SpriteRenderer fighter = skin != null ? skin.Renderer : null;
        part.sortingLayerID = fighter != null ? fighter.sortingLayerID : 0;
        part.sortingOrder = (fighter != null ? fighter.sortingOrder : 100) + order;
        part.enabled = false;
        return part;
    }

    /// <summary>A piece of a drawing, one unit for each of its pixels, held at the middle of its lower edge.</summary>
    public static Sprite Slice(Texture2D drawing, Rect pixels)
    {
        drawing.filterMode = FilterMode.Point;
        return Sprite.Create(drawing, pixels, new Vector2(0.5f, 0f), 1f, 0, SpriteMeshType.FullRect);
    }

    /// <summary>A star of eight long and short points, one unit across.</summary>
    public static Sprite Star() => _star != null ? _star : _star = Draw(48, (x, y) =>
    {
        float turn = Mathf.Atan2(y, x) / (Mathf.PI / 4f), off = Mathf.Abs(turn - Mathf.Round(turn)) * 2f;
        bool longOne = (Mathf.RoundToInt(turn) & 1) == 0;
        return Mathf.Sqrt(x * x + y * y) <= Mathf.Lerp(longOne ? 1f : 0.62f, 0.24f, Mathf.Pow(off, 0.55f)) ? 1f : 0f;
    });

    public static Sprite Square() => _square != null ? _square : _square = Draw(1, (x, y) => 1f);

    /// <summary>One unit wide and high: bright along the middle, nothing left at the upper and lower edge.</summary>
    public static Sprite Glow() => _glow != null ? _glow : _glow = Draw(13, (x, y) => (1f - Mathf.Abs(y)) * (1f - Mathf.Abs(y)));

    /// <summary>A circle with a bright edge and a second one inside, one unit across. Drawn flat it lies on the floor.</summary>
    public static Sprite Ring() => _ring != null ? _ring : _ring = Draw(41, (x, y) =>
    {
        float r = Mathf.Sqrt(x * x + y * y);
        return r > 1f ? 0f : r > 0.86f ? 1f : r > 0.52f && r < 0.62f ? 0.75f : 0.28f;
    });

    /// <summary>Only the edge of a circle, one unit across: a shock wave.</summary>
    public static Sprite Hoop() => _hoop != null ? _hoop : _hoop = Draw(65, (x, y) =>
    {
        float r = Mathf.Sqrt(x * x + y * y);
        return r > 1f || r < 0.8f ? 0f : Mathf.InverseLerp(0.8f, 0.94f, r);
    });

    /// <param name="alpha">How solid each point is, from -1 to 1 both ways.</param>
    private static Sprite Draw(int size, System.Func<float, float, float> alpha)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float c = Mathf.Max(0.5f, (size - 1) / 2f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, size == 1 ? 1f : alpha((x - c) / c, (y - c) / c)));
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
    }
}

/// <summary>A red shock wave that runs over the floor and fades.</summary>
public class ShockWave : MonoBehaviour
{
    private SpriteRenderer _wave;
    private Color _color;
    private float _age, _frames, _from, _to;

    /// <param name="from">How wide it is at first, and at the end (battle units).</param>
    /// <param name="order">In front of (or behind) the fighters.</param>
    public static ShockWave Spawn(PowerUser owner, float x, float from, float to, float frames, Color color, int order)
    {
        var shock = EffectArt.New<ShockWave>("Shock wave", owner);
        shock._wave = EffectArt.Part(shock, "Wave", EffectArt.Hoop(), owner.Skin, order);
        shock._wave.enabled = true;
        shock._color = color;
        shock._frames = frames;
        (shock._from, shock._to) = (from, to);
        shock.transform.position = new Vector3(x, (float)DemonicsPhysics.GROUND_POINT + 0.6f, 0f);
        shock.Update();
        return shock;
    }

    private void Update()
    {
        _age += FightClock.Main.Frames;
        if (_age >= _frames)
        {
            Destroy(gameObject);
            return;
        }
        float time = _age / _frames, open = Mathf.Lerp(_from, _to, 1f - (1f - time) * (1f - time));
        _wave.transform.localScale = new Vector3(open, open * 0.2f, 1f);
        Color color = Color.Lerp(Color.white, _color, time * 3f);
        color.a = 1f - time * time;
        _wave.color = color;
    }
}

/// <summary>Square pieces that fly off, fall, and are gone after a moment: earth, torn vines, bits of the truck.</summary>
public class PixelBurst : MonoBehaviour
{
    private static readonly Color[] Reds = { new Color32(255, 92, 72, 255), new Color32(206, 34, 44, 255), new Color32(150, 18, 36, 255), new Color32(60, 14, 30, 255) };

    private SpriteRenderer[] _pieces;
    private Vector2[] _speeds;
    private float _age, _frames, _fall, _floor;

    /// <param name="area">Where they start: anywhere in this box.</param>
    /// <param name="up">How fast they fly up at most, and to the sides (battle units a frame).</param>
    /// <param name="fall">How much faster they fall every frame. Below 0 they rise.</param>
    public static PixelBurst Spawn(PowerUser owner, Rect area, int count, Vector2 side, Vector2 up, float fall, float frames, float size, int order = 6)
    {
        var burst = EffectArt.New<PixelBurst>("Pieces", owner);
        burst._pieces = new SpriteRenderer[count];
        burst._speeds = new Vector2[count];
        burst._frames = frames;
        burst._fall = fall;
        burst._floor = (float)DemonicsPhysics.GROUND_POINT;
        for (int i = 0; i < count; i++)
        {
            SpriteRenderer piece = EffectArt.Part(burst, "Piece", EffectArt.Square(), owner.Skin, order);
            piece.enabled = true;
            piece.color = Reds[Random.Range(0, Reds.Length)];
            piece.transform.position = new Vector3(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax), 0f);
            piece.transform.localScale = Vector3.one * (size * Random.Range(1, 4));
            burst._pieces[i] = piece;
            burst._speeds[i] = new Vector2(Random.Range(side.x, side.y), Random.Range(up.x, up.y));
        }
        return burst;
    }

    private void Update()
    {
        float frames = FightClock.Main.Frames;
        _age += frames;
        if (_age >= _frames)
        {
            Destroy(gameObject);
            return;
        }
        float left = 1f - _age / _frames;
        for (int i = 0; i < _pieces.Length; i++)
        {
            Transform t = _pieces[i].transform;
            _speeds[i].y -= _fall * frames;
            Vector3 at = t.position + (Vector3)(_speeds[i] * frames);
            if (at.y < _floor && _speeds[i].y < 0f)
            {
                at.y = _floor;
                _speeds[i] = new Vector2(_speeds[i].x * 0.5f, 0f);
            }
            t.position = at;
            Color color = _pieces[i].color;
            color.a = Mathf.Clamp01(left * 2.5f);
            _pieces[i].color = color;
        }
    }
}
