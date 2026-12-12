using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// Command normals: forward + K is the villain's overhead (6M), a slow chop from above that hits an opponent who blocks
/// low. It only comes out of neutral, never in a chain, and nothing can be chained from it. Every other direction and
/// button is the attack it was before.
/// </summary>
public class CommandNormalTests : FightTestBase
{
    private const string Overhead = "6M";

    [UnityTest]
    public IEnumerator ForwardMedium_IsTheOverhead_EverythingElseStaysTheSame([Values(1, -1)] int facing)
    {
        Key forward = facing > 0 ? Key.D : Key.A, back = facing > 0 ? Key.A : Key.D;
        foreach ((string expected, Key[] keys) in new[]
        {
            (Overhead, new[] { forward, Key.K }),
            ("5M", new[] { back, Key.K }),
            ("5M", new[] { Key.K }),
            ("2M", new[] { Key.S, forward, Key.K }),
            ("5L", new[] { forward, Key.J }),
            ("5H", new[] { forward, Key.L }),
        })
        {
            yield return Place(OutOfRange, facing);
            string seen = "";
            Keys(keys);
            yield return NextAttack(s => seen = s);
            Assert.AreEqual(expected, seen, string.Join(" + ", keys));
        }
    }

    [UnityTest]
    public IEnumerator Overhead_HitsAnOpponentBlockingLow_NotOneBlockingStanding([Values("low", "standing")] string guard)
    {
        yield return Place(Close);
        ReleaseFoe();
        yield return Frames(2);
        // Away from the villain, low or standing.
        if (guard == "low") NetworkInput.TWO_DOWN_RIGHT_INPUT = true;
        else NetworkInput.TWO_RIGHT_INPUT = true;
        yield return Frames(4);
        if (guard == "low") Assert.AreEqual("Crouch", _foe.state, "He should be crouching");
        int health = _foe.health;
        Keys(Key.D, Key.K);
        int started = -1, contact = -1;
        string reaction = "";
        for (int i = 0; i < 60 && contact < 0; i++)
        {
            yield return null;
            if (i == 2) Keys();
            if (started < 0 && _me.animation == Overhead) started = Now;
            if (_foe.state is "Hurt" or "Block" or "BlockLow")
            {
                contact = Now;
                reaction = _foe.state;
            }
        }
        Assert.GreaterOrEqual(started, 0, "No overhead");
        Assert.GreaterOrEqual(contact, 0, "The overhead never reached him");
        Debug.Log($"[Overhead] against a {guard} guard: {reaction} after {contact - started} frames, damage {health - _foe.health}");
        if (guard == "low")
        {
            Assert.AreEqual("Hurt", reaction, "A low guard should not stop an overhead");
            Assert.AreEqual((int)(_me.attackNetwork.damage / _foe.playerStats.Defense), health - _foe.health, 1, "Damage");
        }
        else
        {
            Assert.AreEqual("Block", reaction, "A standing guard should stop it");
            Assert.AreEqual(health, _foe.health, "No damage through a block");
        }
        Assert.GreaterOrEqual(contact - started, 18, "An overhead should be slow enough to see coming");

        // Blocked, it leaves the villain open for a moment; on hit it gives him the first move.
        int meFree = -1, foeFree = -1;
        for (int i = 0; i < 120 && (meFree < 0 || foeFree < 0); i++)
        {
            yield return null;
            if (meFree < 0 && IsFree(_me)) meFree = i;
            if (foeFree < 0 && IsFree(_foe)) foeFree = i;
        }
        Debug.Log($"[Overhead] against a {guard} guard: villain free after {meFree}, opponent after {foeFree} frames");
        if (guard == "low") Assert.Greater(foeFree, meFree, "On hit the villain should be free first");
        else Assert.Greater(meFree, foeFree, "On block the opponent should be free first");
        ReleaseFoe();
    }

    [UnityTest]
    public IEnumerator InAChain_ForwardMedium_StaysTheStandingMedium()
    {
        yield return Place(Close);
        Keys(Key.J);
        yield return Until(() => _foe.state == "Hurt", "The light attack never hit", 30);
        Assert.AreEqual("5L", _me.animation);
        Keys(Key.D, Key.K);
        yield return Until(() => _me.animation != "5L", "No chain", 40);
        Keys();
        Assert.AreEqual("5M", _me.animation, "Forward + K in a chain should stay the standing medium");
    }

    [UnityTest]
    public IEnumerator NothingChainsFromTheOverhead()
    {
        yield return Place(Close);
        Assert.IsTrue(UppercutPower.Timing.TryRead(_me.playerStats._animation, Overhead, out UppercutPower.Timing timing), "No overhead animation");
        Keys(Key.D, Key.K);
        yield return Until(() => _me.animation == Overhead, "No overhead", 10);
        Keys();
        yield return Until(() => _foe.state == "Hurt", "The overhead never hit", 40);
        Key[] buttons = { Key.J, Key.K, Key.L };
        for (int i = 0; i < 120 && _me.state == "Attack"; i++)
        {
            Assert.AreEqual(Overhead, _me.animation, "Chained out of the overhead");
            // Pressed until shortly before it ends: a press that is still waiting then is an attack out of neutral.
            bool press = i % 2 == 0 && _me.animationFrames < timing.Total - FightTiming.EarlyPress - 2;
            Keys(press ? new[] { buttons[i / 2 % 3] } : new Key[0]);
            yield return null;
        }
        Keys();
        Assert.AreNotEqual("Attack", _me.state, "Still attacking after the overhead");
    }
}
