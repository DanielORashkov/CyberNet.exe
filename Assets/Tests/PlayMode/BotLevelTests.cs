using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>How good the CPU is: the first fight's opponent is easier than it was, the second one's harder, and it can block.</summary>
public class BotLevelTests : FightTestBase
{
    [Test]
    public void TheFirstIsEasier_TheSecondHarder_ThanItWas()
    {
        BotLevel before = new BotLevel(), first = BotLevel.First, second = BotLevel.Second;
        foreach ((BotLevel easier, BotLevel harder) in new[] { (first, before), (before, second) })
        {
            Assert.Greater(easier.attackEvery.x, harder.attackEvery.x);
            Assert.Greater(easier.attackEvery.y, harder.attackEvery.y);
            Assert.Less(easier.burstChance, harder.burstChance);
            Assert.Less(easier.throwBreakChance, harder.throwBreakChance);
            Assert.Greater(easier.thinkEvery.x, harder.thinkEvery.x);
            Assert.Less(easier.powerChance, harder.powerChance);
        }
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
