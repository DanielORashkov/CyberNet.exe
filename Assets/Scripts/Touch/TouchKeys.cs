using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Users;

/// <summary>
/// The keyboard the fingers press: a second, virtual keyboard next to the real one. The fight and the platformer read it
/// through the very same key bindings, so on a phone everything has the same rules and the same timing as on a computer.
/// It only exists once the screen has been touched, or on a phone: a computer without a touch screen never gets it.
/// </summary>
public static class TouchKeys
{
    public const string DeviceName = "TouchKeyboard";
    /// <summary>The second player's keyboard that Darklings adds for every fight (GameplayManager). Nobody types on it.</summary>
    private const string DarklingsSecondKeyboard = "KeyboardTwo";

    private static Keyboard _device;
    /// <summary>Null until Create.</summary>
    public static Keyboard Device => _device != null && _device.added ? _device : null;

    private static readonly HashSet<Key> _down = new HashSet<Key>();

    /// <summary>The key of a button: the same as on the keyboard. (The pause button needs none: it opens the menu itself.)</summary>
    public static Key KeyOf(TouchButton button)
    {
        switch (button)
        {
            case TouchButton.Light: return Key.J;
            case TouchButton.Medium: return Key.K;
            case TouchButton.Heavy: return Key.L;
            case TouchButton.Boost: return Key.U; // light + medium
            case TouchButton.Grab: return Key.I;
            case TouchButton.Super: return Key.O; // medium + heavy
            case TouchButton.Burst: return Key.M;
            case TouchButton.Left: return Key.A;
            case TouchButton.Right: return Key.D;
            case TouchButton.Jump: return Key.W;
            default: return Key.None;
        }
    }

    public static void Create()
    {
        if (Device != null) return;
        Remove();
        Keyboard before = Keyboard.current;
        _device = InputSystem.AddDevice<Keyboard>(DeviceName);
        before?.MakeCurrent();
    }

    public static void Remove()
    {
        _down.Clear();
        for (int i = InputSystem.devices.Count - 1; i >= 0; i--)
            if (InputSystem.devices[i].name == DeviceName) InputSystem.RemoveDevice(InputSystem.devices[i]);
        _device = null;
    }

    /// <summary>Exactly these keys are down now. Called while the touches are read, it counts in the same frame.</summary>
    /// <param name="direction">The stick, as numbers on a number pad: 5 = nothing, 6 = right, 2 = down, 3 = both...</param>
    public static void Hold(int direction, IEnumerable<TouchButton> buttons)
    {
        if (Device == null) return;
        var state = new KeyboardState();
        int x = (direction - 1) % 3 - 1, y = (direction - 1) / 3 - 1;
        _next.Clear();
        if (x < 0) _next.Add(Key.A);
        if (x > 0) _next.Add(Key.D);
        if (y < 0) _next.Add(Key.S);
        if (y > 0) _next.Add(Key.W);
        foreach (TouchButton button in buttons)
            if (KeyOf(button) != Key.None) _next.Add(KeyOf(button));
        if (_next.SetEquals(_down)) return;
        foreach (Key key in _next) state.Press(key);
        InputSystem.QueueStateEvent(Device, state);
        _down.Clear();
        _down.UnionWith(_next);
    }

    private static readonly HashSet<Key> _next = new HashSet<Key>();

    /// <summary>
    /// A fighter and the menus only listen to the devices they were given when they were switched on. This adds another one
    /// next to those, so the real keyboard goes on working.
    /// </summary>
    public static void Connect(PlayerInput listener, InputDevice device)
    {
        if (listener == null || device == null || !device.added || !listener.isActiveAndEnabled || !listener.user.valid) return;
        foreach (InputDevice paired in listener.user.pairedDevices)
            if (paired == device) return;
        InputUser.PerformPairingWithDevice(device, listener.user);
    }

    /// <summary>
    /// The keyboard player 1 gets for the fight: the one used last, but a real one if there is any. The fingers' keyboard is
    /// added to it (Connect). Null = there is none at all.
    /// </summary>
    public static Keyboard ForPlayerOne()
    {
        if (IsReal(Keyboard.current)) return Keyboard.current;
        foreach (InputDevice device in InputSystem.devices)
            if (device is Keyboard keyboard && IsReal(keyboard)) return keyboard;
        return Device ?? Keyboard.current ?? InputSystem.GetDevice<Keyboard>();
    }

    /// <summary>A keyboard somebody types on.</summary>
    public static bool IsReal(InputDevice device) =>
        device is Keyboard && device.added && device.name != DeviceName && !device.name.StartsWith(DarklingsSecondKeyboard);
}
