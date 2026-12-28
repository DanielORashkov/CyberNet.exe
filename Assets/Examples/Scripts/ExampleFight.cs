using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CyberNetExamples
{
    /// <summary>One part of an example. The fight calls it before and after every fight frame, once the fighters are there.</summary>
    public abstract class ExampleFeature : MonoBehaviour
    {
        protected ExampleFight Fight { get; private set; }
        protected PlayerNetwork Me => Fight.Me;
        protected PlayerNetwork Foe => Fight.Foe;
        protected ExampleUi Ui => Fight.Ui;
        /// <summary>Switched off with G, to feel the difference.</summary>
        public bool On { get; private set; } = true;

        public void Init(ExampleFight fight)
        {
            Fight = fight;
            Begin();
        }

        /// <summary>The fighters are there, the fight hasn't started yet.</summary>
        protected virtual void Begin() { }
        public virtual void BeforeFrame() { }
        public virtual void AfterFrame() { }
        /// <summary>Before anyone hears of a hit: the place to change what it took.</summary>
        public virtual void Adjust(ref Contact touch) { }
        /// <summary>A hit or a block, right after the fight frame it happened in.</summary>
        public virtual void Touched(Contact touch) { }
        /// <summary>Someone got out of a combo.</summary>
        public virtual void ComboOver(PlayerNetwork victim, int hits, int damage) { }
        /// <summary>A new round (or a rematch) can be fought.</summary>
        public virtual void RoundStarted() { }
        protected virtual void Switched() { }

        public void Switch(bool on)
        {
            On = on;
            Switched();
        }
    }

    /// <summary>One fighter touched the other one.</summary>
    public struct Contact
    {
        public PlayerNetwork by, on;
        public bool blocked;
        /// <summary>What it took from him, and which hit of the combo it was.</summary>
        public int damage, hits;
        /// <summary>The attack: "5L", "Harpoon", "Truck"...</summary>
        public string name;
        /// <summary>What he was doing when it hit him.</summary>
        public string wasState, wasAnimation;
        public int wasFrame;
    }

    /// <summary>
    /// One fight with an example on it: finds the fighters, skips the dialogue, watches every fight frame and tells the parts of
    /// the example what happened.
    /// </summary>
    public class ExampleFight : MonoBehaviour
    {
        /// <summary>What a fighter was like after the last fight frame.</summary>
        private class Before
        {
            public int health, combo, entered, frame, damage;
            public string state = "", animation = "";
        }

        public ExampleKind Kind { get; private set; }
        public Material Flash { get; private set; }
        public PlayerNetwork Me => Fighter(0);
        public PlayerNetwork Foe => Fighter(1);
        /// <summary>The powers of the player and of the opponent.</summary>
        public PowerUser User { get; private set; }
        public PowerUser FoeUser { get; private set; }
        public CpuController Cpu { get; private set; }
        public BotAbilities Abilities { get; private set; }
        public CyberNetBattleLoader Loader { get; private set; }
        public ExampleUi Ui { get; private set; }
        /// <summary>The first round can be fought.</summary>
        public bool Ready { get; private set; }
        /// <summary>Fight frames since the fighters are there.</summary>
        public int Now { get; private set; }

        private readonly List<ExampleFeature> _features = new List<ExampleFeature>();
        private readonly Before[] _before = { new Before(), new Before() };
        private bool _ran;

        private static PlayerNetwork Fighter(int index)
        {
            PlayerNetwork[] fighters = GameSimulation._players;
            return fighters != null && index < fighters.Length ? fighters[index] : null;
        }

        public T Part<T>() where T : ExampleFeature
        {
            foreach (ExampleFeature feature in _features)
                if (feature is T part) return part;
            return null;
        }

        public void Init(ExampleKind kind, Material flash)
        {
            Kind = kind;
            Flash = flash;
            Ui = new ExampleUi(transform);
            Ui.Cover(TitleOf(kind));
            StartCoroutine(Begin());
        }

        public static string TitleOf(ExampleKind kind) => kind switch
        {
            ExampleKind.Training => "TRAINING ROOM",
            ExampleKind.Parry => "PARRY",
            ExampleKind.Boss => "BOSS IN THREE PHASES",
            ExampleKind.Show => "MORE IMPACT",
            _ => "ALL TOGETHER",
        };

        private IEnumerator Begin()
        {
            while (Loader == null || !Loader.Ready || Me == null || Foe == null || Me.player == null || Foe.player == null)
            {
                if (Loader == null) Loader = FindAnyObjectByType<CyberNetBattleLoader>();
                yield return null;
            }
            User = PowerUser.Of(playerOne: true);
            FoeUser = PowerUser.Of(playerOne: false);
            Cpu = GameplayManager.Instance.PlayerTwo.GetComponent<CpuController>();
            Abilities = Cpu.GetComponent<BotAbilities>();

            switch (Kind)
            {
                case ExampleKind.Training:
                    BotLevel.First.Apply(Cpu, Abilities);
                    Add<TrainingRoom>();
                    Add<FrameMeter>();
                    Add<MoveList>();
                    Add<Trials>();
                    break;
                case ExampleKind.Parry:
                    BotLevel.First.Apply(Cpu, Abilities);
                    Add<Parry>();
                    Add<RiskAndReward>();
                    Add<ParryPractice>();
                    break;
                case ExampleKind.Boss:
                    Add<BossFight>();
                    break;
                case ExampleKind.Show:
                    BotLevel.First.Apply(Cpu, Abilities);
                    Add<FightShow>();
                    break;
                case ExampleKind.Everything:
                    Add<BossFight>();
                    Add<Parry>();
                    Add<RiskAndReward>();
                    Add<FightShow>();
                    break;
            }
            if (Kind is not (ExampleKind.Training or ExampleKind.Boss)) Ui.Touch.Add(Key.G, "ON / OFF");
            Ui.Touch.Add(Key.Backspace, "MENU");
            Remember();
            SharedGame.GameManager.BeforeFrame += BeforeFrame;
            SharedGame.GameManager.AfterFrame += AfterFrame;

            // The dialogue is about the story: not here. (The simulation counts the intro in frames, 880 of them.)
            while (!User.CanAct() || !GameSimulation.Run)
            {
                GameplayManager gm = GameplayManager.Instance;
                if (gm == null) yield break;
                if (gm.IsDialogueRunning)
                {
                    gm.SkipIntro();
                    Ui.Uncover();
                }
                if (gm.HasGameStarted && !GameSimulation._introPlayed && GameSimulation.IntroFrame > 1) GameSimulation.IntroFrame = 1;
                yield return null;
            }
            Ui.Uncover();
            Ready = true;
        }

        private void Add<T>() where T : ExampleFeature
        {
            T feature = gameObject.AddComponent<T>();
            _features.Add(feature);
            feature.Init(this);
        }

        private void OnDestroy()
        {
            SharedGame.GameManager.BeforeFrame -= BeforeFrame;
            SharedGame.GameManager.AfterFrame -= AfterFrame;
        }

        private void Update()
        {
            if (!Ready || Kind is ExampleKind.Training or ExampleKind.Boss || !Keys.Pressed(Key.G)) return;
            bool on = false;
            foreach (ExampleFeature feature in _features)
                if (feature is not BossFight) feature.Switch(on = !feature.On);
            Ui.Say(on ? "ON" : "OFF: AS IN THE GAME NOW", 1.2f);
        }

        private void BeforeFrame()
        {
            if (Me == null || Foe == null) return;
            foreach (ExampleFeature feature in _features) feature.BeforeFrame();
            Remember(); // after them: what they give back is no damage
        }

        private void Remember()
        {
            for (int i = 0; i < 2; i++)
            {
                PlayerNetwork fighter = Fighter(i);
                Before before = _before[i];
                before.health = fighter.health;
                before.combo = fighter.combo;
                before.entered = fighter.statesEntered;
                before.state = fighter.state ?? "";
                before.animation = fighter.animation ?? "";
                before.frame = fighter.animationFrames;
            }
        }

        private void AfterFrame()
        {
            if (Me == null || Foe == null) return;
            Now++;
            if (GameSimulation.Run && !_ran && GameplayManager.Instance.HasGameStarted)
            {
                _ran = true;
                _before[0].damage = _before[1].damage = 0;
                foreach (ExampleFeature feature in _features) feature.RoundStarted();
            }
            if (!GameSimulation.Run) _ran = false;
            for (int i = 0; i < 2; i++) Watch(Fighter(i), _before[i]);
            foreach (ExampleFeature feature in _features) feature.AfterFrame();
        }

        private void Watch(PlayerNetwork fighter, Before before)
        {
            bool hit = fighter.combo > before.combo || fighter.combo == 1 && before.combo > 1;
            bool blocked = !hit && fighter.statesEntered != before.entered && fighter.state is ("Block" or "BlockLow" or "BlockAir");
            if (before.combo > 0 && (fighter.combo == 0 || fighter.combo < before.combo))
            {
                foreach (ExampleFeature feature in _features) feature.ComboOver(fighter, before.combo, before.damage);
                before.damage = 0;
            }
            if (!hit && !blocked) return;
            var touch = new Contact
            {
                by = fighter.otherPlayer, on = fighter, blocked = blocked, damage = Mathf.Max(0, before.health - fighter.health), hits = fighter.combo,
                name = fighter.attackHurtNetwork.name ?? "", wasState = before.state, wasAnimation = before.animation, wasFrame = before.frame,
            };
            foreach (ExampleFeature feature in _features) feature.Adjust(ref touch);
            before.damage += touch.damage;
            foreach (ExampleFeature feature in _features) feature.Touched(touch);
        }

        /// <summary>He could do something now.</summary>
        public static bool IsFree(PlayerNetwork fighter) => fighter.state is "Idle" or "Walk" or "Crouch" or "Run";
    }
}
