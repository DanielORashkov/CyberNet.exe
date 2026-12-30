using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Where the touch controls, the bars and the picture go on every phone: big enough buttons that never overlap, clear of the
/// notch and the corners, and never over a fighter, a bar or a meter. And the stick: eight directions, and quarter circles
/// that never lose their diagonal.
/// </summary>
public class TouchLayoutTests
{
    private static IEnumerable<string> PhoneNames => Phones.All.Select(phone => phone.name);

    private static TouchLayout LayOut(string phone, TouchScene scene)
    {
        TouchPage.Info s = Phones.Named(phone);
        return new TouchLayout(scene, s.width, s.height, s.left, s.right, s.top, s.bottom);
    }

    private static readonly TouchButton[] FightButtons =
    {
        TouchButton.Light, TouchButton.Medium, TouchButton.Heavy, TouchButton.Grab, TouchButton.Super, TouchButton.Burst, TouchButton.Pause,
        TouchButton.Harpoon,
    };

    [Test]
    public void EveryPartOfTheGame_ShowsOnlyTheButtonsItNeeds([ValueSource(nameof(PhoneNames))] string phone)
    {
        TouchLayout fight = LayOut(phone, TouchScene.Fight), platformer = LayOut(phone, TouchScene.Platformer);
        CollectionAssert.AreEquivalent(FightButtons, fight.Buttons.Keys, "The fight");
        Assert.IsTrue(fight.HasStick, "The fight needs the stick");
        CollectionAssert.AreEquivalent(new[] { TouchButton.Left, TouchButton.Right, TouchButton.Jump }, platformer.Buttons.Keys, "The platformer");
        Assert.IsFalse(platformer.HasStick, "The platformer needs no stick");
        foreach (TouchScene scene in new[] { TouchScene.Intro, TouchScene.Nothing })
        {
            Assert.IsEmpty(LayOut(phone, scene).Buttons, $"{scene} needs no buttons");
            Assert.IsFalse(LayOut(phone, scene).HasStick, $"{scene} needs no stick");
        }
    }

    [Test]
    public void Buttons_AreBigEnough_Apart_AndClearOfTheNotch([ValueSource(nameof(PhoneNames))] string phone, [Values(TouchScene.Fight, TouchScene.Platformer)] TouchScene scene)
    {
        TouchPage.Info s = Phones.Named(phone);
        TouchLayout layout = LayOut(phone, scene);
        Rect free = Rect.MinMaxRect(s.left, s.bottom, s.width - s.right, s.height - s.top);
        List<KeyValuePair<TouchButton, Rect>> buttons = layout.Buttons.ToList();
        foreach (KeyValuePair<TouchButton, Rect> button in buttons)
        {
            // An attack is pressed without looking; the pause button may be smaller, but not hard to hit.
            float least = button.Key == TouchButton.Pause ? 32f : TouchLayout.SmallestButton;
            Assert.GreaterOrEqual(Mathf.Min(button.Value.width, button.Value.height), least, $"{button.Key} is too small");
            AssertInside(free, button.Value, button.Key.ToString());
        }
        for (int i = 0; i < buttons.Count; i++)
            for (int j = i + 1; j < buttons.Count; j++)
                Assert.GreaterOrEqual(Apart(buttons[i].Value, buttons[j].Value), TouchLayout.Gap - 0.01f, $"{buttons[i].Key} and {buttons[j].Key} are too close");
        if (!layout.HasStick) return;
        AssertInside(free, Stick(layout), "The stick");
        foreach (KeyValuePair<TouchButton, Rect> button in buttons)
        {
            Assert.IsFalse(layout.StickArea.Overlaps(button.Value), $"A thumb on {button.Key} could take the stick");
            Assert.GreaterOrEqual(Apart(Stick(layout), button.Value), TouchLayout.Gap, $"{button.Key} is too close to the stick");
        }
        Assert.GreaterOrEqual(layout.StickSize, 96f, "The stick is too small");
        Assert.IsTrue(layout.StickArea.Contains(layout.StickHome), "The stick is not where a thumb takes it");
    }

    [Test]
    public void ControlsAndBars_NeverCoverTheFighters([ValueSource(nameof(PhoneNames))] string phone)
    {
        TouchPage.Info s = Phones.Named(phone);
        TouchLayout layout = LayOut(phone, TouchScene.Fight);
        Rect free = Rect.MinMaxRect(s.left, s.bottom, s.width - s.right, s.height - s.top);
        // From the floor to the head of a fighter who jumps while they are as close, and drawn as big, as can be.
        Rect fighters = Rect.MinMaxRect(0f, layout.FloorLine, s.width, layout.FloorLine + 73f * layout.CloseScale);
        Assert.LessOrEqual(layout.FarScale, layout.CloseScale);
        Assert.GreaterOrEqual(layout.FarScale * 28f, 38f, "The fighters are drawn too small");
        Assert.LessOrEqual(256f * layout.FarScale, s.width + 0.5f, "Fighters as far apart as they get do not fit");

        var bars = new Dictionary<string, Rect>
        {
            ["health 1"] = layout.HealthOne, ["health 2"] = layout.HealthTwo, ["burst 1"] = layout.BurstOne, ["burst 2"] = layout.BurstTwo,
            ["super 1"] = layout.SuperOne, ["super 2"] = layout.SuperTwo, ["clock"] = layout.Clock,
            ["face 1"] = layout.FaceOne, ["face 2"] = layout.FaceTwo, ["wins 1"] = layout.WinsOne, ["wins 2"] = layout.WinsTwo,
        };
        foreach (KeyValuePair<string, Rect> bar in bars)
        {
            Assert.IsFalse(fighters.Overlaps(bar.Value), $"The {bar.Key} bar covers the fighters");
            AssertInside(free, bar.Value, bar.Key);
            Assert.GreaterOrEqual(bar.Value.width, bar.Key.StartsWith("wins") ? 10f : bar.Key.StartsWith("face") ? 28f : 40f, $"{bar.Key} is too narrow");
            Assert.GreaterOrEqual(bar.Value.height, 11f, $"{bar.Key} is too thin");
            foreach (KeyValuePair<TouchButton, Rect> button in layout.Buttons)
                Assert.IsFalse(button.Value.Overlaps(bar.Value), $"{button.Key} covers {bar.Key}");
            Assert.IsFalse(Stick(layout).Overlaps(bar.Value), $"The stick covers {bar.Key}");
            foreach (KeyValuePair<string, Rect> other in bars)
                if (other.Key != bar.Key) Assert.IsFalse(other.Value.Overlaps(bar.Value), $"{other.Key} covers {bar.Key}");
        }
        foreach (KeyValuePair<TouchButton, Rect> button in layout.Buttons)
            Assert.IsFalse(button.Value.Overlaps(fighters), $"{button.Key} covers the fighters");
        Assert.IsFalse(Stick(layout).Overlaps(fighters), "The stick covers the fighters");
    }

    [Test]
    public void Platformer_StandsAboveItsControls_AndIsSeenFromEdgeToEdge([ValueSource(nameof(PhoneNames))] string phone)
    {
        TouchPage.Info s = Phones.Named(phone);
        TouchLayout layout = LayOut(phone, TouchScene.Platformer);
        TouchLayout.LevelSize level = TouchLayout.LevelSize.Usual;
        foreach (KeyValuePair<TouchButton, Rect> button in layout.Buttons)
            Assert.LessOrEqual(button.Value.yMax, layout.FloorLine, $"{button.Key} covers the lowest ground");
        Assert.LessOrEqual(layout.FloorLine + (level.highestHead - level.lowestGround) * layout.LevelScale, s.height - s.top, "His head leaves the picture in a jump");
        Assert.GreaterOrEqual(layout.LevelScale, 24f, "He is drawn too small");
        float half = s.width * 0.5f / layout.LevelScale;
        foreach (float x in new[] { level.field.xMin + 0.5f, 0f, level.field.xMax - 0.5f })
            Assert.That(layout.LevelMiddle(level, x), Is.InRange(x - half, x + half), $"At {x} he is outside the picture");
        if (level.field.width > 2f * half) // a part of it is shown: never what is beyond the level
        {
            Assert.GreaterOrEqual(layout.LevelMiddle(level, level.field.xMin) - half, level.field.xMin - 0.01f);
            Assert.LessOrEqual(layout.LevelMiddle(level, level.field.xMax) + half, level.field.xMax + 0.01f);
        }
    }

    [Test]
    public void AFingerBesideAButton_MeansTheNearestOne()
    {
        TouchLayout layout = LayOut("iPhone on its side", TouchScene.Fight);
        Rect light = layout.Buttons[TouchButton.Light], medium = layout.Buttons[TouchButton.Medium], heavy = layout.Buttons[TouchButton.Heavy];
        Assert.IsTrue(layout.ButtonAt(new Vector2(light.xMax + 2f, light.center.y), out TouchButton hit));
        Assert.AreEqual(TouchButton.Light, hit);
        Assert.IsTrue(layout.ButtonAt(new Vector2(medium.xMin - 2f, medium.center.y), out hit));
        Assert.AreEqual(TouchButton.Medium, hit);
        Assert.IsTrue(layout.ButtonAt(new Vector2(heavy.center.x, heavy.yMin - TouchLayout.Reach + 1f), out hit), "A little below the button");
        Assert.AreEqual(TouchButton.Heavy, hit);
        Assert.IsFalse(layout.ButtonAt(new Vector2(layout.Width * 0.5f, layout.FloorLine + 40f), out _), "The middle of the picture is no button");
    }

    private static Rect Stick(TouchLayout layout) =>
        new Rect(layout.StickHome - Vector2.one * layout.StickSize * 0.5f, Vector2.one * layout.StickSize);

    private static void AssertInside(Rect outer, Rect inner, string what)
    {
        Assert.GreaterOrEqual(inner.xMin, outer.xMin - 0.01f, $"{what}: left");
        Assert.LessOrEqual(inner.xMax, outer.xMax + 0.01f, $"{what}: right");
        Assert.GreaterOrEqual(inner.yMin, outer.yMin - 0.01f, $"{what}: bottom");
        Assert.LessOrEqual(inner.yMax, outer.yMax + 0.01f, $"{what}: top");
    }

    /// <summary>Free space between two boxes (0 = they touch or overlap).</summary>
    private static float Apart(Rect a, Rect b)
    {
        float x = Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax), y = Mathf.Max(a.yMin - b.yMax, b.yMin - a.yMax);
        return Mathf.Max(0f, x, y);
    }

    // ---------------------------------------------------------------- the stick

    private const float Radius = 40f, Frame = 1f / 60f;

    private TouchStick _stick;
    private List<int> _passed;
    private float _clock;

    [SetUp]
    public void PutTheStickThere()
    {
        _stick = new TouchStick();
        _stick.Place(Vector2.zero, Radius);
        _passed = new List<int>();
        _clock = 10f;
    }

    private void Land(Vector2 at)
    {
        _clock += Frame;
        _stick.Begin(at, _clock, _passed);
    }

    private void Slide(Vector2 to, float seconds = Frame)
    {
        _clock += seconds;
        _stick.Move(to, _clock, _passed);
    }

    /// <summary>The thumb stays where it is.</summary>
    private void Rest(float seconds) => _clock += seconds;

    private static Vector2 Way(float degrees, float share = 0.9f) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * Radius * share;

    [Test]
    public void Stick_HasAllEightDirections_AndNoneInTheMiddle()
    {
        Land(Vector2.zero);
        Assert.AreEqual(5, _stick.Direction, "The thumb only landed");
        foreach ((float degrees, int direction) in new[] { (0f, 6), (50f, 9), (90f, 8), (130f, 7), (180f, 4), (225f, 1), (270f, 2), (315f, 3) })
        {
            _stick.End();
            Land(Vector2.zero);
            Slide(Way(degrees));
            Assert.AreEqual(direction, _stick.Direction, $"{degrees} degrees");
            Slide(Vector2.zero);
            Assert.AreEqual(5, _stick.Direction, $"Back in the middle from {degrees} degrees");
        }
        _stick.End();
        Assert.AreEqual(5, _stick.Direction);
        Assert.IsFalse(_stick.Held);
    }

    /// <summary>Quarter circles at every speed and size: seen in every step on the way, or only at its beginning and its end.</summary>
    [Test]
    public void Stick_QuarterCircle_NeverLosesItsDiagonal_AndNeverJumps([Values(1, 2, 3, 5, 12)] int steps, [Values(true, false)] bool forward, [Values(0.55f, 0.9f, 1.6f, 3f)] float size)
    {
        Land(Vector2.zero);
        Slide(Way(270f, size));
        for (int i = 1; i <= steps; i++) Slide(Way(270f + (forward ? 90f : -90f) * i / steps, size));
        CollectionAssert.AreEqual(forward ? new[] { 2, 3, 6 } : new[] { 2, 1, 4 }, _passed);
    }

    [Test]
    public void Stick_LandingOnAnArrow_IsThatDirectionAtOnce_AnywhereElseIsTheMiddle()
    {
        Land(Way(270f, 1f));
        Assert.AreEqual(2, _stick.Direction, "He tapped the arrow down");
        CollectionAssert.AreEqual(new[] { 2 }, _passed);
        _stick.End();
        Land(new Vector2(2.2f, 1.1f) * Radius);
        Assert.AreEqual(5, _stick.Direction, "Far from the drawn stick, the middle is under the thumb");
        Slide(new Vector2(2.2f, 1.1f) * Radius + Way(180f));
        Assert.AreEqual(4, _stick.Direction);
    }

    [Test]
    public void Stick_GoneTooFar_TurnsBackAtOnce()
    {
        Land(Vector2.zero);
        Slide(new Vector2(5f * Radius, 0f)); // the thumb slid far to the right
        Assert.AreEqual(6, _stick.Direction);
        Slide(new Vector2(3.7f * Radius, 0f)); // little more than one radius back
        Assert.AreEqual(4, _stick.Direction, "The middle should have come along");
    }

    [Test]
    public void Stick_AShakyThumb_DoesNotFlicker()
    {
        Land(Vector2.zero);
        Slide(Way(-10f));
        _passed.Clear();
        for (int i = 0; i < 20; i++) Slide(Way(-TouchStick.SideEndsBelow + (i % 2 == 0 ? 3f : -3f)));
        Assert.IsEmpty(_passed, "Shaking on the edge between two directions");
        Slide(Way(30f)); // a little too high is still to the side
        Assert.AreEqual(6, _stick.Direction);
    }

    /// <summary>A round movement often ends too high: that must not be a jump. But he can jump again right afterwards.</summary>
    [Test]
    public void Stick_AQuarterCircleThatEndsTooHigh_DoesNotJump_ButAJumpRightAfterItDoes()
    {
        Land(Vector2.zero);
        Slide(Way(270f));
        foreach (float degrees in new[] { 300f, 330f, 0f, 30f, 50f }) Slide(Way(degrees));
        CollectionAssert.AreEqual(new[] { 2, 3, 6 }, _passed, "The end of the movement is no jump");
        Vector2 there = _stick.Thumb;
        for (int i = 0; i < 30; i++) Slide(there);
        Assert.AreEqual(6, _stick.Direction, "Nor is it one later, when the thumb rests there");
        Slide(there + new Vector2(0f, Radius), 0.05f);
        Assert.AreEqual(9, _stick.Direction, "Up from there is a jump");
    }

    /// <summary>
    /// The motion has to be done in one go (0.45 s). Out of a crouch held for longer, a keyboard's player taps S again; the
    /// thumb only has to roll off quickly. Drifting to the side is no motion.
    /// </summary>
    [Test]
    public void Stick_RollingQuicklyOutOfAHeldCrouch_CountsAsDownAgain_DriftingDoesNot()
    {
        Land(Vector2.zero);
        Slide(Way(270f));
        Rest(2f);
        for (int i = 1; i <= 4; i++) Slide(Way(270f + 90f * i / 4f));
        CollectionAssert.AreEqual(new[] { 2, 5, 2, 3, 6 }, _passed, "A roll");

        _stick.End();
        _passed.Clear();
        Land(Vector2.zero);
        Slide(Way(270f));
        Rest(2f);
        for (int i = 1; i <= 40; i++) Slide(Way(270f + 90f * i / 40f));
        CollectionAssert.AreEqual(new[] { 2, 3, 6 }, _passed, "A drift");
    }

    // ---------------------------------------------------------------- thumbs as they are

    /// <summary>How the thumb does its quarter circle.</summary>
    public enum Roll { Round, Flat, OutOfACrouch, OnTheArrow }

    /// <summary>
    /// Real thumbs miss the middle, make circles that are too small or too big, too round or too flat, shake, and end too high
    /// or too low, on phones that see them 30 to 120 times a second. The fight's own reader has to see the motion in (nearly)
    /// all of them when the button is pressed, and he must not jump.
    /// </summary>
    [Test]
    public void Stick_ClumsyQuarterCircles_StillCount_AndDoNotJump([Values] Roll how)
    {
        const int Thumbs = 1500;
        var chance = new System.Random(5);
        int seen = 0, jumps = 0;
        for (int i = 0; i < Thumbs; i++)
        {
            float radius = new[] { 38f, 43f, 47f, 49f }[chance.Next(4)]; // the stick's sizes on phones
            bool forward = chance.Next(2) == 0;
            (List<Vector3> way, float button) = QuarterCircleOf(chance, how, forward ? 1 : -1, radius);
            List<(int direction, float time)> log = Follow(radius, way, button);
            var reader = new MotionInputReader();
            foreach ((int direction, float time) in log) reader.Feed(direction, time);
            if (reader.Performed(forward ? MotionInput.DownForward : MotionInput.QuarterCircleBack, button)) seen++;
            if (log.Exists(entry => entry.direction >= 7)) jumps++;
        }
        Debug.Log($"[Touch] {how}: {100f * seen / Thumbs:0.0}% of the quarter circles count, {100f * jumps / Thumbs:0.0}% jump");
        Assert.GreaterOrEqual(seen, Thumbs * (how == Roll.Flat ? 0.88f : 0.95f), $"{how}: too many quarter circles are lost");
        Assert.LessOrEqual(jumps, Thumbs * 0.025f, $"{how}: he jumps instead");
    }

    /// <summary>And the other way round: what is meant as a jump is one, and nothing else.</summary>
    [Test]
    public void Stick_ClumsyJumpsAndSteps_AreWhatTheyWereMeantToBe()
    {
        const int Thumbs = 1000;
        var chance = new System.Random(6);
        float Between(float a, float b) => Mathf.Lerp(a, b, (float)chance.NextDouble());
        Vector3 Polar(float from, float to, float shortest, float longest, float seconds)
        {
            float angle = Between(from, to) * Mathf.Deg2Rad, length = Between(shortest, longest);
            return new Vector3(Mathf.Cos(angle) * length, Mathf.Sin(angle) * length, seconds);
        }
        foreach ((string what, System.Func<Vector3[]> moves, System.Func<List<int>, bool> right) in new (string, System.Func<Vector3[]>, System.Func<List<int>, bool>)[]
        {
            ("jump", () => new[] { Polar(78f, 102f, 27f, 60f, Between(0.04f, 0.12f)) }, d => d[d.Count - 1] == 8),
            ("jump forward", () => new[] { Polar(41f, 60f, 28f, 60f, Between(0.04f, 0.12f)) }, d => d[d.Count - 1] == 9),
            ("walk, then jump", () => new[] { new Vector3(Between(25f, 75f), Between(-6f, 6f), 0.08f), Pause(Between(0.25f, 0.8f)), new Vector3(Between(-22f, 4f), Between(36f, 55f), Between(0.05f, 0.13f)) }, d => d[d.Count - 1] >= 8),
            ("crouch, then jump", () => new[] { new Vector3(0f, -Between(25f, 70f), 0.08f), Pause(Between(0.25f, 0.8f)), new Vector3(0f, Between(75f, 95f), Between(0.06f, 0.15f)) }, d => d[d.Count - 1] == 8),
            ("forward, then back", () => new[] { new Vector3(Between(25f, 90f), 0f, 0.1f), Pause(Between(0.05f, 0.5f)), new Vector3(-Between(70f, 95f), Between(-9f, 9f), Between(0.06f, 0.15f)) }, d => d[d.Count - 1] == 4),
            ("high block, then low block", () => new[] { new Vector3(-Between(30f, 70f), 0f, 0.08f), Pause(0.3f), new Vector3(Between(0f, 18f), -Between(28f, 45f), 0.08f) }, d => d[d.Count - 1] == 1),
            ("walking with a thumb that creeps up", () => new[] { new Vector3(Between(25f, 70f), 0f, 0.1f), Pause(0.4f), new Vector3(Between(-3f, 3f), Between(3f, 9f), 0.3f), Pause(0.3f) }, d => !d.Exists(x => x >= 7)),
            ("letting go of down", () => new[] { new Vector3(0f, -Between(50f, 90f), 0.1f), Pause(Between(0.05f, 0.5f)), new Vector3(0f, Between(20f, 45f), 0.1f) }, d => !d.Exists(x => x >= 7)),
        })
        {
            int good = 0;
            for (int i = 0; i < Thumbs; i++)
            {
                float radius = new[] { 38f, 43f, 47f, 49f }[chance.Next(4)];
                var way = new List<Vector3> { new Vector3(Bell(chance) * 8f, Bell(chance) * 8f, 0f) };
                foreach (Vector3 move in moves()) Go(way, move, Frame);
                Go(way, Pause(0.05f), Frame);
                Shake(chance, way, 1f);
                var directions = new List<int> { 5 };
                foreach ((int direction, float _) in Follow(radius, way, float.MaxValue)) directions.Add(direction);
                if (right(directions)) good++;
            }
            Assert.GreaterOrEqual(good, Thumbs * 0.96f, $"{what}: only {100f * good / Thumbs:0.0}%");
        }
    }

    /// <summary>Everything the stick says while a thumb goes this way (x, y, and z = when), until the button.</summary>
    private static List<(int direction, float time)> Follow(float radius, List<Vector3> way, float until)
    {
        var stick = new TouchStick();
        stick.Place(Vector2.zero, radius);
        var log = new List<(int, float)>();
        var passed = new List<int>();
        for (int i = 0; i < way.Count && way[i].z <= until; i++)
        {
            passed.Clear();
            if (i == 0) stick.Begin(way[i], way[i].z, passed);
            else stick.Move(way[i], way[i].z, passed);
            foreach (int direction in passed) log.Add((direction, way[i].z));
        }
        return log;
    }

    private static (List<Vector3> way, float button) QuarterCircleOf(System.Random chance, Roll how, int side, float radius)
    {
        float Between(float a, float b) => Mathf.Lerp(a, b, (float)chance.NextDouble());
        float frame = 1f / new[] { 30f, 60f, 60f, 120f }[chance.Next(4)], deep = Between(22f, 72f);
        var middle = new Vector2(Bell(chance) * 8f, Bell(chance) * 8f);
        var way = new List<Vector3> { middle };
        if (how == Roll.OnTheArrow)
        {
            deep = 1.04f * radius + Bell(chance) * 8f;
            middle.y = 0f;
            way[0] = new Vector3(middle.x, -deep, 0f);
        }
        else Go(way, new Vector3(0f, -deep, how == Roll.OutOfACrouch ? Between(0.05f, 0.15f) : Between(0.03f, 0.13f)), frame);
        if (how == Roll.OutOfACrouch) Go(way, Pause(Between(0.3f, 1f)), frame);

        if (how == Roll.Flat)
            Go(way, new Vector3(side * Between(1f, 1.8f) * Mathf.Max(deep, 38f), Between(-0.1f, 0.45f) * deep, Between(0.06f, 0.22f)), frame);
        else
        {
            float end = Between(-18f, 22f), wide = Between(0.85f, 1.35f) * deep, begin = way[way.Count - 1].z;
            int steps = Mathf.Max(1, Mathf.RoundToInt(Between(0.06f, 0.25f) / frame));
            for (int i = 1; i <= steps; i++)
            {
                float angle = Mathf.Lerp(-90f, end, i / (float)steps) * Mathf.Deg2Rad;
                way.Add(new Vector3(middle.x + side * wide * Mathf.Cos(angle), middle.y + deep * Mathf.Sin(angle), begin + i * frame));
            }
        }
        // The other thumb presses the button about when this one arrives; it stays there, sinking or rising a little.
        float button = way[way.Count - 1].z + Between(-0.03f, 0.12f);
        Go(way, new Vector3(0f, Between(-6f, 9f), 0.12f), frame);
        Go(way, Pause(0.1f), frame);
        Shake(chance, way, 1.2f);
        return (way, button);
    }

    /// <summary>A movement (x, y) that takes z seconds, slower at its beginning and its end.</summary>
    private static void Go(List<Vector3> way, Vector3 move, float frame)
    {
        Vector3 from = way[way.Count - 1];
        int steps = Mathf.Max(1, Mathf.RoundToInt(move.z / frame));
        for (int i = 1; i <= steps; i++)
        {
            float share = Mathf.SmoothStep(0f, 1f, i / (float)steps);
            way.Add(new Vector3(from.x + move.x * share, from.y + move.y * share, from.z + i * frame));
        }
    }

    private static Vector3 Pause(float seconds) => new Vector3(0f, 0f, seconds);

    /// <summary>The slow trembling of a fingertip.</summary>
    private static void Shake(System.Random chance, List<Vector3> way, float points)
    {
        float x = Bell(chance) * points, y = Bell(chance) * points, turn = (float)chance.NextDouble() * 6.28f;
        float speedX = 19f + 38f * (float)chance.NextDouble(), speedY = 19f + 38f * (float)chance.NextDouble();
        for (int i = 0; i < way.Count; i++)
            way[i] += new Vector3(x * Mathf.Sin(speedX * way[i].z + turn), y * Mathf.Sin(speedY * way[i].z + turn), 0f);
    }

    /// <summary>Mostly near 0, seldom beyond 2 or -2.</summary>
    private static float Bell(System.Random chance) =>
        Mathf.Sqrt(-2f * Mathf.Log(1f - (float)chance.NextDouble() * 0.9999f)) * Mathf.Cos(6.2832f * (float)chance.NextDouble());
}
