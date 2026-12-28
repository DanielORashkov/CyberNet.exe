using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CyberNetExamples
{
    /// <summary>What the opponent does in the training room.</summary>
    public enum Dummy { Stands, Crouches, Jumps, GuardsLow, GuardsAll, GuardsAfterTheFirstHit, FirstOpponent, SecondOpponent }

    /// <summary>
    /// Example 1. A place to try things out: nobody runs out of health, meter or time, the opponent does what he is told (C), and
    /// everything about the last hit is written down. The other parts are FrameMeter, MoveList and Trials.
    /// </summary>
    public class TrainingRoom : ExampleFeature
    {
        /// <summary>Fight frames after a combo until both are healthy again, and the health he never drops below in between.</summary>
        private const int HealAfter = 45, Floor = 4500;
        /// <summary>Battle units: from further away he doesn't raise his guard against a normal attack.</summary>
        private const float GuardDistance = 90f;

        private static readonly string[] Names =
        {
            "STANDS", "CROUCHES", "JUMPS", "GUARDS LOW", "GUARDS EVERYTHING", "GUARDS AFTER THE FIRST HIT", "FIGHTS (OPPONENT 1)", "FIGHTS (OPPONENT 2)",
        };

        public Dummy Dummy { get; private set; } = Dummy.Stands;
        /// <summary>The last combo: hits and damage. It stays until the next one.</summary>
        public int Hits { get; private set; }
        public int Damage { get; private set; }
        public int BestDamage { get; private set; }

        private TextMeshProUGUI _dummyText, _hitText, _inputText;
        private ExampleTouch.Knob _knob;
        private Vector2Int _held;
        private int _calm, _guardFor;
        private string _last = "";
        private readonly StringBuilder _line = new StringBuilder();
        private readonly string[] _inputs = new string[7];
        private InputAction _move;
        private readonly System.Collections.Generic.List<(InputAction action, string key)> _buttons = new System.Collections.Generic.List<(InputAction, string)>();
        private int _direction = 5;

        protected override void Begin()
        {
            RectTransform panel = Ui.Panel(new Vector2(0f, 1f), new Vector2(40f, -452f), new Vector2(430f, 132f)); // under the game's hit counter
            Ui.Text(panel, "OPPONENT  <size=70%><color=#FFFFFF88>C</color></size>", 21f, new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(400f, 26f), TextAlignmentOptions.TopLeft);
            _dummyText = Ui.Text(panel, "", 21f, new Vector2(0f, 1f), new Vector2(16f, -37f), new Vector2(400f, 26f), TextAlignmentOptions.TopLeft);
            _dummyText.color = ExampleUi.Yellow;
            _hitText = Ui.Plain(panel, "", 21f, new Vector2(0f, 1f), new Vector2(16f, -66f), new Vector2(400f, 60f), TextAlignmentOptions.TopLeft);
            _inputText = Ui.Plain(Ui.Desk, "", 21f, new Vector2(0f, 1f), new Vector2(56f, -602f), new Vector2(240f, 220f), TextAlignmentOptions.TopLeft);
            Ui.ShowKeys("C  OPPONENT     N / B  NEXT / LAST LESSON     X  BACK TO THE MIDDLE     V  MOVES     BACKSPACE  MENU");

            var input = GameplayManager.Instance.PlayerOne.GetComponent<PlayerInput>();
            if (input != null && input.actions != null)
            {
                _move = input.actions.FindAction("Movement");
                foreach ((string name, string key) in new[] { ("Light", "J"), ("Medium", "K"), ("Heavy", "L"), ("Throw", "I"), ("Harpoon", "M"), ("Assist", "P") })
                {
                    InputAction action = input.actions.FindAction(name);
                    if (action != null) _buttons.Add((action, key));
                }
            }
            Ui.Touch.Add(Key.B, "< LESSON");
            Ui.Touch.Add(Key.N, "LESSON >");
            Ui.Touch.Add(Key.V, "MOVES");
            Ui.Touch.Add(Key.X, "RESET");
            _knob = Ui.Touch.Add(Key.C, "", wide: true);
            Set(Dummy.Stands);
            Write();
        }

        public void Set(Dummy dummy)
        {
            Dummy = dummy;
            bool fights = dummy >= Dummy.FirstOpponent;
            if (fights) (dummy == Dummy.FirstOpponent ? BotLevel.First : BotLevel.Second).Apply(Fight.Cpu, Fight.Abilities);
            Fight.Cpu.enabled = fights;
            NetworkInput.HoldDirection(false, Vector2Int.zero);
            _held = Vector2Int.zero;
            _guardFor = 0;
            _dummyText.text = Names[(int)dummy];
            Ui.Touch.Rename(_knob, "OPPONENT: " + Names[(int)dummy]);
        }

        /// <summary>Both in the middle again, this far apart, healthy and free.</summary>
        public void Reset(float apart = 60f)
        {
            ExternalHits.Clear();
            foreach (Fireball ball in FindObjectsByType<Fireball>(FindObjectsSortMode.None)) Destroy(ball.gameObject);
            Stand(Me, -apart / 2f);
            Stand(Foe, apart / 2f);
            // That forgot what he holds: he has to press it anew.
            NetworkInput.HoldDirection(false, Vector2Int.zero);
            _held = Vector2Int.zero;
            Refill(true);
        }

        private static void Stand(PlayerNetwork fighter, float x)
        {
            fighter.gotHit = false;
            fighter.hitstop = false;
            fighter.isAir = false;
            fighter.invincible = false;
            fighter.stunFrames = 0;
            fighter.pushbackDuration = 0;
            fighter.velocity = DemonVector2.Zero;
            fighter.position = new DemonVector2((DemonFloat)x, DemonicsPhysics.GROUND_POINT);
            fighter.CurrentState.ResetPlayerTraining(fighter);
        }

        private void Refill(bool meterToo)
        {
            foreach (PlayerNetwork fighter in new[] { Me, Foe })
            {
                fighter.health = fighter.healthRecoverable = fighter.playerStats.maxHealth;
                fighter.shadowGauge = GameSimulation.maxShadowGauge;
            }
            if (meterToo) Me.arcanaGauge = Me.playerStats.Arcana;
        }

        public override void BeforeFrame()
        {
            if (!GameSimulation.Run) return;
            GameSimulation.Timer = GameSimulation._timerMax;
            // Healthy again a moment after the last hit, and in between nobody is knocked out.
            _calm = Me.combo == 0 && Foe.combo == 0 && ExampleFight.IsFree(Me) && ExampleFight.IsFree(Foe) ? _calm + 1 : 0;
            if (_calm >= HealAfter) Refill(true);
            foreach (PlayerNetwork fighter in new[] { Me, Foe })
                if (fighter.health < Floor)
                {
                    fighter.health = Floor;
                    fighter.healthRecoverable = Mathf.Max(fighter.healthRecoverable, Floor);
                }
            if (Dummy < Dummy.FirstOpponent) Move();
        }

        private void Move()
        {
            Vector2Int want = Vector2Int.zero;
            int back = -Foe.flip;
            switch (Dummy)
            {
                case Dummy.Crouches:
                    want = new Vector2Int(0, -1);
                    break;
                case Dummy.Jumps:
                    want = Foe.state is "Idle" or "Walk" && _calm > 20 ? new Vector2Int(0, 1) : Vector2Int.zero;
                    break;
                case Dummy.GuardsLow:
                    want = new Vector2Int(back, -1);
                    break;
                case Dummy.GuardsAll:
                    want = Guard(back);
                    break;
                case Dummy.GuardsAfterTheFirstHit:
                    if (Foe.combo > 0) _guardFor = 40;
                    else if (_guardFor > 0 && Foe.state is not ("Block" or "BlockLow")) _guardFor--;
                    if (_guardFor > 0) want = Guard(back);
                    break;
            }
            // A new direction counts only as a new press: let go in between.
            if (want == _held) return;
            _held = _held == Vector2Int.zero ? want : Vector2Int.zero;
            NetworkInput.HoldDirection(false, _held);
        }

        /// <summary>Low, where he stays in his place, but high against an attack from above.</summary>
        private Vector2Int Guard(int back)
        {
            bool high = Me.state == "Attack" && Me.attackNetwork.attackType == AttackTypeEnum.Overhead || Me.position.y > DemonicsPhysics.GROUND_POINT
                || Me.truck != null && Me.truck.phase is TruckPhase.Falling;
            return new Vector2Int(back, high && Mathf.Abs((float)(Me.position.x - Foe.position.x)) < GuardDistance ? 0 : -1);
        }

        public override void Touched(Contact touch)
        {
            if (touch.on != Foe) return;
            if (touch.blocked)
            {
                _last = $"{touch.name}  <color=#66BFFF>blocked</color>";
                Write();
                return;
            }
            if (touch.hits <= 1) Damage = 0;
            Hits = touch.hits;
            Damage += touch.damage;
            BestDamage = Mathf.Max(BestDamage, Damage);
            _last = $"{touch.name}  {touch.damage}";
            Write();
        }

        private void Write()
        {
            _hitText.text = $"Last hit: {(_last.Length > 0 ? _last : "-")}\nCombo: <color=#FFDB40>{Hits} {(Hits == 1 ? "hit" : "hits")}, {Damage} damage</color>   best {BestDamage}";
            Ui.Touch.Count(true, Hits < 2 ? "" : $"{Hits} HITS\n<size=70%><color=#FFDB40>{Damage}</color> DAMAGE</size>");
        }

        public override void ComboOver(PlayerNetwork victim, int hits, int damage)
        {
            if (victim == Foe) Ui.Touch.Count(true, "");
        }

        private void Update()
        {
            if (Fight == null || !Fight.Ready) return;
            if (Keys.Pressed(Key.C)) Set((Dummy)(((int)Dummy + 1) % Names.Length));
            if (Keys.Pressed(Key.X)) Reset();
            Log();
        }

        /// <summary>What he pressed last, the newest on top.</summary>
        private void Log()
        {
            if (_move == null || Time.timeScale <= 0f) return;
            Vector2 stick = _move.ReadValue<Vector2>();
            int direction = MotionInputReader.ToNumpad(Mathf.RoundToInt(stick.x), Mathf.RoundToInt(stick.y), true);
            _line.Clear();
            foreach ((InputAction action, string key) in _buttons)
                if (action.WasPressedThisFrame()) _line.Append(_line.Length > 0 ? " + " : "").Append(key);
            if (direction == _direction && _line.Length == 0) return;
            bool pressed = _line.Length > 0;
            _direction = direction;
            string way = KeysOf(direction);
            if (!pressed && way.Length == 0) return;
            string text = pressed ? (way.Length > 0 ? $"{way} + <color=#FFDB40>{_line}</color>" : $"<color=#FFDB40>{_line}</color>") : way;
            for (int i = _inputs.Length - 1; i > 0; i--) _inputs[i] = _inputs[i - 1];
            _inputs[0] = text;
            _inputText.text = string.Join("\n", _inputs);
        }

        private static string KeysOf(int direction) => direction switch
        {
            1 => "S A", 2 => "S", 3 => "S D", 4 => "A", 6 => "D", 7 => "W A", 8 => "W", 9 => "W D", _ => "",
        };
    }
}
