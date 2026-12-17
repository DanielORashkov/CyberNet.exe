using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A black screen over everything (the platformer, the fight and both HUDs), for the switches between the platformer
/// and the fight. It lives across scene loads, so the screen can go black in one FightSpace and come back in the next.
/// It only draws: it catches no clicks. Times are real seconds, because the fight may have slowed or paused the game.
/// </summary>
public class ScreenFade : MonoBehaviour
{
    private static ScreenFade _instance;
    private Image _black;
    private Coroutine _running;

    /// <summary>How black the screen is: 0 = no fade at all, 1 = black.</summary>
    public static float Alpha => _instance != null && _instance._black != null ? _instance._black.color.a : 0f;

    /// <summary>Darkens the screen to black in this many seconds, then calls whenBlack. The screen stays black.</summary>
    public static void ToBlack(float seconds, Action whenBlack = null) => Instance().Fade(1f, seconds, whenBlack);

    /// <summary>Brings the picture back out of the black in this many seconds, then calls whenClear and goes away.</summary>
    public static void FromBlack(float seconds, Action whenClear = null)
    {
        if (_instance == null)
        {
            whenClear?.Invoke();
            return;
        }
        _instance.Fade(0f, seconds, whenClear);
    }

    /// <summary>No fade any more, right now (what was waiting for one is never called).</summary>
    public static void Clear()
    {
        if (_instance == null) return;
        _instance.StopAllCoroutines();
        Destroy(_instance.gameObject);
        _instance = null;
    }

    private static ScreenFade Instance()
    {
        if (_instance != null) return _instance;
        var root = new GameObject("ScreenFade");
        DontDestroyOnLoad(root);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue; // over the fight's HUD and Darklings' own fades

        var black = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
        black.transform.SetParent(root.transform, false);
        RectTransform area = black.rectTransform;
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = Vector2.zero;
        area.offsetMax = Vector2.zero;
        black.color = new Color(0f, 0f, 0f, 0f);
        black.raycastTarget = false;

        _instance = root.AddComponent<ScreenFade>();
        _instance._black = black;
        return _instance;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Fade(float to, float seconds, Action then)
    {
        if (_running != null) StopCoroutine(_running);
        _running = StartCoroutine(Run(to, seconds, then));
    }

    private IEnumerator Run(float to, float seconds, Action then)
    {
        float from = _black.color.a;
        // A frame is counted as at most 1/30 s: the first frame after a scene load can take long, and the fade should
        // still be seen.
        for (float t = 0f; t < seconds; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            SetAlpha(Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        SetAlpha(to);
        _running = null;
        then?.Invoke();
        if (to <= 0f && _running == null && _instance == this) Clear(); // fully back: nothing left to draw
    }

    private void SetAlpha(float alpha) => _black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
}
