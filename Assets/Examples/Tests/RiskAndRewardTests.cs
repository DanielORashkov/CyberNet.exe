using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace CyberNetExamples.Tests
{
    public class RiskAndRewardTests : ExampleTestBase
    {
        private static RiskAndReward Rules => Fight.Part<RiskAndReward>();
        protected override bool Quick => true;

        [UnityTest]
        public IEnumerator WhatMCosts_CanBeWonBackWithHits()
        {
            yield return Play(ExampleKind.Parry);
            yield return Place(60f);
            int full = Me.health;
            yield return Tap(Key.D, Key.M);
            yield return Until(() => Foe.state == HookedState.Name, "Hooked");
            int cost = Mathf.RoundToInt(Me.playerStats.maxHealth * 0.04f);
            Assert.Greater(Rules.Owed, 0f);
            Assert.AreEqual(full - cost + Rules.WonBack, Me.health, "Paid, and the harpoon itself has won some of it back");
            Assert.AreEqual(cost, Rules.Owed + Rules.WonBack, 1f);
            Shot("risk_owed");
            yield return Until(() => Free(Me), "He may act");
            yield return Tap(Key.J);
            yield return Until(() => Me.canChainAttack, "The first one hits", 60);
            yield return Tap(Key.K);
            yield return Until(() => Rules.Owed < 1f, "J and K win the rest back", 120);
            Assert.AreEqual(full, Me.health, 1f, "All of it, and not more");
            Assert.AreEqual(cost, Rules.WonBack, 1f);
        }

        [UnityTest]
        public IEnumerator WithoutAHit_ItFadesAway()
        {
            yield return Play(ExampleKind.Parry);
            yield return Place(200f);
            Foe.position = new DemonVector2((DemonFloat)90f, DemonicsPhysics.GROUND_POINT + (DemonFloat)60f); // out of reach
            yield return Tap(Key.D, Key.M);
            yield return Until(() => Me.harpoon != null && Me.harpoon.phase == HarpoonPhase.Returning || Foe.state == HookedState.Name, "Thrown");
            if (Foe.state == HookedState.Name) Assert.Inconclusive("It caught him in the fall");
            int left = Me.health;
            Assert.Greater(Rules.Owed, 0f);
            yield return Until(() => Rules.Owed <= 0f, "Gone", 600);
            Assert.AreEqual(left, Me.health, "Nothing came back");
            Assert.AreEqual(0, Rules.WonBack);
        }

        [UnityTest]
        public IEnumerator BeingHit_TakesItFirst()
        {
            yield return Play(ExampleKind.Parry);
            yield return Place(24f);
            yield return Tap(Key.A, Key.M); // the truck: it costs the most
            yield return Until(() => Rules.Owed > 1000f, "Paid", 60);
            float owed = Rules.Owed;
            FoePresses(NetworkInput.LIGHT_BYTE);
            yield return Until(() => Me.combo > 0, "Hit", 60);
            Assert.Less(Rules.Owed, owed);
        }

        [UnityTest]
        public IEnumerator SwitchedOff_ItIsTheGameAsItIs()
        {
            yield return Play(ExampleKind.Parry);
            yield return Tap(Key.G);
            Assert.IsFalse(Rules.On);
            yield return Place(60f);
            int full = Me.health;
            yield return Tap(Key.D, Key.M);
            yield return Until(() => Foe.state == HookedState.Name && Free(Me), "Hooked");
            yield return Tap(Key.K);
            yield return Until(() => Foe.combo >= 2, "Hit", 90);
            yield return Frames(5);
            Assert.AreEqual(full - Mathf.RoundToInt(Me.playerStats.maxHealth * 0.04f), Me.health);
        }
    }
}
