using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Draws the touch controls where TouchLayout puts them: the stick, the buttons and what is pressed. It only draws; what a
/// finger does is up to TouchControls. Everything is measured in points, so a button is as big on every phone.
/// </summary>
public class TouchView : MonoBehaviour
{
    /// <summary>Over the fight and its bars, below the fade to black.</summary>
    private const int Order = 900;
    /// <summary>What the button of the attacks that cost health says.</summary>
    public const string HarpoonLabel = "AI";

    private class ButtonLook
    {
        public RectTransform root;
        public TouchShape box;
        public readonly List<TouchShape> icons = new List<TouchShape>();
        public TextMeshProUGUI letter, word;
    }

    private readonly Dictionary<TouchButton, ButtonLook> _buttons = new Dictionary<TouchButton, ButtonLook>();
    private readonly TouchShape[] _arrows = new TouchShape[4]; // right, up, left, down
    private Canvas _canvas;
    private RectTransform _stick, _knob;
    private TouchShape _rim, _knobShape;
    private TouchControls _controls;
    private TouchLook _look;
    private PowerUser _user;

    /// <summary>The controls' canvas (null until they are shown for the first time).</summary>
    public Canvas Canvas => _canvas;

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
            if (used) Arrange(button.Key, button.Value, rect);
        }
        _stick.gameObject.SetActive(layout.HasStick);
        if (layout.HasStick) ArrangeStick(layout);
        LateUpdate();
    }

    private static void Arrange(TouchButton button, ButtonLook look, Rect rect)
    {
        Put(look.root, rect);
        float size = Mathf.Min(rect.width, rect.height);
        if (look.word != null)
        {
            // As big as the longest word fits: MEDIUM under a letter, BOOST alone. (So many letter sizes is it wide.)
            look.word.fontSize = Mathf.Min((rect.width - 6f) / (look.letter != null ? 5.25f : 4.75f), size * 0.26f);
            Place(look.word.rectTransform, new Vector2(0f, look.letter != null || look.icons.Count > 0 ? -size * 0.27f : 0f), rect.size);
        }
        if (look.letter != null)
        {
            look.letter.fontSize = size * 0.44f;
            Place(look.letter.rectTransform, new Vector2(0f, look.word != null ? size * 0.1f : 0f), rect.size);
        }
        for (int i = 0; i < look.icons.Count; i++)
        {
            float x = button == TouchButton.Pause ? (i == 0 ? -0.13f : 0.13f) * size : 0f;
            Vector2 icon = button == TouchButton.Pause ? new Vector2(size * 0.12f, size * 0.44f) : new Vector2(size * 0.4f, size * 0.34f);
            Place(look.icons[i].rectTransform, new Vector2(x, look.word != null ? size * 0.12f : 0f), icon);
        }
    }

    private void ArrangeStick(TouchLayout layout)
    {
        float size = layout.StickSize;
        Put(_stick, new Rect(layout.StickHome - Vector2.one * size * 0.5f, Vector2.one * size));
        for (int i = 0; i < 4; i++)
        {
            Vector2 to = Quaternion.Euler(0f, 0f, 90f * i) * Vector2.right;
            Place(_arrows[i].rectTransform, to * size * 0.385f, new Vector2(size * 0.17f, size * 0.11f));
        }
        _knob.sizeDelta = Vector2.one * size * 0.36f;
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
        bool pressed = _controls.IsPressed(button), ready = true;
        Color fill = _look.fill;
        switch (button)
        {
            // The one that a power costs super meter with: purple as long as he has enough for the cheaper one.
            case TouchButton.Super: ready = _user != null && _user.CanPayFor(AttackButton.MediumHeavy); break;
            // The attacks that cost health: off when he has too little left for the one the stick points to.
            case TouchButton.Harpoon: ready = CanPayOnM(); break;
            case TouchButton.Burst:
                // Fills up and flashes like the bar.
                Image bar = _controls.Battle != null ? _controls.Battle.PlayerOneBurstFill : null;
                ready = bar != null && bar.fillAmount >= 1f;
                if (bar != null) look.box.Fill(pressed ? 0f : bar.fillAmount, ready ? bar.color : Faded(bar.color, 0.45f));
                break;
        }
        if (ready && button == TouchButton.Super) fill = Faded(_look.super, 0.75f);
        if (pressed) fill = _look.pressed;
        Color line = ready || pressed ? _look.line : _look.off;
        look.box.Paint(fill, line);
        Color text = button == TouchButton.Burst && ready && !pressed ? Color.black : line; // on yellow
        if (look.word != null) look.word.color = text;
        if (look.letter != null) look.letter.color = text;
        foreach (TouchShape icon in look.icons) icon.Paint(line, Color.clear);
    }

    /// <summary>Is there an attack on M for where the stick points now, and has he the health for it?</summary>
    private bool CanPayOnM()
    {
        HealthPower power = _user != null ? _user.OnM : null;
        return power != null && power.CanPay(_user.SimPlayer);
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
        _knobShape.Paint(stick.Held ? _look.pressed : Faded(_look.line, 0.25f), _look.line);
        // A quarter circle was done: until the rim is white again, a button turns it into a power.
        bool motion = _user != null && _user.MotionJustDone;
        _rim.Paint(motion ? Faded(_look.super, 0.8f) : _look.fill, _look.line);
    }

    private void Show(TouchShape arrow, bool pointed) => arrow.Paint(pointed ? _look.pressed : _look.line, Color.clear);

    private static Color Faded(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

    // ---------------------------------------------------------------- building

    private void Build()
    {
        _look = TouchLook.Get();
        _canvas = NewCanvas(transform, "TouchControls_canvas", Order);

        _stick = Holder("Stick");
        _rim = TouchShape.Create(_stick, "Rim", TouchShape.Kind.Octagon, _look.fill, _look.line);
        Stretch(_rim.rectTransform);
        for (int i = 0; i < 4; i++)
            _arrows[i] = TouchShape.Create(_stick, "Arrow", TouchShape.Kind.Arrow, _look.line, Color.clear, 0f, 90f * i - 90f);
        _knobShape = TouchShape.Create(_stick, "Knob", TouchShape.Kind.Octagon, _look.fill, _look.line);
        _knob = _knobShape.rectTransform;

        Add(TouchButton.Light, "Light", "L");
        Add(TouchButton.Medium, "Medium", "M");
        Add(TouchButton.Heavy, "Heavy", "H");
        Add(TouchButton.Grab, "Grab");
        Add(TouchButton.Super, "Super");
        Add(TouchButton.Burst, "Burst");
        Add(TouchButton.Harpoon, null, HarpoonLabel);
        Add(TouchButton.Left, null, null, 90f);
        Add(TouchButton.Right, null, null, -90f);
        Add(TouchButton.Jump, "Jump", null, 0f);
        ButtonLook pause = Add(TouchButton.Pause, null);
        for (int i = 0; i < 2; i++) pause.icons.Add(TouchShape.Create(pause.root, "Bar", TouchShape.Kind.Box, _look.line, Color.clear, 0f));
    }

    private ButtonLook Add(TouchButton button, string word, string letter = null, float? arrow = null)
    {
        var look = new ButtonLook { root = Holder(button.ToString()) };
        look.box = TouchShape.Create(look.root, "Box", TouchShape.Kind.Box, _look.fill, _look.line);
        Stretch(look.box.rectTransform);
        if (arrow.HasValue) look.icons.Add(TouchShape.Create(look.root, "Arrow", TouchShape.Kind.Arrow, _look.line, Color.clear, 0f, arrow.Value));
        if (word != null) look.word = _look.Text(look.root, word, 10f);
        if (letter != null) look.letter = _look.Text(look.root, letter, 24f);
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
