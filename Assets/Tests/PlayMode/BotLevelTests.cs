using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>How good the CPU is: the first fight's opponent is easier than it was, the second one's harder, and it can block.</summary>
public class BotLevelTests : FightTestBase
{
    /// <summary>The second one may attack a little less often than it once did: it guards much more instead, and so hits when it is its turn.</summary>
    [Test]
    public void TheFirstIsEasier_TheSecondHarder_ThanItWas()
    {
        BotLevel before = new BotLevel(), first = BotLevel.First, second = BotLevel.Second;
        foreach ((BotLevel easier, BotLevel harder) in new[] { (first, before), (before, second) })
        {
            Assert.Less(easier.burstChance, harder.burstChance);
            Assert.Less(easier.throwBreakChance, harder.throwBreakChance);
            Assert.Greater(easier.thinkEvery.x, harder.thinkEvery.x);
            Assert.Less(easier.powerChance, harder.powerChance);
        }
        Assert.Greater(first.attackEvery.x, second.attackEvery.x);
        Assert.Greater(first.attackEvery.y, second.attackEvery.y);
        Assert.Greater(first.attackEvery.x, before.attackEvery.x);
        Assert.Less(first.guardAfterHit, second.guardAfterHit);
        Assert.Less(first.guardPerRepeat, second.guardPerRepeat);
        Assert.AreEqual(0f, before.guardAfterHit + before.guardPerRepeat + before.expectPerUse, "A fight on its own should stay as it was");
        Assert.AreEqual(0f, first.blockChance);
        Assert.Greater(second.blockChance, 0f);
        Assert.AreEqual(0f, first.fireballChance);
        Assert.AreEqual(0f, before.fireballChance, "A fight on its own should stay as it was");
        Assert.Greater(second.fireballChance, 0f);
    }

    /// <summary>Medium attacks: standing (either way), crouching (low), forward (overhead). The crouching one must be blocked low.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator ItBlocks_StandingAndLow_OnlyIfItShould([Values(0f, 1f)] float chance)
    {
        CpuController cpu = _foe.player.GetComponent<CpuController>();
        BotAbilities powers = cpu.GetComponent<BotAbilities>();
        powers.UseChance = 0f;
        cpu.AttackDistance = 0f; // it only walks, jumps and blocks
        cpu.BlockReaction = Vector2Int.zero;
        cpu.BlockChance = chance;
        foreach ((Key direction, string guard) in new[] { (Key.None, "Block"), (Key.S, "BlockLow"), (Key.D, "Block") })
        {
            int blocked = 0, hit = 0;
            for (int i = 0; i < 40 && blocked + hit < 6; i++)
            {
                yield return Place(Close);
                cpu.enabled = true;
                if (direction == Key.None) Keys(Key.K);
                else Keys(direction, Key.K);
                bool ground = true;
                for (int f = 0; f < 30; f++)
                {
                    yield return null;
                    ground &= !_foe.isAir && _foe.state != "PreJump";
                    if (_foe.state is "Block" or "BlockLow" or "Hurt" or "HurtAir" or "Airborne") break;
                }
                if (ground && _foe.state == "Hurt") hit++;
                if (_foe.state is "Block" or "BlockLow")
                {
                    blocked++;
                    Assert.AreEqual(guard, _foe.state, $"{direction} + K");
                }
                Keys();
                cpu.enabled = false;
            }
            Debug.Log($"[Bot] block chance {chance}, {direction} + K: blocked {blocked}, hit {hit}");
            if (chance > 0f) Assert.AreEqual(0, hit, $"{direction} + K got through");
            else Assert.AreEqual(0, blocked, $"It blocked {direction} + K, but should never block on purpose up close");
            Assert.Greater(blocked + hit, 0, "No attack reached it");
        }
    }

    /// <summary>
    /// It learns: the same attack again and again is blocked more and more often, one after another other never. With chance 0
    /// (a fight on its own) it learns nothing.
    /// </summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator TheSameAttackAgainAndAgain_IsBlocked_DifferentOnesAreNot([Values("the same", "different ones", "the same, but it can't learn")] string what)
    {
        CpuController cpu = _foe.player.GetComponent<CpuController>();
        cpu.GetComponent<BotAbilities>().UseChance = 0f;
        cpu.AttackDistance = 0f; // it only walks, jumps and blocks
        cpu.BlockReaction = Vector2Int.zero;
        cpu.BlockChance = cpu.GuardAfterHit = 0f;
        cpu.GuardPerRepeat = what.EndsWith("learn") ? 0f : 1f;
        int blocked = 0, hit = 0;
        cpu.enabled = true; // all the time: switched off it would forget
        for (int i = 0; i < 40 && blocked + hit < 8; i++)
        {
            yield return Until(() => _me.state == "Idle" && _foe.state is "Idle" or "Walk" or "Crouch", "Both are free", 300);
            _foe.position = new DemonVector2(_me.position.x + (DemonFloat)(Close * _me.flip), DemonicsPhysics.GROUND_POINT);
            _foe.health = _foe.healthRecoverable = _foe.playerStats.maxHealth;
            GameSimulation.Timer = GameSimulation._timerMax;
            bool low = what == "different ones" && i % 2 == 1;
            Keys(low ? new[] { Key.S, Key.K } : new[] { Key.K });
            bool ground = true;
            for (int f = 0; f < 34; f++)
            {
                yield return null;
                if (f == 2) Keys();
                ground &= !_foe.isAir && _foe.state != "PreJump";
                if (_foe.state is "Block" or "BlockLow" or "Hurt" or "HurtAir" or "Airborne") break;
            }
            if (i == 0) continue; // the first one it can't know yet
            if (ground && _foe.state == "Hurt") hit++;
            if (_foe.state is "Block" or "BlockLow") blocked++;
        }
        cpu.enabled = false;
        Keys();
        Debug.Log($"[Bot] {what}: blocked {blocked}, hit {hit}");
        Assert.Greater(blocked + hit, 0, "No attack reached it");
        if (what == "the same") Assert.AreEqual(0, hit, "It should know that one by now");
        else Assert.AreEqual(0, blocked, "It should not block these");
    }

    /// <summary>One attack on M at the right moment is no surprise to nobody; one after the other is seen coming, and later forgotten.</summary>
    [UnityTest]
    public IEnumerator AttacksOnM_OneAfterTheOther_AreExpected_AndForgottenAgain()
    {
        BotAbilities bot = _foe.player.GetComponent<BotAbilities>();
        bot.UseChance = bot.ThrowBreakChance = 0f;
        bot.ExpectPerUse = 0.4f;
        yield return Ready(FarAway);
        CpuController cpu = _foe.player.GetComponent<CpuController>();
        cpu.AttackDistance = 0f;
        cpu.enabled = true;
        var expected = new List<float>();
        for (int i = 0; i < 3; i++)
        {
            _me.truck = new TruckDrop { move = new TruckMove(), phase = TruckPhase.Gone }; // a new one, without playing it
            yield return Frames(3);
            expected.Add(bot.Expects);
            yield return Frames(20);
        }
        Debug.Log($"[Bot] expects: {string.Join(", ", expected)}");
        Assert.AreEqual(0f, expected[0], 0.001f, "The first one it can't expect");
        Assert.That(expected[1], Is.InRange(0.25f, 0.4f), "The second one");
        Assert.That(expected[2], Is.InRange(0.55f, 0.8f), "The third one");
        Assert.AreEqual(expected[2], bot.Harpoons.Expects, 0.001f);
        Assert.AreEqual(expected[2], bot.Casts.Expects, 0.001f);
        yield return Frames((int)(3 * BotAbilities.ForgetsAfter * FightTiming.FramesPerSecond));
        _me.truck = new TruckDrop { move = new TruckMove(), phase = TruckPhase.Gone };
        yield return Frames(3);
        Assert.AreEqual(0f, bot.Expects, 0.001f, "It has forgotten them");
        cpu.enabled = false;
        _me.truck = null;
    }

    /// <summary>A fireball from afar at the CPU, which stands still except for what it does about fireballs.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator AFireballFromAfar_ItBlocks_JumpsOver_OrTakes(
        [Values("takes", "blocks", "jumps")] string what, [Values(AttackButton.Medium, AttackButton.Heavy, AttackButton.MediumHeavy)] AttackButton button)
    {
        FireballDefense defense = Defense(what == "takes" ? 0f : 1f, what == "jumps" ? 1f : 0f, Vector2Int.zero);
        yield return Ready(FarAway);
        List<string> states = new List<string>();
        yield return ShootAtIt(button, defense, states);
        string seen = $"{button} fireball, it {what}: {string.Join(" > ", states)}, health {_foe.health} of {_foe.playerStats.maxHealth}";
        Debug.Log($"[Bot] {seen}");
        bool hit = states.Exists(s => s is "Hurt" or "HurtAir" or "Airborne"), blocked = states.Contains("Block");
        bool jumped = states.Contains("Jump") || states.Contains("JumpForward");
        Assert.AreEqual(what == "takes", hit, $"Hit: {seen}");
        Assert.AreEqual(what == "blocks", blocked, $"Blocked: {seen}");
        Assert.AreEqual(what == "jumps", jumped, $"Jumped: {seen}");
        if (what == "jumps") Assert.AreEqual(_foe.playerStats.maxHealth, _foe.health, $"It touched him: {seen}");
        if (what != "takes") Assert.AreEqual("Idle", _foe.state, $"It still holds a direction: {seen}");
    }

    /// <summary>However good it is, it needs a moment to see a fireball: one from right in front of it hits.</summary>
    [UnityTest]
    public IEnumerator AFireballFromCloseUp_IsTooQuickForIt()
    {
        FireballDefense defense = Defense(1f, 0.5f, BotLevel.Second.fireballReaction);
        yield return Ready(Close);
        List<string> states = new List<string>();
        yield return ShootAtIt(AttackButton.Medium, defense, states);
        Assert.IsTrue(states.Contains("Hurt"), $"Not hit: {string.Join(" > ", states)}");
    }

    private FireballDefense Defense(float chance, float jumpShare, Vector2Int reaction)
    {
        BotAbilities bot = _foe.player.GetComponent<BotAbilities>();
        Assert.IsNotNull(bot, "The CPU has no BotAbilities");
        bot.Fireballs.Chance = chance;
        bot.Fireballs.JumpShare = jumpShare;
        bot.Fireballs.Reaction = reaction;
        return bot.Fireballs;
    }

    /// <summary>I throw one, and for two seconds the CPU thinks about nothing but fireballs. Notes every state it goes through.</summary>
    private IEnumerator ShootAtIt(AttackButton button, FireballDefense defense, List<string> states)
    {
        yield return Until(() => _user.CooldownLeft(SuperFireball, Time.time) <= 0f && _user.CanAct(), "ready to throw");
        _me.arcanaGauge = SuperFireball.MeterCostFor(button);
        int frame = 0;
        yield return BeforeEachFightFrame(() =>
        {
            if (frame == 0) Assert.IsTrue(CastFireball(button), "No fireball");
            if (states.Count == 0 || states[states.Count - 1] != _foe.state) states.Add(_foe.state);
            defense.Think(_foe);
            return ++frame >= 120;
        }, 120, "the fireball");
        defense.Stop(_foe.player.IsPlayerOne);
    }
}
