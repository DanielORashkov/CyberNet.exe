using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// Everything around the fight with fingers only: the platformer, the dialogue, the pause menu and its options, a restart and
/// the end of a match. The fingers are on the real screen here, so they press the real menus. And without a touch screen
/// everything is where it always was.
/// </summary>
public class TouchGameTests
{
    private Fingers _fingers;
    private TouchPage.Info _page;
    private InputSettings.BackgroundBehavior _oldBackground;
    private InputSettings.EditorInputBehaviorInPlayMode _oldEditorBehavior;

    private static TouchControls Controls => TouchControls.Instance;
    private static GameplayManager Fight => GameplayManager.Instance;

    [UnitySetUp]
    public IEnumerator TakeThePhone()
    {
        InputSettings settings = InputSystem.settings;
        _oldBackground = settings.backgroundBehavior;
        _oldEditorBehavior = settings.editorInputBehaviorInPlayMode;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        TouchPage.Override = null;
        _page = TouchPage.Read();
        _page.handheld = true;
        TouchPage.Override = () => _page;
        _fingers = new Fingers();
        Controls.Use(true);
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator PutThePhoneAway()
    {
        _fingers.Remove();
        yield return null;
        // A test that failed in a menu leaves none open for the next one.
        OptionsMenu options = Object.FindAnyObjectByType<OptionsMenu>();
        if (options != null) Find<Button>("Close_button", options.transform).onClick.Invoke();
        yield return null;
        Controls.Use(false);
        TouchPage.Override = null;
        InputSystem.settings.backgroundBehavior = _oldBackground;
        InputSystem.settings.editorInputBehaviorInPlayMode = _oldEditorBehavior;
        PlatformerLevel.PlayFromTheStart();
        TrainingSettings.ShowHurtboxes = false;
        Time.timeScale = 1f;
        ScreenFade.Clear();
    }

    // ---------------------------------------------------------------- the platformer

    private PlatformerLevel _level;

    private IEnumerator StartPlatformer()
    {
        PlatformerLevel.PlayFromTheStart();
        SceneManager.LoadScene("FightSpace");
        yield return null;
        yield return null;
        _level = Object.FindAnyObjectByType<PlatformerLevel>();
        yield return Wait(0.3f);
        Assert.AreEqual(TouchScene.Platformer, Controls.Scene, "The platformer should have its own controls");
    }

    private Vector3 Him => _level.Player.position;

    [UnityTest]
    public IEnumerator Platformer_RunsAndStops_WithTheArrows()
    {
        yield return StartPlatformer();
        float start = Him.x;
        _fingers.Down(1, TouchButton.Right);
        yield return Wait(0.4f);
        Assert.Greater(Him.x, start + 1.5f, "The right arrow should run right");
        float right = Him.x;
        // The thumb rolls over to the other arrow without leaving the glass.
        _fingers.Move(1, Controls.Layout.Buttons[TouchButton.Left].center);
        yield return Wait(0.25f);
        Assert.Less(Him.x, right - 0.5f, "Sliding to the left arrow should run left");
        _fingers.Up(1);
        yield return Frames(3);
        float stopped = Him.x;
        yield return Wait(0.3f);
        Assert.AreEqual(stopped, Him.x, 0.3f, "He should stop when the thumb is lifted");

        // Off the button: he stops, too.
        _fingers.Down(1, TouchButton.Right);
        yield return Wait(0.1f);
        _fingers.Move(1, new Vector2(_page.width * 0.5f, _page.height * 0.8f));
        yield return Frames(4);
        stopped = Him.x;
        yield return Wait(0.3f);
        Assert.AreEqual(stopped, Him.x, 0.3f, "He should stop when the thumb slides off the arrow");
    }

    [UnityTest]
    public IEnumerator Platformer_JumpsHigherWhenHeld_AndWhileRunning()
    {
        yield return StartPlatformer();
        float low = 0f, high = 0f;
        yield return Jump(2, height => low = height);
        yield return Jump(40, height => high = height);
        Assert.Greater(high, 2f, "Holding JUMP should jump high enough for the steps");
        Assert.Less(low, high - 0.5f, "A short tap should be a short hop");

        float x = Him.x, y = Him.y;
        _fingers.Down(1, TouchButton.Right);
        yield return Frames(2);
        _fingers.Down(2, TouchButton.Jump);
        yield return Wait(0.3f);
        Assert.Greater(Him.x, x + 0.8f, "Running");
        Assert.Greater(Him.y, y + 1f, "and jumping at the same time");
    }

    private IEnumerator Jump(int held, System.Action<float> height)
    {
        yield return Until(() => _level.Grounded, "He stands");
        float y = Him.y, top = y;
        _fingers.Down(2, TouchButton.Jump);
        for (int i = 0; i < 90; i++)
        {
            yield return null;
            if (i == held) _fingers.Up(2);
            top = Mathf.Max(top, Him.y);
        }
        height(top - y);
    }

    [UnityTest]
    public IEnumerator Platformer_FadingToTheFight_LetsGoOfEverything_AndTheFightHasItsOwnControls()
    {
        yield return StartPlatformer();
        _level.EnterPart(1);
        Transform enemy = _level.EnemiesIn(1)[0];
        _level.Player.position = enemy.position + Vector3.left * 1.5f;
        _fingers.Down(1, TouchButton.Right);
        yield return Until(() => _level.Locked, "Running into the enemy should start the fight", 120);
        _fingers.Down(2, TouchButton.Jump); // and another finger while it fades
        yield return UntilRealTime(() => _level.InBattle, "The fight never came", 10f);
        yield return UntilRealTime(() => Fight != null && Fight.PlayerOne != null && Fight.IsDialogueRunning, "The dialogue never came", 20f);
        yield return Frames(3);
        Assert.AreEqual(TouchScene.Intro, Controls.Scene);
        AssertNothingHeld("The fingers from the platformer are still on the glass");
        Assert.IsEmpty(Controls.Layout.Buttons, "The dialogue needs no buttons");
        _fingers.AllUp();
        yield return SkipDialogue();
        yield return UntilRealTime(() => Fight.HasGameStarted, "The round never started", 30f);
        yield return Frames(2);
        Assert.AreEqual(TouchScene.Fight, Controls.Scene);
        Assert.IsFalse(GameSimulation._players[0].isAi, "Player 1 is the one with the phone");
    }

    // ---------------------------------------------------------------- the fight's menus

    private IEnumerator StartFight()
    {
        PlatformerLevel.SkipToBattle = true;
        SceneManager.LoadScene("FightSpace");
        yield return null;
        yield return null;
        yield return UntilRealTime(() => Fight != null && Fight.PlayerOne != null && Fight.IsDialogueRunning, "The dialogue never came", 20f);
        yield return SkipDialogue();
        yield return UntilRealTime(() => Fight.HasGameStarted && GameSimulation.Run, "The round never started", 30f);
        foreach (CpuController cpu in Object.FindObjectsByType<CpuController>(FindObjectsSortMode.None)) cpu.enabled = false;
        yield return Frames(3);
        Assert.AreEqual(TouchScene.Fight, Controls.Scene);
    }

    /// <summary>Taps the screen until the dialogue is gone (like the keyboard's "any key", it can't be skipped at once).</summary>
    private IEnumerator SkipDialogue()
    {
        TextMeshProUGUI prompt = Find<TextMeshProUGUI>("Prompt_text", Fight.IntroUI.transform);
        yield return Frames(2);
        StringAssert.AreEqualIgnoringCase("Tap to skip", prompt.text, "The hint should be for a finger");
        for (int i = 0; i < 60 && Fight.IsDialogueRunning; i++)
        {
            _fingers.Down(7, new Vector2(_page.width * 0.5f, _page.height * 0.5f));
            yield return Frames(5);
            _fingers.Up(7);
            yield return Frames(5);
        }
        Assert.IsFalse(Fight.IsDialogueRunning, "Tapping should skip the dialogue");
    }

    /// <summary>Taps something of a menu, in its middle.</summary>
    private IEnumerator Tap(Component target)
    {
        Vector2 at = PlaceOf(target);
        Assert.IsTrue(new Rect(0f, 0f, _page.width, _page.height).Contains(at), $"{target.name} is outside the screen: {at}");
        _fingers.Down(5, at);
        yield return Frames(3);
        _fingers.Up(5);
        yield return Frames(3);
    }

    /// <summary>What a slider's knob moves along. (The slider itself is wider: its name stands beside it.)</summary>
    private static Component Track(Slider slider) => (slider.handleRect != null ? slider.handleRect : slider.fillRect).parent;

    /// <summary>Its middle, in points.</summary>
    private Vector2 PlaceOf(Component target, float across = 0.5f)
    {
        var rect = (RectTransform)target.transform;
        Vector3 local = new Vector3(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, across), rect.rect.center.y);
        return (Vector2)RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(local)) / _page.pixelsPerPoint;
    }

    private static T Find<T>(string objectName, Transform under) where T : Component
    {
        foreach (T child in under.GetComponentsInChildren<T>(true))
            if (child.name == objectName) return child;
        Assert.Fail($"No {objectName} in {under.name}");
        return null;
    }

    private Button InPause(string button) => Find<Button>(button, Fight.PlayerOne.PlayerUI.PauseMenu.transform);

    private IEnumerator OpenPauseMenu()
    {
        PauseMenu menu = Fight.PlayerOne.PlayerUI.PauseMenu;
        _fingers.Down(5, TouchButton.Pause);
        yield return Frames(3);
        Assert.IsFalse(menu.gameObject.activeInHierarchy, "The menu should open when the finger leaves the button");
        _fingers.Up(5);
        yield return UntilRealTime(() => menu.gameObject.activeInHierarchy, "The pause button should open the menu", 2f);
        Assert.AreEqual(0f, Time.timeScale, "The fight should stand still");
        yield return Frames(3);
        Assert.AreEqual(TouchScene.Nothing, Controls.Scene, "The menu needs no fight buttons over it");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator PauseMenu_ResumesByTap_AndTheFightGoesOn()
    {
        yield return StartFight();
        _fingers.Stick(6);
        yield return Frames(3);
        yield return OpenPauseMenu();
        AssertNothingHeld("The menu is open");
        PauseMenu menu = Fight.PlayerOne.PlayerUI.PauseMenu;
        Assert.AreEqual(0f, Find<RectTransform>("Prompts_group", menu.transform).GetComponent<CanvasGroup>().alpha, "The TAB hint should be gone on a phone");
        // Every button is as high as a finger needs.
        foreach (string button in new[] { "Resume_button", "Options_button", "Restart_button", "QuitToCharacterSelect_button", "Quit_button" })
        {
            Rect rect = ScreenRect(InPause(button));
            Assert.GreaterOrEqual(rect.height, TouchMenus.FingerSize - 0.5f, $"{button} is too low");
            Assert.IsTrue(rect.yMin >= 0f && rect.yMax <= _page.height && rect.xMin >= 0f && rect.xMax <= _page.width, $"{button} is not on the screen: {rect}");
        }
        yield return Tap(InPause("Resume_button"));
        yield return UntilRealTime(() => !menu.gameObject.activeInHierarchy && Time.timeScale == 1f, "RESUME by tap should go on", 5f);
        yield return Frames(4);
        Assert.AreEqual(TouchScene.Fight, Controls.Scene, "The controls should be back");
        AssertNothingHeld("The thumb was on the stick all the time: it has to land again");
        _fingers.AllUp();
        yield return Frames(2);
        yield return Until(() => GameSimulation._players[0].state == "Idle", "He stands");
        _fingers.Down(2, TouchButton.Light);
        yield return null;
        Assert.AreEqual("5L", GameSimulation._players[0].animation, "He should fight again");
    }

    /// <summary>What is drawn of it, in points.</summary>
    private Rect ScreenRect(Component target)
    {
        var corners = new Vector3[4];
        ((RectTransform)target.transform).GetWorldCorners(corners);
        Vector2 min = corners[0] / _page.pixelsPerPoint, max = corners[2] / _page.pixelsPerPoint;
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator Options_VolumeByFinger_TheXCloses_AndHitboxesHaveAButton()
    {
        yield return StartFight();
        yield return OpenPauseMenu();

        bool before = TrainingSettings.ShowHurtboxes;
        yield return Tap(Find<Button>("Hitboxes_button", Fight.PlayerOne.PlayerUI.PauseMenu.transform));
        Assert.AreNotEqual(before, TrainingSettings.ShowHurtboxes, "The button should do what the key 5 does");

        yield return Tap(InPause("Options_button"));
        OptionsMenu options = Object.FindAnyObjectByType<OptionsMenu>(FindObjectsInactive.Include);
        yield return UntilRealTime(() => options.gameObject.activeInHierarchy, "OPTIONS by tap", 5f);
        yield return WaitRealTime(0.6f); // it fades in
        Transform sound = Find<Transform>("Audio_scrollView", options.transform);
        Assert.IsTrue(sound.gameObject.activeInHierarchy, "On a phone the options are the sound");
        Assert.AreEqual(0f, Find<RectTransform>("Options_horizontalLayout", options.transform).GetComponent<CanvasGroup>().alpha, "The page with the window's size is not for a phone");
        Slider[] sliders = sound.GetComponentsInChildren<Slider>();
        Assert.AreEqual(3, sliders.Length, "Effects, menus and music");
        foreach (Slider slider in sliders)
        {
            foreach (float share in new[] { 0.25f, 0.8f })
            {
                _fingers.Down(5, PlaceOf(Track(slider), 0.5f));
                yield return Frames(2);
                _fingers.Move(5, PlaceOf(Track(slider), share));
                yield return Frames(2);
                _fingers.Up(5);
                yield return Frames(2);
                Assert.AreEqual(share, slider.normalizedValue, 0.12f, $"{slider.transform.parent.name}: the slider should follow the finger");
            }
        }
        Button close = Find<Button>("Close_button", options.transform);
        Assert.GreaterOrEqual(ScreenRect(close).height, 30f, "The X is too small");
        yield return Tap(close);
        yield return UntilRealTime(() => !options.gameObject.activeInHierarchy, "The X should close the options", 5f);
        PauseMenu menu = Fight.PlayerOne.PlayerUI.PauseMenu;
        Assert.IsTrue(menu.gameObject.activeInHierarchy, "Back in the pause menu");
        yield return WaitRealTime(0.3f);
        yield return Tap(InPause("Resume_button"));
        yield return UntilRealTime(() => !menu.gameObject.activeInHierarchy && Time.timeScale == 1f, "RESUME after the options", 5f);
    }

    /// <summary>The phone is turned, or the browser's bar comes up, while the menu is open: it moves, and goes on answering.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator PauseMenu_LaidOutAgainWhileItIsOpen_StillAnswers()
    {
        yield return StartFight();
        yield return OpenPauseMenu();
        PauseMenu menu = Fight.PlayerOne.PlayerUI.PauseMenu;
        for (int i = 1; i <= 2; i++)
        {
            float before = PlaceOf(InPause("Resume_button")).y;
            _page.top += 30f;
            _page.lost++;
            yield return WaitRealTime(0.3f);
            Assert.AreNotEqual(before, PlaceOf(InPause("Resume_button")).y, "The menu should have moved");
            bool shown = TrainingSettings.ShowHurtboxes;
            yield return Tap(Find<Button>("Hitboxes_button", menu.transform));
            Assert.AreNotEqual(shown, TrainingSettings.ShowHurtboxes, $"The menu should still answer (change {i})");
        }
        yield return Tap(InPause("Resume_button"));
        yield return UntilRealTime(() => !menu.gameObject.activeInHierarchy && Time.timeScale == 1f, "RESUME by tap should go on", 5f);
    }

    /// <summary>
    /// The phone is turned, or the match ends, while he is pressing: the menu comes up under his fingers. They press nothing in it.
    /// </summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator MenuUnderAFinger_IsNotPressedByIt([Values("Restart_button", "Quit_button")] string button)
    {
        yield return StartFight();
        yield return OpenPauseMenu();
        PauseMenu menu = Fight.PlayerOne.PlayerUI.PauseMenu;
        Vector2 place = PlaceOf(InPause(button));
        yield return Tap(InPause("Resume_button"));
        yield return UntilRealTime(() => Controls.Scene == TouchScene.Fight, "RESUME by tap should go on", 5f);
        yield return Frames(3);

        GameplayManager fight = Fight;
        _fingers.Down(1, place + Vector2.right * 3f);
        _fingers.Down(2, TouchButton.Pause); // another finger that stays
        yield return Frames(3);
        _page.lost++;
        _page.hidden++; // like turning it, this opens the menu
        yield return UntilRealTime(() => menu.gameObject.activeInHierarchy, "The menu should open", 5f);
        yield return Frames(3);
        _fingers.Move(1, place);
        yield return WaitRealTime(0.3f);
        _fingers.Up(1);
        yield return WaitRealTime(1f);
        Assert.AreEqual(fight, Fight, $"The finger was there before the menu: it should not have pressed {button}");
        Assert.IsTrue(menu.gameObject.activeInHierarchy, "The menu should still be open");
        // The same finger, landing again.
        yield return Tap(InPause("Resume_button"));
        yield return UntilRealTime(() => !menu.gameObject.activeInHierarchy && Time.timeScale == 1f, "RESUME by tap should go on", 5f);
    }

    private static InputSystemUIInputModule MenuInput => (InputSystemUIInputModule)EventSystem.current.currentInputModule;

    /// <summary>Browsers pretend that a mouse moved when a finger taps. Unity's menus then took every later finger for that mouse.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator PauseMenu_AnswersTaps_AlsoWhenTheBrowserPretendsAMouse()
    {
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        try
        {
            yield return StartFight();
            _fingers.Down(5, new Vector2(_page.width * 0.5f, _page.height * 0.5f));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(20f, 20f), delta = new Vector2(1f, 0f) });
            yield return Frames(2);
            _fingers.Up(5);
            yield return Frames(3);
            Assert.IsTrue(TouchControls.InUse, "On a phone there is no mouse that could put the controls away");
            // (Taps only get lost with the fight's locked cursor, which there is none of without a window: so this, too.)
            Assert.AreEqual(UIPointerBehavior.AllPointersAsIs, MenuInput.pointerBehavior, "The menus should keep mouse and fingers apart");
            yield return OpenPauseMenu();
            PauseMenu menu = Fight.PlayerOne.PlayerUI.PauseMenu;
            yield return Tap(InPause("Resume_button"));
            yield return UntilRealTime(() => !menu.gameObject.activeInHierarchy && Time.timeScale == 1f, "RESUME by tap should go on", 5f);
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
        }
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator Restart_ByTap_StartsTheFightOver_WithTheTouchControls()
    {
        yield return StartFight();
        GameplayManager old = Fight;
        yield return OpenPauseMenu();
        yield return Tap(InPause("Restart_button"));
        yield return UntilRealTime(() => Fight != null && Fight != old && Fight.PlayerOne != null && Fight.IsDialogueRunning, "RESTART should load the fight again", 20f);
        yield return SkipDialogue();
        yield return UntilRealTime(() => Fight.HasGameStarted && GameSimulation.Run, "The round never started", 30f);
        yield return Frames(3);
        Assert.AreEqual(TouchScene.Fight, Controls.Scene);
        Assert.IsFalse(GameSimulation._players[0].isAi, "Player 1 is still the one with the phone");
        _fingers.Down(2, TouchButton.Medium);
        yield return null;
        Assert.AreEqual("5M", GameSimulation._players[0].animation);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator Quit_ByTap_StartsThePlatformerOver([Values("Quit_button", "QuitToCharacterSelect_button")] string button)
    {
        yield return StartFight();
        PlatformerLevel.PlayFromTheStart(); // SkipToBattle was only for this test
        yield return OpenPauseMenu();
        yield return Tap(InPause(button));
        yield return UntilRealTime(() =>
        {
            _level = Object.FindAnyObjectByType<PlatformerLevel>();
            return _level != null && !_level.InBattle && Controls.Scene == TouchScene.Platformer;
        }, $"{button} should start the platformer over", 20f);
        yield return Wait(0.4f);
        float x = Him.x;
        _fingers.Down(1, TouchButton.Right);
        yield return Wait(0.3f);
        Assert.Greater(Him.x, x + 0.8f, "The platformer should be playable by touch again");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator MatchOver_RematchByTap_FightsAgain()
    {
        yield return StartFight();
        GameplayManager.MatchOverOverride = null;
        for (int round = 1; round <= 2; round++)
        {
            yield return UntilRealTime(() => Fight.HasGameStarted, $"Round {round} never started", 20f);
            GameSimulation._players[0].health = 4000;
            Fight.RoundOver(true);
            yield return UntilRealTime(() => !Fight.HasGameStarted, "The round never ended", 20f);
        }
        BaseMenu menu = Fight.MatchOverMenu;
        yield return UntilRealTime(() => menu.gameObject.activeInHierarchy && Time.timeScale == 0f, "The match-over menu never came", 20f);
        yield return Frames(5);
        Assert.AreEqual(TouchScene.Nothing, Controls.Scene);
        foreach (string button in new[] { "Rematch_button", "QuitToCharacterSelect_button", "Quit_button" })
        {
            Rect rect = ScreenRect(Find<Button>(button, menu.transform));
            Assert.GreaterOrEqual(rect.height, TouchMenus.FingerSize - 0.5f, $"{button} is too low");
            Assert.IsTrue(rect.yMin >= 0f && rect.yMax <= _page.height && rect.xMin >= 0f && rect.xMax <= _page.width, $"{button} is not on the screen: {rect}");
        }
        yield return Tap(Find<Button>("Rematch_button", menu.transform));
        yield return UntilRealTime(() => Fight.HasGameStarted && Time.timeScale == 1f, "REMATCH should start a new match", 20f);
        yield return UntilRealTime(() => GameSimulation.Run, "The round never started", 20f);
        yield return Frames(3);
        Assert.AreEqual(TouchScene.Fight, Controls.Scene);
        yield return Until(() => GameSimulation._players[0].state == "Idle", "He stands");
        _fingers.Down(2, TouchButton.Heavy);
        yield return null;
        Assert.AreEqual("5H", GameSimulation._players[0].animation, "The rematch should be playable by touch");
    }

    // ---------------------------------------------------------------- the computer

    /// <summary>Switching to the touch screen and back changes nothing of what a computer shows.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator OnAComputer_EverythingIsWhereItWas()
    {
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();
        try
        {
            Controls.Use(false);
            TouchKeys.Remove();
            PlatformerLevel.PlayFromTheStart();
            SceneManager.LoadScene("FightSpace");
            yield return null;
            yield return null;
            yield return Wait(0.3f);
            string platformer = Describe();
            Assert.IsNull(TouchKeys.Device, "A computer should not get the fingers' keyboard");
            Assert.IsFalse(AnyTouchCanvas(), "No touch controls on a computer");

            PlatformerLevel.SkipToBattle = true;
            SceneManager.LoadScene("FightSpace");
            yield return null;
            yield return null;
            yield return UntilRealTime(() => Fight != null && Fight.PlayerOne != null && Fight.IsDialogueRunning, "The dialogue never came", 20f);
            TextMeshProUGUI prompt = Find<TextMeshProUGUI>("Prompt_text", Fight.IntroUI.transform);
            StringAssert.Contains("key", prompt.text, "The hint should be for the keyboard");
            Fight.SkipIntro();
            yield return UntilRealTime(() => Fight.HasGameStarted && GameSimulation.Run, "The round never started", 30f);
            foreach (CpuController cpu in Object.FindObjectsByType<CpuController>(FindObjectsSortMode.None)) cpu.enabled = false;
            yield return UntilNothingMoves();
            Assert.IsFalse(AnyTouchCanvas(), "No touch controls on a computer");
            string before = Describe();

            Controls.Use(true);
            yield return Wait(0.5f);
            Assert.IsTrue(AnyTouchCanvas());
            Assert.AreNotEqual(before, Describe(), "On a phone the picture should be another one");
            StringAssert.Contains("Tap", prompt.text);

            Controls.Use(false);
            yield return UntilNothingMoves();
            Assert.IsFalse(AnyTouchCanvas(), "The touch controls should be gone");
            StringAssert.Contains("key", prompt.text);
            Assert.AreEqual(before, Describe(), "Everything should be back where it was");
            Assert.AreEqual(UIPointerBehavior.SingleMouseOrPenButMultiTouchAndTrack, MenuInput.pointerBehavior, "The menus' mouse, too");

            SceneManager.LoadScene("FightSpace");
            PlatformerLevel.PlayFromTheStart();
            yield return null;
            yield return null;
            yield return Wait(0.3f);
            Assert.AreEqual(platformer, Describe(), "The platformer, too");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
        }
    }

    /// <summary>The camera follows the fighters softly: until it rests.</summary>
    private static IEnumerator UntilNothingMoves()
    {
        string last = "";
        for (int i = 0; i < 20; i++)
        {
            yield return Wait(0.5f);
            string now = Describe();
            if (now == last) yield break;
            last = now;
        }
        Assert.Fail("The picture never comes to rest");
    }

    private static bool AnyTouchCanvas()
    {
        foreach (Canvas canvas in Controls.GetComponentsInChildren<Canvas>()) // only the ones that are shown
            if (canvas.enabled) return true;
        return false;
    }

    /// <summary>Every camera, every canvas and every piece of the menus: where it is and how big.</summary>
    private static string Describe()
    {
        var lines = new List<string>();
        foreach (Camera camera in Camera.allCameras)
        {
            Vector3 p = camera.transform.position;
            lines.Add($"{camera.name} at {p.x:0.0} {p.y:0.0} {p.z:0.0} size {camera.orthographicSize:0.00} angle {camera.fieldOfView:0.0} {camera.backgroundColor}");
        }
        foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (canvas.transform.IsChildOf(Controls.transform)) continue;
            lines.Add($"{canvas.name} {canvas.enabled} {canvas.isActiveAndEnabled} scale {canvas.scaleFactor:0.000}");
            foreach (string menu in new[] { "Pause_canvas", "PopUpOptions_canvas", "MatchOver_canvas", "Intro_canvas", "Music_canvas", "PlayerUIDialogue" })
                if (canvas.name.StartsWith(menu))
                    foreach (RectTransform piece in canvas.GetComponentsInChildren<RectTransform>(true))
                        if (piece != canvas.transform)
                            lines.Add($"  {piece.name} {piece.anchorMin} {piece.anchorMax} {piece.sizeDelta} {(piece.TryGetComponent(out CanvasGroup group) ? group.alpha : 1f)}");
        }
        lines.Sort();
        return string.Join("\n", lines);
    }

    // ---------------------------------------------------------------- pictures

    /// <summary>
    /// Pictures of the fight on many phones, for looking at (only with the folder for them in CYBERNET_SHOT_DIR). The menus are
    /// looked at in the browser: their size follows the real screen.
    /// </summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator Pictures()
    {
        string folder = System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");
        if (string.IsNullOrEmpty(folder)) Assert.Ignore("No folder for the pictures");
        yield return StartPlatformer();
        foreach ((string name, TouchPage.Info phone) in Phones.All)
        {
            _page = phone;
            yield return Frames(3);
            Save(folder, $"{name} - platformer");
        }
        _page = Phones.All[0].info;
        yield return StartFight();
        PlayerNetwork me = GameSimulation._players[0], foe = GameSimulation._players[1];
        foreach ((string name, TouchPage.Info phone) in Phones.All)
        {
            _page = phone;
            yield return Frames(2);
            if (Time.timeScale == 0f) Fight.PlayerOne.PlayerUI.PauseMenu.ClosePause(); // the phone was turned
            foreach ((string what, float x) in new[] { ("close", 14f), ("far", 100f) })
            {
                me.position = new DemonVector2((DemonFloat)(-x), DemonicsPhysics.GROUND_POINT);
                foe.position = new DemonVector2((DemonFloat)x, DemonicsPhysics.GROUND_POINT);
                me.arcanaGauge = 700;
                me.shadowGauge = GameSimulation.maxShadowGauge;
                yield return Frames(40);
                _fingers.Stick(3);
                _fingers.Down(2, TouchButton.Light);
                yield return Frames(3);
                Save(folder, $"{name} - fight {what}");
                _fingers.AllUp();
                yield return Frames(2);
            }
        }
    }

    private void Save(string folder, string name)
    {
        Texture2D picture = FightSpaceSceneTests.RenderAllCameras(Mathf.RoundToInt(_page.width * _page.pixelsPerPoint), Mathf.RoundToInt(_page.height * _page.pixelsPerPoint));
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
        Object.Destroy(picture);
    }

    // ---------------------------------------------------------------- tools

    private static void AssertNothingHeld(string when)
    {
        foreach (KeyControl key in TouchKeys.Device.allKeys)
            Assert.IsFalse(key != null && key.isPressed, $"{when}: {key?.keyCode} is still down");
        Assert.AreEqual(5, Controls.Stick.Direction, $"{when}: the stick is still held");
    }

    private static IEnumerator Frames(int count)
    {
        for (int i = 0; i < count; i++) yield return null;
    }

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
    }

    private static IEnumerator WaitRealTime(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    private static IEnumerator Until(System.Func<bool> condition, string what, int frames = 400)
    {
        for (int i = 0; i < frames && !condition(); i++) yield return null;
        Assert.IsTrue(condition(), $"{what}: not within {frames} frames");
    }

    private static IEnumerator UntilRealTime(System.Func<bool> condition, string what, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end && !condition()) yield return null;
        Assert.IsTrue(condition(), $"{what}: not within {seconds} s");
    }
}
