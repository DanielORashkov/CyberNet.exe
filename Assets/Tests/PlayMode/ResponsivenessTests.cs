using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// The player's buttons: every move starts in the next fight frame, and a press that comes a moment too early, while he
/// is still busy, starts its move as soon as he is free (FightTiming: EarlyPress, EarlyPower, EarlyJump).
/// </summary>
public class ResponsivenessTests : FightTestBase
{
    /// <summary>What he is still busy with when the next button is pressed.</summary>
    public enum Busy
    {
        LightMissed, MediumMissed, HeavyMissed, CrouchingMediumMissed, ThrowMissed, UppercutMissed, SuperUppercutMissed, Burst,
        HitByLight, HitByMedium, Blocking, GettingUp, Landing, Dashing,
    }

    /// <summary>The latest fight frame before he is free in which a press must still count: the first free one only lets him stand.</summary>
    private const int Earliest = FightTiming.EarlyPress - 1;

    // ---------------------------------------------------------------- right away

    [UnityTest]
    public IEnumerator EveryMove_StartsInTheNextFightFrame_WithItsOwnAnimation()
    {
        foreach ((Key key, string state, string animation) in new[]
        {
            (Key.J, "Attack", "5L"), (Key.K, "Attack", "5M"), (Key.L, "Attack", "5H"), (Key.I, "Grab", "Grab"), (Key.P, "PsychicBurst", "Shadowbreak"),
            (Key.W, "PreJump", "Crouch"), (Key.S, "Crouch", "Crouch"), (Key.D, "Walk", "WalkForward"), (Key.A, "Walk", "WalkBackward"),
        })
        {
            yield return Ready(FarAway);
            int pressed = Now;
            Keys(key);
            yield return null;
            Assert.AreEqual(pressed + 1, Now);
            Assert.AreEqual(state, _me.state, $"{key} should count in the very next fight frame");
            Assert.AreEqual(animation, _me.animation, $"{key}: his first frame shows another move");
            yield return null;
            Keys();
        }
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator ButtonsAndDirections_PressedTogether_GoTogether()
    {
        yield return Expect("Attack 5L", "forward and light", new[] { Key.D, Key.J });
        yield return Expect("Attack 5M", "back and medium", new[] { Key.A, Key.K });
        yield return Expect("Attack 2L", "down and light", new[] { Key.S, Key.J });
        yield return Expect("Attack 2M", "down and medium", new[] { Key.S, Key.K });
        yield return Expect("Attack 2H", "down and heavy", new[] { Key.S, Key.L });
        yield return Expect("Attack 2L", "down, light one frame later", new[] { Key.S, Key.J }, Hold(1, Key.S));
        yield return Expect("Attack 5L", "lets go of forward and presses light", new[] { Key.J }, Hold(10, Key.D));
        yield return Expect("Attack 5L", "lets go of down and presses light", new[] { Key.J }, Hold(10, Key.S));
        yield return Expect("Walk", "lets go of down, forward is still held", new[] { Key.D }, Hold(10, Key.D), Hold(3, Key.D, Key.S));
        yield return Expect("Harpoon", "forward and M", new[] { Key.D, Key.M });
        yield return Expect("Truck", "back and M", new[] { Key.A, Key.M });
        yield return Expect("Idle > Vines", "M alone (it waits 3 frames whether a direction still comes)", new[] { Key.M });
        yield return Expect("PreJump", "jumps out of a crouch", new[] { Key.W }, Hold(10, Key.S));
        yield return Expect("Dash > Idle > Attack 5L", "dashes and presses light at once", new[] { Key.J },
            Hold(2, Key.D), Hold(2), Hold(2, Key.D), Hold(1));
    }

    private IEnumerator Hold(int frames, params Key[] keys)
    {
        Keys(keys);
        for (int i = 0; i < frames; i++) yield return null;
    }

    /// <summary>What he does from the moment these keys are down.</summary>
    private IEnumerator Expect(string expected, string what, Key[] keys, params IEnumerator[] before)
    {
        yield return Ready(FarAway);
        foreach (IEnumerator hold in before) yield return hold;
        Keys(keys);
        string seen = "";
        for (int i = 0; i < 24; i++)
        {
            yield return null;
            if (i == 1) Keys();
            string now = _me.state == "Attack" ? $"Attack {_me.animation}" : _me.state;
            if (seen == "") seen = now;
            else if (!seen.EndsWith(now)) seen += $" > {now}";
        }
        StringAssert.StartsWith(expected, seen, what);
    }

    // ---------------------------------------------------------------- a moment too early

    [UnityTest, Timeout(600000)]
    public IEnumerator APressTooEarly_StartsTheAttack_AsSoonAsHeIsFree([Values] Busy busy)
    {
        yield return Get(busy);
        int start = Now;
        yield return Until(() => IsFree(_me), $"{busy} is over");
        int lasts = Now - start;
        // In the air the button is an air attack. Only one that is cut off by the landing comes out on the ground.
        int[] earlies = busy == Busy.Landing ? new[] { 1, 3 } : busy == Busy.Dashing ? new[] { 1, 5, Earliest, 13 } : new[] { 1, 5, Earliest };
        foreach (int early in earlies)
        {
            yield return Get(busy);
            int free = Now + lasts;
            while (Now < free - early - 1) yield return null;
            Keys(_held == Key.None ? new[] { Key.J } : new[] { _held, Key.J }); // counts in the next fight frame
            yield return Frames(2);
            Keys(_held == Key.None ? new Key[0] : new[] { _held });
            while (Now <= free) yield return null;
            if (busy == Busy.Landing && _me.state != "Attack") yield return null;
            Assert.AreEqual("Attack", _me.state, $"{busy}: light was pressed {early} frames too early and lost");
            Assert.AreEqual("5L", _me.animation, $"{busy}, {early} frames too early");
            Assert.LessOrEqual(_me.animationFrames, 1, $"{busy}, {early} frames too early");
            Keys();
            // One press is one attack.
            yield return Until(() => IsFree(_me), "the attack is over");
            for (int i = 0; i < 15; i++)
            {
                yield return null;
                Assert.AreEqual("Idle", _me.state, $"{busy}: one press attacked twice");
            }
        }
    }

    private Key _held;

    private IEnumerator Get(Busy busy)
    {
        bool near = busy is Busy.HitByLight or Busy.HitByMedium or Busy.Blocking or Busy.GettingUp;
        yield return Ready(near ? Close - 2f : FarAway);
        _held = Key.None;
        switch (busy)
        {
            case Busy.LightMissed: yield return Start("Attack", Key.J); break;
            case Busy.MediumMissed: yield return Start("Attack", Key.K); break;
            case Busy.HeavyMissed: yield return Start("Attack", Key.L); break;
            case Busy.CrouchingMediumMissed: yield return Start("Attack", Key.S, Key.K); break;
            case Busy.ThrowMissed: yield return Start("Grab", Key.I); break;
            case Busy.Burst: yield return Start("PsychicBurst", Key.P); break;
            case Busy.Landing: yield return Start("PreJump", Key.W); break;
            case Busy.UppercutMissed:
                Assert.IsTrue(Cast());
                break;
            case Busy.SuperUppercutMissed:
                Assert.IsTrue(CastSuperUppercut());
                break;
            case Busy.Dashing:
                yield return DoubleTap(Key.D);
                yield return Until(() => _me.state == "Dash", "dash", 5);
                break;
            case Busy.HitByLight:
                yield return FoePresses(on => NetworkInput.TWO_LIGHT_INPUT = on, () => _me.state == "Hurt");
                break;
            case Busy.HitByMedium:
                yield return FoePresses(on => NetworkInput.TWO_MEDIUM_INPUT = on, () => _me.state == "Hurt");
                break;
            case Busy.Blocking:
                _held = Key.A; // away from him
                yield return FoePresses(on => { NetworkInput.TWO_MEDIUM_INPUT = on; Keys(Key.A); }, () => _me.state == "Block");
                break;
            case Busy.GettingUp:
                yield return FoePresses(on => NetworkInput.TWO_GRAB_INPUT = on, () => _me.state == "Grabbed");
                break;
        }
    }

    private IEnumerator Start(string state, params Key[] keys)
    {
        Keys(keys);
        yield return null;
        Assert.AreEqual(state, _me.state);
        yield return null;
        Keys();
        yield return null;
    }

    private IEnumerator DoubleTap(Key key)
    {
        Keys(key);
        yield return Frames(2);
        Keys();
        yield return Frames(2);
        Keys(key);
        yield return Frames(2);
        Keys();
    }

    private IEnumerator FoePresses(Action<bool> press, Func<bool> until)
    {
        press(true);
        yield return Frames(3);
        press(false);
        yield return Until(until, "the opponent's attack", 60);
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator EveryMove_CanBePressedAMomentTooEarly()
    {
        yield return Start5M();
        int start = Now;
        yield return Until(() => IsFree(_me), "the medium attack is over");
        int lasts = Now - start;
        foreach ((string what, string state, string animation, Func<IEnumerator> press) in new (string, string, string, Func<IEnumerator>)[]
        {
            ("light", "Attack", "5L", () => Hold(2, Key.J)),
            ("medium", "Attack", "5M", () => Hold(2, Key.K)),
            ("heavy", "Attack", "5H", () => Hold(2, Key.L)),
            ("down + medium", "Attack", "2M", () => Hold(2, Key.S, Key.K)),
            ("throw", "Grab", "Grab", () => Hold(2, Key.I)),
            ("burst", "PsychicBurst", "Shadowbreak", () => Hold(2, Key.P)),
            ("jump", "PreJump", "Crouch", () => Hold(2, Key.W)),
            ("dash", "Dash", "Dash", () => DoubleTap(Key.D)),
        })
        {
            yield return Start5M();
            int free = Now + lasts;
            while (Now < free - 7) yield return null;
            yield return press();
            Keys();
            while (Now <= free) yield return null;
            Assert.AreEqual(state, _me.state, $"{what} was pressed a moment too early and lost");
            Assert.AreEqual(animation, _me.animation, what);
        }
    }

    private IEnumerator Start5M()
    {
        yield return Ready(FarAway);
        yield return Start("Attack", Key.K);
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator APower_PressedAMomentTooEarly_GoesOff_InsteadOfTheNormalAttack()
    {
        yield return Start5M();
        int start = Now;
        yield return Until(() => IsFree(_me), "the medium attack is over");
        int lasts = Now - start;
        foreach ((string what, Key button, Key[] motion, int meter, string animation) in new[]
        {
            ("Uppercut", Key.L, new[] { Key.S, Key.D }, 0, Attack),
            ("super Uppercut", Key.O, new[] { Key.S, Key.D }, _uppercut.SuperCost, SuperAttack),
            ("Fireball", Key.J, new[] { Key.S, Key.A }, 0, null),
            ("super Fireball", Key.O, new[] { Key.S, Key.A }, SuperFireball.SuperCost, null),
        })
        {
            yield return Start5M();
            _me.arcanaGauge = meter;
            int free = Now + lasts;
            while (Now < free - 10) yield return null;
            Keys(motion[0]);
            yield return Frames(2);
            Keys(motion[0], motion[1]);
            yield return Frames(2);
            Keys(motion[1], button);
            yield return Frames(2);
            Keys();
            Assert.Less(Now, free, "Should be too early");
            Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<Fireball>(), "He is still busy");
            Assert.AreEqual("5M", _me.animation, "He is still busy");
            while (Now <= free) yield return null;
            if (animation != null) Assert.AreEqual(animation, _me.animation, $"{what}: lost");
            else Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<Fireball>(), $"{what}: lost");
            Assert.AreEqual(0, _me.arcanaGauge, $"{what}: meter");
            for (int i = 0; i < 12; i++)
            {
                if (animation == null) Assert.AreNotEqual("Attack", _me.state, $"{what}: the button is a normal attack as well");
                else Assert.AreEqual(animation, _me.animation, what);
                yield return null;
            }
        }
    }

    [UnityTest]
    public IEnumerator APressFromLongAgo_IsForgotten()
    {
        yield return Ready(FarAway);
        yield return Start("Attack", Key.L);
        yield return Frames(20);
        Keys(Key.J);
        yield return Frames(3);
        Keys();
        yield return Until(() => IsFree(_me), "the heavy attack is over");
        for (int i = 0; i < 30; i++)
        {
            Assert.AreEqual("Idle", _me.state, "A press from half a second ago must not come out now");
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator APressDuringThePause_IsForTheMenu()
    {
        yield return Ready(FarAway);
        Time.timeScale = 0f;
        try
        {
            yield return Frames(3);
            Keys(Key.J);
            yield return Frames(3);
            Keys();
            yield return Frames(3);
        }
        finally { Time.timeScale = 1f; }
        for (int i = 0; i < 20; i++)
        {
            yield return null;
            Assert.AreEqual("Idle", _me.state, "Attacks with a press from the pause menu");
        }
    }

    /// <summary>The same early press that helps the player must not make the CPU stronger.</summary>
    [UnityTest]
    public IEnumerator TheCpu_GetsNoHelpWithItsButtons()
    {
        yield return Ready(FarAway);
        Assert.IsTrue(_foe.isAi);
        NetworkInput.TWO_LIGHT_INPUT = true;
        yield return Frames(3);
        NetworkInput.TWO_LIGHT_INPUT = false;
        int start = Now;
        yield return Until(() => _foe.state == "Idle", "his attack is over");
        int lasts = Now - start;
        yield return Frames(20);
        NetworkInput.TWO_LIGHT_INPUT = true;
        yield return Frames(3);
        NetworkInput.TWO_LIGHT_INPUT = false;
        yield return Frames(lasts - 5);
        Assert.AreEqual("Attack", _foe.state);
        NetworkInput.TWO_LIGHT_INPUT = true;
        yield return Frames(2);
        NetworkInput.TWO_LIGHT_INPUT = false;
        yield return Until(() => _foe.state == "Idle", "his attack is over");
        for (int i = 0; i < 20; i++)
        {
            Assert.AreEqual("Idle", _foe.state, "The CPU got its early press as well");
            yield return null;
        }
    }

    // ---------------------------------------------------------------- mashing and chaining

    [UnityTest, Timeout(300000)]
    public IEnumerator Mashing_AttacksWithoutAPause([Values(2, 3, 4, 5)] int held)
    {
        yield return Ready(FarAway);
        int attacks = 0, between = 0, longest = 0, lastFrame = 0;
        bool attacking = false;
        for (int i = 0; i < 240; i++)
        {
            if (i % (2 * held) == 0) Keys(Key.J);
            else if (i % (2 * held) == held) Keys();
            yield return null;
            if (_me.state == "Attack")
            {
                if (!attacking || _me.animationFrames < lastFrame) attacks++;
                between = 0;
            }
            else if (attacks > 0) longest = Mathf.Max(longest, ++between);
            attacking = _me.state == "Attack";
            lastFrame = _me.animationFrames;
        }
        Keys();
        Assert.AreEqual(1, longest, "Frames he just stands there between two attacks");
        Assert.AreEqual(11, attacks, "Light attacks of 21 frames in 240");
    }

    /// <summary>On a hit an attack goes over into a stronger one, wherever the next button comes during it.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator OnHit_AttacksChain_WheneverTheNextButtonIsPressed()
    {
        foreach (int later in new[] { 1, 4, 8, 12, 16 })
            foreach ((string chain, Key button, bool crouching) in new[] { ("5L > 5M", Key.K, false), ("5L > 5H", Key.L, false), ("2L > 2M", Key.K, true) })
            {
                Key[] Together(params Key[] keys) => crouching ? new System.Collections.Generic.List<Key>(keys) { Key.S }.ToArray() : keys;
                yield return Ready(Close);
                yield return Hold(Mathf.Min(2, later), Together(Key.J));
                yield return Hold(later - Mathf.Min(2, later), Together());
                Keys(Together(button));
                string seen = _me.animation;
                for (int i = 0; i < 40; i++)
                {
                    yield return null;
                    if (i == 2) Keys(Together());
                    if (!seen.EndsWith(_me.animation)) seen += $" > {_me.animation}";
                }
                Keys();
                StringAssert.Contains(chain, seen, $"{button} {later} frames after the first one");
                yield return Until(() => IsFree(_me) && IsFree(_foe), "both free");
            }
    }
}
