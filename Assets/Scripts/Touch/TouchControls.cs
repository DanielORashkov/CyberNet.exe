using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

/// <summary>
/// Plays the game with fingers. It reads the touch screen, decides what each finger is on (TouchLayout, TouchStick) and
/// presses the same keys a player at a computer would press (TouchKeys): nothing in the fight or the platformer knows that
/// there is a touch screen, so the moves, the timing and the rules cannot differ.
///
/// It shows on phones and tablets from the start, and on a computer with a touch screen from the first touch on. A key on a
/// real keyboard, or a real mouse, puts it away again. On a computer without a touch screen it does nothing at all.
///
/// No key ever stays down: a finger that slides off its button lets go of it, and everything is let go of when the tab, the
/// phone's position or the part of the game changes. Whatever finger is still on the glass then has to land again.
///
/// This class only knows what is pressed. TouchView draws the controls, TouchHud the bars, TouchFightCamera and
/// TouchLevelCamera frame the picture above them and TouchMenus makes the menus big enough for fingers.
/// </summary>
[DefaultExecutionOrder(-7000)] // before everything that asks what is pressed or shown in this frame
public class TouchControls : MonoBehaviour
{
    /// <summary>
    /// Two taps to the same side dash when they are at most PlayerController.DashTime fight frames (0.2 s) apart. A thumb has to
    /// leave the glass in between, which takes longer than letting a key come up, so it gets this many frames (0.3 s).
    /// </summary>
    public const int SlowDashTime = 18;
    /// <summary>After a touch, browsers may pretend for a moment that a mouse did the same.</summary>
    private const float NoMouseAfterTouch = 1f;

    public static TouchControls Instance { get; private set; }
    /// <summary>The player uses the touch screen: the controls are shown, and everything is laid out for a phone.</summary>
    public static bool InUse { get; private set; }
    /// <summary>The touch screen was put to use or away, or something else is shown on it (Layout).</summary>
    public static event Action Changed;

    public TouchLayout Layout { get; private set; }
    public TouchPage.Info Page { get; private set; }
    public TouchStick Stick { get; } = new TouchStick();
    public TouchScene Scene => Layout != null ? Layout.Scene : TouchScene.Nothing;
    /// <summary>The level that is loaded: the platformer, and what loads its fight.</summary>
    public PlatformerLevel Level { get; private set; }
    public CyberNetBattleLoader Battle { get; private set; }

    private class Finger
    {
        public int id;
        public bool onStick, onButton;
        public TouchButton button;
    }

    private readonly List<Finger> _fingers = new List<Finger>();
    /// <summary>All fingers on the glass, also the ones that were let go of.</summary>
    private readonly HashSet<int> _onGlass = new HashSet<int>();
    private TouchBlocker _blocker;
    private readonly HashSet<TouchButton> _pressed = new HashSet<TouchButton>();
    private readonly List<int> _passed = new List<int>();
    private TouchLayout.LevelSize _levelSize;
    private PlayerInput _playerOne;
    private InputSystemUIInputModule _menuInput;
    private UIPointerBehavior _menuPointers;
    private bool _wanted, _pauseAsked;
    private float _lastTouch = float.NegativeInfinity;
    private int _direction = 5, _tapDirection = 5, _tapFrame;

    public bool IsPressed(TouchButton button) => _pressed.Contains(button);
    public int FingerCount => _fingers.Count;
    public TouchLayout.LevelSize LevelSize => _levelSize;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        InUse = false;
        Changed = null;
        TouchPage.Override = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (Instance != null) return;
        var root = new GameObject("TouchControls");
        DontDestroyOnLoad(root);
        root.AddComponent<TouchControls>();
    }

    private void Awake()
    {
        Instance = this;
        Page = TouchPage.Read();
        gameObject.AddComponent<TouchView>();
        gameObject.AddComponent<TouchHud>();
        gameObject.AddComponent<TouchLevelCamera>();
        gameObject.AddComponent<TouchMenus>();
        _blocker = gameObject.AddComponent<TouchBlocker>();
        if (Page.handheld) Use(true);
    }

    private void OnEnable()
    {
        InputSystem.onEvent += OnInputEvent;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        InputSystem.onEvent -= OnInputEvent;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        TouchKeys.Remove();
        InUse = false;
        Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlatformerLevel level = FindAnyObjectByType<PlatformerLevel>();
        if (level != Level && level != null && !level.InBattle) _levelSize = level.MeasureForTouch();
        Level = level;
        Battle = FindAnyObjectByType<CyberNetBattleLoader>(FindObjectsInactive.Include);
    }

    /// <summary>Puts the touch screen to use, or away.</summary>
    public void Use(bool touch)
    {
        _wanted = touch;
        if (InUse == touch) return;
        ReleaseAll();
        InUse = touch;
        if (touch)
        {
            Page = TouchPage.Read();
            TouchKeys.Create();
            LayOut();
        }
        else if (_menuInput != null)
        {
            _menuInput.pointerBehavior = _menuPointers;
            _menuInput = null;
        }
        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- fingers

    /// <summary>
    /// Every single change of every device, in the order they happened. The keys pressed here are read in the same frame,
    /// after the touch that pressed them.
    /// </summary>
    private void OnInputEvent(InputEventPtr change, InputDevice device)
    {
        if (device is Touchscreen screen)
        {
            // Piece by piece: a browser and a phone send a shorter record of a touch than TouchState, which is never read as a whole.
            TouchControl touch = screen.primaryTouch;
            if (change.IsA<StateEvent>() && touch.touchId.ReadValueFromEvent(change, out int id)
                && touch.position.ReadValueFromEvent(change, out Vector2 at) && touch.phase.ReadValueFromEvent(change, out TouchPhase phase))
                OnTouch(id, phase, at);
        }
        else if (!InUse) return;
        else if (TouchKeys.IsReal(device))
        {
            if (change.HasButtonPress()) _wanted = false;
        }
        else if (device is Mouse mouse && !Page.handheld && Time.realtimeSinceStartup - _lastTouch > NoMouseAfterTouch)
        {
            if (change.HasButtonPress() || mouse.delta.ReadValueFromEvent(change, out Vector2 moved) && moved.sqrMagnitude > 9f) _wanted = false;
        }
    }

    private void OnTouch(int id, TouchPhase phase, Vector2 pixel)
    {
        _lastTouch = Time.realtimeSinceStartup;
        if (phase == TouchPhase.Began)
        {
            _onGlass.Add(id);
            _blocker.Fingers.Remove(id);
        }
        else if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled) _onGlass.Remove(id);
        if (!InUse)
        {
            // This finger only brings the controls up: he could not see what he was touching.
            if (phase == TouchPhase.Began) _wanted = true;
            return;
        }
        Vector2 at = pixel / Page.pixelsPerPoint;
        switch (phase)
        {
            case TouchPhase.Began: Land(id, at); break;
            case TouchPhase.Moved: Slide(id, at); break;
            case TouchPhase.Ended:
                Finger finger = Find(id);
                if (finger != null && finger.onStick) Slide(id, at); // a quick flick ends where it was going
                Lift(id, true);
                break;
            case TouchPhase.Canceled: Lift(id, false); break;
        }
    }

    private Finger Find(int id)
    {
        foreach (Finger finger in _fingers)
            if (finger.id == id) return finger;
        return null;
    }

    private void Land(int id, Vector2 at)
    {
        Lift(id, false); // never two fingers with the same number
        var finger = new Finger { id = id };
        _fingers.Add(finger);
        if (Scene == TouchScene.Intro) NetworkInput.SKIP_INPUT = true; // "any key" skips the dialogue

        _passed.Clear();
        if (Layout.HasStick && !Stick.Held && Layout.StickArea.Contains(at) && !Layout.ButtonAt(at, 0f, out _))
        {
            finger.onStick = true;
            Stick.Begin(at, Time.time, _passed);
        }
        else
            finger.onButton = Layout.ButtonAt(at, out finger.button);
        PressKeys();
    }

    private void Slide(int id, Vector2 at)
    {
        Finger finger = Find(id);
        if (finger == null) return; // it was let go of meanwhile: it has to land again
        _passed.Clear();
        if (finger.onStick)
            Stick.Move(at, Time.time, _passed);
        else
        {
            // Onto another button: that one. Off his button: still his, until he is as far away as a finger may land.
            bool on = Layout.ButtonAt(at, 0f, out TouchButton button);
            if (!on && finger.onButton && Layout.Buttons.TryGetValue(finger.button, out Rect his) && TouchLayout.Distance(his, at) <= TouchLayout.Reach) return;
            if (on == finger.onButton && button == finger.button) return;
            finger.onButton = on;
            finger.button = button;
        }
        PressKeys();
    }

    /// <param name="onPurpose">He lifted it. False: the phone took it away.</param>
    private void Lift(int id, bool onPurpose)
    {
        Finger finger = Find(id);
        if (finger == null) return;
        _fingers.Remove(finger);
        if (finger.onStick) Stick.End();
        // The menu opens when the finger leaves: opened under it, the finger would press something in the menu as well.
        if (onPurpose && finger.onButton && finger.button == TouchButton.Pause) _pauseAsked = true;
        _passed.Clear();
        PressKeys();
    }

    /// <summary>Lets go of everything. Fingers that are still on the glass count again when they land the next time.</summary>
    public void ReleaseAll()
    {
        _fingers.Clear();
        _passed.Clear();
        _pauseAsked = false;
        _tapDirection = 5;
        _blocker.Fingers.UnionWith(_onGlass);
        Stick.End();
        PressKeys();
    }

    /// <summary>Presses the keys the fingers are on now: every direction the thumb went through first, one after the other.</summary>
    private void PressKeys()
    {
        _pressed.Clear();
        foreach (Finger finger in _fingers)
            if (finger.onButton) _pressed.Add(finger.button);
        foreach (int direction in _passed) Point(direction);
        Point(Stick.Direction);
    }

    private void Point(int direction)
    {
        bool tapped = _direction == 5 && (direction == 4 || direction == 6);
        _direction = direction;
        TouchKeys.Hold(direction, _pressed);
        if (!tapped) return;

        int frame = DemonicsWorld.Frame, since = frame - _tapFrame;
        bool twice = direction == _tapDirection && since >= 0 && since <= SlowDashTime;
        if (twice && since > PlayerController.DashTime)
        {
            // Too slow for a keyboard, but not for a thumb: the key comes up and goes down once more, which the fight takes for two taps.
            TouchKeys.Hold(5, _pressed);
            TouchKeys.Hold(direction, _pressed);
        }
        _tapDirection = twice ? 5 : direction; // a dash uses up both taps
        _tapFrame = frame;
    }

    // ---------------------------------------------------------------- what is shown

    private void Update()
    {
        if (_wanted != InUse) Use(_wanted);
        if (!InUse) return;

        TouchPage.Info before = Page;
        Page = TouchPage.Read();
        bool turned = Page.height > Page.width != Layout.Upright;
        if (_pauseAsked || Page.hidden != before.hidden || turned) Pause(); // he comes back to the pause menu, not into a punch
        _pauseAsked = false;
        // The browser took the fingers away without telling us which: another tab, a phone call, a lost touch.
        if (Page.lost != before.lost || Page.fingers == 0 && _fingers.Count > 0) ReleaseAll();
        if (!Page.SameShape(before) || SceneNow() != Scene) LayOut();
    }

    /// <summary>After the game has switched its inputs on and off in this frame.</summary>
    private void LateUpdate()
    {
        if (InUse) Connect();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) ReleaseAll();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) ReleaseAll();
    }

    private void LayOut()
    {
        ReleaseAll();
        Layout = new TouchLayout(SceneNow(), Page.width, Page.height, Page.left, Page.right, Page.top, Page.bottom,
            Level != null ? _levelSize : (TouchLayout.LevelSize?)null);
        Stick.Place(Layout.StickHome, Layout.StickRadius);
        Changed?.Invoke();
    }

    /// <summary>What is being played right now.</summary>
    private TouchScene SceneNow()
    {
        if (Level != null && !Level.InBattle) return TouchScene.Platformer;
        GameplayManager fight = GameplayManager.Instance;
        if (fight == null || fight.PlayerOne == null || Battle != null && !Battle.Ready) return TouchScene.Nothing;
        if (fight.IsDialogueRunning) return TouchScene.Intro;
        // The fight stops listening to player 1 while a menu is open.
        PlayerInput playerOne = PlayerOne(fight);
        return playerOne != null && playerOne.isActiveAndEnabled && ScreenFade.Alpha < 1f ? TouchScene.Fight : TouchScene.Nothing;
    }

    private PlayerInput PlayerOne(GameplayManager fight)
    {
        if (_playerOne == null || _playerOne.gameObject != fight.PlayerOne.gameObject) _playerOne = fight.PlayerOne.GetComponent<PlayerInput>();
        return _playerOne;
    }

    /// <summary>Opens the pause menu, if he is in the fight. A key has to be held for it; the button asks for nothing else.</summary>
    private void Pause()
    {
        if (SceneNow() != TouchScene.Fight) return;
        ReleaseAll();
        GameplayManager.Instance.PlayerOne.PlayerUI.OpenPause(true);
    }

    /// <summary>The fighter listens to the fingers' keyboard as well, and the menus to the touch screen.</summary>
    private void Connect()
    {
        GameplayManager fight = GameplayManager.Instance;
        if (fight == null || fight.PlayerOne == null) return;
        TouchKeys.Connect(PlayerOne(fight), TouchKeys.Device);
        if (fight.PlayerInput != null && fight.PlayerInput != _playerOne)
        {
            TouchKeys.Connect(fight.PlayerInput, SceneSettings.ControllerOne);
            TouchKeys.Connect(fight.PlayerInput, Touchscreen.current);
        }
        // Browsers pretend that a mouse moved when a finger taps. The menus take mouse and finger for one pointer, and once they
        // have been mixed up they take every following finger for the mouse, and no button answers any more. So: apart.
        var menuInput = EventSystem.current != null ? EventSystem.current.currentInputModule as InputSystemUIInputModule : null;
        if (menuInput == null || menuInput == _menuInput) return;
        _menuInput = menuInput;
        _menuPointers = menuInput.pointerBehavior;
        menuInput.pointerBehavior = UIPointerBehavior.AllPointersAsIs;
    }
}
