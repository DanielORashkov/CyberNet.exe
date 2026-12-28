using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CyberNetExamples
{
    /// <summary>The first screen of the examples build: which one? With the number keys, W / S and J or Enter, or the mouse.</summary>
    public class ExampleMenu : MonoBehaviour
    {
        [SerializeField] private Material _flash = default;

        /// <param name="phone">The same in fewer words: there is less room.</param>
        private static readonly (ExampleKind kind, string text, string phone)[] Entries =
        {
            (ExampleKind.Training, "Nobody loses here. Eight short lessons from the first combo to Harpoon + Vines + Truck, a list of all moves, an opponent who does what you tell him, and a meter that shows every frame.",
                "Eight short lessons, a list of all moves, and an opponent who does what you tell him. Nobody loses here."),
            (ExampleKind.Parry, "Tap towards him at the very moment his attack lands: it takes nothing from you, and he is open. He repeats one attack to practise, C goes on to the next. Also: hits win back the health you paid for M.",
                "Tap the stick towards him at the moment his attack lands: it takes nothing from you, and he is open. First to practise, then in a fight."),
            (ExampleKind.Boss, "One long round against an opponent with your own attacks. He announces each of them, and gets one more at two thirds and at one third of his health.",
                "One long round against an opponent with your own attacks. He announces each of them."),
            (ExampleKind.Show, "The same fight, shown with more impact: what a hit and a combo took, COUNTER apart from PUNISH, slow motion at the knockout. G switches it off and on, to compare.",
                "The same fight with damage numbers, COUNTER and a slow knockout. ON / OFF compares it with the game as it is."),
            (ExampleKind.Everything, "The boss, with the parry, winning back health and all the effects.",
                "The boss, with the parry and all the effects."),
        };

        private ExampleUi _ui;
        private RectTransform[] _rows;
        private int _chosen;
        private Canvas _phone;
        private readonly RectTransform[] _phoneRows = new RectTransform[Entries.Length];
        /// <summary>The finger that brought him here must not press something in here as well.</summary>
        private float _fingersFrom;

        private void Start()
        {
            ExampleDirector.Leave();
            _fingersFrom = Time.unscaledTime + 0.35f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _ui = new ExampleUi(transform);
            _ui.Text(_ui.Root, "CYBERNET: EXAMPLES", 58f, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1700f, 80f), TextAlignmentOptions.Center);
            _ui.Plain(_ui.Root, "Five ways the fight could go on from here. The game itself is not changed by any of them.", 26f, new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(1500f, 40f), TextAlignmentOptions.Center);
            _rows = new RectTransform[Entries.Length];
            for (int i = 0; i < Entries.Length; i++)
            {
                RectTransform row = _rows[i] = _ui.Panel(new Vector2(0.5f, 1f), new Vector2(0f, -215f - i * 150f), new Vector2(1500f, 134f));
                _ui.Text(row, (i + 1).ToString(), 52f, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(70f, 70f), TextAlignmentOptions.Center);
                _ui.Text(row, ExampleFight.TitleOf(Entries[i].kind), 31f, new Vector2(0f, 1f), new Vector2(120f, -14f), new Vector2(1340f, 40f), TextAlignmentOptions.TopLeft);
                _ui.Plain(row, Entries[i].text, 23f, new Vector2(0f, 1f), new Vector2(120f, -58f), new Vector2(1350f, 70f), TextAlignmentOptions.TopLeft).color = new Color(1f, 1f, 1f, 0.8f);
            }
            _ui.ShowKeys("1 - 5  PLAY     BACKSPACE  BACK HERE     TAB  PAUSE");
            Light();
            _ui.Touch.Changed += ForPhone;
            _ui.Touch.Tapped += Tapped;
            ForPhone();
        }

        /// <summary>The same list for fingers: five big rows over the whole screen, lying or upright.</summary>
        private void ForPhone()
        {
            if (_phone != null) Destroy(_phone.gameObject);
            _phone = null;
            _ui.Root.gameObject.SetActive(!ExampleTouch.InUse);
            if (!ExampleTouch.InUse) return;
            TouchLook look = TouchLook.Get();
            TouchLayout layout = TouchControls.Instance.Layout;
            Rect safe = layout.Safe;
            _phone = TouchView.NewCanvas(transform, "ExampleMenu_phone", 50);
            TouchView.SetScale(_phone, TouchControls.Instance.Page.pixelsPerPoint);
            const float title = 26f, gap = 5f;
            TextMeshProUGUI head = look.Text(_phone.transform, "CyberNet: examples", 15f);
            TouchView.Put(head.rectTransform, new Rect(safe.xMin, safe.yMax - title, safe.width, title));
            float height = Mathf.Min(104f, (safe.height - title - Entries.Length * gap) / Entries.Length);
            for (int i = 0; i < Entries.Length; i++)
            {
                TouchShape box = TouchShape.Create(_phone.transform, "Row", TouchShape.Kind.Box, ExampleUi.Box, new Color(1f, 1f, 1f, 0.6f), 1f);
                _phoneRows[i] = box.rectTransform;
                TouchView.Put(box.rectTransform, new Rect(safe.xMin, safe.yMax - title - (i + 1) * (height + gap), safe.width, height));
                TextMeshProUGUI name = look.Text(box.transform, $"{i + 1}  {ExampleFight.TitleOf(Entries[i].kind)}", 13f);
                name.alignment = TextAlignmentOptions.TopLeft;
                TouchView.Put(name.rectTransform, new Rect(10f, height - 23f, safe.width - 20f, 18f));
                TextMeshProUGUI text = ExampleTouch.Letters(box.transform, 11.5f, TextAlignmentOptions.TopLeft);
                text.textWrappingMode = TextWrappingModes.Normal;
                text.text = Entries[i].phone;
                text.color = new Color(1f, 1f, 1f, 0.85f);
                TouchView.Put(text.rectTransform, new Rect(10f, 2f, safe.width - 20f, height - 25f));
            }
        }

        private void Tapped(Vector2 at)
        {
            if (_phone == null || !enabled || Time.unscaledTime < _fingersFrom) return;
            for (int i = 0; i < _phoneRows.Length; i++)
                if (new Rect(_phoneRows[i].anchoredPosition, _phoneRows[i].sizeDelta).Contains(at))
                {
                    Play(i);
                    return;
                }
        }

        private void Light()
        {
            for (int i = 0; i < _rows.Length; i++)
                _rows[i].GetComponent<TouchShape>().Paint(i == _chosen ? new Color(0.55f, 0f, 0.3f, 0.85f) : ExampleUi.Box, i == _chosen ? Color.white : new Color(1f, 1f, 1f, 0.35f));
        }

        private void Update()
        {
            if (_phone != null) return; // the browser makes a mouse out of every finger: only the finger itself counts (Tapped)
            for (int i = 0; i < Entries.Length; i++)
                if (Keys.Pressed(Key.Digit1 + i) || Keys.Pressed(Key.Numpad1 + i)) { Play(i); return; }
            int move = (Keys.Pressed(Key.S) || Keys.Pressed(Key.DownArrow) ? 1 : 0) - (Keys.Pressed(Key.W) || Keys.Pressed(Key.UpArrow) ? 1 : 0);
            int chosen = (_chosen + move + Entries.Length) % Entries.Length;
            Pointer pointer = Pointer.current;
            int under = pointer != null ? RowUnder(pointer.position.ReadValue()) : -1;
            if (under >= 0 && (pointer.delta.ReadValue().sqrMagnitude > 0f || pointer.press.wasPressedThisFrame)) chosen = under;
            if (chosen != _chosen)
            {
                _chosen = chosen;
                Light();
            }
            if (Keys.Pressed(Key.Enter) || Keys.Pressed(Key.NumpadEnter) || Keys.Pressed(Key.J) || under >= 0 && pointer.press.wasPressedThisFrame) Play(_chosen);
            if (Keys.Pressed(Key.Escape) && !Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer) Application.Quit();
        }

        private int RowUnder(Vector2 at)
        {
            for (int i = 0; i < _rows.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(_rows[i], at, null)) return i;
            return -1;
        }

        private void Play(int index)
        {
            enabled = false;
            ExampleDirector.Play(Entries[index].kind, _flash);
        }
    }
}
