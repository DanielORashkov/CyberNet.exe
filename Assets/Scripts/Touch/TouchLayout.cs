using System.Collections.Generic;
using UnityEngine;

/// <summary>What the player can press on the screen. (The stick is not a button.)</summary>
public enum TouchButton { Light, Medium, Heavy, Grab, Super, Burst, Left, Right, Jump, Pause, Harpoon }

/// <summary>
/// What is being played: every part of the game shows only the buttons it needs. Nothing = the fight with a menu over it,
/// or while it loads.
/// </summary>
public enum TouchScene { Nothing, Platformer, Intro, Fight }

/// <summary>
/// Where everything goes on a phone or tablet: the buttons, the stick, the picture of the game and the bars.
/// Worked out from the shape of the screen only, so it can be tested for any phone without one.
///
/// Lengths are points: CSS pixels, about 1/160 inch on every phone (a fingertip covers about 45 of them). The origin is the
/// bottom-left corner of the screen. The insets are what the notch, the rounded corners and the home bar take away.
///
/// The controls always get the bottom of the screen, and the picture is lifted above them: FloorLine is where the
/// fighters' feet are, so no button ever covers a fighter. The health bars go to the top. On its side a phone has little
/// height, so the other two meters go between the thumbs. Held upright it has height to spare: the bars, the picture and
/// the controls sit below each other, with the controls where the thumbs are.
/// </summary>
public class TouchLayout
{
    /// <summary>Smallest and largest button of the fight, and the free space between two buttons.</summary>
    public const float SmallestButton = 48f, LargestButton = 78f, Gap = 7f;
    /// <summary>Free space between a control and the edge of the screen.</summary>
    public const float Edge = 10f;
    /// <summary>A finger that lands this far outside of a button still means it (the nearest button wins).</summary>
    public const float Reach = 14f;
    /// <summary>Battle units above the floor that must fit below the bars: the top of a normal jump.</summary>
    public const float JumpRoom = 75f;
    /// <summary>Battle units of background there are above the floor of the fight.</summary>
    public const float SkyAboveFloor = 116f;
    /// <summary>Battle units across that must fit when the fighters are as far apart as they can be, and when they are close.</summary>
    public const float WidestFight = 256f, ClosestFight = 150f;
    /// <summary>Close to each other the fighters are drawn at most this much bigger than far apart, or this many points per battle unit.</summary>
    private const float MostZoom = 1.35f, MostZoomScale = 2.6f;

    public TouchScene Scene { get; }
    public float Width { get; }
    public float Height { get; }
    /// <summary>Taller than wide: the picture on top, the controls below it.</summary>
    public bool Upright => Height > Width;
    /// <summary>The part of the screen that no notch, corner or home bar takes away.</summary>
    public Rect Safe { get; }

    public IReadOnlyDictionary<TouchButton, Rect> Buttons => _buttons;
    private readonly Dictionary<TouchButton, Rect> _buttons = new Dictionary<TouchButton, Rect>();

    public bool HasStick => Scene == TouchScene.Fight;
    public Vector2 StickHome { get; private set; }
    /// <summary>How far the thumb travels from the middle to the rim, and how big the stick is drawn.</summary>
    public float StickRadius { get; private set; }
    public float StickSize { get; private set; }
    /// <summary>A thumb that lands anywhere in here takes the stick.</summary>
    public Rect StickArea { get; private set; }

    /// <summary>The top of the highest control at the bottom of the screen.</summary>
    public float ControlsTop { get; private set; }
    /// <summary>Where the floor of the fight, or the lowest ground of the platformer, is on the screen.</summary>
    public float FloorLine { get; private set; }

    // ---- the fight's picture and bars
    /// <summary>The bottom of the bars at the top: the fighters stay below it.</summary>
    public float BarsBottom { get; private set; }
    /// <summary>Points per battle unit when the fighters are far apart, and when they are close.</summary>
    public float FarScale { get; private set; }
    public float CloseScale { get; private set; }
    public Rect HealthOne { get; private set; }
    public Rect HealthTwo { get; private set; }
    public Rect BurstOne { get; private set; }
    public Rect BurstTwo { get; private set; }
    public Rect SuperOne { get; private set; }
    public Rect SuperTwo { get; private set; }
    /// <summary>The fighters' faces, in the corners.</summary>
    public Rect FaceOne { get; private set; }
    public Rect FaceTwo { get; private set; }
    public Rect Clock { get; private set; }
    /// <summary>The score: a mark for each round won, on both sides of the clock.</summary>
    public Rect WinsOne { get; private set; }
    public Rect WinsTwo { get; private set; }

    // ---- the platformer's picture
    /// <summary>Points per level unit.</summary>
    public float LevelScale { get; private set; }

    /// <param name="level">The platformer's level (only needed for its scene).</param>
    public TouchLayout(TouchScene scene, float width, float height, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f, LevelSize? level = null)
    {
        Scene = scene;
        Width = Mathf.Max(1f, width);
        Height = Mathf.Max(1f, height);
        // An inset already keeps clear of the edge, so only little is added to it.
        Safe = Rect.MinMaxRect(
            Mathf.Max(left, 0f) + Edge * (left > 0f ? 0.4f : 1f), Mathf.Max(bottom, 0f) + Edge * (bottom > 0f ? 0.2f : 1f),
            Width - Mathf.Max(right, 0f) - Edge * (right > 0f ? 0.4f : 1f), Height - Mathf.Max(top, 0f) - Edge * (top > 0f ? 0.2f : 0.8f));
        ControlsTop = FloorLine = Safe.yMin;
        if (scene == TouchScene.Platformer) LayOutPlatformer(level ?? LevelSize.Usual);
        else LayOutFight();
    }

    /// <summary>The button meant by a finger that lands here: the nearest one within reach.</summary>
    public bool ButtonAt(Vector2 point, out TouchButton button) => ButtonAt(point, Reach, out button);

    public bool ButtonAt(Vector2 point, float reach, out TouchButton button)
    {
        button = default;
        float best = float.MaxValue;
        foreach (KeyValuePair<TouchButton, Rect> b in _buttons)
        {
            float distance = Distance(b.Value, point);
            if (distance > reach || distance >= best) continue;
            best = distance;
            button = b.Key;
        }
        return best < float.MaxValue;
    }

    /// <summary>How far a point is outside of a rectangle (0 = in it).</summary>
    public static float Distance(Rect rect, Vector2 point)
    {
        float x = Mathf.Max(rect.xMin - point.x, 0f, point.x - rect.xMax);
        float y = Mathf.Max(rect.yMin - point.y, 0f, point.y - rect.yMax);
        return Mathf.Sqrt(x * x + y * y);
    }

    // ---------------------------------------------------------------- fight

    private void LayOutFight()
    {
        // On its side the height is scarce: the two rows of buttons get about a third of it. Upright the width is.
        float size = Upright
            ? Mathf.Min(LargestButton, (Safe.width - 3f * Gap) / 5.35f)
            : Mathf.Min(LargestButton, (Height - Safe.yMin) * 0.163f, (Safe.width - 3f * Gap) / 7.5f);
        size = Mathf.Max(size, SmallestButton);
        float block = 2f * size + Gap;

        LayOutTop();

        // Upright there is room below the controls too: they go up to where the thumbs of the hands holding the phone are.
        float spare = 0f;
        if (Upright)
        {
            float picture = SkyAboveFloor * (Width / WidestFight);
            spare = Mathf.Max(0f, BarsBottom - picture - (Safe.yMin + block + Gap + BurstHeight(size) + 2f * Gap));
        }
        float bottom = Safe.yMin + Mathf.Min(spare * 0.4f, 200f);

        // The keyboard's two rows: I O above K L, with J beside them. Above J is the harpoon (M). The burst (P) stands apart.
        float right = Safe.xMax;
        for (int column = 0; column < 3; column++)
        {
            float x = right - (3 - column) * size - (2 - column) * Gap;
            _buttons[TouchButton.Light + column] = new Rect(x, bottom, size, size);
            _buttons[column == 0 ? TouchButton.Harpoon : column == 1 ? TouchButton.Grab : TouchButton.Super] = new Rect(x, bottom + size + Gap, size, size);
        }
        float left = right - 3f * size - 2f * Gap;
        Rect burst = Upright
            ? new Rect(left, bottom + block + Gap, 3f * size + 2f * Gap, BurstHeight(size))
            : new Rect(left - Gap - size, bottom + (block - size) * 0.5f, size, size);
        _buttons[TouchButton.Burst] = burst;

        StickSize = block;
        StickRadius = block * 0.37f;
        StickHome = new Vector2(Safe.xMin + block * 0.5f, bottom + block * 0.5f);
        ControlsTop = Upright ? burst.yMax : bottom + block;
        StickArea = Rect.MinMaxRect(0f, 0f, Mathf.Min(burst.xMin - Gap, Width * 0.5f), Upright ? ControlsTop + size : BarsBottom - Gap);

        FloorLine = ControlsTop + 6f + spare * 0.25f;
        float above = BarsBottom - FloorLine;
        FarScale = Mathf.Min(above / JumpRoom, Width / WidestFight);
        CloseScale = Mathf.Min(above / JumpRoom, Width / ClosestFight, Mathf.Max(FarScale * MostZoom, MostZoomScale));
        CloseScale = Mathf.Max(CloseScale, FarScale);

        LayOutMeters(size, burst.xMin);
        if (Scene != TouchScene.Fight) _buttons.Clear(); // the dialogue and the menus: the same picture, no buttons
    }

    /// <summary>Upright the burst is a wide button above the others, and a little lower than they are.</summary>
    private static float BurstHeight(float size) => Mathf.Max(SmallestButton, size * 0.8f);

    /// <summary>The health bars in the top corners, the clock between them, the pause button beside it (upright: below it).</summary>
    private void LayOutTop()
    {
        float row = Mathf.Clamp((Upright ? Width : Height) * 0.072f, 28f, 42f), clock = row * 1.9f, pause = row + 4f;
        float middle = Safe.center.x;
        Clock = new Rect(middle - clock * 0.5f, Safe.yMax - row, clock, row);
        WinsOne = new Rect(Clock.xMin - 3f - WinsWidth, Clock.yMin, WinsWidth, row);
        if (Upright)
        {
            // The face is as tall as the health and the burst beside it.
            float health = row * 0.66f, face = health + MeterGap + health * 0.66f, begins = Safe.xMin + face + FaceGap;
            FaceOne = new Rect(Safe.xMin, Safe.yMax - face, face, face);
            HealthOne = new Rect(begins, Safe.yMax - health, WinsOne.xMin - 3f - begins, health);
            _buttons[TouchButton.Pause] = new Rect(middle - pause * 0.5f, Clock.yMin - Gap - pause, pause, pause);
        }
        else
        {
            float health = row * 0.74f, begins = Safe.xMin + row + FaceGap, pauseBegins = Clock.xMax + 3f + WinsWidth + Gap;
            float room = Safe.xMax - pauseBegins - pause - 2f * Gap; // beside the pause button, which only one side has
            FaceOne = new Rect(Safe.xMin, Clock.yMin, row, row);
            HealthOne = new Rect(begins, Clock.center.y - health * 0.5f, Mathf.Min(Width * 0.31f, room) - row - FaceGap, health);
            _buttons[TouchButton.Pause] = new Rect(pauseBegins, Safe.yMax - pause, pause, pause);
        }
        FaceTwo = Mirrored(FaceOne, middle);
        WinsTwo = Mirrored(WinsOne, middle);
        HealthTwo = Mirrored(HealthOne, middle);
        // Upright the pause button hangs lowest, below the clock.
        BarsBottom = Mathf.Min(_buttons[TouchButton.Pause].yMin, HealthOne.yMin - (Upright ? 2f * (MeterGap + MeterHeight) : 0f)) - 2f;
    }

    /// <summary>Burst and super. Upright: under the health bars. On its side: between the thumbs, right below the fighters.</summary>
    private void LayOutMeters(float size, float buttonsBegin)
    {
        float middle = Safe.center.x;
        if (Upright)
        {
            float thin = MeterHeight;
            BurstOne = new Rect(HealthOne.x, HealthOne.y - MeterGap - thin, HealthOne.width, thin);
            SuperOne = new Rect(FaceOne.x, BurstOne.y - MeterGap - thin, HealthOne.xMax - FaceOne.x, thin);
        }
        else
        {
            float from = StickHome.x + StickSize * 0.5f + 2f * Gap, to = buttonsBegin - 2f * Gap;
            middle = (from + to) * 0.5f;
            float width = Mathf.Clamp((to - from - 3f * Gap) * 0.5f, 40f, 240f), thin = Mathf.Clamp(size * 0.38f, 18f, 26f);
            BurstOne = new Rect(middle - 1.5f * Gap - width, ControlsTop - thin, width, thin);
            SuperOne = new Rect(BurstOne.x, BurstOne.y - MeterGap - thin, width, thin);
        }
        BurstTwo = Mirrored(BurstOne, middle);
        SuperTwo = Mirrored(SuperOne, middle);
    }

    private const float MeterGap = 4f, FaceGap = 4f, WinsWidth = 11f;

    private float MeterHeight => HealthOne.height * 0.66f;

    private static Rect Mirrored(Rect rect, float around) => new Rect(2f * around - rect.xMax, rect.y, rect.width, rect.height);

    // ---------------------------------------------------------------- platformer

    /// <summary>The platformer's level, in level units.</summary>
    public struct LevelSize
    {
        /// <summary>The background: its edges are the level's.</summary>
        public Rect field;
        /// <summary>The lowest ground he can stand on, and the highest his head gets.</summary>
        public float lowestGround, highestHead;

        /// <summary>What the level is like, for where none is loaded.</summary>
        public static LevelSize Usual => new LevelSize { field = new Rect(-8.85f, -5f, 17.7f, 10f), lowestGround = -3f, highestHead = 3.6f };
    }

    /// <summary>
    /// Points per level unit it is drawn with at least. A narrow screen shows only a part of the level then, and the picture
    /// follows the player.
    /// </summary>
    public const float SmallestLevel = 36f;

    private void LayOutPlatformer(LevelSize level)
    {
        float size = Mathf.Clamp(Upright ? Safe.width * 0.21f : Height * 0.2f, 62f, 92f);
        float across = Mathf.Max(Width / level.field.width, SmallestLevel);

        // The lowest ground of the level stands on the controls. Height that is left over goes above, between and below them.
        float spare = Mathf.Max(0f, Safe.height - size - 40f - (level.field.yMax - level.lowestGround) * across);
        float bottom = Safe.yMin + (Upright ? Mathf.Min(spare * 0.4f, 200f) : 0f);
        _buttons[TouchButton.Left] = new Rect(Safe.xMin, bottom, size, size);
        _buttons[TouchButton.Right] = new Rect(Safe.xMin + size + Gap, bottom, size, size);
        _buttons[TouchButton.Jump] = new Rect(Safe.xMax - size * 1.3f, bottom, size * 1.3f, size);
        ControlsTop = bottom + size;
        FloorLine = ControlsTop + 6f + spare * 0.25f;
        LevelScale = Mathf.Min(across, (Safe.yMax - FloorLine) / Mathf.Max(1f, level.highestHead - level.lowestGround));
    }

    /// <summary>
    /// The level's x in the middle of the screen: the level's own middle if it fits. Otherwise the player's, as far as the
    /// level's edges allow.
    /// </summary>
    public float LevelMiddle(LevelSize level, float playerX)
    {
        float half = Width * 0.5f / Mathf.Max(0.01f, LevelScale);
        if (level.field.width <= 2f * half) return level.field.center.x;
        return Mathf.Clamp(playerX, level.field.xMin + half, level.field.xMax - half);
    }
}
