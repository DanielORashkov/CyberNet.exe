using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>States one after another as the fight went through them (each fight frame, repeats left out).</summary>
public class StateLog
{
    public readonly List<string> Mine = new List<string>(), His = new List<string>();

    public void Note(PlayerNetwork me, PlayerNetwork foe)
    {
        Add(Mine, me.state);
        Add(His, foe.state);
    }

    private static void Add(List<string> states, string state)
    {
        if (states.Count == 0 || states[states.Count - 1] != state) states.Add(state);
    }

    public override string ToString() => $"me: {string.Join(" > ", Mine)}; him: {string.Join(" > ", His)}";
}

/// <summary>
/// Throws, frame by frame: the thrown one breaks the throw with the throw button inside GrabbedState.BreakWindow and not
/// later, and two throws that come out at most GrabState.ClashFrames apart break each other, whoever's turn comes first in a
/// fight frame. Every way out ends with both fighters on their feet again: nobody stays frozen.
/// </summary>
public class ThrowBreakTests : FightTestBase
{
    /// <summary>Both throws reach from here (the other throw tests use the same distance).</summary>
    private const float ThrowRange = Close - 2f;

    [UnityTest]
    public IEnumerator TheThrownOne_BreaksIt_OnlyInsideTheWindow([Values(1, 3, GrabbedState.BreakWindow, GrabbedState.BreakWindow + 1, 12)] int pressAt)
    {
        yield return Ready(ThrowRange);
        int health = _me.health;
        var log = new StateLog();
        void Note() => log.Note(_me, _foe);
        SharedGame.GameManager.AfterFrame += Note;
        int frame = 0, pressedIn = -1;
        try
        {
            // He throws. I press throw for one fight frame, pressAt frames into the grab (as GrabbedState counts them: a
            // press before a fight frame counts in it, one animation frame further than now). One step function for all of
            // it, so that no fight frame goes by unseen.
            yield return BeforeEachFightFrame(() =>
            {
                NetworkInput.TWO_GRAB_INPUT = frame++ == 0; // his throw, one fight frame
                if (pressedIn >= 0)
                {
                    NetworkInput.ONE_GRAB_INPUT = false;
                    return true;
                }
                if (_me.state != "Grabbed" || _me.animationFrames + 1 < pressAt) return false;
                pressedIn = _me.animationFrames + 1;
                NetworkInput.ONE_GRAB_INPUT = true;
                return false;
            }, 80, "his throw and my press");
            yield return BothStandAgain();
        }
        finally
        {
            SharedGame.GameManager.AfterFrame -= Note;
            NetworkInput.ONE_GRAB_INPUT = NetworkInput.TWO_GRAB_INPUT = false;
        }
        Debug.Log($"[Throw break] pressed {pressedIn} frames into the grab: {log}");
        Assert.AreEqual(pressAt, pressedIn, "Pressed in the wrong frame of the grab");
        CollectionAssert.Contains(log.Mine, "Grabbed", $"Never grabbed: {log}");
        CollectionAssert.Contains(log.His, "Throw", $"He never threw: {log}");
        if (pressAt <= GrabbedState.BreakWindow)
        {
            CollectionAssert.Contains(log.Mine, "Knockback", $"Not broken in time: {log}");
            CollectionAssert.Contains(log.His, "Knockback", $"The thrower was not pushed back: {log}");
            Assert.AreEqual(health, _me.health, "A broken throw does no damage");
        }
        else
        {
            CollectionAssert.DoesNotContain(log.Mine, "Knockback", $"Broken after the window: {log}");
            Assert.Less(_me.health, health, "The throw did no damage");
        }
    }

    /// <summary>
    /// The two press throw hisLater fight frames apart (negative: I press later). Close together the throws break each other,
    /// on the same frame as well, where player 1 used to win every time; further apart the earlier one throws.
    /// </summary>
    [UnityTest]
    public IEnumerator ThrowsAtOnce_BreakEachOther_TheEarlierOneWinsOtherwise(
        [Values(-(GrabState.ClashFrames + 1), -GrabState.ClashFrames, 0, GrabState.ClashFrames, GrabState.ClashFrames + 1)] int hisLater)
    {
        yield return Ready(ThrowRange);
        int myHealth = _me.health, hisHealth = _foe.health;
        var log = new StateLog();
        void Note() => log.Note(_me, _foe);
        SharedGame.GameManager.AfterFrame += Note;
        try
        {
            int frame = 0, mineAt = Math.Max(0, -hisLater), hisAt = Math.Max(0, hisLater);
            yield return BeforeEachFightFrame(() =>
            {
                NetworkInput.ONE_GRAB_INPUT = frame == mineAt; // each held for one fight frame
                NetworkInput.TWO_GRAB_INPUT = frame == hisAt;
                return frame++ > Math.Max(mineAt, hisAt);
            }, 20, "the two presses");
            yield return BothStandAgain();
        }
        finally
        {
            SharedGame.GameManager.AfterFrame -= Note;
            NetworkInput.ONE_GRAB_INPUT = NetworkInput.TWO_GRAB_INPUT = false;
        }
        Debug.Log($"[Throw clash] he pressed {hisLater} frames after me: {log}");
        CollectionAssert.Contains(log.Mine, "Grab", $"I never threw: {log}");
        CollectionAssert.Contains(log.His, "Grab", $"He never threw: {log}");
        if (Math.Abs(hisLater) <= GrabState.ClashFrames)
        {
            CollectionAssert.DoesNotContain(log.Mine, "Grabbed", $"I was thrown: {log}");
            CollectionAssert.DoesNotContain(log.His, "Grabbed", $"He was thrown: {log}");
            CollectionAssert.Contains(log.Mine, "Knockback", $"No clash: {log}");
            CollectionAssert.Contains(log.His, "Knockback", $"No clash: {log}");
            Assert.AreEqual(myHealth, _me.health, "A clash does no damage");
            Assert.AreEqual(hisHealth, _foe.health, "A clash does no damage");
        }
        else
        {
            List<string> later = hisLater > 0 ? log.His : log.Mine, earlier = hisLater > 0 ? log.Mine : log.His;
            CollectionAssert.Contains(later, "Grabbed", $"The later one was not thrown: {log}");
            CollectionAssert.Contains(earlier, "Throw", $"The earlier one did not throw: {log}");
            CollectionAssert.DoesNotContain(earlier, "Grabbed", $"The earlier one was thrown: {log}");
            CollectionAssert.DoesNotContain(later, "Knockback", $"Broken, though nobody pressed to break it: {log}");
        }
    }

    /// <summary>Whatever happened, both get back up: nobody stays frozen in a throw.</summary>
    private IEnumerator BothStandAgain() =>
        Until(() => _me.state == "Idle" && _foe.state == "Idle", "both on their feet again", 900);
}

/// <summary>
/// The CPU's powers and throw breaks (BotAbilities). The CPU's walking and normals stay switched off so that only these act:
/// the test calls BotAbilities.Think before every fight frame, as the CPU does. Its powers obey the player's rules: the
/// cooldown, one fireball of its own on screen, and super meter it must have and pays exactly.
/// </summary>
public class BotAbilitiesTests : FightTestBase
{
    private BotAbilities _bot;
    private FireballPower _fireball;
    private UppercutPower _botUppercut;
    private readonly List<Used> _used = new List<Used>();
    private int _meterBefore, _onScreenBefore;

    private struct Used
    {
        public PowerItem item;
        public AttackButton button;
        public float time;
        public int meterBefore, meterAfter, onScreenBefore;
        public override string ToString() => $"{item.name} {button} at {time:0.00}s (meter {meterBefore} > {meterAfter})";
    }

    [UnityTest]
    public IEnumerator TheCpu_ThrowsFireballsFromAfar_OneAtATime_AfterTheCooldown_WithoutMeter()
    {
        yield return Ready(FarAway);
        TakeBot();
        try
        {
            yield return BotThinks(5f, () => _foe.arcanaGauge = 0); // nothing to pay with
        }
        finally { LetGo(); }
        Debug.Log($"[CPU powers] without meter: {string.Join(", ", _used)}");
        Assert.GreaterOrEqual(_used.Count, 2, "It hardly threw a fireball from afar");
        for (int i = 0; i < _used.Count; i++)
        {
            Used use = _used[i];
            Assert.AreSame(_fireball, use.item, $"Not a fireball from afar: {use}");
            Assert.IsTrue(use.button == AttackButton.Light || use.button == AttackButton.Medium || use.button == AttackButton.Heavy,
                $"Without meter only a plain fireball: {use}");
            Assert.AreEqual(0, use.onScreenBefore, $"Another fireball while its own was still on screen: {use}");
            Assert.AreEqual(use.meterBefore, use.meterAfter, $"A plain fireball costs nothing: {use}");
            if (i > 0)
                Assert.GreaterOrEqual(use.time - _used[i - 1].time, _fireball.Cooldown - 0.001f, $"Before the cooldown was over: {use}");
        }
    }

    [UnityTest]
    public IEnumerator TheCpu_SpendsMeter_OnlyWhatItHas_AndPaysTheCost([Values(0, 1)] int extraBars)
    {
        yield return Ready(FarAway);
        TakeBot();
        _bot.SpareMeter = 0; // everything it has is to spare
        int start = _fireball.SuperCost + extraBars * PlayerStatsSO.ARCANA_MULTIPLIER; // one super fireball, or three
        _foe.arcanaGauge = start;
        int lowest = start;
        try
        {
            yield return BotThinks(4f, () => lowest = Mathf.Min(lowest, _foe.arcanaGauge));
        }
        finally { LetGo(); }
        Debug.Log($"[CPU powers] starting with {start} meter: {string.Join(", ", _used)}");
        Assert.IsNotEmpty(_used, "It threw nothing");
        Assert.AreEqual(AttackButton.MediumHeavy, _used[0].button, $"With the meter for it, the first one should be the super fireball: {_used[0]}");
        foreach (Used use in _used)
        {
            int cost = _fireball.MeterCostFor(use.button);
            Assert.GreaterOrEqual(use.meterBefore, cost, $"Used meter it did not have: {use}");
            Assert.AreEqual(use.meterBefore - cost, use.meterAfter, $"Did not pay exactly the cost: {use}");
            Assert.AreEqual(0, use.onScreenBefore, $"Another fireball while its own was still on screen: {use}");
        }
        Assert.GreaterOrEqual(lowest, 0, "The meter went below zero");
    }

    /// <summary>The uppercut only when its hitbox reaches me now and I can't block (here: in the middle of my jab).</summary>
    [UnityTest]
    public IEnumerator TheCpu_Uppercuts_OnlyWhenItWouldLand([Values("idle close", "attacking close", "attacking close, a bar", "attacking far")] string when)
    {
        bool close = when.Contains("close"), attacking = when.StartsWith("attacking"), bar = when.Contains("bar");
        yield return Ready(close ? Close - 4f : OutOfRange);
        TakeBot();
        Assert.IsTrue(UppercutPower.Timing.TryRead(_foe.playerStats._animation, _botUppercut.Attack.name, out _),
            $"The CPU's moves ({_foe.playerStats.name}) have no '{_botUppercut.Attack.name}' animation");
        _foe.arcanaGauge = bar ? _botUppercut.SuperCost : 0;
        int frame = 0;
        try
        {
            yield return BotThinks(1f, () =>
            {
                if (attacking) NetworkInput.ONE_LIGHT_INPUT = frame == 0; // my jab, pressed for one fight frame
                frame++;
            });
        }
        finally { LetGo(); }
        Debug.Log($"[CPU powers] {when}: {string.Join(", ", _used)}");
        List<Used> uppercuts = _used.FindAll(u => u.item == _botUppercut);
        if (close && attacking)
        {
            Assert.IsNotEmpty(uppercuts, "No uppercut into my jab");
            Assert.AreEqual(bar ? AttackButton.MediumHeavy : AttackButton.Heavy, uppercuts[0].button, $"The wrong uppercut: {uppercuts[0]}");
            Assert.AreEqual(uppercuts[0].meterBefore - _botUppercut.MeterCostFor(uppercuts[0].button), uppercuts[0].meterAfter, $"Paid wrong: {uppercuts[0]}");
        }
        else
            Assert.IsEmpty(uppercuts, $"An uppercut that could not land: {string.Join(", ", uppercuts)}");
    }

    [UnityTest]
    public IEnumerator TheCpu_BreaksThrows_AtItsRate_InsideTheWindow([Values(0f, 1f)] float chance)
    {
        yield return Ready(Close - 2f);
        TakeBot();
        _bot.UseChance = 0f; // no powers: this is about throws
        _bot.ThrowBreakChance = chance;
        int health = _foe.health;
        var log = new StateLog();
        void Note() => log.Note(_me, _foe);
        SharedGame.GameManager.AfterFrame += Note;
        int frame = 0;
        try
        {
            // I throw (one fight frame), the CPU thinks before every fight frame meanwhile.
            yield return BotThinks(2f, () => NetworkInput.ONE_GRAB_INPUT = frame++ == 0);
            yield return Until(() => _me.state == "Idle" && _foe.state == "Idle", "both on their feet again", 900);
        }
        finally
        {
            SharedGame.GameManager.AfterFrame -= Note;
            LetGo();
        }
        Debug.Log($"[CPU throw break] chance {chance}, pressed {_bot.LastBreakFrame} frames in: {log}");
        CollectionAssert.Contains(log.His, "Grabbed", $"My throw never caught him: {log}");
        if (chance >= 1f)
        {
            CollectionAssert.Contains(log.His, "Knockback", $"He did not break it: {log}");
            Assert.AreEqual(health, _foe.health, "A broken throw does no damage");
            Assert.That(_bot.LastBreakFrame, Is.InRange(1, GrabbedState.BreakWindow), "Pressed outside the break window");
        }
        else
        {
            CollectionAssert.DoesNotContain(log.His, "Knockback", $"He broke it with a chance of 0: {log}");
            Assert.Less(_foe.health, health, "The throw did no damage");
            Assert.AreEqual(-1, _bot.LastBreakFrame, "He pressed to break it");
        }
    }

    /// <summary>The CPU's own PowerUser and BotAbilities, thinking every fight frame and taking every chance it gets.</summary>
    private void TakeBot()
    {
        _bot = _foe.player.GetComponent<BotAbilities>();
        Assert.IsNotNull(_bot, "The CPU has no BotAbilities");
        Assert.IsNotNull(_bot.User, "The CPU has no PowerUser");
        Assert.IsFalse(_bot.User.Player.IsPlayerOne, "The CPU's powers should be player 2's");
        Assert.AreNotSame(_user, _bot.User, "The CPU uses the player's PowerUser");
        _fireball = null;
        _botUppercut = null;
        foreach (PowerItem item in _bot.User.Inventory.Items)
        {
            if (item is FireballPower fireball) _fireball = fireball;
            if (item is UppercutPower uppercut) _botUppercut = uppercut;
        }
        Assert.IsNotNull(_fireball, "The CPU has no fireball");
        Assert.IsNotNull(_botUppercut, "The CPU has no uppercut");
        _bot.UseChance = 1f;
        _bot.ThinkEvery = Vector2.zero;
        _bot.FirstLook = 0f;
        _used.Clear();
        _bot.User.OnPowerUsed += NoteUse;
    }

    private void NoteUse(PowerItem item, AttackButton button) => _used.Add(new Used
    {
        item = item, button = button, time = Time.time, meterBefore = _meterBefore, meterAfter = _foe.arcanaGauge, onScreenBefore = _onScreenBefore,
    });

    /// <summary>
    /// Lets the CPU's abilities, and nothing else of the CPU, think before every fight frame for this long. before runs first
    /// in each frame; my health and the clock are kept full so that the round goes on.
    /// </summary>
    private IEnumerator BotThinks(float seconds, Action before = null)
    {
        int frames = Mathf.RoundToInt(seconds * FightTiming.FramesPerSecond), done = 0;
        yield return BeforeEachFightFrame(() =>
        {
            _me.health = _me.healthRecoverable = _me.playerStats.maxHealth;
            GameSimulation.Timer = GameSimulation._timerMax;
            before?.Invoke();
            _meterBefore = _foe.arcanaGauge;
            _onScreenBefore = Fireball.CountActive(_bot.User, _fireball);
            _bot.Think();
            return ++done >= frames;
        }, frames, "the CPU thinking");
    }

    private void LetGo()
    {
        NetworkInput.ONE_GRAB_INPUT = NetworkInput.ONE_LIGHT_INPUT = false;
        ReleaseFoe();
        if (_bot != null && _bot.User != null) _bot.User.OnPowerUsed -= NoteUse;
    }
}
