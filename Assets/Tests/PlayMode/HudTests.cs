using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>What stands on the screen besides the picture: the bars, the menus and the phone's buttons.</summary>
public class HudTests
{
    private TouchPage.Info _page;
    private Fingers _fingers;
    private InputSettings.BackgroundBehavior _oldBackground;
    private InputSettings.EditorInputBehaviorInPlayMode _oldEditorBehavior;

    private static GameplayManager Fight => GameplayManager.Instance;
    private static FightHud Hud => Object.FindAnyObjectByType<CyberNetBattleLoader>().Hud;
    private static PlayerNetwork Me => GameSimulation._players[0];
    private static PlayerNetwork Foe => GameSimulation._players[1];

    [SetUp]
    public void ReadInputsInTheBackground()
    {
        InputSettings settings = InputSystem.settings;
        _oldBackground = settings.backgroundBehavior;
        _oldEditorBehavior = settings.editorInputBehaviorInPlayMode;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
    }

    [UnityTearDown]
    public IEnumerator PutEverythingBack()
    {
        Time.timeScale = 1f;
        if (_fingers != null) _fingers.Remove();
        _fingers = null;
        yield return null;
        TouchControls.Instance.Use(false);
        TouchPage.Override = null;
        InputSystem.settings.backgroundBehavior = _oldBackground;
        InputSystem.settings.editorInputBehaviorInPlayMode = _oldEditorBehavior;
        PlatformerLevel.PlayFromTheStart();
        ScreenFade.Clear();
        yield return null;
    }

    private void TakeThePhone(string name)
    {
        _page = Phones.Named(name);
        TouchPage.Override = () => _page;
        _fingers = new Fingers();
        TouchControls.Instance.Use(true);
    }

    private static IEnumerator Seconds(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
    }

    // ---------------------------------------------------------------- the bars

    [UnityTest]
    public IEnumerator NothingIsWrittenAboveTheFighters_AndOnlyOurBarsAreDrawn()
    {
        yield return StartFight();
        yield return Frames(3);
        Assert.IsEmpty(Object.FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None), "Letters in the picture of the fight");
        CyberNetBattleLoader battle = Object.FindAnyObjectByType<CyberNetBattleLoader>();
        foreach (Component old in new Component[] { battle.PlayerOneHealthFill, battle.PlayerTwoBurstFill, Fight.RoundClock, Fight.PlayerOne.PlayerUI.ArcanaSlider, Fight.PlayerTwo.PlayerUI.ArcanaSlider })
            Assert.IsFalse(old.GetComponentInParent<Canvas>(true).enabled, $"{old.name} is still drawn");
        Assert.IsTrue(Hud.Canvas.enabled);
    }

    [UnityTest]
    public IEnumerator Bars_ShowWhatTheFightersHave_AndWhatTheyJustLost()
    {
        yield return StartFight();
        TouchLook look = TouchLook.Get();
        int full = Me.playerStats.maxHealth;
        Assert.AreEqual(1f, Hud.HealthBar(0).Share, 0.001f);
        Foe.health = full * 6 / 10;
        Me.shadowGauge = GameSimulation.maxShadowGauge / 4;
        Me.arcanaGauge = Me.playerStats.Arcana / 2;
        yield return Frames(3);
        Assert.AreEqual(0.6f, Hud.HealthBar(1).Share, 0.001f);
        Assert.AreEqual(1f, Hud.HealthBar(1).Trail, 0.001f, "What he lost is still lit");
        Assert.AreEqual(look.health, Hud.HealthBar(1).FillColor);
        Assert.AreEqual(0.25f, Hud.BurstBar(0).Share, 0.02f);
        Assert.AreEqual(0.5f, Hud.SuperBar(0).Share, 0.02f);
        yield return Seconds(1f);
        Assert.AreEqual(0.6f, Hud.HealthBar(1).Trail, 0.001f, "Now it is gone");
        Foe.health = full / 10;
        yield return Frames(3);
        Assert.AreEqual(look.healthLow, Hud.HealthBar(1).FillColor, "He has little left");
        Assert.AreEqual(1f, Hud.HealthBar(0).Trail, 0.001f, "The other one lost nothing");
    }

    [UnityTest]
    public IEnumerator Hits_AreCounted_BesideTheOneWhoLandsThem()
    {
        yield return StartFight();
        Assert.AreEqual("", Hud.Hits(0));
        Foe.combo = 1;
        yield return Frames(2);
        Assert.AreEqual("", Hud.Hits(0), "One hit is no combo");
        for (int i = 0; i < 4; i++)
        {
            Foe.combo = 3;
            yield return null;
        }
        StringAssert.StartsWith("3", Hud.Hits(0));
        Assert.AreEqual("", Hud.Hits(1));
        Foe.combo = 0;
        yield return Seconds(1.2f);
        Assert.AreEqual("", Hud.Hits(0), "It goes away again");

        Fight.PlayerTwo.PlayerUI.DisplayNotification(NotificationTypeEnum.ThrowBreak);
        yield return null;
        Assert.AreEqual("Throw Break", Hud.Message(1));
        Assert.AreEqual("", Hud.Message(0));
        yield return Seconds(1.3f);
        Assert.AreEqual("", Hud.Message(1));
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator AWonRound_LightsAMark([Values("knockout", "time up")] string how)
    {
        yield return StartFight();
        Assert.AreEqual(0, Hud.WinsShown(0) + Hud.WinsShown(1));
        // The way a round really ends: the loser's own state gives both their health back for the next one.
        if (how == "knockout")
        {
            Foe.health = 0;
            Foe.CurrentState.EnterState(Foe, "Death");
        }
        else
        {
            Foe.health = 4000;
            GameSimulation.Timer = 1;
        }
        yield return Until(() => Hud.WinsShown(0) > 0, "The mark");
        Assert.AreEqual(0, Hud.WinsShown(1));
        yield return Until(() => !Fight.HasGameStarted, "The end of the round");
        yield return Until(() => Fight.HasGameStarted && GameSimulation.Run, "The next round");
        yield return Frames(2);
        Assert.AreEqual(1, Hud.WinsShown(0), "It stays for the next round");
        Assert.AreEqual(1f, Hud.HealthBar(1).Share, 0.001f);
        Assert.AreEqual(1f, Hud.HealthBar(1).Trail, 0.001f);
    }

    // ---------------------------------------------------------------- the phone's buttons

    /// <summary>The AI button shows the attack that would come out: it changes with the stick, and with the side he is on.</summary>
    [UnityTest]
    public IEnumerator TheAiButton_ShowsWhatWouldComeOut([Values(1, -1)] int facing)
    {
        TakeThePhone("iPhone on its side");
        yield return StartFight();
        TouchView view = TouchControls.Instance.GetComponent<TouchView>();
        Me.position = new DemonVector2((DemonFloat)(-40 * facing), DemonicsPhysics.GROUND_POINT);
        Foe.position = new DemonVector2((DemonFloat)(40 * facing), DemonicsPhysics.GROUND_POINT);
        yield return Frames(5);
        int towards = facing > 0 ? 6 : 4, away = facing > 0 ? 4 : 6;
        foreach ((int stick, string name, HudIcon icon) in new[] { (5, HudIcons.VinesName, HudIcon.Vines), (towards, HudIcons.HarpoonName, HudIcon.Harpoon), (away, HudIcons.TruckName, HudIcon.Truck), (5, HudIcons.VinesName, HudIcon.Vines) })
        {
            _fingers.Stick(stick);
            yield return Frames(4);
            Assert.AreEqual(name, view.WordOn(TouchButton.Harpoon), $"Stick {stick}");
            Assert.AreSame(HudIcons.Picture(icon), view.PictureOn(TouchButton.Harpoon), $"Stick {stick}");
        }
        foreach (TouchButton button in new[] { TouchButton.Light, TouchButton.Medium, TouchButton.Heavy, TouchButton.Grab, TouchButton.Super, TouchButton.Burst })
        {
            Assert.IsNotNull(view.PictureOn(button), $"{button} has no picture");
            Assert.AreEqual(button.ToString(), view.WordOn(button));
        }
    }

    /// <summary>Taking the phone and putting it away again: the same bars, each time where they belong.</summary>
    [UnityTest]
    public IEnumerator TheSameBars_OnAPhoneAndOnAComputer()
    {
        yield return StartFight();
        yield return Frames(2);
        Vector2 computer = Hud.HealthBar(0).rectTransform.rect.size;
        Assert.IsNotNull(GameObject.Find("M Truck"), "The attacks on M, with their key");
        TakeThePhone("Pixel upright");
        yield return Frames(3);
        TouchLayout layout = TouchControls.Instance.Layout;
        Assert.AreEqual(layout.HealthOne.size, Hud.HealthBar(0).rectTransform.rect.size);
        Assert.IsNull(GameObject.Find("M Truck"), "On a phone they are on the AI button");
        TouchControls.Instance.Use(false);
        yield return Frames(3);
        Assert.AreEqual(computer.x, Hud.HealthBar(0).rectTransform.rect.size.x, 0.5f);
        Assert.AreEqual(computer.y, Hud.HealthBar(0).rectTransform.rect.size.y, 0.5f);
    }

    [Test]
    public void EveryIcon_IsDrawn([Values] HudIcon icon)
    {
        Texture2D picture = HudIcons.Picture(icon);
        Assert.AreEqual(HudIcons.Size, picture.width);
        Assert.AreEqual(HudIcons.Size, picture.height);
    }

    // ---------------------------------------------------------------- pictures

    private static IEnumerator Until(System.Func<bool> condition, string what, float seconds = 25f)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end && !condition()) yield return null;
        Assert.IsTrue(condition(), $"{what}: not within {seconds} s");
    }

    private static IEnumerator Frames(int count)
    {
        for (int i = 0; i < count; i++) yield return null;
    }

    private static IEnumerator StartFight()
    {
        PlatformerLevel.SkipToBattle = true;
        SceneManager.LoadScene("FightSpace");
        yield return Frames(2);
        yield return Until(() => Fight != null && Fight.PlayerOne != null, "The fight's scene");
        bool announced = false; // ROUND 1, FIGHT!
        yield return Until(() =>
        {
            if (Fight.IsDialogueRunning) Fight.SkipIntro();
            announced |= Fight.ReadyText.text != "";
            return announced && Fight.ReadyText.text == "" && Fight.HasGameStarted && GameSimulation.Run && !Fight.IsDialogueRunning;
        }, "The fight");
        foreach (CpuController cpu in Object.FindObjectsByType<CpuController>(FindObjectsSortMode.None)) cpu.enabled = false;
    }

    private static void Save(string name, int width, int height)
    {
        string folder = System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");
        Texture2D picture = FightSpaceSceneTests.RenderAllCameras(width, height);
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
        Object.Destroy(picture);
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator PicturesOfTheFight([Values("computer", "iPhone on its side", "Pixel upright")] string screen) => Pictures(screen, false);

    [UnityTest, Timeout(300000)]
    public IEnumerator PicturesOfTheMenus([Values("computer", "iPhone on its side", "Pixel upright")] string screen) => Pictures(screen, true);

    private IEnumerator Pictures(string screen, bool menus)
    {
        if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR"))) Assert.Ignore("No folder for the pictures");
        bool phone = screen != "computer";
        int width = 1600, height = 1000;
        if (phone)
        {
            TakeThePhone(screen);
            width = Mathf.RoundToInt(_page.width * _page.pixelsPerPoint);
            height = Mathf.RoundToInt(_page.height * _page.pixelsPerPoint);
        }
        yield return StartFight();
        PlayerNetwork me = Me, foe = Foe;
        yield return Frames(20);
        me.arcanaGauge = 1700;
        foe.arcanaGauge = 600;
        me.shadowGauge = GameSimulation.maxShadowGauge / 2;
        me.health = 6200;
        foe.health = 2100;
        yield return Frames(10);
        if (!menus)
        {
            Save($"{screen} 1 fight", width, height);
            yield return Frames(90);
            Save($"{screen} 2 fight", width, height);
            yield break;
        }
        Fight.PlayerOne.PlayerUI.OpenPause(true);
        float wait = Time.realtimeSinceStartup + 0.6f;
        while (Time.realtimeSinceStartup < wait) yield return null;
        Save($"{screen} 3 pause", width, height);
        OptionsMenu options = Object.FindAnyObjectByType<OptionsMenu>(FindObjectsInactive.Include);
        options.Show();
        wait = Time.realtimeSinceStartup + 0.6f;
        while (Time.realtimeSinceStartup < wait) yield return null;
        Save($"{screen} 4 options", width, height);
        options.Hide();
        Fight.PlayerOne.PlayerUI.ClosePause();
        yield return Frames(5);
        for (int round = 0; round < 2; round++)
        {
            yield return Until(() => Fight.HasGameStarted, "The round");
            GameSimulation._players[1].health = 100;
            Fight.RoundOver(true);
            yield return Frames(50);
            Save($"{screen} 5 round {round + 1} over", width, height);
            yield return Until(() => !Fight.HasGameStarted, "Its end");
        }
        yield return Until(() => Fight.MatchOverMenu.gameObject.activeInHierarchy, "The menu at the end");
        wait = Time.realtimeSinceStartup + 0.8f;
        while (Time.realtimeSinceStartup < wait) yield return null;
        Save($"{screen} 6 match over", width, height);
    }
}
