using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The fight's bars on a phone. The computer's are made for a big, wide screen: here the same bars are drawn again where
/// TouchLayout has room for them. How full they are and their colours come from the originals, which are only hidden, so
/// everything about them keeps being decided in one place. Without the touch screen the originals are back.
/// </summary>
public class TouchHud : MonoBehaviour
{
    /// <summary>Over the picture, but below everything the game puts in front of its own bars.</summary>
    private const int Order = -2;

    private class Bar
    {
        public RectTransform root;
        public TouchShape frame, back, fill;
        public readonly List<TouchShape> notches = new List<TouchShape>();
        public bool toTheRight; // it empties towards the edge of the screen
    }

    private readonly Bar[] _health = new Bar[2], _burst = new Bar[2], _super = new Bar[2];
    private readonly List<Canvas> _hidden = new List<Canvas>();
    private Canvas _canvas;
    private TouchShape _clockBox;
    private TextMeshProUGUI _clock, _wins;
    private TouchControls _controls;
    private TouchLook _look;
    private CyberNetBattleLoader _battle;

    /// <summary>The bars' canvas (null until a fight is played with the touch screen).</summary>
    public Canvas Canvas => _canvas;

    private void Awake() => _controls = GetComponent<TouchControls>();
    private void OnEnable() => TouchControls.Changed += Arrange;
    private void OnDisable() => TouchControls.Changed -= Arrange;

    private void Arrange()
    {
        CyberNetBattleLoader battle = TouchControls.InUse && _controls.Scene != TouchScene.Platformer ? _controls.Battle : null;
        if (battle == null || !battle.Ready)
        {
            Restore();
            return;
        }
        if (_canvas == null) Build();
        if (_battle != battle) Restore();
        _battle = battle;
        _canvas.gameObject.SetActive(true);
        _canvas.enabled = _controls.Scene != TouchScene.Intro; // the dialogue's black strips would cut through them
        TouchView.SetScale(_canvas, _controls.Page.pixelsPerPoint);
        HideOriginals();

        TouchLayout layout = _controls.Layout;
        Place(_health[0], layout.HealthOne);
        Place(_health[1], layout.HealthTwo);
        Place(_burst[0], layout.BurstOne);
        Place(_burst[1], layout.BurstTwo);
        Place(_super[0], layout.SuperOne);
        Place(_super[1], layout.SuperTwo);
        TouchView.Put(_clockBox.rectTransform, layout.Clock);
        _clock.fontSize = layout.Clock.height * 0.62f;
        TouchView.Put(_wins.rectTransform, layout.Wins);
        _wins.fontSize = Mathf.Min(layout.Wins.width / 3.1f, 12f);
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (_battle == null)
        {
            // The fight becomes ready some time after it was loaded; it is gone with its scene.
            if (TouchControls.InUse && _controls.Scene != TouchScene.Platformer && _controls.Battle != null && _controls.Battle.Ready) Arrange();
            else if (_canvas != null && _canvas.gameObject.activeSelf) Restore();
            return;
        }
        if (_canvas == null || !_canvas.gameObject.activeSelf) return;
        Show(_health[0], _battle.PlayerOneHealthFill);
        Show(_health[1], _battle.PlayerTwoHealthFill);
        Show(_burst[0], _battle.PlayerOneBurstFill);
        Show(_burst[1], _battle.PlayerTwoBurstFill);
        PlayerNetwork[] fighters = GameSimulation._players;
        for (int i = 0; i < 2; i++)
        {
            bool known = fighters != null && i < fighters.Length && fighters[i] != null;
            Show(_super[i], known ? fighters[i].arcanaGauge / (float)Mathf.Max(1, fighters[i].playerStats.Arcana) : 0f, _look.super);
        }
        GameplayManager fight = GameplayManager.Instance;
        if (fight == null) return;
        if (_clock.text != fight.CountdownText.text) _clock.text = fight.CountdownText.text;
        _clock.color = fight.CountdownText.color;
        if (_wins.text != fight.WinsText.text) _wins.text = fight.WinsText.text;
    }

    // ---------------------------------------------------------------- bars

    private static void Show(Bar bar, Image original)
    {
        if (original != null) Show(bar, original.fillAmount, original.color);
    }

    private static void Show(Bar bar, float share, Color color)
    {
        bar.fill.Paint(color, Color.clear);
        RectTransform rect = bar.fill.rectTransform;
        share = Mathf.Clamp01(share);
        Vector2 min = new Vector2(bar.toTheRight ? 0f : 1f - share, 0f), max = new Vector2(bar.toTheRight ? share : 1f, 1f);
        if (rect.anchorMin != min) rect.anchorMin = min;
        if (rect.anchorMax != max) rect.anchorMax = max;
    }

    private static void Place(Bar bar, Rect at) => TouchView.Put(bar.root, at);

    private Bar AddBar(string barName, bool toTheRight, int parts = 1)
    {
        var bar = new Bar { toTheRight = toTheRight };
        bar.frame = TouchShape.Create(_canvas.transform, barName, TouchShape.Kind.Box, Color.black, _look.line, 1f);
        bar.root = bar.frame.rectTransform;
        bar.back = TouchShape.Create(bar.root, "Empty", TouchShape.Kind.Box, _look.empty, Color.clear, 0f);
        TouchView.Stretch(bar.back.rectTransform, 2.5f);
        bar.fill = TouchShape.Create(bar.back.rectTransform, "Fill", TouchShape.Kind.Box, _look.line, Color.clear, 0f);
        TouchView.Stretch(bar.fill.rectTransform);
        for (int i = 1; i < parts; i++)
        {
            RectTransform notch = TouchShape.Create(bar.back.rectTransform, "Notch", TouchShape.Kind.Box, Color.black, Color.clear, 0f).rectTransform;
            notch.anchorMin = new Vector2(i / (float)parts, 0f);
            notch.anchorMax = new Vector2(i / (float)parts, 1f);
            notch.pivot = new Vector2(0.5f, 0.5f);
            notch.sizeDelta = new Vector2(2f, 0f);
            notch.anchoredPosition = Vector2.zero;
        }
        return bar;
    }

    private void Build()
    {
        _look = TouchLook.Get();
        _canvas = TouchView.NewCanvas(transform, "TouchHud_canvas", Order);
        // A notch between the stocks of the super meter, like on the computer's.
        Player playerOne = GameplayManager.Instance.PlayerOne;
        int stocks = playerOne != null && playerOne.playerStats != null ? Mathf.Clamp(playerOne.playerStats.arcanaLevel, 1, 10) : 1;
        for (int i = 0; i < 2; i++)
        {
            bool right = i == 1; // player 2's bars mirror player 1's
            _health[i] = AddBar(right ? "HealthTwo" : "HealthOne", right);
            _burst[i] = AddBar(right ? "BurstTwo" : "BurstOne", right);
            _super[i] = AddBar(right ? "SuperTwo" : "SuperOne", right, stocks);
        }
        _clockBox = TouchShape.Create(_canvas.transform, "Clock", TouchShape.Kind.Box, Color.black, _look.line);
        _clock = _look.Text(_clockBox.transform, "", 18f);
        TouchView.Stretch(_clock.rectTransform);
        _wins = _look.Text(_canvas.transform, "", 10f);
    }

    // ---------------------------------------------------------------- the computer's bars

    private void HideOriginals()
    {
        if (_hidden.Count > 0) return;
        Hide(_battle.PlayerOneHealthFill);
        Hide(_battle.PlayerTwoHealthFill);
        Hide(_battle.PlayerOneBurstFill);
        Hide(_battle.PlayerTwoBurstFill);
        GameplayManager fight = GameplayManager.Instance;
        Hide(fight.RoundClock);
        foreach (Player player in new[] { fight.PlayerOne, fight.PlayerTwo })
            if (player != null && player.PlayerUI != null) Hide(player.PlayerUI.ArcanaSlider);
    }

    private void Hide(Component piece)
    {
        Canvas canvas = piece != null ? piece.GetComponentInParent<Canvas>(true) : null;
        if (canvas == null || !canvas.enabled || _hidden.Contains(canvas)) return;
        canvas.enabled = false;
        _hidden.Add(canvas);
    }

    private void Restore()
    {
        foreach (Canvas canvas in _hidden)
            if (canvas != null) canvas.enabled = true;
        _hidden.Clear();
        _battle = null;
        if (_canvas != null) _canvas.gameObject.SetActive(false);
    }
}
