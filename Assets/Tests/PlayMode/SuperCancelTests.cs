using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// Super cancel: a super (motion + O) cuts a special short. The uppercut once it has hit or been blocked, the fireball
/// right after it is thrown. A miss can't be saved, and a super can't be cancelled.
/// </summary>
public class SuperCancelTests : FightTestBase
{
    private string UppercutName(bool boosted) => boosted ? _uppercut.BoostAttack.name : Attack;

    private bool CastUppercut(bool boosted) => boosted ? Cast(AttackButton.LightMedium) : Cast();

    /// <summary>
    /// Tries both supers every frame while he is in this move and checks that neither comes out. It stops a moment before
    /// the move is over, so that no press is still waiting when he is free (that would be a super out of neutral).
    /// </summary>
    private IEnumerator NoSuperDuring(string move)
    {
        Assert.IsTrue(UppercutPower.Timing.TryRead(_me.playerStats._animation, move, out UppercutPower.Timing timing), move);
        for (int i = 0; i < 200 && _me.state == "Attack"; i++)
        {
            Assert.AreEqual(move, _me.animation, $"{move} was cancelled");
            if (_me.animationFrames < timing.Total - FightTiming.EarlyPower - 2)
            {
                Assert.IsFalse(Cast(AttackButton.MediumHeavy), $"{move} was cancelled into the super uppercut");
                Assert.IsFalse(CastFireball(AttackButton.MediumHeavy), $"{move} was cancelled into the super fireball");
            }
            yield return null;
        }
        yield return Frames(FightTiming.EarlyPower + 2);
    }

    [UnityTest]
    public IEnumerator Uppercut_ThatConnects_CancelsIntoTheSuperUppercut([Values("hit", "blocked")] string how, [Values(false, true)] bool boosted)
    {
        yield return Place(Close);
        if (how == "blocked") yield return FoeHolds(new Vector2Int(_me.flip, 0)); // away from us = block
        _me.arcanaGauge = _uppercut.SuperCost + (boosted ? _uppercut.BoostCost : 0);
        int health = _foe.health;
        Assert.IsTrue(CastUppercut(boosted), "No uppercut");
        string contact = how == "hit" ? "Airborne" : "Block";
        yield return Until(() => _foe.state == contact, $"The uppercut never {how}", 60);
        Assert.AreEqual(UppercutName(boosted), _me.animation, "Should still be in the uppercut");
        Assert.Greater(_user.CooldownLeft(_uppercut, Time.time), 0f, "The uppercut's cooldown should be running");
        int meter = _me.arcanaGauge;

        Assert.IsTrue(Cast(AttackButton.MediumHeavy), "The super uppercut didn't cancel it");
        Assert.AreEqual(SuperAttack, _me.attackNetwork.name, "Not the super uppercut");
        Assert.AreEqual(meter - _uppercut.SuperCost, _me.arcanaGauge, "The super costs its bar, also as a cancel");

        // It catches him before he can do anything: on hit before he lands, on block before he is out of the block.
        bool caught = false, escaped = false;
        for (int i = 0; i < 120 && _me.state == "Attack" && !caught; i++)
        {
            yield return null;
            caught = _foe.attackHurtNetwork.name == SuperAttack && _foe.state == contact;
            escaped |= !caught && _foe.state is "Idle" or "Walk" or "Crouch" or "HardKnockdown" or "WakeUp";
        }
        Debug.Log($"[SuperCancel] {(boosted ? "boosted " : "")}uppercut {how}, then the super uppercut: caught him {caught}, he got away first {escaped}, damage {health - _foe.health}");
        Assert.IsTrue(caught, "The super uppercut never connected");
        Assert.IsFalse(escaped, "He got away between the uppercut and the super");
        yield return UntilRecovered();
    }

    [UnityTest]
    public IEnumerator Uppercut_ThatMisses_CannotBeCancelled([Values(false, true)] bool boosted)
    {
        yield return Place(FarAway);
        _me.arcanaGauge = _uppercut.SuperCost + (boosted ? _uppercut.BoostCost : 0);
        Assert.IsTrue(CastUppercut(boosted), "No uppercut");
        int meter = _me.arcanaGauge;
        yield return NoSuperDuring(UppercutName(boosted));
        Assert.AreEqual(meter, _me.arcanaGauge, "Super meter was spent");
        Assert.AreEqual(0, FireballCount, "A fireball came out");
    }

    [UnityTest]
    public IEnumerator ASuper_CannotBeCancelled()
    {
        yield return Place(Close);
        Assert.IsTrue(CastSuperUppercut(), "No super uppercut");
        _me.arcanaGauge = 3 * PlayerStatsSO.ARCANA_MULTIPLIER;
        yield return Until(() => _foe.state == "Airborne", "The super uppercut never hit", 60);
        yield return NoSuperDuring(SuperAttack);
        Assert.AreEqual(3 * PlayerStatsSO.ARCANA_MULTIPLIER, _me.arcanaGauge, "Super meter was spent");
        Assert.AreEqual(0, FireballCount, "A fireball came out");
        yield return UntilRecovered();
    }

    [UnityTest]
    public IEnumerator BlockedUppercut_CancelsIntoTheSuperFireball_AndHeIsFreeFirst()
    {
        yield return Place(Close);
        yield return FoeHolds(new Vector2Int(_me.flip, 0));
        Assert.IsTrue(Cast(), "No uppercut");
        yield return Until(() => _foe.state == "Block", "The uppercut was never blocked", 60);
        Assert.IsTrue(CastSuperFireball(), "The super fireball didn't cancel the uppercut");
        Assert.AreEqual(0, _me.arcanaGauge, "The super fireball costs half a bar");
        Assert.AreNotEqual("Attack", _me.state, "The rest of the uppercut should be gone");
        Assert.AreEqual(1, FireballCount, "No fireball");

        // The fireball keeps him in his block, so the villain is free first.
        int meFree = -1, foeFree = -1;
        for (int i = 0; i < 120 && (meFree < 0 || foeFree < 0); i++)
        {
            if (meFree < 0 && IsFree(_me)) meFree = i;
            if (foeFree < 0 && IsFree(_foe)) foeFree = i;
            yield return null;
        }
        Debug.Log($"[SuperCancel] blocked uppercut, then the super fireball: villain free after {meFree}, opponent after {foeFree} frames");
        Assert.GreaterOrEqual(meFree, 0, "The villain never got free");
        Assert.Greater(foeFree, meFree, "The opponent should still be blocking when the villain can act");
    }

    [UnityTest]
    public IEnumerator RightAfterAFireball_TheSuperFireballStillComesOut_LaterNot()
    {
        yield return Place(FarAway);
        Assert.IsTrue(CastFireball(AttackButton.Heavy), "No fireball");
        yield return Frames(3);
        Assert.IsTrue(CastSuperFireball(), "The super fireball should cancel the fireball");
        Assert.AreEqual(2, FireballCount, "Both should fly");
        Assert.AreEqual(0, _me.arcanaGauge);

        // A moment later it would just be a second fireball: the one on screen and the cooldown stop it.
        yield return Place(FarAway);
        yield return Until(() => _user.CooldownLeft(SuperFireball, Time.time) <= 0f, "The fireball's cooldown", 120);
        Assert.IsTrue(CastFireball(AttackButton.Heavy), "No fireball");
        yield return Frames(SuperFireball.SuperCancelFrames + 3);
        Assert.AreEqual(1, FireballCount, "The first fireball should still fly");
        Assert.IsFalse(CastSuperFireball(), "Too late for a super cancel");
        Assert.AreEqual(SuperFireball.SuperCost, _me.arcanaGauge, "Super meter was spent");
    }

    [UnityTest]
    public IEnumerator RightAfterAFireball_NoSuperOutOfAJabOrAHit([Values("jab", "hit")] string then)
    {
        yield return Place(OutOfRange);
        Assert.IsTrue(CastFireball(AttackButton.Light), "No fireball");
        yield return Frames(1);
        if (then == "jab")
        {
            Keys(Key.J);
            yield return Until(() => _me.animation == "5L", "No jab", 5);
            Keys();
        }
        else
        {
            ExternalHits.Queue(_me, State.SetAttack(InputEnum.Light, _foe.playerStats.m5L), _me.position);
            yield return Until(() => _me.state == "Hurt", "Not hit", 5);
        }
        int fireballs = FireballCount;
        Assert.IsFalse(CastSuperFireball(), $"A super fireball came out of his {then}");
        Assert.AreEqual(SuperFireball.SuperCost, _me.arcanaGauge, "Super meter was spent");
        Assert.AreEqual(fireballs, FireballCount, "A fireball came out");
        Assert.IsFalse(CastSuperUppercut(), $"A super uppercut came out of his {then}");
        Assert.AreEqual(_uppercut.SuperCost, _me.arcanaGauge, "Super meter was spent");
        Assert.AreEqual(then == "jab" ? "5L" : "Hurt", then == "jab" ? _me.animation : _me.state, $"His {then} was cut short");
    }

    [UnityTest]
    public IEnumerator FireballAndSuperFireball_HitAsACombo()
    {
        yield return Place(OutOfRange);
        int health = _foe.health;
        Assert.IsTrue(CastFireball(AttackButton.Light), "No fireball");
        yield return Frames(4);
        Assert.IsTrue(CastSuperFireball(), "No super cancel");
        var states = new List<string>();
        bool escaped = false;
        for (int i = 0; i < 180 && FireballCount > 0; i++)
        {
            yield return null;
            if (states.Count == 0 || states[states.Count - 1] != _foe.state) states.Add(_foe.state);
            escaped |= states.Count > 1 && IsFree(_foe) && FireballCount > 0;
        }
        int damage = health - _foe.health;
        Debug.Log($"[SuperCancel] fireball, then the super fireball: {string.Join(" > ", states)}; damage {damage}");
        Assert.Contains("Hurt", states, "The fireball never hit");
        Assert.Contains("Airborne", states, "The super fireball never knocked him down");
        Assert.IsFalse(escaped, "He was free between the two");
        int both = DamageOf(Move.SuperFireball) + (int)(SuperFireball.DamageFor(_me.playerStats, AttackButton.Light) / _foe.playerStats.Defense);
        Assert.Greater(damage, DamageOf(Move.SuperFireball), "Should be both fireballs' damage");
        Assert.LessOrEqual(damage, both + 1, "More than both fireballs");
        yield return UntilRecovered();
    }

    [UnityTest]
    public IEnumerator OnTheKeyboard_TheSuperMotionDuringTheUppercut_CancelsItWhenItHits([Values(1, -1)] int facing)
    {
        Key forward = facing > 0 ? Key.D : Key.A;
        yield return Place(Close, facing);
        _me.arcanaGauge = _uppercut.SuperCost;
        Keys(Key.S); yield return Frames(3); Keys(Key.S, forward); yield return Frames(3); Keys(forward); yield return Frames(3); Keys(forward, Key.L);
        yield return Until(() => _me.animation == Attack, "No uppercut", 10);
        // At once, before it has hit: the super goes off the moment it does.
        Keys(Key.S); yield return Frames(2); Keys(Key.S, forward); yield return Frames(2); Keys(forward); yield return Frames(1); Keys(forward, Key.O);
        bool uppercutHit = false;
        int meter = _me.arcanaGauge; // the uppercut's hit fills it a little before the super spends it
        for (int i = 0; i < 40 && _me.animation != SuperAttack; i++)
        {
            if (i == 2) Keys();
            uppercutHit |= _foe.attackHurtNetwork.name == Attack && _foe.state == "Airborne";
            meter = _me.arcanaGauge;
            yield return null;
        }
        Keys();
        Assert.AreEqual(SuperAttack, _me.animation, "The super uppercut never cancelled it");
        Assert.IsTrue(uppercutHit, "The super came out before the uppercut hit");
        Assert.AreEqual(meter - _uppercut.SuperCost, _me.arcanaGauge, "The super costs its bar");
        yield return Until(() => _foe.attackHurtNetwork.name == SuperAttack, "The super uppercut never connected", 40);
        yield return UntilRecovered();
    }
}
