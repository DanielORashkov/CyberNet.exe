using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CyberNetExamples
{
    /// <summary>What the opponent does while the parry is practised.</summary>
    /// <summary>His own attacks, the slowest one first. (Forward + K, the slow one from above, is the player's alone.)</summary>
    public enum Practice { Heavy, Punch, Low, Fireball, Fights }

    /// <summary>
    /// For learning the parry: the opponent does the same attack again and again, with a "!" before it, nobody is knocked out, and
    /// after each one it says whether the tap came too early or too late. C goes on to the next attack, and in the end he fights.
    /// </summary>
    public class ParryPractice : ExampleFeature
    {
        /// <summary>Fight frames from one attack to the next, and from the "!" to the button.</summary>
        public const int Pause = 80, Warning = 30;
        /// <summary>Battle units between them: he walks up to him until his fist reaches, and away from him for a fireball.</summary>
        private const float Close = 25f, Far = 95f;
        /// <summary>Fight frames without a hit until both are healthy again.</summary>
        private const int HealAfter = 45;
        /// <summary>A tap this many fight frames before the attack or after it was meant for it.</summary>
        private const int Early = 40, Late = 25;

        private static readonly string[] Names = { "SLOW HEAVY HIT", "QUICK PUNCH", "LOW KICK", "FIREBALL", "FIGHTS" };

        public Practice Doing { get; private set; }
        /// <summary>What it said about the last tap.</summary>
        public string LastWord { get; private set; } = "";

        private TextMeshProUGUI _what;
        private ExampleTouch.Knob _knob;
        private FireballPower _fireball;
        private Parry _parry;
        private int _nextIn = Pause, _calm, _lateFor, _parries;
        private Vector2Int _held;

        protected override void Begin()
        {
            _parry = Fight.Part<Parry>();
            foreach (PowerItem item in Fight.FoeUser.Inventory.Items)
                if (item is FireballPower fireball) _fireball = fireball;
            RectTransform panel = Ui.Panel(new Vector2(0f, 1f), new Vector2(40f, -452f), new Vector2(430f, 104f)); // under the game's hit counter
            Ui.Text(panel, "OPPONENT  <size=70%><color=#FFFFFF88>C</color></size>", 21f, new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(400f, 26f), TextAlignmentOptions.TopLeft);
            _what = Ui.Text(panel, "", 21f, new Vector2(0f, 1f), new Vector2(16f, -37f), new Vector2(400f, 26f), TextAlignmentOptions.TopLeft);
            _what.color = ExampleUi.Yellow;
            Ui.Plain(panel, "Tap towards him as it lands", 21f, new Vector2(0f, 1f), new Vector2(16f, -66f), new Vector2(400f, 28f), TextAlignmentOptions.TopLeft);
            Ui.ShowKeys("C  OPPONENT     G  RULES ON / OFF     BACKSPACE  MENU");
            _knob = Ui.Touch.Add(Key.C, "", wide: true);
            Set(Practice.Heavy);
        }

        public void Set(Practice what)
        {
            Doing = what;
            _what.text = Names[(int)what];
            Ui.Touch.Rename(_knob, "OPPONENT: " + Names[(int)what]);
            Ui.Touch.Note("what to do", what == Practice.Fights ? "" : "Tap the stick towards him at the moment it lands. After the \"!\" it comes.");
            _nextIn = Pause;
            _lateFor = 0;
            LastWord = "";
            Hold(Vector2Int.zero);
            Fight.Cpu.enabled = what == Practice.Fights;
        }

        public override void RoundStarted() => _nextIn = Pause;

        public override void BeforeFrame()
        {
            if (Doing == Practice.Fights || !GameSimulation.Run) return;
            GameSimulation.Timer = GameSimulation._timerMax;
            bool free = ExampleFight.IsFree(Me) && ExampleFight.IsFree(Foe) && GameSimulation.Hitstop <= 0;
            _calm = free && Me.combo == 0 && Foe.combo == 0 ? _calm + 1 : 0;
            foreach (PlayerNetwork fighter in new[] { Me, Foe })
                if (_calm >= HealAfter || fighter.health < fighter.playerStats.maxHealth / 2)
                    fighter.health = fighter.healthRecoverable = fighter.playerStats.maxHealth;
            if (ExampleFight.IsFree(Foe) && GameSimulation.Hitstop <= 0) Go();
            else if (Foe.state != "Attack") Hold(Vector2Int.zero);
        }

        /// <summary>To where he can reach him, then the "!", then the attack.</summary>
        private void Go()
        {
            float apart = Mathf.Abs((float)(Me.position.x - Foe.position.x));
            bool flies = Doing == Practice.Fireball, onTheWay = _nextIn > Warning;
            if (onTheWay && flies && apart < Far && !DemonicsPhysics.IsInCorner(Foe)) { Hold(new Vector2Int(-Foe.flip, 0)); return; }
            if (onTheWay && !flies && apart > Close) { Hold(new Vector2Int(Foe.flip, 0)); return; }
            if (_nextIn == Pause && !ExampleFight.IsFree(Me)) { Hold(Vector2Int.zero); return; } // he lets him get up first
            _nextIn--;
            if (_nextIn == Warning && Fight.FoeUser.Skin != null) Fight.FoeUser.Skin.ShowAction("!", 0.35f, ExampleUi.Red, 4f);
            // The CPU's direction has to be there a moment before its button.
            Hold(_nextIn <= 3 && Doing == Practice.Low ? new Vector2Int(0, -1) : Vector2Int.zero);
            if (_nextIn > 0) return;
            _nextIn = Pause;
            if (!flies) NetworkInput.Press(false, Doing == Practice.Low ? NetworkInput.LIGHT_BYTE : Doing == Practice.Heavy ? NetworkInput.HEAVY_BYTE : NetworkInput.MEDIUM_BYTE);
            else if (_fireball != null) Throw(Fight.FoeUser, _fireball);
        }

        /// <summary>A fireball with its motion, the way the keys give it: down, down and back, back + L. False = he can't right now.</summary>
        public static bool Throw(PowerUser user, FireballPower fireball)
        {
            float now = Time.time;
            user.Motion.Clear();
            user.Motion.Feed(2, now - 0.09f);
            user.Motion.Feed(1, now - 0.06f);
            user.Motion.Feed(4, now - 0.03f);
            return user.HandleButton(AttackButton.Heavy, now);
        }

        private void Hold(Vector2Int direction)
        {
            if (direction == _held) return;
            _held = direction;
            NetworkInput.HoldDirection(false, direction);
        }

        public override void Touched(Contact touch)
        {
            if (Doing == Practice.Fights || !_parry.On || touch.on != Me || touch.blocked || touch.hits > 1) return;
            _lateFor = 0;
            if (_parry.TapAge < Parry.Window)
            {
                if (!_parry.TapCounts) Say("ONE TAP, NOT MANY", ExampleUi.Red); // it came in time, but too soon after another one
            }
            else if (_parry.TapAge < Early) Say("TOO EARLY", ExampleUi.Red);
            else _lateFor = Late;
        }

        public override void AfterFrame()
        {
            if (_parry.Count != _parries)
            {
                _parries = _parry.Count;
                _lateFor = 0;
                if (Doing != Practice.Fights) Say(Foe.state is "Hurt" or "HurtAir" ? "NOW HIT HIM!" : "GOOD!", ExampleUi.Green);
            }
            if (_lateFor <= 0) return;
            _lateFor--;
            if (_parry.TapAge < Late - _lateFor) Say("TOO LATE", ExampleUi.Red);
            else if (_lateFor == 0) Say("TAP TOWARDS HIM AS IT LANDS", Color.white);
            else return;
            _lateFor = 0;
        }

        private void Say(string word, Color color)
        {
            LastWord = word;
            Ui.Say(word, 0.9f, color);
        }

        private void Update()
        {
            if (Fight != null && Fight.Ready && Keys.Pressed(Key.C)) Set((Practice)(((int)Doing + 1) % Names.Length));
        }
    }
}
