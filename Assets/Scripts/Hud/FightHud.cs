using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Everything over the fight's picture that is not a button: both fighters' faces, health, burst and super, the clock, the
/// rounds won, the hits of a combo and short messages. The same on a computer and on a phone; only the places differ (a
/// phone's are in TouchLayout). On a computer it also shows the three attacks on M, which on a phone are on their button.
///
/// The bars of the scene and of Darklings are still there, but not drawn: they go on deciding how full everything is.
/// </summary>
public class FightHud : MonoBehaviour
{
    /// <summary>Over the picture, but below everything the game puts in front of its own bars.</summary>
    private const int Order = -2;
    /// <summary>A computer's screen is at least this big, in the units everything here is measured in.</summary>
    private static readonly Vector2 SmallestScreen = new Vector2(800f, 600f);
    /// <summary>Under the bars at the top of a computer's screen.</summary>
    private const float TopEnds = 62f;
    /// <summary>Below this share the health bar changes its colour.</summary>
    public const float LittleHealth = 0.25f;
    /// <summary>What he lost stays lit this long, and is gone this much later (seconds).</summary>
    private const float TrailStays = 0.45f, TrailFalls = 0.3f;
    private const float ComboStays = 1f;

    /// <summary>What one fighter has on the screen.</summary>
    private class Side
    {
        public int index;
        public Player player;
        public PixelShape faceBox;
        public RawImage face, burstIcon, superIcon;
        public PixelBar health, burst, super;
        public readonly List<PixelShape> wins = new List<PixelShape>();
        public TextMeshProUGUI hits, message;
        public float trail = 1f, trailFrom = 1f, last = 1f, lostAt = -10f, hurtAt = -10f, hitsAt = -10f, messageUntil = -1f;
        public int combo;
    }

    /// <summary>One of the attacks on M (only on a computer).</summary>
    private class Tile
    {
        public HealthPower power;
        public PixelShape box;
        public RawImage icon, way;
        public TextMeshProUGUI key;
    }

    private readonly Side[] _sides = new Side[2];
    private readonly List<Tile> _tiles = new List<Tile>();
    private CyberNetBattleLoader _battle;
    private GameplayManager _fight;
    private PowerUser _user;
    private TouchLook _look;
    private Canvas _canvas;
    private PixelShape _clockBox;
    private TextMeshProUGUI _clock;
    private Vector2Int _screen;
    private bool _phone;
    private float _refusedUntil;
    private HealthPower _refused;

    public Canvas Canvas => _canvas;
    public PixelBar HealthBar(int index) => _sides[index].health;
    public PixelBar BurstBar(int index) => _sides[index].burst;
    public PixelBar SuperBar(int index) => _sides[index].super;
    /// <summary>The message beside a fighter's bars ("" = none).</summary>
    public string Message(int index) => _sides[index] != null && _sides[index].message.enabled ? _sides[index].message.text : "";
    /// <summary>The hits he has landed in a row, as shown ("" = nothing).</summary>
    public string Hits(int index) => _sides[index] != null && _sides[index].hits.enabled ? _sides[index].hits.text : "";
    /// <summary>The marks for won rounds that are lit.</summary>
    public int WinsShown(int index)
    {
        int lit = 0;
        foreach (PixelShape mark in _sides[index].wins)
            if (mark.color.a > 0.9f) lit++;
        return lit;
    }

    /// <summary>Where the bars at the top end, as a share of the screen's height. (On a phone TouchFightCamera frames the picture.)</summary>
    public float TopEndsAt
    {
        get
        {
            float width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
            return 1f - TopEnds * Mathf.Min(width / SmallestScreen.x, height / SmallestScreen.y) / height;
        }
    }

    /// <summary>The fight is ready: from now on these are its bars.</summary>
    /// <param name="user">Whose attacks on M a computer shows.</param>
    public void Begin(CyberNetBattleLoader battle, GameplayManager fight, PowerUser user, Sprite faceOne, Sprite faceTwo, bool oneLooksRight, bool twoLooksRight)
    {
        _battle = battle;
        _fight = fight;
        _user = user;
        _look = TouchLook.Get();
        Build(fight, new[] { faceOne, faceTwo }, new[] { oneLooksRight, twoLooksRight });
        HideOriginals();
        foreach (Side side in _sides)
            if (side.player.PlayerUI != null)
            {
                Side his = side;
                side.player.PlayerUI.Notified += what => Say(his.index, Words(what), _look.line, 1.1f);
            }
        TouchControls.Changed += Arrange;
        Arrange();
    }

    private void OnDestroy()
    {
        TouchControls.Changed -= Arrange;
        if (_canvas != null) Destroy(_canvas.gameObject);
    }

    /// <summary>A short message beside a fighter's bars.</summary>
    public void Say(int index, string words, Color color, float seconds)
    {
        Side side = _sides[index];
        if (side == null) return;
        side.message.text = words;
        side.message.color = color;
        side.message.enabled = true;
        side.messageUntil = Time.time + seconds;
    }

    /// <summary>He pressed M, and this attack doesn't come: why, and its picture turns red.</summary>
    public void Refuse(int index, HealthPower power, string why)
    {
        Say(index, why, _look != null ? _look.danger : HealthPower.RefusedRed, 0.9f);
        _refused = power;
        _refusedUntil = Time.time + 0.5f;
    }

    /// <summary>This attack on M was just refused (for the phone's button).</summary>
    public bool WasRefused(HealthPower power) => power != null && _refused == power && Time.time < _refusedUntil;

    private static string Words(NotificationTypeEnum what) => what switch
    {
        NotificationTypeEnum.SoftKnockdown => "Knockdown",
        _ => Regex.Replace(what.ToString(), "([a-z])([A-Z])", "$1 $2"),
    };

    // ---------------------------------------------------------------- what it shows

    private void LateUpdate()
    {
        if (_canvas == null || _fight == null) return;
        // The dialogue's black strips would cut through the bars.
        _canvas.enabled = !_fight.IsDialogueRunning;
        if (!_phone && (_screen.x != Screen.width || _screen.y != Screen.height)) Arrange();
        PlayerNetwork[] fighters = GameSimulation._players;
        for (int i = 0; i < 2; i++)
            Show(_sides[i], fighters != null && i < fighters.Length ? fighters[i] : null);
        foreach (Tile tile in _tiles)
            if (tile.box.isActiveAndEnabled) Show(tile);
        if (_clock.text != _fight.CountdownText.text) _clock.text = _fight.CountdownText.text;
        // The last ten seconds.
        bool hurry = int.TryParse(_clock.text, out int left) && left <= 10;
        _clock.color = hurry ? Color.Lerp(_look.danger, _look.line, 0.5f + 0.5f * Mathf.Cos(Time.time * 2f * Mathf.PI)) : _look.line;
    }

    private void Show(Side side, PlayerNetwork fighter)
    {
        bool one = side.index == 0;
        Image health = one ? _battle.PlayerOneHealthFill : _battle.PlayerTwoHealthFill, burst = one ? _battle.PlayerOneBurstFill : _battle.PlayerTwoBurstFill;
        float share = health != null ? health.fillAmount : 1f, time = Time.time;

        // What he lost stays lit behind the bar for a moment, then runs out.
        if (share < side.last - 0.0001f)
        {
            if (side.trail <= side.last + 0.0001f) side.trail = side.last;
            side.lostAt = side.hurtAt = time;
            side.trailFrom = side.trail;
        }
        else if (share > side.last) side.trail = share; // a new round
        side.last = share;
        side.trail = Mathf.Max(share, Mathf.Lerp(side.trailFrom, share, (time - side.lostAt - TrailStays) / TrailFalls));

        Color fill = share <= LittleHealth ? _look.healthLow : _look.health;
        if (_battle.HealthLit(side.index, out Color lit)) fill = lit;
        side.health.Show(share, side.trail, fill, _look.lost);
        side.face.color = time - side.hurtAt < 0.12f ? _look.danger : Color.white;

        bool ready = burst != null && burst.fillAmount >= 1f;
        Color yellow = ready ? Color.Lerp(_look.burst, Color.white, 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 6f * Mathf.PI)) : _look.burst;
        side.burst.Show(burst != null ? burst.fillAmount : 0f, ready ? yellow : Color.Lerp(yellow, _look.empty, 0.3f));
        side.burstIcon.color = ready ? yellow : _look.off;

        int most = fighter != null ? Mathf.Max(1, fighter.playerStats.Arcana) : 1;
        float super = fighter != null ? fighter.arcanaGauge / (float)most : 0f;
        side.super.Show(super, _look.super);
        side.superIcon.color = fighter != null && fighter.arcanaGauge >= PlayerStatsSO.ARCANA_MULTIPLIER / 2 ? Color.Lerp(_look.super, Color.white, 0.55f) : _look.off;

        // Every fighter has as many lives as rounds have to be won against him.
        Player other = one ? _fight.PlayerTwo : _fight.PlayerOne;
        int won = Player.FullLives - other.Lives;
        for (int i = 0; i < side.wins.Count; i++)
            side.wins[i].Paint(i < won ? _look.burst : _look.empty, i < won ? Color.white : _look.off);

        // Counted on the one who is hit, shown beside the one who hits.
        PlayerNetwork hurt = fighter != null ? fighter.otherPlayer : null;
        int combo = hurt != null ? hurt.combo : 0;
        if (combo > 1 && combo != side.combo)
        {
            side.hitsAt = time;
            side.hits.text = $"{combo}<size=42%> hits";
        }
        side.combo = combo;
        if (combo > 1 && time - side.hitsAt > 0.2f) side.hitsAt = time - 0.2f; // as long as it goes on
        side.hits.enabled = side.hitsAt > 0f && time - side.hitsAt < ComboStays;
        if (side.hits.enabled) side.hits.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, (time - side.hitsAt) / 0.12f);
        if (side.message.enabled && time >= side.messageUntil) side.message.enabled = false;
    }

    private void Show(Tile tile)
    {
        float left = _user.CooldownLeft(tile.power, Time.time);
        bool pays = _user.SimPlayer != null && tile.power.CanPay(_user.SimPlayer), ready = left <= 0f && pays;
        bool refused = WasRefused(tile.power), now = ready && _user.OnM == tile.power;
        tile.box.Fill(left > 0f ? 1f - left / Mathf.Max(0.01f, tile.power.Cooldown) : 0f, Faded(_look.danger, 0.3f));
        tile.box.Paint(refused ? Faded(_look.danger, 0.8f) : _look.fill, refused ? Color.white : ready ? now ? _look.line : _look.danger : _look.off);
        Color ink = ready || refused ? _look.line : _look.off;
        tile.icon.color = tile.key.color = ink;
        if (tile.way == null) return;
        // Towards him or away from him: that changes when they change sides.
        PlayerNetwork me = _user.SimPlayer;
        bool heIsRight = me == null || me.otherPlayer == null || me.otherPlayer.position.x >= me.position.x, right = heIsRight == tile.power is HarpoonPower;
        tile.way.color = ink;
        tile.way.rectTransform.localRotation = Quaternion.Euler(0f, 0f, right ? -90f : 90f);
    }

    public static Color Faded(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

    // ---------------------------------------------------------------- where it is

    private void Arrange()
    {
        if (_canvas == null) return;
        TouchControls touch = TouchControls.Instance;
        TouchLayout layout = TouchControls.InUse && touch != null && touch.Scene != TouchScene.Platformer ? touch.Layout : null;
        _phone = layout != null;
        _screen = new Vector2Int(Screen.width, Screen.height);
        CanvasScaler scaler = _canvas.GetComponent<CanvasScaler>();
        if (_phone)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            TouchView.SetScale(_canvas, touch.Page.pixelsPerPoint);
            ArrangeForAPhone(layout, touch.Page.pixelsPerPoint);
        }
        else
        {
            // As big as the smallest screen fits into this one, whichever side is the tighter one.
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = SmallestScreen;
            scaler.matchWidthOrHeight = _screen.x * SmallestScreen.y >= _screen.y * SmallestScreen.x ? 1f : 0f;
            ArrangeForAComputer();
        }
        foreach (Tile tile in _tiles) tile.box.gameObject.SetActive(!_phone);
        LateUpdate();
    }

    private void ArrangeForAPhone(TouchLayout layout, float pixelsPerPoint)
    {
        for (int i = 0; i < 2; i++)
        {
            Side side = _sides[i];
            bool one = i == 0;
            TouchView.Put(side.faceBox.rectTransform, one ? layout.FaceOne : layout.FaceTwo);
            TouchView.Put(side.health.rectTransform, one ? layout.HealthOne : layout.HealthTwo);
            PutMeter(side.burst, side.burstIcon, one ? layout.BurstOne : layout.BurstTwo, one, pixelsPerPoint);
            PutMeter(side.super, side.superIcon, one ? layout.SuperOne : layout.SuperTwo, one, pixelsPerPoint);

            Rect marks = one ? layout.WinsOne : layout.WinsTwo;
            for (int mark = 0; mark < side.wins.Count; mark++)
            {
                float size = Mathf.Min(marks.width, marks.height / side.wins.Count - 1f);
                float y = marks.yMax - marks.height * (mark + 0.5f) / side.wins.Count;
                TouchView.Put(side.wins[mark].rectTransform, new Rect(marks.center.x - size * 0.5f, y - size * 0.5f, size, size));
            }
            // Under the bars, against the edge of the screen.
            float top = (layout.Upright ? Mathf.Min(layout.SuperOne.yMin, layout.BarsBottom) : layout.FaceOne.yMin) - 5f, wide = layout.Safe.width * 0.46f;
            float x = one ? layout.Safe.xMin : layout.Safe.xMax - wide;
            TouchView.Put(side.message.rectTransform, new Rect(x, top - 13f, wide, 13f));
            side.message.fontSize = 10.5f;
            TouchView.Put(side.hits.rectTransform, new Rect(x, top - 47f, wide, 32f));
            side.hits.fontSize = 28f;
        }
        TouchView.Put(_clockBox.rectTransform, layout.Clock);
        _clock.fontSize = layout.Clock.height * 0.6f;
    }

    /// <summary>A meter with its icon at the outer end.</summary>
    private static void PutMeter(PixelBar bar, RawImage icon, Rect at, bool one, float pixelsPerPoint)
    {
        float size = HudIcons.Fit(at.height + 4f, pixelsPerPoint), room = size + 3f;
        TouchView.Put(icon.rectTransform, new Rect(one ? at.xMin : at.xMax - size, at.center.y - size * 0.5f, size, size));
        TouchView.Put(bar.rectTransform, new Rect(one ? at.xMin + room : at.xMin, at.y, at.width - room, at.height));
    }

    /// <summary>
    /// The top corners: face, health, burst and the won rounds. The bottom corners: super, and the player's attacks on M.
    /// Everything hangs on its corner; only the health bars get longer on a wide screen.
    /// </summary>
    private void ArrangeForAComputer()
    {
        const float edge = 20f, top = 16f, face = 44f, bars = edge + face + 6f, clock = 38f;
        for (int i = 0; i < 2; i++)
        {
            Side side = _sides[i];
            bool one = i == 0;
            Corner(side.faceBox.rectTransform, one, true, edge, top, face, face);
            Between(side.health.rectTransform, one, bars, clock + 10f, top, 26f);
            Corner(side.burstIcon.rectTransform, one, true, bars, top + 29f, 16f, 16f);
            Corner(side.burst.rectTransform, one, true, bars + 20f, top + 31f, 170f, 13f);
            for (int mark = 0; mark < side.wins.Count; mark++)
                Between(side.wins[mark].rectTransform, one, -1f, clock + 12f + mark * 18f, top + 30f, 14f);
            Corner(side.message.rectTransform, one, true, edge, TopEnds + 6f, 330f, 18f);
            side.message.fontSize = 15f;
            Corner(side.hits.rectTransform, one, true, edge, TopEnds + 28f, 330f, 52f);
            side.hits.fontSize = 46f;
            Corner(side.superIcon.rectTransform, one, false, edge, 14f, 32f, 32f);
            Corner(side.super.rectTransform, one, false, edge + 37f, 18f, 290f, 24f);
        }
        RectTransform box = _clockBox.rectTransform;
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 1f);
        box.pivot = new Vector2(0.5f, 1f);
        box.sizeDelta = new Vector2(2f * clock, 46f);
        box.anchoredPosition = new Vector2(0f, -12f);
        _clock.fontSize = 28f;
        for (int i = 0; i < _tiles.Count; i++) Corner(_tiles[i].box.rectTransform, true, false, edge + i * 54f, 52f, 48f, 48f);
    }

    /// <summary>So far from a corner of the screen: the left ones are player 1's.</summary>
    private static void Corner(RectTransform rect, bool left, bool top, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(left ? 0f : 1f, top ? 1f : 0f);
        rect.anchoredPosition = new Vector2(left ? x : -x, top ? -y : y);
        rect.sizeDelta = new Vector2(width, height);
    }

    /// <summary>At the top, from so far from the edge to so far from the middle. An edge below 0: square, at the middle.</summary>
    private static void Between(RectTransform rect, bool left, float fromEdge, float fromMiddle, float top, float height)
    {
        bool square = fromEdge < 0f;
        rect.pivot = new Vector2(left ? 0f : 1f, 1f);
        rect.anchorMin = new Vector2(left && !square ? 0f : 0.5f, 1f);
        rect.anchorMax = new Vector2(left || square ? 0.5f : 1f, 1f);
        float outer = square ? -fromMiddle - height : fromEdge;
        rect.offsetMin = new Vector2(left ? outer : fromMiddle, -top - height);
        rect.offsetMax = new Vector2(left ? -fromMiddle : -outer, -top);
    }

    // ---------------------------------------------------------------- building

    private void Build(GameplayManager fight, Sprite[] faces, bool[] looksRight)
    {
        _canvas = TouchView.NewCanvas(null, "FightHud_canvas", Order);
        SceneManager.MoveGameObjectToScene(_canvas.gameObject, gameObject.scene);
        Transform root = _canvas.transform;
        PlayerStatsSO stats = fight.PlayerOne.playerStats;
        int stocks = stats != null ? Mathf.Clamp(stats.arcanaLevel, 1, 10) : 1;
        for (int i = 0; i < 2; i++)
        {
            bool one = i == 0;
            string name = one ? " one" : " two";
            Color frame = one ? _look.playerOne : _look.playerTwo;
            var side = new Side { index = i, player = one ? fight.PlayerOne : fight.PlayerTwo };
            side.faceBox = PixelShape.Create(root, "Face" + name, _look.fill, frame, 2f, one ? new Vector4(4f, 0f, 0f, 0f) : new Vector4(0f, 4f, 0f, 0f));
            side.face = Face(side.faceBox.transform, faces[i], looksRight[i] == one);
            side.health = PixelBar.Create(root, "Health" + name, _look.empty, frame, 2f, !one);
            side.burst = PixelBar.Create(root, "Burst" + name, _look.empty, _look.line, 1.5f, !one);
            side.super = PixelBar.Create(root, "Super" + name, _look.empty, _look.line, 1.5f, !one, stocks);
            side.burstIcon = HudIcons.Create(root, HudIcon.Burst, _look.off);
            side.superIcon = HudIcons.Create(root, HudIcon.Super, _look.off);
            for (int win = 0; win < Player.FullLives; win++)
                side.wins.Add(PixelShape.Create(root, "Win" + name, _look.empty, _look.off, 1.5f, Vector4.one * 99f));
            side.hits = Words(root, one, 40f);
            side.message = Words(root, one, 14f);
            _sides[i] = side;
        }
        _clockBox = PixelShape.Create(root, "Clock", _look.fill, _look.line, 2f, new Vector4(0f, 0f, 4f, 4f));
        _clock = _look.Text(_clockBox.transform, "", 18f);
        TouchView.Stretch(_clock.rectTransform);
        AddTiles(root);
    }

    private TextMeshProUGUI Words(Transform root, bool left, float size)
    {
        TextMeshProUGUI words = _look.Text(root, "", size);
        words.alignment = left ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
        words.rectTransform.pivot = new Vector2(left ? 0f : 1f, 0.5f);
        words.outlineWidth = 0.22f; // they stand on the bright city
        words.outlineColor = new Color32(14, 8, 36, 255);
        words.enabled = false;
        return words;
    }

    /// <summary>The head and shoulders out of his standing picture.</summary>
    private static RawImage Face(Transform box, Sprite sprite, bool asDrawn)
    {
        var face = new GameObject("Face", typeof(RectTransform)).AddComponent<RawImage>();
        face.transform.SetParent(box, false);
        face.raycastTarget = false;
        TouchView.Stretch(face.rectTransform, 2f);
        if (sprite == null)
        {
            face.enabled = false;
            return face;
        }
        // His outline in the picture's own pixels. The head is what is in its top quarter.
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (Vector2 v in sprite.vertices)
        {
            min = Vector2.Min(min, v);
            max = Vector2.Max(max, v);
        }
        float tall = max.y - min.y, left = float.MaxValue, right = float.MinValue;
        foreach (Vector2 v in sprite.vertices)
        {
            if (v.y < max.y - tall * 0.25f) continue;
            left = Mathf.Min(left, v.x);
            right = Mathf.Max(right, v.x);
        }
        float unit = sprite.pixelsPerUnit, size = Mathf.Round(tall * unit * 0.46f);
        Vector2 origin = sprite.textureRect.position - sprite.textureRectOffset + sprite.pivot;
        float x = Mathf.Round(origin.x + (left + right) * 0.5f * unit - size * 0.5f), y = Mathf.Round(origin.y + max.y * unit - size + 1f);
        Texture2D texture = sprite.texture;
        var part = new Rect(x / texture.width, y / texture.height, size / texture.width, size / texture.height);
        if (!asDrawn) part = new Rect(part.xMax, part.y, -part.width, part.height);
        face.texture = texture;
        face.uvRect = part;
        return face;
    }

    /// <summary>The attacks on M: their pictures, the key, and which way to hold.</summary>
    private void AddTiles(Transform root)
    {
        if (_user == null || _user.Inventory == null) return;
        foreach (PowerItem item in _user.Inventory.Items)
        {
            if (!(item is HealthPower power)) continue;
            var tile = new Tile { power = power, box = PixelShape.Create(root, "M " + HudIcons.NameOf(power), _look.fill, _look.danger, 2f, new Vector4(3f, 0f, 3f, 0f)) };
            tile.icon = HudIcons.Create(tile.box.transform, HudIcons.Of(power), _look.line);
            Center(tile.icon.rectTransform, new Vector2(0f, 6f), 24f);
            tile.key = _look.Text(tile.box.transform, "M", 11f);
            bool alone = power is VinePower;
            Center(tile.key.rectTransform, new Vector2(alone ? 0f : 6f, -15f), 12f);
            if (!alone)
            {
                tile.way = HudIcons.Create(tile.box.transform, HudIcon.Arrow, _look.line);
                Center(tile.way.rectTransform, new Vector2(-9f, -15f), 12f);
            }
            _tiles.Add(tile);
        }
        _tiles.Sort((a, b) => HudIcons.Of(a.power).CompareTo(HudIcons.Of(b.power)));
    }

    private static void Center(RectTransform rect, Vector2 at, float size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = at;
        rect.sizeDelta = Vector2.one * size;
    }

    // ---------------------------------------------------------------- the bars it replaces

    private void HideOriginals()
    {
        Hide(_battle.PlayerOneHealthFill);
        Hide(_battle.PlayerTwoHealthFill);
        Hide(_battle.PlayerOneBurstFill);
        Hide(_battle.PlayerTwoBurstFill);
        Hide(_fight.RoundClock);
        foreach (Side side in _sides)
            if (side.player.PlayerUI != null) Hide(side.player.PlayerUI.ArcanaSlider);
    }

    private static void Hide(Component piece)
    {
        Canvas canvas = piece != null ? piece.GetComponentInParent<Canvas>(true) : null;
        if (canvas != null) canvas.enabled = false;
    }
}
