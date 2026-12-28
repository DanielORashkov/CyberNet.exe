using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace CyberNetExamples.Tests
{
    public class TrainingTests : ExampleTestBase
    {
        private static Trials Lessons => Fight.Part<Trials>();
        private static TrainingRoom Room => Fight.Part<TrainingRoom>();
        private static FrameMeter Meter => Fight.Part<FrameMeter>();

        /// <summary>The next button as soon as the last one has touched him.</summary>
        private IEnumerator Chain(params Key[] buttons)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                yield return Tap(buttons[i]);
                if (i < buttons.Length - 1) yield return Until(() => Me.canChainAttack || Me.state != "Attack", "Chain", 60);
            }
        }

        private static bool InTheAir(PlayerNetwork p) => p.position.y > DemonicsPhysics.GROUND_POINT;

        private static bool NothingCoolsDown()
        {
            foreach (PowerItem item in Fight.User.Inventory.Items)
                if (Fight.User.CooldownLeft(item, Time.time) > 0f) return false;
            return true;
        }

        private IEnumerator Do(int lesson)
        {
            switch (lesson)
            {
                case 0: yield return Chain(Key.J, Key.K); break;
                case 1: yield return Tap(Key.D, Key.K); break;
                case 2: yield return Tap(Key.I); break;
                case 3: yield return Motion(Key.S, Key.A, Key.L); break;
                case 4:
                    yield return Until(() => InTheAir(Foe) && (float)Foe.velocity.y < 0f && (float)(Foe.position.y - DemonicsPhysics.GROUND_POINT) < 34f, "He jumps");
                    yield return Motion(Key.S, Key.D, Key.L);
                    break;
                case 5:
                    yield return Tap(Key.D, Key.M);
                    yield return Until(() => Foe.state == HookedState.Name && Free(Me), "Hooked");
                    yield return Chain(Key.J, Key.K);
                    break;
                case 6:
                    yield return Tap(Key.M);
                    yield return Until(() => Foe.state == RootedState.Name && Free(Me), "Held");
                    yield return Tap(Key.A, Key.M);
                    break;
                case 7:
                    yield return Tap(Key.D, Key.M);
                    yield return Until(() => Foe.state == HookedState.Name, "Hooked");
                    yield return Tap(Key.M);
                    yield return Until(() => Foe.state == RootedState.Name && Free(Me), "Held");
                    yield return Tap(Key.A, Key.M);
                    break;
            }
        }

        [UnityTest]
        public IEnumerator EveryLesson_CanBeDone_WithTheKeysItSays([NUnit.Framework.Range(0, 7)] int lesson)
        {
            yield return Play(ExampleKind.Training, alone: false);
            Lessons.Go(lesson);
            yield return Frames(10);
            int finished = Lessons.Finished;
            string seen = "";
            for (int attempt = 0; attempt < 4 && Lessons.Finished == finished; attempt++)
            {
                yield return Until(() => Free(Me) && (Free(Foe) || lesson == 4) && NothingCoolsDown(), "Both free", 900);
                yield return Do(lesson);
                for (int i = 0; i < 90 && Lessons.Finished == finished; i++) yield return null;
                seen += $"[{Lessons.Landed} of {Trials.All[lesson].steps.Length} landed, last hit {Foe.attackHurtNetwork.name}, he: {Foe.state}] ";
            }
            Shot($"training_{lesson + 1}");
            Assert.AreEqual(finished + 1, Lessons.Finished, $"{Trials.All[lesson].title}: {seen}");
            yield return Until(() => Lessons.Index != lesson, "On to the next lesson");
        }

        [UnityTest]
        public IEnumerator NobodyRunsOutOfAnything()
        {
            yield return Play(ExampleKind.Training);
            for (int i = 0; i < 6; i++)
            {
                Foe.health = 1;
                Me.health = 1;
                yield return Tap(Key.J);
                yield return Frames(20);
                Assert.Greater(Foe.health, 0);
                Assert.IsTrue(GameSimulation.Run, "The round goes on");
            }
            yield return Until(() => Me.health == Me.playerStats.maxHealth && Foe.health == Foe.playerStats.maxHealth, "Healthy again");
            Assert.AreEqual(Me.playerStats.Arcana, Me.arcanaGauge, "A full super meter");
            Assert.AreEqual(GameSimulation._timerMax, GameSimulation.Timer, "No time limit");
        }

        [UnityTest]
        public IEnumerator TheOpponent_DoesWhatHeIsTold()
        {
            yield return Play(ExampleKind.Training, alone: false);
            Room.Set(Dummy.Stands);
            Room.Reset(26f);
            yield return Frames(30);
            Assert.AreEqual("Idle", Foe.state);

            Room.Set(Dummy.Crouches);
            yield return Until(() => Foe.state == "Crouch", "Crouches", 60);

            Room.Set(Dummy.Jumps);
            yield return Until(() => InTheAir(Foe), "Jumps", 120);

            Room.Set(Dummy.GuardsLow);
            yield return Until(() => Free(Foe), "Down again");
            Room.Reset(26f);
            yield return Frames(20);
            float x = (float)Foe.position.x;
            yield return Frames(60);
            Assert.AreEqual(x, (float)Foe.position.x, 1f, "He guards where he stands");
            yield return Tap(Key.S, Key.K);
            yield return Until(() => Foe.state == "BlockLow", "Blocks the low kick", 60);

            Room.Set(Dummy.GuardsAll);
            Room.Reset(26f);
            yield return Frames(20);
            yield return Tap(Key.D, Key.K); // from above
            yield return Until(() => Foe.state == "Block", "Blocks the overhead", 90);
            Assert.AreEqual(0, Foe.combo);

            Room.Set(Dummy.GuardsAfterTheFirstHit);
            Room.Reset(22f);
            yield return Frames(20);
            yield return Tap(Key.J);
            yield return Until(() => Foe.combo == 1, "The first one hits", 60);
            yield return Until(() => Free(Foe) || Foe.state == "BlockLow", "And over");
            yield return Tap(Key.K); // the first one has pushed him out of reach of another J
            bool blocked = false;
            for (int i = 0; i < 40; i++)
            {
                blocked |= Foe.state is "Block" or "BlockLow";
                yield return null;
            }
            Assert.IsTrue(blocked, "The next one he blocks");

            Room.Set(Dummy.FirstOpponent);
            int entered = Foe.statesEntered;
            yield return Until(() => Foe.statesEntered > entered + 6, "He fights", 900);
        }

        [UnityTest]
        public IEnumerator TheMeter_TellsTheTruth([Values(Key.J, Key.K, Key.L)] Key button)
        {
            yield return Play(ExampleKind.Training);
            yield return Place(22f);
            int pressedIn = -1, touched = -1, meFree = -1, foeFree = -1, frame = 0;
            bool down = false;
            void After()
            {
                frame++;
                if (pressedIn < 0 && Me.state == "Attack") pressedIn = frame;
                if (touched < 0 && Foe.combo > 0) touched = frame;
                if (touched >= 0 && meFree < 0 && Free(Me)) meFree = frame;
                if (touched >= 0 && foeFree < 0 && Free(Foe)) foeFree = frame;
                down |= Foe.state is "HardKnockdown" or "SoftKnockdown";
            }
            SharedGame.GameManager.AfterFrame += After;
            yield return Tap(button);
            yield return Until(() => meFree >= 0 && foeFree >= 0, "Over");
            yield return Frames(5);
            SharedGame.GameManager.AfterFrame -= After;
            Assert.IsTrue(UppercutPower.Timing.TryRead(Me.playerStats._animation, Me.attackNetwork.name, out UppercutPower.Timing timing));
            Assert.AreEqual(foeFree - meFree, Meter.Advantage, "Who is free first, and by how much");
            Assert.AreEqual(timing.startup + 1, Meter.LastStartup, 1, "The first frame that can hit");
            Debug.Log($"[Examples] {Me.attackNetwork.name}: first hits in {Meter.LastStartup} (its animation: {timing.startup}+{timing.active}+{timing.recovery}), advantage {Meter.Advantage}, down {down}");
            Shot($"meter_{button}");
        }

        [UnityTest]
        public IEnumerator TheCombo_IsAddedUpRight()
        {
            yield return Play(ExampleKind.Training);
            yield return Place(22f);
            int before = Foe.health;
            yield return Chain(Key.J, Key.K);
            yield return Until(() => Foe.combo >= 2, "Two hits", 60);
            yield return Frames(3);
            Assert.AreEqual(2, Room.Hits);
            Assert.AreEqual(before - Foe.health, Room.Damage);
        }
    }
}
