using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CyberNetExamples.Tests
{
    public class ShowTests : ExampleTestBase
    {
        private static FightShow Look => Fight.Part<FightShow>();

        private IEnumerator Combo()
        {
            yield return Tap(Key.J);
            yield return Until(() => Me.canChainAttack || Me.state != "Attack", "Chain", 60);
            yield return Tap(Key.K);
        }

        [UnityTest]
        public IEnumerator TheNumbersAreRight_AndTheStripeRunsOut()
        {
            yield return Play(ExampleKind.Show);
            yield return Place(22f);
            int before = Foe.health;
            yield return Combo();
            yield return Until(() => Foe.combo >= 2, "Two hits", 60);
            yield return Frames(2);
            Assert.AreEqual(2, Look.ShownHits(playerOne: true));
            Assert.AreEqual(before - Foe.health, Look.ShownDamage(playerOne: true));
            TextMeshProUGUI damage = Look.ShownLine(playerOne: true);
            Assert.IsTrue(damage != null, "The game's own hit counter has it");
            Assert.IsTrue(damage.isActiveAndEnabled, "Shown together with the counter");
            Assert.IsTrue(Look.ShownLine(playerOne: false) != null && Look.ShownLine(playerOne: false) != damage, "The opponent has his own");
            StringAssert.Contains((before - Foe.health).ToString(), damage.text);
            Shot("show_combo");
            UnityEngine.UI.Image bar = Fight.Loader.PlayerTwoHealthFill;
            var stripe = bar.transform.parent.Find("What the hit took").GetComponent<UnityEngine.UI.Image>();
            Assert.Greater(stripe.fillAmount, bar.fillAmount + 0.05f, "What the hit took is still there");
            Assert.Less(stripe.transform.GetSiblingIndex(), bar.transform.GetSiblingIndex(), "Behind the bar");
            yield return Until(() => stripe.fillAmount <= bar.fillAmount + 0.001f, "And runs out", 600);
        }

        [UnityTest]
        public IEnumerator CounterAndPunish()
        {
            yield return Play(ExampleKind.Show);
            // Into the start of his medium one. (His heavy one has armor: a jab doesn't stop it.)
            yield return Place(20f);
            FoePresses(NetworkInput.MEDIUM_BYTE);
            yield return Until(() => Foe.state == "Attack", "He starts", 30);
            yield return Tap(Key.J);
            yield return Until(() => Foe.combo > 0 || Me.combo > 0, "A hit", 60);
            Assert.Greater(Foe.combo, 0, "The light one is quicker");
            yield return null;
            StringAssert.Contains("COUNTER", Look.LastWord);
            Shot("show_counter");
            // After it has missed.
            yield return Place(70f);
            FoePresses(NetworkInput.HEAVY_BYTE);
            yield return Until(() => Foe.state == "Attack", "He starts", 30);
            UppercutPower.Timing.TryRead(Foe.playerStats._animation, Foe.animation, out UppercutPower.Timing timing);
            yield return Until(() => Foe.animationFrames >= timing.startup + timing.active + 1 || Foe.state != "Attack", "He has missed", 90);
            Me.position = new DemonVector2(Foe.position.x - 20, DemonicsPhysics.GROUND_POINT);
            yield return Tap(Key.J);
            yield return Until(() => Foe.combo > 0, "A hit", 60);
            yield return null;
            StringAssert.Contains("PUNISH", Look.LastWord);
        }

        [UnityTest]
        public IEnumerator TheKnockout_IsSlow_ThenEverythingRunsAsBefore()
        {
            yield return Play(ExampleKind.Show);
            yield return Place(22f);
            float speed = Time.timeScale;
            Foe.health = 50;
            yield return Tap(Key.L);
            yield return Until(() => Look.InSlowMotion, "Slow motion", 120);
            Assert.Less(Time.timeScale, 0.5f);
            Shot("show_ko");
            float started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup < started + 0.5f) yield return null;
            Shot("show_ko_later");
            while (Look.InSlowMotion && Time.realtimeSinceStartup < started + 5f) yield return null;
            Assert.IsFalse(Look.InSlowMotion);
            Assert.AreEqual(speed, Time.timeScale, 0.001f);
            // The next round comes, and the knockout after it is slow again.
            yield return Until(() => GameSimulation.Run && Fight.User.CanAct(), "The next round", 3000);
            Assert.AreEqual(speed, Time.timeScale, 0.001f);
        }

        [UnityTest]
        public IEnumerator TheStateNamesAreGone_WhatTheyShoutStays()
        {
            yield return Play(ExampleKind.Show);
            yield return Frames(5);
            var label = Fight.User.Skin.GetComponentInChildren<TextMeshPro>(true);
            Assert.IsFalse(label.enabled, $"'{label.text}' is only for the one who builds the game");
            yield return Tap(Key.D, Key.M);
            yield return Until(() => Me.state == HarpoonState.Name, "Harpoon", 30);
            yield return null;
            Assert.IsTrue(label.enabled && label.text.Contains("Harpoon"), label.text);
            yield return Until(() => Free(Me) && Free(Foe), "Over");
            yield return Tap(Key.G);
            yield return Frames(3);
            Assert.IsTrue(label.enabled, "Switched off, it looks as it does in the game");
        }

        /// <summary>The same keys and the same dice, with the effects and without them: the same fight to the last point.</summary>
        [UnityTest]
        public IEnumerator TheEffects_NeverChangeTheFight()
        {
            var traces = new List<string>[2];
            for (int run = 0; run < 2; run++)
            {
                yield return Play(ExampleKind.Show);
                if (run == 1) Fight.Part<FightShow>().Switch(false);
                yield return Place(40f);
                var trace = traces[run] = new List<string>();
                int frame = 0;
                var script = new Dictionary<int, int>
                {
                    { 5, NetworkInput.MEDIUM_BYTE }, { 40, NetworkInput.HEAVY_BYTE }, { 80, NetworkInput.LIGHT_BYTE }, { 95, NetworkInput.MEDIUM_BYTE },
                    { 110, NetworkInput.HEAVY_BYTE }, { 190, NetworkInput.LIGHT_BYTE }, { 260, NetworkInput.HEAVY_BYTE },
                };
                yield return EveryFightFrame(() =>
                {
                    if (frame == 0) foreach (PlayerNetwork p in new[] { Me, Foe }) p.arcanaGauge = 0;
                    if (script.TryGetValue(frame, out int bits))
                    {
                        NetworkInput.Press(true, bits);
                        if (frame % 20 == 0) NetworkInput.Press(false, NetworkInput.LIGHT_BYTE);
                    }
                    if (frame % 90 == 60) Me.position = new DemonVector2(Foe.position.x - 24, Me.position.y);
                    trace.Add($"{Me.health} {Foe.health} {Me.state} {Foe.state} {(float)Me.position.x:0.00} {(float)Foe.position.x:0.00} {Me.arcanaGauge}");
                    return ++frame >= 360;
                }, 400, "The script");
                ExampleDirector.Leave();
                yield return null;
            }
            for (int i = 0; i < traces[0].Count; i++) Assert.AreEqual(traces[1][i], traces[0][i], $"Fight frame {i}");
            Assert.AreNotEqual(traces[0][0], traces[0][359], "Something happened at all");
        }

        [UnityTest]
        public IEnumerator Leaving_LeavesNothingBehind()
        {
            foreach (ExampleKind kind in new[] { ExampleKind.Everything, ExampleKind.Training })
            {
                yield return Play(kind);
                ExampleDirector.Leave();
                yield return null;
            }
            // The game's own fight, as its own tests start it.
            PlatformerLevel.SkipToBattle = true;
            SceneManager.LoadScene("FightSpace");
            yield return null;
            yield return null;
            CyberNetBattleLoader loader = null;
            yield return Until(() => (loader = Object.FindAnyObjectByType<CyberNetBattleLoader>()) != null && loader.Ready, "The fight", 2000);
            Assert.IsNull(ExampleDirector.Instance);
            Assert.IsNull(Object.FindAnyObjectByType<ExampleFight>());
            Assert.IsNull(loader.PlayerTwoHealthFill.transform.parent.Find("What the hit took"));
            Assert.AreEqual(1f, Time.timeScale);
            PlatformerLevel.PlayFromTheStart();
        }
    }
}
