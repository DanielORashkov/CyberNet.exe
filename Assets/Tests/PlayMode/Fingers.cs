using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

/// <summary>
/// Fingers on a touch screen, for tests: what they do goes the same way as a real finger's, from the touch screen device on.
/// Places are points, like in TouchLayout. A finger counts in the next frame, like a key.
/// </summary>
public class Fingers
{
    /// <summary>The thumb on the stick; the buttons get other fingers.</summary>
    public const int Thumb = 1;

    private readonly Touchscreen _screen;
    private readonly Dictionary<int, Vector2> _at = new Dictionary<int, Vector2>();

    public Fingers() => _screen = InputSystem.AddDevice<Touchscreen>();

    public Touchscreen Screen => _screen;

    private static TouchControls Controls => TouchControls.Instance;

    public void Down(int finger, Vector2 at) => Send(finger, TouchPhase.Began, at);
    public void Down(int finger, TouchButton button) => Down(finger, Controls.Layout.Buttons[button].center);
    public void Move(int finger, Vector2 to) => Send(finger, TouchPhase.Moved, to);
    public void Up(int finger) => Send(finger, TouchPhase.Ended, _at[finger]);
    /// <summary>The browser takes the finger away.</summary>
    public void Cancel(int finger) => Send(finger, TouchPhase.Canceled, _at[finger]);

    public bool IsDown(int finger) => _at.ContainsKey(finger);

    /// <summary>The thumb holds the stick this way (numpad). It lands in the middle first; 5 lifts it.</summary>
    public void Stick(int direction)
    {
        if (direction == 5)
        {
            if (IsDown(Thumb)) Up(Thumb);
            return;
        }
        if (!IsDown(Thumb)) Down(Thumb, Controls.Layout.StickHome);
        Move(Thumb, OnTheRim(direction));
    }

    /// <summary>Where the thumb is when it holds the stick this way, seen from where the stick is drawn.</summary>
    public static Vector2 OnTheRim(int direction, float share = 0.95f)
    {
        var way = new Vector2((direction - 1) % 3 - 1, (direction - 1) / 3 - 1);
        return Controls.Layout.StickHome + way.normalized * Controls.Layout.StickRadius * share;
    }

    public void AllUp()
    {
        foreach (int finger in new List<int>(_at.Keys)) Up(finger);
    }

    /// <summary>All of them are gone, and the touch screen too.</summary>
    public void Remove()
    {
        AllUp();
        InputSystem.RemoveDevice(_screen);
    }

    /// <summary>A browser gives a finger the lowest number that is free: one finger alone is always number 1.</summary>
    private readonly Dictionary<int, int> _numbers = new Dictionary<int, int>();

    private void Send(int finger, TouchPhase phase, Vector2 at)
    {
        if (!_numbers.TryGetValue(finger, out int number))
        {
            number = 1;
            while (_numbers.ContainsValue(number)) number++;
            _numbers[finger] = number;
        }
        InputSystem.QueueStateEvent(_screen, new BrowserTouch { touchId = number, phase = (byte)phase, position = at * Controls.Page.pixelsPerPoint });
        if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
        {
            _at.Remove(finger);
            _numbers.Remove(finger);
        }
        else _at[finger] = at;
    }
}

/// <summary>
/// A touch as browsers and phones send it: the beginning of Unity's own TouchState, without what the Input System adds to it.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 36)]
public struct BrowserTouch : IInputStateTypeInfo
{
    [FieldOffset(0)] public int touchId;
    [FieldOffset(4)] public Vector2 position;
    [FieldOffset(32)] public byte phase;

    public FourCC format => new FourCC('T', 'O', 'U', 'C');
}

/// <summary>The screens of real phones and tablets, in points, with what the notch, the corners and the browser's bars take away.</summary>
public static class Phones
{
    public static readonly (string name, TouchPage.Info info)[] All =
    {
        Screen("iPhone on its side", 844, 390, 47, 47, 0, 21),
        Screen("iPhone on its side in Safari", 844, 340, 47, 47, 0, 21),
        Screen("iPhone upright", 390, 844, 0, 0, 47, 34),
        Screen("iPhone upright in Safari", 390, 664),
        Screen("iPhone Pro Max on its side", 932, 430, 59, 59, 0, 21),
        Screen("iPhone Pro Max upright", 430, 932, 0, 0, 59, 34),
        Screen("iPhone SE on its side", 667, 375),
        Screen("iPhone SE on its side in Safari", 667, 325),
        Screen("iPhone SE upright", 375, 667),
        Screen("iPhone SE upright in Safari", 375, 553),
        Screen("small Android on its side", 640, 360),
        Screen("small Android on its side in Chrome", 640, 304),
        Screen("small Android upright in Chrome", 360, 560),
        Screen("Pixel on its side", 915, 412, 34, 0, 0, 0),
        Screen("Pixel upright", 412, 915, 0, 0, 34, 0),
        Screen("Galaxy S on its side in Chrome", 780, 304),
        Screen("open folding phone", 720, 798),
        Screen("open folding phone on its side", 841, 701),
        Screen("iPad on its side", 1180, 820, 0, 0, 24, 20),
        Screen("iPad upright", 820, 1180, 0, 0, 24, 20),
    };

    private static (string, TouchPage.Info) Screen(string name, float width, float height, float left = 0, float right = 0, float top = 0, float bottom = 0) =>
        (name, new TouchPage.Info
        {
            width = width, height = height, left = left, right = right, top = top, bottom = bottom,
            pixelsPerPoint = 2f, handheld = true, fingers = -1,
        });

    public static TouchPage.Info Named(string name)
    {
        foreach ((string phone, TouchPage.Info info) in All)
            if (phone == name) return info;
        throw new KeyNotFoundException(name);
    }
}
