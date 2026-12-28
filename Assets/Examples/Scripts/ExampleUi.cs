using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CyberNetExamples
{
    /// <summary>
    /// What the examples write on the screen, in the look of the game's menus (TouchLook). Measured on a screen of 1920 x 1080
    /// and scaled to the real one.
    /// </summary>
    public class ExampleUi
    {
        public static readonly Color Pink = new Color(1f, 0.24f, 0.6f), Yellow = new Color(1f, 0.86f, 0.25f), Green = new Color(0.35f, 1f, 0.5f),
            Red = new Color(1f, 0.3f, 0.25f), Blue = new Color(0.4f, 0.75f, 1f), Dim = new Color(1f, 1f, 1f, 0.55f), Box = new Color(0.03f, 0.02f, 0.08f, 0.72f);

        public readonly Canvas Canvas;
        /// <summary>The whole screen, and on it what is only for a computer: the panels and the keys.</summary>
        public readonly RectTransform Root, Desk;
        /// <summary>What a phone shows instead of them.</summary>
        public readonly ExampleTouch Touch;
        private readonly TextMeshProUGUI _banner, _keys;
        private readonly Runner _runner;
        private Image _cover;
        private float _bannerUntil;

        /// <summary>Lets the banner go away by itself.</summary>
        private class Runner : MonoBehaviour
        {
            public ExampleUi ui;
            private void Update() => ui.Tick();
        }

        public ExampleUi(Transform parent)
        {
            Canvas = new GameObject("Example_canvas").AddComponent<Canvas>();
            Canvas.transform.SetParent(parent, false);
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 40;
            Canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
            CanvasScaler scaler = Canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Root = (RectTransform)Canvas.transform;
            _runner = Canvas.gameObject.AddComponent<Runner>();
            _runner.ui = this;
            Desk = Place(new GameObject("Desk", typeof(RectTransform)).GetComponent<RectTransform>(), Vector2.zero, Vector2.zero, Vector2.zero);
            Desk.SetParent(Root, false);
            Desk.anchorMax = Vector2.one;
            Desk.sizeDelta = Vector2.zero;
            Touch = new GameObject("Example_touch").AddComponent<ExampleTouch>();
            Touch.transform.SetParent(parent, false);
            _banner = Text(Root, "", 54f, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(1500f, 80f), TextAlignmentOptions.Center);
            _keys = Text(Desk, "", 21f, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(1000f, 30f), TextAlignmentOptions.Center);
            _keys.color = Dim;
            Touch.Changed += Arrange;
            Arrange();
        }

        /// <summary>For a computer or for a phone.</summary>
        private void Arrange()
        {
            bool phone = ExampleTouch.InUse;
            Desk.gameObject.SetActive(!phone);
            Transform to = phone && Touch.Canvas != null ? Touch.Canvas.transform : Root;
            if (_banner.transform.parent != to) _banner.transform.SetParent(to, false);
            _banner.fontSizeMax = 20f;
            _banner.fontSizeMin = 8f;
            _banner.enableAutoSizing = to != Root;
            if (to == Root)
            {
                _banner.fontSize = 54f;
                Place(_banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(1500f, 80f));
                return;
            }
            TouchLayout layout = TouchControls.Instance.Layout;
            float y = Mathf.Min(Touch.Bottom - 26f, (layout.BarsBottom + layout.FloorLine) * 0.5f);
            TouchView.Put(_banner.rectTransform, new Rect(layout.Safe.xMin, y, layout.Safe.width, 26f));
        }

        /// <summary>
        /// The names of the buttons, for whatever he plays on: {J} is J on the keyboard and LIGHT on a phone. {down} and {back} are the
        /// steps of a motion.
        /// </summary>
        public static string Names(string text, bool phone)
        {
            foreach ((string token, string key, string word) in ButtonNames) text = text.Replace(token, phone ? word : key);
            return text;
        }

        private static readonly (string token, string key, string word)[] ButtonNames =
        {
            ("{J}", "J", "LIGHT"), ("{K}", "K", "MEDIUM"), ("{L}", "L", "HEAVY"), ("{I}", "I", "GRAB"), ("{O}", "O", "SUPER"), ("{M}", "M", "AI"), ("{P}", "P", "BURST"),
            ("{down-back}", "S  A", "DOWN, AWAY"), ("{down-forward}", "S  D", "DOWN, TO HIM"),
        };

        private void Tick()
        {
            if (_banner.text.Length == 0) return;
            float left = _bannerUntil - Time.unscaledTime;
            if (left <= 0f) _banner.text = "";
            else _banner.alpha = Mathf.Clamp01(left * 4f);
        }

        /// <summary>A big line in the middle of the picture for a moment.</summary>
        public void Say(string text, float seconds, Color? color = null)
        {
            Color letters = color ?? Color.white;
            letters.a = 1f;
            _banner.color = letters;
            _banner.text = text;
            _bannerUntil = Time.unscaledTime + seconds;
            _banner.transform.SetAsLastSibling();
        }

        /// <summary>The keys of the example, along the lower edge.</summary>
        public void ShowKeys(string text) => _keys.text = text;

        /// <summary>Black with a title, while the fight loads.</summary>
        public void Cover(string title)
        {
            _cover = Picture(Root, null, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _cover.rectTransform.anchorMin = Vector2.zero;
            _cover.rectTransform.anchorMax = Vector2.one;
            _cover.rectTransform.sizeDelta = Vector2.zero;
            _cover.color = Color.black;
            Text(_cover.rectTransform, title, 60f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 100f), TextAlignmentOptions.Center);
        }

        public void Uncover()
        {
            if (_cover != null) Object.Destroy(_cover.gameObject);
            _cover = null;
        }

        /// <param name="anchor">The point of the parent it hangs on, and the same point of itself.</param>
        public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 at, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            return rect;
        }

        public TextMeshProUGUI Text(Transform parent, string text, float size, Vector2 anchor, Vector2 at, Vector2 box, TextAlignmentOptions align)
        {
            TextMeshProUGUI label = TouchLook.Get().Text(parent, text, size);
            label.alignment = align;
            label.richText = true;
            Place(label.rectTransform, anchor, at, box);
            return label;
        }

        /// <summary>Smaller, quieter letters that are easier to read in a sentence. (TextMeshPro's own font.)</summary>
        public TextMeshProUGUI Plain(Transform parent, string text, float size, Vector2 anchor, Vector2 at, Vector2 box, TextAlignmentOptions align)
        {
            TextMeshProUGUI label = Text(parent, text, size, anchor, at, box, align);
            if (TMP_Settings.defaultFontAsset != null) label.font = TMP_Settings.defaultFontAsset;
            label.fontStyle = FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        /// <summary>A dark box with a thin outline.</summary>
        public RectTransform Panel(Vector2 anchor, Vector2 at, Vector2 size, Transform parent = null)
        {
            TouchShape box = TouchShape.Create(parent != null ? parent : Desk, "Panel", TouchShape.Kind.Box, Box, new Color(1f, 1f, 1f, 0.35f), 2f);
            return Place(box.rectTransform, anchor, at, size);
        }

        public Image Picture(Transform parent, Sprite sprite, Vector2 anchor, Vector2 at, Vector2 size)
        {
            var image = new GameObject("Picture", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.raycastTarget = false;
            Place(image.rectTransform, anchor, at, size);
            return image;
        }

        /// <summary>
        /// The same bar again behind (or in front of) one of the game's bars: as big, and it empties to the same side.
        /// </summary>
        public static Image Twin(Image bar, string name, Color color, bool behind)
        {
            var twin = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            RectTransform from = bar.rectTransform, to = twin.rectTransform;
            to.SetParent(from.parent, false);
            to.anchorMin = from.anchorMin;
            to.anchorMax = from.anchorMax;
            to.pivot = from.pivot;
            to.sizeDelta = from.sizeDelta;
            to.anchoredPosition = from.anchoredPosition;
            to.localRotation = from.localRotation;
            to.localScale = from.localScale;
            twin.sprite = bar.sprite;
            twin.material = bar.material;
            twin.type = Image.Type.Filled;
            twin.fillMethod = Image.FillMethod.Horizontal;
            twin.fillOrigin = bar.fillOrigin;
            twin.color = color;
            twin.raycastTarget = false;
            to.SetSiblingIndex(from.GetSiblingIndex() + (behind ? 0 : 1));
            return twin;
        }
    }
}
