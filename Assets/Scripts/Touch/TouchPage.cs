using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// What the browser (or the phone) says about the screen the game is on: its size in points, what the notch and the rounded
/// corners take away, whether it is a touch screen, and how many fingers really are on it.
/// </summary>
public static class TouchPage
{
    public struct Info
    {
        /// <summary>The size of the game's picture, and what is taken away from its edges (points).</summary>
        public float width, height, left, right, top, bottom;
        public float pixelsPerPoint;
        /// <summary>The main way to point on this device is a finger: a phone or a tablet, not a laptop that also has a touch screen.</summary>
        public bool handheld;
        /// <summary>Fingers on the glass. -1 = nobody says.</summary>
        public int fingers;
        /// <summary>Goes up every time the browser takes the fingers away: another tab or app, a turned phone, a dialog.</summary>
        public int lost;
        /// <summary>Goes up every time the page is hidden completely (another tab or app, the phone locked).</summary>
        public int hidden;

        public bool SameShape(Info other) =>
            Same(width, other.width) && Same(height, other.height) && Same(left, other.left) && Same(right, other.right)
            && Same(top, other.top) && Same(bottom, other.bottom) && Mathf.Abs(pixelsPerPoint - other.pixelsPerPoint) < 0.01f;

        private static bool Same(float a, float b) => Mathf.Abs(a - b) < 0.5f;
    }

    /// <summary>Another screen than the real one (tests).</summary>
    public static Func<Info> Override;

    public static Info Read()
    {
        if (Override != null) return Override();
        var info = new Info { fingers = -1 };
        int width = UnityEngine.Device.Screen.width, height = UnityEngine.Device.Screen.height;
#if UNITY_WEBGL && !UNITY_EDITOR
        CyberNetTouchPage(_values, _values.Length);
        info.pixelsPerPoint = _values[0] > 1f ? width / _values[0] : 1f;
        info.left = _values[2];
        info.right = _values[3];
        info.top = _values[4];
        info.bottom = _values[5];
        info.handheld = _values[6] > 0f;
        info.fingers = Mathf.RoundToInt(_values[7]);
        info.lost = Mathf.RoundToInt(_values[8]);
        info.hidden = Mathf.RoundToInt(_values[9]);
#else
        // A phone, or the Editor's Device Simulator. (In the Editor's ordinary Game view the short side counts as a phone's.)
        info.handheld = UnityEngine.Device.SystemInfo.deviceType == DeviceType.Handheld;
        float dpi = UnityEngine.Device.Screen.dpi;
        info.pixelsPerPoint = info.handheld && dpi > 0f ? Mathf.Clamp(dpi / 160f, 1f, 4f) : Mathf.Max(1f, Mathf.Min(width, height) / 390f);
        Rect safe = UnityEngine.Device.Screen.safeArea;
        info.left = safe.xMin / info.pixelsPerPoint;
        info.right = (width - safe.xMax) / info.pixelsPerPoint;
        info.top = (height - safe.yMax) / info.pixelsPerPoint;
        info.bottom = safe.yMin / info.pixelsPerPoint;
#endif
        info.pixelsPerPoint = Mathf.Max(0.1f, info.pixelsPerPoint);
        info.width = width / info.pixelsPerPoint;
        info.height = height / info.pixelsPerPoint;
        return info;
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    private static readonly float[] _values = new float[10];

    [DllImport("__Internal")]
    private static extern void CyberNetTouchPage(float[] values, int length);
#endif
}
