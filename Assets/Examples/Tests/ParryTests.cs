using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace CyberNetExamples.Tests
{
    public class ParryTests : ExampleTestBase
    {
        private static Parry Rule => Fight.Part<Parry>();
        private static ParryPractice Lesson => Fight.Part<ParryPractice>();
        private static readonly Vector2Int ToHim = new Vector2Int(1, 0);
        protected override bool Quick => true;

        public enum Move { Light, Medium, Low, GuardBreaker, Fireball, Throw, OutOfAJump }

        /// <summary>When things happened, counted in fight frames.</summary>
        private int _frame, _contact, _meFree, _foeFree, _tapAge, _parries;

        /// <summary>The attack it was: a bot may do another one than it was told to.</summary>
        private string _with = "";
        private static string NameOf(Move move) => move switch
        {
            Move.Light => "5L", Move.Medium => "5M", Move.Low => "2L", Move.GuardBreaker => "5H", Move.OutOfAJump => "JM", _ => null,
        };

        private void Watch()
        {
            _frame++;
            if (_contact < 0 && (Me.combo > 0 || Rule.Count > _parries || Me.state is "Block" or "BlockLow" or "Grabbed"))
            {
                _contact = _frame;
                _with = Foe.animation;
                _tapAge = Rule.TapAge;
            }
            if (_contact >= 0 && _meFree < 0 && Free(Me) && GameSimulation.Hitstop <= 0) _meFree = _frame;
            if (_contact >= 0 && _foeFree < 0 && Free(Foe) && GameSimulation.Hitstop <= 0) _foeFree = _frame;
        }

        /// <summary>The opponent does this; it takes a few fight frames until his button is down.</summary>
        private static bool Does(Move move, int since)
        {
            if (since == 0 && move == Move.Low) NetworkInput.HoldDirection(false, new Vector2Int(0, -1));
            if (since == 0 && move == Move.OutOfAJump) NetworkInput.HoldDirection(false, new Vector2Int(0, 1));
            if (since == 6) NetworkInput.HoldDirection(false, Vector2Int.zero);
            if (move == Move.OutOfAJump)
            {
                if (Foe.position.y > DemonicsPhysics.GROUND_POINT && (float)Foe.velocity.y < -0.5f && Foe.state != "Attack") FoePresses(NetworkInput.MEDIUM_BYTE);
                return false;
            }
            if (since != 3) return since > 6;
            if (move == Move.Fireball)
            {
                foreach (PowerItem item in Fight.FoeUser.Inventory.Items)
                {
                    if (item is FireballPower fireball) Assert.IsTrue(ParryPractice.Throw(Fight.FoeUser, fireball), "He throws a fireball");
                }
            }
            else FoePresses(move switch
            {
                Move.Light or Move.Low => NetworkInput.LIGHT_BYTE, Move.GuardBreaker => NetworkInput.HEAVY_BYTE, Move.Throw => NetworkInput.GRAB_BYTE, _ => NetworkInput.MEDIUM_BYTE,
            });
            return false;
        }

        private IEnumerator Attacked(Move move, Action<int> hands, string what)
        {
            yield return Place(move == Move.Fireball ? 110f : 22f);
            yield return Frames(move == Move.Fireball ? 150 : 5); // his fireball is ready again
            Me.health = Me.healthRecoverable = 6000;
            Me.arcanaGauge = 0;
            _frame = 0;
            _contact = _meFree = _foeFree = _tapAge = -1;
            _parries = Rule.Count;
            SharedGame.GameManager.AfterFrame += Watch;
            try
            {
                int since = 0;
                yield return EveryFightFrame(() =>
                {
                    Does(move, since++);
                    hands?.Invoke(_frame + 1);
                    return _contact >= 0;
                }, 240, what);
                NetworkInput.HoldDirection(true, Vector2Int.zero);
                yield return Until(() => _meFree >= 0 && _foeFree >= 0, "Both free again");
            }
            finally
            {
                SharedGame.GameManager.AfterFrame -= Watch;
            }
        }

        /// <summary>First without doing anything, to see when it arrives; then he taps this many fight frames before that.</summary>
        private IEnumerator TapBefore(Move move, int early, Func<bool> asItLands = null, string what = "")
        {
            yield return Attacked(move, null, "It hits him");
            Assert.AreEqual(0, Rule.Count, "He did nothing");
            if (NameOf(move) != null) Assert.AreEqual(NameOf(move), _with);
            bool right = true;
            int arrives = _contact;
            yield return Attacked(move, frame =>
            {
                int left = arrives - frame;
                if (left == 0 && asItLands != null) right = asItLands();
                if (left == early) NetworkInput.HoldDirection(true, ToHim);
                if (left == early - 3) NetworkInput.HoldDirection(true, Vector2Int.zero);
            }, "It comes again");
            Assert.IsTrue(right, what);
        }

        [UnityTest]
        public IEnumerator TappedAsItLands_ItTakesNothing_AndHeIsOpen(
            [Values(Move.Light, Move.Medium, Move.Low, Move.GuardBreaker)] Move move)
        {
            yield return Play(ExampleKind.Parry);
            yield return TapBefore(move, 4);
            Assert.AreEqual(1, Rule.Count, $"Parried (tapped {_tapAge} frames before)");
            Assert.AreEqual(6000, Me.health, "It took nothing");
            Assert.AreEqual(Parry.Meter, Me.arcanaGauge, "And it brings super meter");
            Assert.GreaterOrEqual(_foeFree - _meFree, 20, "He can act long before the attacker");
            Debug.Log($"[Examples] parry against {move}: he is free after {_meFree - _contact} frames, the attacker after {_foeFree - _contact}");
        }

        [UnityTest]
        public IEnumerator AFireball_IsGone()
        {
            yield return Play(ExampleKind.Parry);
            yield return TapBefore(Move.Fireball, 4);
            Assert.AreEqual(1, Rule.Count);
            Assert.AreEqual(6000, Me.health);
            Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<Fireball>());
        }

        [UnityTest]
        public IEnumerator TheWindow_IsAsLongAsItSays()
        {
            yield return Play(ExampleKind.Parry);
            yield return TapBefore(Move.Medium, Parry.Window - 1);
            Assert.AreEqual(Parry.Window - 1, _tapAge, "The earliest tap");
            Assert.AreEqual(1, Rule.Count, "still counts");
            yield return Frames(60);
            int arrives = _contact;
            yield return Attacked(Move.Medium, frame =>
            {
                if (arrives - frame == Parry.Window) NetworkInput.HoldDirection(true, ToHim);
                if (arrives - frame == Parry.Window - 3) NetworkInput.HoldDirection(true, Vector2Int.zero);
            }, "One frame earlier");
            Assert.AreEqual(Parry.Window, _tapAge);
            Assert.AreEqual(1, Rule.Count, "is too early");
            Assert.Less(Me.health, 6000, "and he takes all of it");
            yield return Attacked(Move.Medium, frame =>
            {
                if (frame == arrives) NetworkInput.HoldDirection(true, ToHim);
            }, "In the very frame it lands");
            Assert.AreEqual(2, Rule.Count, "is the last moment");
            yield return Attacked(Move.Medium, frame =>
            {
                if (frame == arrives + 1) NetworkInput.HoldDirection(true, ToHim);
            }, "One frame later");
            Assert.AreEqual(2, Rule.Count, "is too late");
        }

        [UnityTest]
        public IEnumerator Hammering_OrWalkingUpToHim_IsNoParry([Values(false, true)] bool walking)
        {
            yield return Play(ExampleKind.Parry);
            yield return Attacked(Move.GuardBreaker, frame =>
            {
                if (walking) { if (frame == 1) NetworkInput.HoldDirection(true, ToHim); }
                else NetworkInput.HoldDirection(true, frame / 3 % 2 == 0 ? ToHim : Vector2Int.zero);
            }, "It hits him");
            Assert.AreEqual(0, Rule.Count);
            Assert.Less(Me.health, 6000);
        }

        [UnityTest]
        public IEnumerator AThrow_IsStrongerThanAParry()
        {
            yield return Play(ExampleKind.Parry);
            yield return Attacked(Move.Throw, frame =>
            {
                if (Foe.state == "Grab" && Foe.animationFrames == 1) NetworkInput.HoldDirection(true, ToHim);
            }, "He is thrown");
            Assert.AreEqual(0, Rule.Count);
            Assert.Less(Me.health, 6000);
        }

        /// <summary>He parries the next attack that comes, whatever it is, by asking when it touches him.</summary>
        private IEnumerator ParryOne(Move move)
        {
            yield return TapBefore(move, 3);
            Assert.AreEqual(1, Rule.Count);
        }

        [UnityTest]
        public IEnumerator PressedInTheFreeze_HisOwnAttackHits_AndSoDoesTheHarpoon([Values(Key.K, Key.L, Key.M)] Key button)
        {
            yield return Play(ExampleKind.Parry);
            yield return Attacked(Move.Medium, null, "It hits him");
            int arrives = _contact;
            yield return Place(22f);
            int since = 0, frame = 0;
            yield return EveryFightFrame(() =>
            {
                Does(Move.Medium, since++);
                frame++;
                if (arrives - frame == 4) NetworkInput.HoldDirection(true, ToHim);
                if (arrives - frame == 1) NetworkInput.HoldDirection(true, Vector2Int.zero);
                return Rule.Count == 1;
            }, 120, "Parried");
            Shot($"parry_{button}");
            Assert.AreEqual(0, Foe.combo, "Thrown off balance is no hit yet");
            int health = Foe.health;
            Assert.AreEqual(Foe.playerStats.maxHealth, health, "and takes nothing from him");
            yield return Frames(5);
            if (button == Key.M) yield return Tap(Key.D, Key.M);
            else yield return Tap(button);
            yield return Until(() => Foe.combo == 1, "It hits him while he is open", 70);
            Assert.Less(Foe.health, health);
            if (button == Key.M) Assert.AreEqual(HookedState.Name, Foe.state);
            yield return Until(() => Free(Me) && Free(Foe), "And it goes on as always");
        }

        [UnityTest]
        public IEnumerator OutOfAJump_HeFalls_AndIsOpenOnTheFloor()
        {
            yield return Play(ExampleKind.Parry);
            yield return TapBefore(Move.OutOfAJump, 4, () => Foe.position.y > DemonicsPhysics.GROUND_POINT, "He was still in the air");
            Assert.AreEqual(1, Rule.Count, $"Parried (tapped {_tapAge} frames before)");
            Assert.AreEqual(6000, Me.health);
            Assert.GreaterOrEqual(_foeFree - _meFree, 20, "He can act long before the attacker");
            Assert.AreEqual(DemonicsPhysics.GROUND_POINT, Foe.position.y, "He came down");
        }

        [UnityTest]
        public IEnumerator SwitchedOff_OrGone_ItIsTheGameAsItIs()
        {
            yield return Play(ExampleKind.Parry);
            yield return Tap(Key.G);
            Assert.IsFalse(Rule.On);
            yield return TapBefore(Move.Medium, 4);
            Assert.AreEqual(0, Rule.Count);
            Assert.Less(Me.health, 6000);
            Assert.IsNotNull(GroundParentState.Parries);
            ExampleDirector.ToMenu();
            ExampleDirector.Leave();
            UnityEngine.Object.Destroy(Fight != null ? Fight.gameObject : GameObject.Find("Example fight"));
            yield return Frames(3);
            Assert.IsNull(GroundParentState.Parries, "Nothing of it stays in the game");
        }

        /// <summary>With the real key D, against what the practice opponent does by himself.</summary>
        [UnityTest]
        public IEnumerator Practice_EveryAttackCanBeParriedWithTheKey([Values(Practice.Heavy, Practice.Punch, Practice.Low, Practice.Fireball)] Practice what)
        {
            yield return Play(ExampleKind.Parry);
            Lesson.Set(what);
            int hits = 0, since = -1, lands = -1;
            string with = "";
            void After()
            {
                if (since >= 0) since++;
                bool starts = what == Practice.Fireball ? UnityEngine.Object.FindAnyObjectByType<Fireball>() != null : Foe.state == "Attack";
                if (since < 0 && starts) since = 0;
                if (since >= 0 && Me.combo > 0 && lands < 0) { lands = since; hits++; with = Foe.animation; }
                if (!starts && Free(Foe) && Free(Me)) since = -1;
            }
            SharedGame.GameManager.AfterFrame += After;
            try
            {
                yield return Until(() => hits == 1, "Without a tap it hits him", 900);
                if (what != Practice.Fireball) Assert.AreEqual(what switch { Practice.Heavy => "5H", Practice.Punch => "5M", _ => "2L" }, with, "He does what it says");
                Debug.Log($"[Examples] practice {what}: {with} lands {lands} frames after it starts");
                yield return Until(() => Lesson.LastWord.StartsWith("TAP"), "It says what to do", 120);
                yield return Until(() => since < 0, "Over");
                // Two times much too early, then right.
                yield return Until(() => since == 0 || since == 1, "The next one", 900);
                int early = Mathf.Max(0, lands - 18);
                yield return Until(() => since >= early, "Early", 200);
                yield return Tap(Key.D);
                yield return Until(() => Rule.Count == 1 || Lesson.LastWord != "TAP TOWARDS HIM AS IT LANDS", "It lands", 200);
                bool couldBeEarly = lands - early > Parry.Window + 2;
                if (couldBeEarly) Assert.AreEqual("TOO EARLY", Lesson.LastWord);
                int parries = Rule.Count;
                yield return Until(() => since < 0, "Over");
                yield return Until(() => since >= Mathf.Max(0, lands - 5), "The next one", 900);
                yield return Tap(Key.D);
                yield return Until(() => Rule.Count == parries + 1, "Parried", 30);
                yield return Frames(2);
                Shot($"parry_practice_{what}");
                Assert.AreEqual(what == Practice.Fireball ? "GOOD!" : "NOW HIT HIM!", Lesson.LastWord);
                yield return Until(() => since < 0 && Free(Foe), "Over");
                yield return Until(() => since > 0, "And he goes on", 900);
            }
            finally
            {
                SharedGame.GameManager.AfterFrame -= After;
            }
        }

        [UnityTest]
        public IEnumerator Practice_CGoesOn_AndInTheEndHeFights()
        {
            yield return Play(ExampleKind.Parry);
            Lesson.Set(Practice.Heavy);
            Assert.IsFalse(Fight.Cpu.enabled);
            for (int i = 0; i < 4; i++) yield return Tap(Key.C);
            Assert.AreEqual(Practice.Fights, Lesson.Doing);
            Assert.IsTrue(Fight.Cpu.enabled);
            yield return Tap(Key.C);
            Assert.AreEqual(Practice.Heavy, Lesson.Doing);
        }

        /// <summary>Against the boss with everything on, tapping and hitting at random: nothing may ever hang.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator ALongFightWithTaps_NeverStops()
        {
            yield return Play(ExampleKind.Everything, alone: false);
            var random = new System.Random(7);
            int same = 0, longest = 0, entered = 0, foeEntered = 0, frames = 0;
            string where = "";
            yield return EveryFightFrame(() =>
            {
                frames++;
                foreach (PlayerNetwork fighter in new[] { Me, Foe })
                    if (fighter.health < 4000) fighter.health = fighter.healthRecoverable = 6000;
                if (frames % 9 == 0) NetworkInput.HoldDirection(true, random.Next(3) == 0 ? new Vector2Int(Me.flip, 0) : random.Next(4) == 0 ? new Vector2Int(-Me.flip, 0) : Vector2Int.zero);
                if (frames % 31 == 0) NetworkInput.Press(true, random.Next(2) == 0 ? NetworkInput.LIGHT_BYTE : NetworkInput.MEDIUM_BYTE);
                bool still = Me.statesEntered == entered && Foe.statesEntered == foeEntered && !(Free(Me) || Free(Foe));
                same = still ? same + 1 : 0;
                (entered, foeEntered) = (Me.statesEntered, Foe.statesEntered);
                if (same > longest) (longest, where) = (same, $"{Me.state} / {Foe.state}");
                return frames >= 4500;
            }, 4600, "A long fight");
            NetworkInput.HoldDirection(true, Vector2Int.zero);
            Debug.Log($"[Examples] {frames} frames, {Rule.Count} parries, longest standstill {longest} ({where})");
            Assert.Less(longest, 200, where);
            Assert.Greater(Rule.Count, 0, "Some of the taps met something");
        }
    }
}
