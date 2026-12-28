using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace CyberNetExamples.Tests
{
    public class BossTests : ExampleTestBase
    {
        private static BossFight Boss => Fight.Part<BossFight>();

        /// <summary>He only stands there and uses his attacks on M: no normals, no powers, no walking.</summary>
        private static void OnlyHisMAttacks()
        {
            CpuController cpu = Fight.Cpu;
            var think = (System.Func<bool>)cpu.Abilities;
            BotAbilities abilities = Fight.Abilities;
            cpu.Abilities = () =>
            {
                abilities.UseChance = 0f; // every phase sets it anew: no fireballs
                if (!think()) NetworkInput.HoldDirection(false, Vector2Int.zero);
                return true;
            };
        }

        private static void ToPhase(int phase) =>
            Foe.health = Mathf.RoundToInt(Foe.playerStats.maxHealth * (phase == 1 ? 1f : BossFight.PhaseAt[phase - 2] - 0.02f));

        private IEnumerator UntilPhase(int phase)
        {
            ToPhase(phase);
            yield return Until(() => Boss.Phase == phase, $"Phase {phase}", 600);
            yield return Until(() => Free(Me) && Free(Foe), "Both free again", 600);
        }

        private IEnumerator Answer(HealthPower attack) => attack is HarpoonPower ? JumpInTime() : attack is VinePower ? BlockThem() : DashAway();

        /// <summary>
        /// Does what the hint says against every attack he announces, until this one has come often enough. (The others count too: in the
        /// last phase the truck comes right after vines that caught him, and then there is no way out.) Health is topped up in between.
        /// </summary>
        private IEnumerator Escape<T>(string what, int tries = 3) where T : HealthPower
        {
            int worked = 0, came = 0;
            string seen = "";
            float timeout = Time.realtimeSinceStartup + 90f;
            while (came < tries && Time.realtimeSinceStartup < timeout)
            {
                yield return Until(() => Free(Me), "Free");
                Me.health = Me.playerStats.maxHealth;
                HealthPower attack = Boss.Announced;
                if (attack == null)
                {
                    yield return null;
                    continue;
                }
                int health = Me.health;
                if (attack is T)
                {
                    yield return Frames(10); // the ring has turned red
                    Shot($"boss_{what}_{came}");
                }
                float x = (float)Me.position.x, his = (float)Foe.position.x;
                var states = new List<string>();
                void Watch()
                {
                    if (Me == null || Foe == null) return;
                    string now = Me.state + (Foe.truck != null && attack is TruckPower ? $"@{(float)Me.position.x - (float)Foe.truck.x:0}/{(float)Foe.truck.height:0}" : "");
                    if (states.Count == 0 || states[states.Count - 1].Split('@')[0] != Me.state) states.Add(now);
                }
                SharedGame.GameManager.AfterFrame += Watch;
                yield return Answer(attack);
                // Until it is over: he can act again, and no truck is on its way.
                yield return Until(() => Free(Foe) && Free(Me) && (Foe.truck == null || Foe.truck.phase is TruckPhase.Landed or TruckPhase.Leaving or TruckPhase.Gone), "Over", 400);
                SharedGame.GameManager.AfterFrame -= Watch;
                if (attack is not T) continue;
                came++;
                bool escaped = Me.health >= health && Me.state != RootedState.Name;
                if (escaped) worked++;
                seen += $"[{(escaped ? "out" : $"-{health - Me.health}")}: me {x:0} > {(float)Me.position.x:0}, him {his:0}, {string.Join(" ", states)}] ";
            }
            Assert.AreEqual(tries, came, $"{what}: he never used it often enough");
            Assert.AreEqual(tries, worked, $"{what}: what the hint says has to work every time. {seen}");
            Debug.Log($"[Examples] escaped the {what}: {seen}");
        }

        [UnityTest]
        public IEnumerator TheHarpoon_CanBeJumped()
        {
            yield return Play(ExampleKind.Boss, alone: false);
            OnlyHisMAttacks();
            yield return Place(110f);
            yield return Escape<HarpoonPower>("harpoon");
        }

        private IEnumerator JumpInTime()
        {
            // As soon as he winds up (he has shown the "!" before that).
            yield return Until(() => Foe.state == HarpoonState.Name, "He throws", 90);
            yield return Frames(8);
            yield return Tap(Key.W);
        }

        [UnityTest]
        public IEnumerator TheVines_CanBeBlocked()
        {
            yield return Play(ExampleKind.Boss, alone: false);
            OnlyHisMAttacks();
            yield return UntilPhase(2);
            yield return Escape<VinePower>("vines");
        }

        private IEnumerator BlockThem()
        {
            Hold(Me.flip > 0 ? Key.A : Key.D);
            yield return Until(() => Foe.state == VinesState.Name && Foe.cast.released, "They come", 120);
            yield return Frames(4);
            Hold();
        }

        [UnityTest]
        public IEnumerator TheTruck_CanBeDashedAwayFrom()
        {
            yield return Play(ExampleKind.Boss, alone: false);
            OnlyHisMAttacks();
            yield return UntilPhase(3);
            yield return Escape<TruckPower>("truck");
        }

        private IEnumerator DashAway()
        {
            yield return Until(() => Foe.truck != null && Foe.truck.phase == TruckPhase.Falling, "It falls", 120);
            // To the side with more room.
            Key way = (float)Me.position.x > 0f ? Key.A : Key.D;
            yield return Tap(way);
            yield return Tap(way);
        }

        [UnityTest]
        public IEnumerator EveryPhase_BringsOneAttackMore_AndItCostsHimNothing()
        {
            yield return Play(ExampleKind.Boss, alone: false);
            OnlyHisMAttacks();
            var expected = new[] { new[] { "Harpoon" }, new[] { "Harpoon", "Vines" }, new[] { "Harpoon", "Vines", "Truck" } };
            for (int phase = 1; phase <= 3; phase++)
            {
                if (phase > 1) yield return UntilPhase(phase);
                var seen = new HashSet<string>();
                int used = Boss.Used, health = Foe.health, warned = -1;
                float timeout = Time.realtimeSinceStartup + 45f;
                while (Time.realtimeSinceStartup < timeout && seen.Count < phase)
                {
                    Me.health = Me.playerStats.maxHealth;
                    if (Boss.Announced != null && warned < 0) warned = Fight.Now;
                    if (CastState.IsMAttack(Foe.state))
                    {
                        if (seen.Add(Foe.state) && warned >= 0)
                            Assert.GreaterOrEqual(Fight.Now - warned, BossFight.WarningFrames[phase - 1] - 4, $"{Foe.state} came without a warning");
                        warned = -1;
                    }
                    if (Boss.Announced == null && !CastState.IsMAttack(Foe.state)) warned = -1;
                    Assert.GreaterOrEqual(Foe.health, health, "It costs him nothing");
                    yield return null;
                }
                CollectionAssert.AreEquivalent(expected[phase - 1], seen, $"Phase {phase}");
                Assert.Greater(Boss.Used, used);
                Shot($"boss_phase{phase}");
            }
        }

        [UnityTest]
        public IEnumerator AHitIntoTheWarning_StopsHim()
        {
            yield return Play(ExampleKind.Boss, alone: false);
            OnlyHisMAttacks();
            yield return UntilPhase(2);
            float timeout = Time.realtimeSinceStartup + 60f;
            while (Boss.Stopped == 0 && Time.realtimeSinceStartup < timeout)
            {
                Me.health = Me.playerStats.maxHealth;
                if (Free(Me) && Mathf.Abs((float)(Me.position.x - Foe.position.x)) > 26f && Free(Foe))
                {
                    Hold();
                    yield return Until(() => Free(Me), "Free");
                    Me.position = new DemonVector2(Foe.position.x - 24 * Me.flip, DemonicsPhysics.GROUND_POINT);
                }
                if (Boss.Announced != null && Free(Me)) yield return Tap(Key.J);
                yield return null;
            }
            Assert.Greater(Boss.Stopped, 0);
        }

        [UnityTest]
        public IEnumerator OneRoundDecides_AndThePlayersOwnAttacksAreAsBefore()
        {
            yield return Play(ExampleKind.Boss);
            foreach (PowerItem item in Fight.User.Inventory.Items)
            {
                if (item is VinePower vines) Assert.AreEqual(90, vines.Move.stun);
                if (item is TruckPower truck) Assert.AreEqual(0.3f, truck.Move.damage, 0.001f);
                if (item is HarpoonPower harpoon) Assert.AreEqual(20, harpoon.Move.windUp);
            }
            bool over = false, won = false;
            GameplayManager.MatchOverOverride = playerOneWon =>
            {
                over = true;
                won = playerOneWon;
                return true;
            };
            yield return UntilPhase(3); // or his next phase would begin instead of the end
            yield return Place(22f);
            Foe.health = 50;
            yield return Tap(Key.L);
            yield return Until(() => over, "The match is over after one round", 1500);
            Assert.IsTrue(won);
        }

        /// <summary>A whole minute of the real thing against someone who only hammers on his buttons: it never stops.</summary>
        [UnityTest]
        public IEnumerator AMinuteOfTheRealFight_NobodyGetsStuck([Values(ExampleKind.Boss, ExampleKind.Everything)] ExampleKind kind)
        {
            yield return Play(kind, alone: false);
            GameplayManager.MatchOverOverride = _ => true;
            var random = new System.Random(5);
            Key[] buttons = { Key.J, Key.K, Key.L, Key.I, Key.M, Key.A, Key.D, Key.S, Key.W };
            int still = 0, entered = 0, longest = 0;
            float end = Time.time + 60f;
            int shots = 0;
            while (Time.time < end && GameSimulation.Run)
            {
                if (Me.health < 3000) Me.health = 8000;
                Hold(buttons[random.Next(buttons.Length)], buttons[random.Next(buttons.Length)]);
                yield return Frames(3);
                int now = Me.statesEntered + Foe.statesEntered;
                still = now == entered ? still + 3 : 0;
                longest = Mathf.Max(longest, still);
                entered = now;
                Assert.Less(still, 420, $"Nothing happens any more ({Me.state}, {Foe.state})");
                if (shots < 8 && Foe.combo + Me.combo > 1) Shot($"{kind}_{shots++}");
            }
            Hold();
            Debug.Log($"[Examples] {kind}: a minute, he used {Boss.Used} attacks on M, {Boss.Stopped} stopped, phase {Boss.Phase}, longest without anything new {longest} frames");
            Assert.Greater(Boss.Used + Boss.Stopped, 3, "He hardly ever used them");
        }
    }
}
