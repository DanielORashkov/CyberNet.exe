using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CyberNetExamples
{
    /// <summary>
    /// Short lessons in the training room, from the first three buttons to the longest combo with the attacks on M. Every step of a
    /// lesson lights up when it lands; if the opponent gets free in between, it starts again. N and B change the lesson, and
    /// a finished one goes on to the next by itself.
    /// </summary>
    public class Trials : ExampleFeature
    {
        public class Step
        {
            public string keys;
            public Func<Contact, bool> lands;
        }

        public class Trial
        {
            public string title, why;
            public Dummy dummy;
            public float apart = 30f;
            public Step[] steps;
        }

        private static Step Hit(string keys, Func<string, bool> name) => new Step { keys = keys, lands = t => !t.blocked && name(t.name) };

        /// <summary>The lessons, in this order.</summary>
        public static readonly Trial[] All =
        {
            new Trial { title = "YOUR FIRST COMBO", why = "Press {K} while {J} still hits him. From {J} you can also go on into {L}.", dummy = Dummy.Stands, apart = 22f,
                steps = new[] { Hit("{J}", n => n == "5L"), Hit("{K}", n => n == "5M") } },
            new Trial { title = "HE GUARDS LOW", why = "Only an attack from above gets through a low guard.", dummy = Dummy.GuardsLow, apart = 26f,
                steps = new[] { Hit("TO HIM + {K}", n => n == "6M") } },
            new Trial { title = "HE GUARDS EVERYTHING", why = "A throw doesn't care about a guard. Go close.", dummy = Dummy.GuardsAll, apart = 22f,
                steps = new[] { Hit("{I}", n => n == "Throw") } },
            new Trial { title = "FROM FAR AWAY", why = "Down, back, button: {L} flies the furthest.", dummy = Dummy.Stands, apart = 120f,
                steps = new[] { new Step { keys = "{down-back} + {L}", lands = t => t.name == "Fireball" } } },
            new Trial { title = "HE JUMPS", why = "The uppercut is made for that. Wait until he comes down.", dummy = Dummy.Jumps, apart = 20f,
                steps = new[] { Hit("{down-forward} + {L}", n => n is "6H" or "8H") } },
            new Trial { title = "HARPOON", why = "It goes through a guard. Hit him while he hangs on it, or it was only a price.", dummy = Dummy.GuardsAll, apart = 90f,
                steps = new[] { Hit("TO HIM + {M}", n => n == "Harpoon"), Hit("{J}", n => n == "5L"), Hit("{K}", n => n == "5M") } },
            new Trial { title = "VINES AND TRUCK", why = "Alone he runs away from the truck. Held by the vines he can't.", dummy = Dummy.Stands, apart = 60f,
                steps = new[] { Hit("{M}", n => n == "Vines"), Hit("AWAY + {M}", n => n == "Truck") } },
            new Trial { title = "ALL THREE", why = "You can call the vines while you still pull him in.", dummy = Dummy.GuardsAll, apart = 90f,
                steps = new[] { Hit("TO HIM + {M}", n => n == "Harpoon"), Hit("{M}", n => n == "Vines"), Hit("AWAY + {M}", n => n == "Truck") } },
        };

        private const int NextAfter = 110;

        /// <summary>The lesson, how many of its steps have landed, and how many lessons are done.</summary>
        public int Index { get; private set; }
        public int Landed { get; private set; }
        public int Finished => _done.Count;

        private readonly HashSet<int> _done = new HashSet<int>();
        private readonly List<TextMeshProUGUI> _steps = new List<TextMeshProUGUI>();
        private TextMeshProUGUI _title, _why;
        private RectTransform _panel, _row;
        private int _nextIn;
        private bool _setUp;

        protected override void Begin()
        {
            _panel = Ui.Panel(new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(900f, 148f));
            _title = Ui.Text(_panel, "", 27f, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(870f, 34f), TextAlignmentOptions.Center);
            _why = Ui.Plain(_panel, "", 21f, new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(870f, 30f), TextAlignmentOptions.Center);
            _row = ExampleUi.Place(new GameObject("Steps", typeof(RectTransform)).GetComponent<RectTransform>(), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(870f, 56f));
            _row.SetParent(_panel, false);
            _row.anchoredPosition = new Vector2(0f, 10f);
            Show();
        }

        public void Go(int index)
        {
            Index = (index % All.Length + All.Length) % All.Length;
            _nextIn = 0;
            Show();
            SetUp();
        }

        private void SetUp()
        {
            var room = Fight.Part<TrainingRoom>();
            room.Set(All[Index].dummy);
            room.Reset(All[Index].apart);
        }

        private void Show()
        {
            Landed = 0;
            Trial trial = All[Index];
            _title.text = $"<color=#FF3D99>{Index + 1} / {All.Length}</color>  {trial.title}";
            _why.text = ExampleUi.Names(trial.why, false);
            foreach (TextMeshProUGUI old in _steps) Destroy(old.transform.parent.gameObject);
            _steps.Clear();
            const float gap = 14f;
            var widths = new float[trial.steps.Length];
            float all = -gap;
            for (int i = 0; i < widths.Length; i++) all += (widths[i] = 54f + 17f * ExampleUi.Names(trial.steps[i].keys, false).Length) + gap;
            float x = -all / 2f;
            for (int i = 0; i < widths.Length; i++)
            {
                RectTransform box = Ui.Panel(new Vector2(0.5f, 0.5f), new Vector2(x + widths[i] / 2f, 0f), new Vector2(widths[i], 48f), _row);
                _steps.Add(Ui.Text(box, ExampleUi.Names(trial.steps[i].keys, false), 24f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(widths[i], 44f), TextAlignmentOptions.Center));
                x += widths[i] + gap;
            }
            Light();
        }

        private void Light()
        {
            for (int i = 0; i < _steps.Count; i++)
            {
                _steps[i].color = i < Landed ? Color.black : Color.white;
                _steps[i].transform.parent.GetComponent<TouchShape>().Paint(i < Landed ? ExampleUi.Green : ExampleUi.Box, i == Landed ? ExampleUi.Yellow : new Color(1f, 1f, 1f, 0.35f));
            }
            // The same on a phone, in one piece of text: green has landed, yellow is next.
            Trial trial = All[Index];
            string line = "";
            for (int i = 0; i < trial.steps.Length; i++)
                line += (i > 0 ? "  >  " : "") + $"<color={(i < Landed ? "#59FF80" : i == Landed ? "#FFDB40" : "#FFFFFF")}>{trial.steps[i].keys}</color>";
            Ui.Touch.Note("lesson", ExampleUi.Names($"<b><color=#FF3D99>{Index + 1} / {All.Length}</color>  {trial.title}</b>\n{trial.why}\n<b>{line}</b>", true));
        }

        public override void RoundStarted()
        {
            if (_setUp) return;
            _setUp = true;
            SetUp();
        }

        public override void Touched(Contact touch)
        {
            if (touch.on != Foe || _nextIn > 0) return;
            Step[] steps = All[Index].steps;
            if (steps[Landed].lands(touch)) Landed++;
            else Landed = steps[0].lands(touch) && touch.hits <= 1 ? 1 : 0;
            Light();
            if (Landed < steps.Length) return;
            _done.Add(Index);
            _nextIn = NextAfter;
            Ui.Say(_done.Count == All.Length ? "ALL LESSONS DONE" : "GOOD!", 1.3f, ExampleUi.Green);
            Me.sound = "Parry";
        }

        public override void ComboOver(PlayerNetwork victim, int hits, int damage)
        {
            if (victim != Foe || _nextIn > 0 || Landed == 0) return;
            Landed = 0;
            Light();
        }

        public override void AfterFrame()
        {
            if (_nextIn > 0 && --_nextIn == 0) Go(Index + 1);
        }

        private void Update()
        {
            if (Fight == null || !Fight.Ready) return;
            if (Keys.Pressed(Key.N)) Go(Index + 1);
            else if (Keys.Pressed(Key.B)) Go(Index - 1);
        }
    }
}
