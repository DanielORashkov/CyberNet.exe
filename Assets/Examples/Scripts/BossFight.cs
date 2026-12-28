using System;
using UnityEngine;
using UnityEngine.UI;

namespace CyberNetExamples
{
    /// <summary>
    /// Example 3: one long round against a boss who gets more dangerous in three phases, and who uses the attacks on M himself.
    /// - Every one of them is announced: he stops, a red "!" and a ring on the floor, and only then it comes. The first times it also
    ///   says what helps. Whoever hits him in that moment stops it.
    /// - At two thirds and at one third of his health he blows the player away, the light changes, and he has one attack more.
    /// - He plays by the rules of the game's own opponents (BotLevel), one level for every phase.
    /// In the game itself the attacks on M are the player's own; this is only what a boss with them could be like.
    /// </summary>
    public class BossFight : ExampleFeature
    {
        /// <summary>His health counts this many times: every hit takes that much less of his bar.</summary>
        public const float Toughness = 1.5f;
        /// <summary>The share of his health at which the second and the third phase begin.</summary>
        public static readonly float[] PhaseAt = { 2f / 3f, 1f / 3f };
        /// <summary>Fight frames of warning before he starts, in each phase, and between two of these attacks.</summary>
        public static readonly int[] WarningFrames = { 34, 28, 22 };
        private static readonly Vector2Int[] Between = { new Vector2Int(230, 330), new Vector2Int(170, 260), new Vector2Int(110, 190) };
        /// <summary>How often it says what helps against an attack.</summary>
        private const int HintsEach = 2;

        private static readonly Color[] Light = { Color.clear, new Color(0.45f, 0f, 0.55f, 0.24f), new Color(0.75f, 0f, 0.05f, 0.32f) };

        /// <summary>1 to 3.</summary>
        public int Phase { get; private set; } = 1;
        /// <summary>The attack he announces right now; null = none.</summary>
        public HealthPower Announced { get; private set; }
        /// <summary>How many of them he has started, and how many the player stopped with a hit.</summary>
        public int Used { get; private set; }
        public int Stopped { get; private set; }

        private HarpoonPower _harpoon;
        private VinePower _vines;
        private TruckPower _truck;
        private Func<bool> _usual;
        private SpriteRenderer _light;
        private int _warning, _nextIn, _pending;
        private readonly int[] _hints = new int[3];
        private TMPro.TextMeshProUGUI _hint;
        private RectTransform _hintBox;
        private float _hintUntil;

        protected override void Begin()
        {
            GiveHimTheAttacks();
            _usual = Fight.Cpu.Abilities;
            Fight.Cpu.Abilities = Think;
            Play(1);
            MakeLight();
            DrawBar();
            _hintBox = Ui.Panel(new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(760f, 92f));
            _hint = Ui.Text(_hintBox, "", 30f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 86f), TMPro.TextAlignmentOptions.Center);
            _hintBox.gameObject.SetActive(false);
            Ui.ShowKeys("BACKSPACE  MENU");
            GameplayManager.Instance.WinsText.gameObject.SetActive(false); // it is only one round
        }

        /// <summary>The marks in a phone's bar: that one stays when the fight is gone.</summary>
        private readonly System.Collections.Generic.List<GameObject> _marks = new System.Collections.Generic.List<GameObject>();

        private void OnDestroy()
        {
            foreach (GameObject mark in _marks) Destroy(mark);
            if (Fight != null && Fight.Cpu != null && Fight.Cpu.Abilities == (Func<bool>)Think) Fight.Cpu.Abilities = _usual;
        }

        /// <summary>His own copies: slower than the player's, so that they can be seen coming, and they hurt less. The player's stay as they are.</summary>
        private void GiveHimTheAttacks()
        {
            PowerInventory his = gameObject.AddComponent<PowerInventory>();
            foreach (PowerItem item in Fight.FoeUser.Inventory.Items)
            {
                PowerItem own = item is HealthPower ? Instantiate(item) : item;
                own.name = item.name;
                if (own is HarpoonPower harpoon) (_harpoon = harpoon).Move.windUp = 24;
                if (own is VinePower vines)
                {
                    _vines = vines;
                    vines.Move.cast = 26;
                    vines.Move.stun = 64;
                }
                if (own is TruckPower truck)
                {
                    _truck = truck;
                    truck.Move.fall = 34;
                    truck.Move.damage = 0.18f;
                }
                his.Add(own);
            }
            Fight.FoeUser.Init(Fight.FoeUser.Player, his, Fight.FoeUser.Skin, readsKeys: false);
        }

        /// <summary>How he plays in each phase: between the game's first and second opponent, and quicker every time.</summary>
        private void Play(int phase)
        {
            Phase = phase;
            BotLevel level = phase == 1 ? BotLevel.First : BotLevel.Second;
            if (phase == 1) level.blockChance = 0.35f;
            if (phase == 2)
            {
                level.attackEvery = new Vector2(0.22f, 0.42f);
                level.blockChance = 0.55f;
                level.guardAfterHit = 0.4f;
            }
            if (phase == 3)
            {
                level.attackEvery = new Vector2(0.16f, 0.34f);
                level.blockChance = 0.6f;
                level.guardAfterHit = 0.35f; // angry: he hits back more and guards less
            }
            level.Apply(Fight.Cpu, Fight.Abilities);
            _nextIn = UnityEngine.Random.Range(Between[phase - 1].x, Between[phase - 1].y);
        }

        public override void RoundStarted()
        {
            // One round decides. (A rematch gives both their two lives back.)
            GameplayManager.Instance.PlayerOne.Lives = GameplayManager.Instance.PlayerTwo.Lives = 1;
            _pending = 0;
            Announced = null;
            _warning = 0;
            Play(1);
            Ui.Say("HE HAS YOUR ATTACKS", 2.2f, ExampleUi.Red);
        }

        public override void BeforeFrame()
        {
            if (GameSimulation.Run) GameSimulation.Timer = GameSimulation._timerMax; // no time limit
        }

        public override void Adjust(ref Contact touch)
        {
            if (touch.on != Foe || touch.blocked || Foe.health <= 0) return;
            int back = Mathf.RoundToInt(touch.damage * (1f - 1f / Toughness));
            Foe.health = Mathf.Min(Foe.playerStats.maxHealth, Foe.health + back);
            Foe.healthRecoverable = Mathf.Clamp(Foe.healthRecoverable + back, Foe.health, Foe.playerStats.maxHealth);
            touch.damage -= back; // everyone else sees what it really took
        }

        public override void AfterFrame()
        {
            if (!GameSimulation.Run || Foe.health <= 0) return;
            float left = Foe.health / (float)Foe.playerStats.maxHealth;
            int phase = left > PhaseAt[0] ? 1 : left > PhaseAt[1] ? 2 : 3;
            if (phase > Phase) _pending = phase;
            if (_pending > Phase && ExampleFight.IsFree(Foe) && Foe.combo == 0 && GameSimulation.Hitstop <= 0) NextPhase();
        }

        /// <summary>He blows the player away from him (the burst; it can be blocked) and has one attack more.</summary>
        private void NextPhase()
        {
            Announced = null;
            _warning = 0;
            Play(_pending);
            ExternalHits.Discard(Foe);
            Foe.CurrentState.EnterState(Foe, PsychicBurstState.MoveName);
            _nextIn = 70;
            Ui.Say(Phase == 2 ? "PHASE 2:  VINES" : "PHASE 3:  THE TRUCK", 2.2f, Phase == 2 ? ExampleUi.Pink : ExampleUi.Red);
        }

        /// <summary>Asked in every fight frame before he does anything else. True = the frame is taken.</summary>
        private bool Think()
        {
            if (!GameSimulation.Run)
            {
                Announced = null;
                return _usual != null && _usual();
            }
            if (Announced != null)
            {
                if (!ExampleFight.IsFree(Foe))
                {
                    if (Foe.state is "Hurt" or "HurtAir" or "Airborne" or "Hooked" or "Rooted" or "Grabbed") Stopped++;
                    Announced = null; // hit out of it
                    _nextIn = Mathf.Max(_nextIn, 45);
                    return _usual != null && _usual();
                }
                NetworkInput.HoldDirection(false, Vector2Int.zero);
                if (--_warning <= 0) Use(Announced);
                return true;
            }
            if (_usual != null && _usual()) return true;
            if (_nextIn > 0) _nextIn--;
            HealthPower next = Follow() ?? (_nextIn <= 0 ? Choose() : null);
            if (next == null || !Fight.FoeUser.CanAct()) return false;
            Announce(next);
            return true;
        }

        /// <summary>In the last phase the vines are the way to the truck.</summary>
        private HealthPower Follow() =>
            Phase == 3 && Me.state == RootedState.Name && Me.animationFrames < 14 && Ready(_truck) ? _truck : null;

        private HealthPower Choose()
        {
            if (Me.health <= 0 || !HarpoonState.CanBeCaught(Me)) return null;
            float apart = Mathf.Abs((float)(Me.position.x - Foe.position.x));
            float pick = UnityEngine.Random.value;
            if (Phase == 3 && pick < 0.35f && Ready(_truck)) return _truck;
            if (Phase >= 2 && pick < 0.6f && Ready(_vines)) return _vines;
            return apart > 45f && Ready(_harpoon) ? _harpoon : Phase >= 2 && Ready(_vines) ? _vines : null;
        }

        private bool Ready(HealthPower power) =>
            power != null && Fight.FoeUser.CooldownLeft(power, Time.time) <= 0f && power.IsReady(Fight.FoeUser, AttackButton.Harpoon);

        private void Announce(HealthPower power)
        {
            Announced = power;
            _warning = WarningFrames[Phase - 1];
            Foe.sound = "ParryStart";
            if (Fight.FoeUser.Skin != null) Fight.FoeUser.Skin.ShowAction("!", _warning / 60f, ExampleUi.Red, 5f);
            ShockWave.Spawn(Fight.FoeUser, (float)Foe.position.x, 60f, 14f, _warning, ExampleUi.Red, -1);
            int which = power == _harpoon ? 0 : power == _vines ? 1 : 2;
            if (_hints[which]++ >= HintsEach) return;
            _hint.text = which == 0 ? "HARPOON!  <color=#FFDB40>JUMP</color>" : which == 1 ? "VINES!  <color=#FFDB40>BLOCK</color>" : "TRUCK!  <color=#FFDB40>DASH AWAY</color>";
            if (ExampleTouch.InUse) Ui.Say(_hint.text, (_warning + 40) / 60f);
            _hintBox.gameObject.SetActive(true);
            _hintUntil = Time.time + (_warning + 40) / 60f;
        }

        /// <summary>The direction and the button, the way the player's keys give them. It costs him nothing.</summary>
        private void Use(HealthPower power)
        {
            Announced = null;
            _nextIn = UnityEngine.Random.Range(Between[Phase - 1].x, Between[Phase - 1].y);
            int health = Foe.health, recoverable = Foe.healthRecoverable;
            Fight.FoeUser.Motion.Clear();
            Fight.FoeUser.Motion.Feed(MotionInputReader.HeldFor(power.Motion), Time.time);
            if (!Fight.FoeUser.HandleButton(AttackButton.Harpoon, Time.time)) return;
            Used++;
            Foe.health = health;
            Foe.healthRecoverable = recoverable;
        }

        /// <summary>Two marks in his bar where the phases change.</summary>
        private void DrawBar()
        {
            foreach (float at in PhaseAt)
            {
                Transform phone = BarStripe.PhoneBar(playerOne: false);
                if (phone == null) break;
                TouchShape mark = TouchShape.Create(phone, "Phase", TouchShape.Kind.Box, Color.black, Color.clear, 0f);
                mark.rectTransform.anchorMin = new Vector2(at, 0f);
                mark.rectTransform.anchorMax = new Vector2(at, 1f);
                mark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                mark.rectTransform.anchoredPosition = Vector2.zero;
                mark.rectTransform.sizeDelta = new Vector2(3f, 0f);
                _marks.Add(mark.gameObject);
            }
            Image bar = Fight.Loader.PlayerTwoHealthFill;
            foreach (float at in PhaseAt)
            {
                Image mark = Ui.Picture(bar.rectTransform, null, Vector2.zero, Vector2.zero, Vector2.zero);
                mark.color = Color.black;
                RectTransform rect = mark.rectTransform;
                // Player 2's bar empties towards the right edge: full health ends at its right side.
                float x = bar.fillOrigin == (int)Image.OriginHorizontal.Left ? at : 1f - at;
                rect.anchorMin = new Vector2(x, 0f);
                rect.anchorMax = new Vector2(x, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(bar.rectTransform.rect.width * 0.018f, 0f);
            }
        }

        /// <summary>A colour over the stage, behind the fighters.</summary>
        private void MakeLight()
        {
            var go = new GameObject("Boss light") { layer = 0 }; // the stage camera's layer
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * 1200f;
            _light = go.AddComponent<SpriteRenderer>();
            _light.sprite = EffectArt.Square();
            SortingLayer[] layers = SortingLayer.layers;
            _light.sortingLayerID = layers[layers.Length - 1].id;
            _light.sortingOrder = short.MaxValue - 1;
            _light.color = Color.clear;
        }

        private void Update()
        {
            if (Fight == null || _light == null) return;
            Color to = Light[Phase - 1];
            if (Phase == 3) to.a *= 0.85f + 0.15f * Mathf.Sin(Time.time * 5f);
            _light.color = Color.Lerp(_light.color, to, 1f - Mathf.Exp(-3f * Time.deltaTime));
            if (_hintBox.gameObject.activeSelf && Time.time >= _hintUntil) _hintBox.gameObject.SetActive(false);
        }
    }
}
