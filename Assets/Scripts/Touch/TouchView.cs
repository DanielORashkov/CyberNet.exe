using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Draws the touch controls where TouchLayout puts them: the stick, the buttons and what is pressed. It only draws; what a
/// finger does is up to TouchControls. Everything is measured in points, so a button is as big on every phone.
///
/// Every button shows a picture of what it does, with its name below. The one for the attacks that cost health shows the
/// attack that would come out right now: it changes with the stick, and fills up again after it was used.
/// </summary>
public class TouchView : MonoBehaviour
{
    /// <summary>Over the fight and its bars, below the fade to black.</summary>
    private const int Order = 900;
    /// <summary>The name of the button of the attacks that cost health, in its corner.</summary>
    public const string HarpoonLabel = "AI";

    private class ButtonLook
    {
        public RectTransform root;
        public PixelShape box;
        public RawImage icon;
        public TextMeshProUGUI word, corner;
        /// <summary>The plate the word in the corner stands on.</summary>
        public PixelShape plate;
        /// <summary>The colour of its outline.</summary>
        public Color line;
    }

    private readonly Dictionary<TouchButton, ButtonLook> _buttons = new Dictionary<TouchButton, ButtonLook>();
    private readonly RawImage[] _arrows = new RawImage[4]; // right, up, left, down
    private Canvas _canvas;
    private RectTransform _stick, _knob;
    private PixelShape _rim, _knobShape;
    private TouchControls _controls;
    private TouchLook _look;
    private PowerUser _user;

    /// <summary>The controls' canvas (null until they are shown for the first time).</summary>
    public Canvas Canvas => _canvas;
    /// <summary>What a button says right now (tests).</summary>
    public string WordOn(TouchButton button) => _buttons[button].word != null ? _buttons[button].word.text : "";
    public Texture PictureOn(TouchButton button) => _buttons[button].icon.texture;

    private void Awake() => _controls = GetComponent<TouchControls>();
    private void OnEnable() => TouchControls.Changed += Arrange;
    private void OnDisable() => TouchControls.Changed -= Arrange;

    private void Arrange()
    {
        bool show = TouchControls.InUse && _controls.Layout != null;
        if (_canvas == null)
        {
            if (!show) return;
            Build();
        }
        _canvas.gameObject.SetActive(show);
        if (!show) return;

        TouchLayout layout = _controls.Layout;
        SetScale(_canvas, _controls.Page.pixelsPerPoint);
        foreach (KeyValuePair<TouchButton, ButtonLook> button in _buttons)
        {
            bool used = layout.Buttons.TryGetValue(button.Key, out Rect rect);
            button.Value.root.gameObject.SetActive(used);
            if (used) Arrange(button.Value, rect, _controls.Page.pixelsPerPoint);
        }
        _stick.gameObject.SetActive(layout.HasStick);
        if (layout.HasStick) ArrangeStick(layout);
        LateUpdate();
    }

    private static void Arrange(ButtonLook look, Rect rect, float pixelsPerPoint)
    {
        Put(look.root, rect);
        float size = Mathf.Min(rect.width, rect.height);
        bool beside = rect.width > 1.8f * rect.height; // the wide one: the picture is beside the word
        float icon = HudIcons.Fit(size * (look.word == null ? 0.62f : beside ? 0.7f : 0.56f), pixelsPerPoint);
        if (look.word != null)
        {
            // As big as its longest word fits. (The letters of this font are about 0.9 of their size wide.)
            look.word.fontSize = beside ? size * 0.34f : Mathf.Min((rect.width - 11f) / (0.9f * Mathf.Max(5, LongestWord(look.word.text))), size * 0.17f);
            Place(look.word.rectTransform, beside ? new Vector2(icon * 0.5f + 4f, 0f) : new Vector2(0f, -size * 0.34f), rect.size);
        }
        Vector2 at = look.word == null ? Vector2.zero : beside ? new Vector2(-look.word.preferredWidth * 0.5f - 4f, 0f) : new Vector2(0f, size * 0.12f);
        if (look.corner != null) at.x += size * 0.09f; // beside the plate
        Place(look.icon.rectTransform, at, Vector2.one * icon);
        if (look.corner == null) return;
        var plate = new Vector2(size * 0.3f, size * 0.22f);
        look.corner.fontSize = size * 0.16f;
        Place(look.plate.rectTransform, new Vector2(plate.x - rect.width, rect.height - plate.y) * 0.5f, plate);
    }

    /// <summary>The word on the AI button changes; it is always written as big as the longest one allows.</summary>
    private static int LongestWord(string word) => word == HudIcons.VinesName || word == HudIcons.TruckName ? HudIcons.HarpoonName.Length : word.Length;

    private void ArrangeStick(TouchLayout layout)
    {
        float size = layout.StickSize;
        Put(_stick, new Rect(layout.StickHome - Vector2.one * size * 0.5f, Vector2.one * size));
        for (int i = 0; i < 4; i++)
        {
            Vector2 to = Quaternion.Euler(0f, 0f, 90f * i) * Vector2.right;
            Place(_arrows[i].rectTransform, to * size * 0.385f, Vector2.one * HudIcons.Fit(size * 0.2f, _controls.Page.pixelsPerPoint));
        }
        _knob.sizeDelta = Vector2.one * size * 0.36f;
        _rim.SetCuts(Vector4.one * (size * 0.29f / StickPixel));
        _knobShape.SetCuts(Vector4.one * (size * 0.36f * 0.29f / StickPixel));
    }

    /// <summary>What is pressed, and what can be paid for, right now.</summary>
    private void LateUpdate()
    {
        if (_canvas == null || !_canvas.gameObject.activeSelf) return;
        if (_user == null && GameplayManager.Instance != null && GameplayManager.Instance.PlayerOne != null)
            _user = GameplayManager.Instance.PlayerOne.GetComponent<PowerUser>();
        foreach (KeyValuePair<TouchButton, ButtonLook> button in _buttons)
            if (button.Value.root.gameObject.activeSelf) Show(button.Key, button.Value);
        if (_stick.gameObject.activeSelf) ShowStick();
    }

    private void Show(TouchButton button, ButtonLook look)
    {
        bool pressed = _controls.IsPressed(button), ready = true, refused = false;
        Color fill = _look.fill;
        switch (button)
        {
            // The one that a power costs super meter with: purple as long as he has enough for the cheaper one.
            case TouchButton.Super:
                ready = _user != null && _user.CanPayFor(AttackButton.MediumHeavy);
                if (ready) fill = FightHud.Faded(_look.super, 0.75f);
                break;
            // The attacks that cost health: off while the one the stick points to can't be used.
            case TouchButton.Harpoon: ready = ShowOnM(look, pressed, out refused); break;
            case TouchButton.Burst:
                // Fills up and flashes like the bar.
                Image bar = _controls.Battle != null ? _controls.Battle.PlayerOneBurstFill : null;
                ready = bar != null && bar.fillAmount >= 1f;
                Color yellow = ready ? Color.Lerp(_look.burst, Color.white, 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 6f * Mathf.PI)) : new Color(0.42f, 0.27f, 0.04f, 0.9f);
                if (bar != null) look.box.Fill(pressed ? 0f : bar.fillAmount, yellow);
                break;
        }
        if (pressed) fill = _look.pressed;
        if (refused) fill = FightHud.Faded(_look.danger, 0.85f);
        look.box.Paint(fill, pressed || refused ? Color.white : ready ? look.line : _look.off);
        Color ink = button == TouchButton.Burst && ready && !pressed ? new Color(0.16f, 0.07f, 0.02f) : ready || pressed || refused || button == TouchButton.Burst ? _look.line : _look.off; // dark on yellow
        look.icon.color = ink;
        if (look.word != null) look.word.color = ink;
        if (look.plate != null) look.plate.Paint(pressed || refused ? Color.white : ready ? look.line : _look.off, Color.clear);
    }

    /// <summary>The attack on M the stick points to now: its picture, its name and how far it is ready again. True = it would come.</summary>
    private bool ShowOnM(ButtonLook look, bool pressed, out bool refused)
    {
        refused = false;
        HealthPower power = _user != null ? _user.OnM : null;
        if (power == null) return false; // up and down: nothing is on M there, the last one stays, in grey
        look.icon.texture = HudIcons.Picture(HudIcons.Of(power));
        look.word.text = HudIcons.NameOf(power);
        FightHud hud = _controls.Battle != null ? _controls.Battle.Hud : null;
        refused = hud != null && hud.WasRefused(power);
        float left = _user.CooldownLeft(power, Time.time);
        look.box.Fill(left > 0f && !pressed ? 1f - left / Mathf.Max(0.01f, power.Cooldown) : 0f, FightHud.Faded(_look.danger, 0.35f));
        return left <= 0f && power.CanPay(_user.SimPlayer);
    }

    private void ShowStick()
    {
        TouchStick stick = _controls.Stick;
        int x = (stick.Direction - 1) % 3 - 1, y = (stick.Direction - 1) / 3 - 1;
        Show(_arrows[0], x > 0);
        Show(_arrows[1], y > 0);
        Show(_arrows[2], x < 0);
        Show(_arrows[3], y < 0);
        _knob.anchoredPosition = stick.Thumb - stick.Middle;
        _knobShape.Paint(stick.Held ? _look.pressed : FightHud.Faded(_look.line, 0.1f), _look.line);
        // A quarter circle was done: until the inside is dark again, a button turns it into a power.
        bool motion = _user != null && _user.MotionJustDone;
        _rim.Paint(motion ? FightHud.Faded(_look.super, 0.8f) : _look.fill, _look.playerOne);
    }

    private void Show(RawImage arrow, bool pointed) => arrow.color = pointed ? _look.playerOne : _look.line;

    // ---------------------------------------------------------------- building

    private void Build()
    {
        _look = TouchLook.Get();
        _canvas = NewCanvas(transform, "TouchControls_canvas", Order);

        _stick = Holder("Stick");
        _rim = PixelShape.Create(_stick, "Rim", _look.fill, _look.playerOne, StickPixel, Vector4.zero);
        Stretch(_rim.rectTransform);
        for (int i = 0; i < 4; i++)
            _arrows[i] = HudIcons.Create(_stick, HudIcon.Triangle, _look.line, 90f * i - 90f);
        _knobShape = PixelShape.Create(_stick, "Knob", _look.fill, _look.line, StickPixel, Vector4.zero);
        _knob = _knobShape.rectTransform;

        Add(TouchButton.Light, HudIcon.Punch, "Light", _look.light);
        Add(TouchButton.Medium, HudIcon.Kick, "Medium", _look.medium);
        Add(TouchButton.Heavy, HudIcon.Heavy, "Heavy", _look.heavy);
        Add(TouchButton.Grab, HudIcon.Grab, "Grab", _look.line);
        Add(TouchButton.Super, HudIcon.Super, "Super", Color.Lerp(_look.super, Color.white, 0.45f));
        Add(TouchButton.Burst, HudIcon.Burst, "Burst", _look.burst);
        ButtonLook ai = Add(TouchButton.Harpoon, HudIcon.Vines, HudIcons.VinesName, _look.danger);
        ai.plate = PixelShape.Create(ai.root, "Plate", ai.line, Color.clear, 2f, new Vector4(2f, 0f, 2f, 0f));
        ai.corner = _look.Text(ai.plate.transform, HarpoonLabel, 9f);
        ai.corner.color = new Color(0.1f, 0.03f, 0.12f);
        Stretch(ai.corner.rectTransform);
        Add(TouchButton.Left, HudIcon.Arrow, null, _look.playerOne, 90f);
        Add(TouchButton.Right, HudIcon.Arrow, null, _look.playerOne, -90f);
        Add(TouchButton.Jump, HudIcon.Arrow, "Jump", _look.playerOne);
        Add(TouchButton.Pause, HudIcon.Pause, null, _look.line);
    }

    /// <summary>How big a pixel of the stick is (points).</summary>
    private const float StickPixel = 2f;

    /// <param name="turn">The picture, in degrees against the clock.</param>
    private ButtonLook Add(TouchButton button, HudIcon icon, string word, Color line, float turn = 0f)
    {
        var look = new ButtonLook { root = Holder(button.ToString()), line = line };
        look.box = PixelShape.Create(look.root, "Box", _look.fill, line, 2f, button == TouchButton.Pause ? Vector4.one * 2f : new Vector4(4f, 2f, 4f, 2f));
        Stretch(look.box.rectTransform);
        look.icon = HudIcons.Create(look.root, icon, _look.line, turn);
        if (word != null) look.word = _look.Text(look.root, word, 10f);
        _buttons[button] = look;
        return look;
    }

    private RectTransform Holder(string holderName)
    {
        var holder = new GameObject(holderName, typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(_canvas.transform, false);
        return holder;
    }

    /// <summary>A canvas over the whole screen, measured in points.</summary>
    public static Canvas NewCanvas(Transform parent, string canvasName, int order)
    {
        var canvas = new GameObject(canvasName).AddComponent<Canvas>();
        canvas.transform.SetParent(parent, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1; // TextMeshPro
        canvas.gameObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        return canvas;
    }

    public static void SetScale(Canvas canvas, float pixelsPerPoint)
    {
        canvas.GetComponent<CanvasScaler>().scaleFactor = pixelsPerPoint;
        canvas.scaleFactor = pixelsPerPoint; // the scaler would do it a frame later
    }

    /// <summary>Puts something at a place of the layout (points from the bottom-left corner of the screen).</summary>
    public static void Put(RectTransform rect, Rect at)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = at.position;
        rect.sizeDelta = at.size;
    }

    private static void Place(RectTransform rect, Vector2 fromMiddle, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = fromMiddle;
        rect.sizeDelta = size;
    }

    public static void Stretch(RectTransform rect, float inwards = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inwards;
        rect.offsetMax = -Vector2.one * inwards;
    }
}
