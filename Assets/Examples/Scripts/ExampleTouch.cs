using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace CyberNetExamples
{
    /// <summary>
    /// The examples on a phone: what the panels say on a computer, in letters one can read there, buttons for the keys a phone
    /// doesn't have, and a counter of the hits (the game hides its own there). All of it lies between the bars and the fighters,
    /// where the game's own touch controls (TouchLayout) have nothing. Lengths are points, as there.
    /// </summary>
    public class ExampleTouch : MonoBehaviour
    {
        /// <summary>A button for a key of the examples.</summary>
        public class Knob
        {
            public Key key;
            public bool wide;
            public string label;
            internal TouchShape box;
            internal TextMeshProUGUI text;
            internal float litUntil;
            /// <summary>Where it is, in points from the bottom-left corner of the screen.</summary>
            public Rect Place { get; internal set; }
        }

        private const float ButtonHeight = 30f, Gap = 5f, Reach = 5f;
        /// <summary>The game's pause button takes fingers from this far away.</summary>
        private const float AwayFromPause = TouchLayout.Reach + 1f;

        /// <summary>The player uses a touch screen: this is shown instead of the panels.</summary>
        public static bool InUse => TouchControls.InUse && TouchControls.Instance != null && TouchControls.Instance.Layout != null;

        /// <summary>A finger has landed (points).</summary>
        public event Action<Vector2> Tapped;
        /// <summary>The touch screen was put to use or away, or turned.</summary>
        public event Action Changed;

        public IReadOnlyList<Knob> Knobs => _knobs;
        public bool Shown => _canvas != null && _canvas.gameObject.activeSelf;
        public Canvas Canvas => _canvas;
        /// <summary>What it says at the top.</summary>
        public string Info => _info != null ? _info.text : "";
        public Rect InfoPlace { get; private set; }
        /// <summary>The lowest point of all this: a word in the middle of the picture goes below it.</summary>
        public float Bottom { get; private set; }

        private readonly List<Knob> _knobs = new List<Knob>();
        private readonly List<(string which, string text)> _notes = new List<(string, string)>();
        private readonly TextMeshProUGUI[] _counters = new TextMeshProUGUI[2];
        private readonly string[] _counts = { "", "" };
        private readonly float[] _countUntil = { float.MaxValue, float.MaxValue };
        private Canvas _canvas;
        private TouchShape _infoBox;
        private TextMeshProUGUI _info;
        private bool _dirty;

        private void OnEnable()
        {
            InputSystem.onEvent += OnInput;
            TouchControls.Changed += Turned;
        }

        private void OnDisable()
        {
            InputSystem.onEvent -= OnInput;
            TouchControls.Changed -= Turned;
        }

        private void Turned()
        {
            _dirty = true;
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- what is shown

        /// <param name="wide">It gets a row of its own.</param>
        public Knob Add(Key key, string label, bool wide = false)
        {
            var knob = new Knob { key = key, label = label, wide = wide };
            _knobs.Add(knob);
            _dirty = true;
            return knob;
        }

        public void Rename(Knob knob, string label)
        {
            knob.label = label;
            if (knob.text != null) knob.text.text = label;
        }

        /// <summary>One piece of what it says at the top. They stay in the order they first came in.</summary>
        public void Note(string which, string text)
        {
            int at = _notes.FindIndex(n => n.which == which);
            if (at >= 0 && _notes[at].text == text) return;
            if (at >= 0) _notes[at] = (which, text);
            else _notes.Add((which, text));
            _dirty = true;
        }

        /// <summary>The hits of a combo, on the side of the one who does it. Empty = gone in a moment.</summary>
        public void Count(bool playerOne, string text)
        {
            int side = playerOne ? 0 : 1;
            if (text.Length == 0)
            {
                if (_countUntil[side] == float.MaxValue) _countUntil[side] = Time.time + 1f;
                return;
            }
            _countUntil[side] = float.MaxValue;
            _counts[side] = text;
            if (_counters[side] != null) _counters[side].text = text;
        }

        private void Update()
        {
            for (int side = 0; side < 2; side++)
                if (Time.time >= _countUntil[side])
                {
                    _countUntil[side] = float.MaxValue;
                    _counts[side] = "";
                    if (_counters[side] != null) _counters[side].text = "";
                }
            // Not over the pause menu, and not in the examples' own menu.
            bool show = InUse && TouchControls.Instance.Scene == TouchScene.Fight && _knobs.Count > 0;
            if (_canvas == null)
            {
                if (!show) return;
                Build();
            }
            if (_canvas.gameObject.activeSelf != show)
            {
                _canvas.gameObject.SetActive(show);
                _dirty = true;
            }
            if (!show) return;
            if (_dirty) Arrange();
            foreach (Knob knob in _knobs)
                knob.box.Paint(Time.unscaledTime < knob.litUntil ? TouchLook.Get().pressed : TouchLook.Get().fill, TouchLook.Get().line);
        }

        private void Build()
        {
            _canvas = TouchView.NewCanvas(transform, "ExampleTouch_canvas", 901); // over the game's controls
            _infoBox = TouchShape.Create(_canvas.transform, "Info", TouchShape.Kind.Box, new Color(0.03f, 0.02f, 0.08f, 0.6f), Color.clear, 0f);
            _info = Letters(_infoBox.transform, 11.5f, TextAlignmentOptions.TopLeft);
            _info.textWrappingMode = TextWrappingModes.Normal;
            TouchView.Stretch(_info.rectTransform, 5f);
            for (int side = 0; side < 2; side++)
            {
                _counters[side] = TouchLook.Get().Text(_canvas.transform, _counts[side], 17f);
                _counters[side].richText = true;
                _counters[side].alignment = side == 0 ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight;
            }
        }

        /// <summary>Easy to read, for sentences.</summary>
        public static TextMeshProUGUI Letters(Transform parent, float size, TextAlignmentOptions align)
        {
            TextMeshProUGUI text = TouchLook.Get().Text(parent, "", size);
            if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
            text.fontStyle = FontStyles.Normal;
            text.alignment = align;
            text.richText = true;
            return text;
        }

        private void Arrange()
        {
            _dirty = false;
            TouchControls controls = TouchControls.Instance;
            TouchLayout layout = controls.Layout;
            TouchView.SetScale(_canvas, controls.Page.pixelsPerPoint);
            Rect safe = layout.Safe;
            // Upright the score hangs below the pause button, lower than the bars.
            float top = (layout.Upright ? Mathf.Min(layout.BarsBottom, layout.Wins.yMin) : layout.BarsBottom) - 3f, middle = layout.Width * 0.5f;

            _info.text = Notes();
            float width = layout.Upright ? safe.width : middle - Gap - safe.xMin;
            float height = _info.text.Length > 0 ? _info.GetPreferredValues(_info.text, width - 10f, 0f).y + 10f : 0f;
            _infoBox.gameObject.SetActive(height > 0f);
            InfoPlace = new Rect(safe.xMin, top - height, width, height);
            TouchView.Put(_infoBox.rectTransform, InfoPlace);

            // On its side the buttons are on the right: the thumb of the stick may land anywhere on the left.
            float from = layout.Upright ? safe.xMin : Mathf.Max(middle, layout.StickArea.xMax) + Gap;
            float y = layout.Upright ? top - height - Gap : Mathf.Min(top, layout.Buttons.TryGetValue(TouchButton.Pause, out Rect pause) ? pause.yMin - AwayFromPause : top);
            var row = new List<Knob>();
            foreach (Knob knob in _knobs)
                if (!knob.wide) row.Add(knob);
            y = Row(row, from, safe.xMax, y);
            foreach (Knob knob in _knobs)
                if (knob.wide) y = Row(new List<Knob> { knob }, from, safe.xMax, y);

            float left = layout.Upright ? y : top - height - Gap;
            TouchView.Put(_counters[0].rectTransform, new Rect(safe.xMin + 4f, left - 60f, 180f, 60f));
            TouchView.Put(_counters[1].rectTransform, new Rect(safe.xMax - 184f, y - 60f, 180f, 60f));
            Bottom = Mathf.Min(left, y);
            Changed?.Invoke();
        }

        private float Row(List<Knob> row, float from, float to, float y)
        {
            if (row.Count == 0) return y;
            float width = (to - from - (row.Count - 1) * Gap) / row.Count;
            if (row.Count <= 2 && !row[0].wide) width = Mathf.Min(width, 110f); // one or two: small, at the edge
            for (int i = 0; i < row.Count; i++)
            {
                Knob knob = row[i];
                if (knob.box == null)
                {
                    knob.box = TouchShape.Create(_canvas.transform, knob.key.ToString(), TouchShape.Kind.Box, TouchLook.Get().fill, TouchLook.Get().line, 1f);
                    knob.text = TouchLook.Get().Text(knob.box.transform, knob.label, 9.5f);
                    TouchView.Stretch(knob.text.rectTransform, 2f);
                    knob.text.enableAutoSizing = true;
                    knob.text.fontSizeMin = 6f;
                    knob.text.fontSizeMax = 9.5f;
                }
                knob.text.text = knob.label;
                knob.Place = new Rect(to - (row.Count - i) * width - (row.Count - 1 - i) * Gap, y - ButtonHeight, width, ButtonHeight);
                TouchView.Put(knob.box.rectTransform, knob.Place);
            }
            return y - ButtonHeight - Gap;
        }

        private string Notes()
        {
            var all = new List<string>();
            foreach ((string _, string text) in _notes)
                if (!string.IsNullOrEmpty(text)) all.Add(text);
            return string.Join("\n", all);
        }

        // ---------------------------------------------------------------- fingers

        /// <summary>Every finger that lands, the moment it lands: also one that is gone again before the next picture.</summary>
        private void OnInput(InputEventPtr change, InputDevice device)
        {
            if (device is not Touchscreen screen || !InUse || !change.IsA<StateEvent>()) return;
            TouchControl touch = screen.primaryTouch;
            if (!touch.phase.ReadValueFromEvent(change, out TouchPhase phase) || phase != TouchPhase.Began || !touch.position.ReadValueFromEvent(change, out Vector2 pixel)) return;
            Vector2 at = pixel / TouchControls.Instance.Page.pixelsPerPoint;
            Tapped?.Invoke(at);
            if (!Shown) return;
            Knob nearest = null;
            foreach (Knob knob in _knobs)
                if (TouchLayout.Distance(knob.Place, at) <= Reach && (nearest == null || TouchLayout.Distance(knob.Place, at) < TouchLayout.Distance(nearest.Place, at))) nearest = knob;
            if (nearest == null) return;
            nearest.litUntil = Time.unscaledTime + 0.15f;
            Keys.Tap(nearest.key);
        }
    }

    /// <summary>
    /// A coloured piece of a fighter's health bar, behind what he has left: in the computer's bar, and in the one the game draws on
    /// a phone (TouchHud), which stays when the fight is gone. So whoever makes one also removes it.
    /// </summary>
    public class BarStripe
    {
        public readonly UnityEngine.UI.Image Bar;
        private readonly string _name;
        private readonly bool _playerOne, _lowest;
        private readonly Color _color;
        private TouchShape _phone;

        /// <param name="lowest">Behind the other stripes too.</param>
        public BarStripe(ExampleFight fight, bool playerOne, string name, Color color, bool lowest)
        {
            UnityEngine.UI.Image bar = playerOne ? fight.Loader.PlayerOneHealthFill : fight.Loader.PlayerTwoHealthFill;
            (_name, _playerOne, _color, _lowest) = (name, playerOne, color, lowest);
            Bar = ExampleUi.Twin(bar, name, color, behind: true);
            Transform other = lowest ? bar.transform.parent.Find(RiskAndReward.BarName) : null;
            if (other != null) Bar.transform.SetSiblingIndex(other.GetSiblingIndex());
        }

        /// <summary>The empty part of this fighter's bar on a phone; null = there is none now.</summary>
        public static Transform PhoneBar(bool playerOne)
        {
            TouchHud hud = ExampleTouch.InUse ? TouchControls.Instance.GetComponent<TouchHud>() : null;
            if (hud == null || hud.Canvas == null) return null;
            Transform bar = hud.Canvas.transform.Find(playerOne ? "HealthOne" : "HealthTwo");
            return bar != null ? bar.Find("Empty") : null;
        }

        /// <param name="upTo">It reaches up to this share of the bar.</param>
        public void Show(float upTo, bool shown)
        {
            Bar.enabled = shown;
            Bar.fillAmount = upTo;
            if (_phone == null)
            {
                Transform bar = shown ? PhoneBar(_playerOne) : null;
                if (bar == null) return;
                _phone = TouchShape.Create(bar, _name, TouchShape.Kind.Box, _color, Color.clear, 0f);
                TouchView.Stretch(_phone.rectTransform);
                Transform fill = bar.Find("Fill");
                _phone.transform.SetSiblingIndex(_lowest || fill == null ? 0 : fill.GetSiblingIndex());
            }
            _phone.enabled = shown;
            upTo = Mathf.Clamp01(upTo);
            _phone.rectTransform.anchorMin = new Vector2(_playerOne ? 1f - upTo : 0f, 0f);
            _phone.rectTransform.anchorMax = new Vector2(_playerOne ? 1f : upTo, 1f);
        }

        public void Remove()
        {
            if (Bar != null) UnityEngine.Object.Destroy(Bar.gameObject);
            if (_phone != null) UnityEngine.Object.Destroy(_phone.gameObject);
        }
    }
}
