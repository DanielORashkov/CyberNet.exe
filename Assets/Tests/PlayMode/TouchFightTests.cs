using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;

/// <summary>
/// The fight played with two thumbs on a phone: every move there is, two and more fingers at once, and the same fight,
/// frame by frame, as with the keyboard. And whatever happens to a finger, no button stays down.
/// </summary>
public class TouchFightTests : FightTestBase
{
    private Fingers _fingers;
    private TouchPage.Info _page;
    private int _oldFrameRate, _oldSync;
    private readonly List<(PowerItem item, AttackButton button)> _powers = new List<(PowerItem, AttackButton)>();

    private static TouchControls Controls => TouchControls.Instance;

    [UnitySetUp]
    public IEnumerator TakeThePhone()
    {
        _page = Phones.Named("iPhone on its side");
        TouchPage.Override = () => _page;
        _fingers = new Fingers();
        Controls.Use(true);
        _powers.Clear();
        _user.OnPowerUsed += Remember;
        // As fast as this computer can: every drawn frame is one fight frame, however long it takes (OneFightFramePerDrawnFrame).
        _oldFrameRate = Application.targetFrameRate;
        _oldSync = QualitySettings.vSyncCount;
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        yield return Frames(3);
        Assert.AreEqual(TouchScene.Fight, Controls.Scene, "The controls of the fight should be shown");
    }

    [UnityTearDown]
    public IEnumerator PutThePhoneAway()
    {
        _fingers.Remove();
        yield return null;
        if (_user != null) _user.OnPowerUsed -= Remember;
        Controls.Use(false);
        TouchPage.Override = null;
        Time.timeScale = 1f;
        Application.targetFrameRate = _oldFrameRate;
        QualitySettings.vSyncCount = _oldSync;
    }

    private void Remember(PowerItem item, AttackButton button) => _powers.Add((item, button));

    // ---------------------------------------------------------------- every move

    [UnityTest, Timeout(300000)]
    public IEnumerator EveryNormal_StartsInTheNextFightFrame()
    {
        foreach ((string move, int direction, TouchButton button) in new[]
        {
            ("5L", 5, TouchButton.Light), ("5M", 5, TouchButton.Medium), ("5H", 5, TouchButton.Heavy),
            ("2L", 2, TouchButton.Light), ("2M", 2, TouchButton.Medium), ("2H", 2, TouchButton.Heavy),
            ("2L", 1, TouchButton.Light), ("2M", 3, TouchButton.Medium), ("2H", 1, TouchButton.Heavy),
            ("6M", 6, TouchButton.Medium), ("5M", 4, TouchButton.Medium), ("5L", 6, TouchButton.Light), ("5H", 6, TouchButton.Heavy),
            ("Grab", 5, TouchButton.Grab), ("Grab", 6, TouchButton.Grab),
            // Without the meter, or without a motion, the super button is the heavy attack.
            ("5H", 5, TouchButton.Super), ("2H", 2, TouchButton.Super),
        })
        {
            yield return Ready(FarAway);
            string what = $"{button} with the stick at {direction}";
            int pressed = Now;
            _fingers.Stick(direction);
            _fingers.Down(2, button);
            yield return null;
            Assert.AreEqual(pressed + 1, Now);
            Assert.AreEqual(move, _me.animation, $"{what}: the wrong move, or not in the next fight frame ({_me.state})");
            Assert.AreEqual(move == "Grab" ? "Grab" : "Attack", _me.state, what);
            yield return Frames(3);
            _fingers.AllUp();
            yield return Until(() => IsFree(_me), $"{what} is over");
        }
        Assert.IsEmpty(_powers, "None of these is a power");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator EveryAirAttack_InEveryJump()
    {
        foreach ((string move, TouchButton button) in new[] { ("JL", TouchButton.Light), ("JM", TouchButton.Medium), ("JH", TouchButton.Heavy) })
            foreach (int direction in new[] { 8, 9, 7 })
            {
                yield return Ready(FarAway);
                float x = (float)_me.position.x;
                _fingers.Stick(direction);
                yield return Until(() => _me.state.StartsWith("Jump"), $"No jump to {direction}", 20);
                _fingers.Stick(5);
                yield return Frames(4);
                _fingers.Down(2, button);
                yield return null;
                Assert.AreEqual(move, _me.animation, $"{button} in a jump to {direction}");
                Assert.IsTrue(_me.isAir);
                yield return Frames(2);
                _fingers.Up(2);
                yield return Until(() => _me.state == "Idle", $"{move} lands");
                float moved = (float)_me.position.x - x;
                Assert.IsTrue(direction == 8 ? Mathf.Abs(moved) < 1f : direction == 9 ? moved > 10f : moved < -10f, $"A jump to {direction} moved him {moved}");
            }
    }

    /// <summary>
    /// Down, diagonal, to the side, and a button: with the thumb rolling at different speeds, and to both sides. (The uppercut
    /// is on HEAVY and SUPER; with the other two buttons the motion gives the normal attack, like on the keyboard.)
    /// </summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator EveryPower_WithAQuarterCircle([Values(1, 3, 5)] int framesPerStep, [Values(1, -1)] int facing)
    {
        PowerItem fireball = SuperFireball;
        foreach ((PowerItem power, TouchButton button, AttackButton expected, string move) in new[]
        {
            (fireball, TouchButton.Light, AttackButton.Light, ""),
            (fireball, TouchButton.Medium, AttackButton.Medium, ""),
            (fireball, TouchButton.Heavy, AttackButton.Heavy, ""),
            (fireball, TouchButton.Super, AttackButton.MediumHeavy, ""),
            (null, TouchButton.Light, AttackButton.Light, "5L"),
            (null, TouchButton.Medium, AttackButton.Medium, "6M"),
            (_uppercut, TouchButton.Heavy, AttackButton.Heavy, "6H"),
            (_uppercut, TouchButton.Super, AttackButton.MediumHeavy, "8H"),
        })
        {
            yield return ReadyForPowers(FarAway, facing);
            string what = $"{(power != null ? power.DisplayName : move)} with {button}";
            _me.arcanaGauge = _me.playerStats.Arcana;
            int full = _me.arcanaGauge, cost = power != null ? power.MeterCostFor(expected) : 0;
            Assert.AreEqual(expected == AttackButton.MediumHeavy, cost > 0, $"{what}: only the super costs meter");

            bool toTheRight = power != fireball == (facing > 0);
            foreach (int direction in toTheRight ? new[] { 2, 3, 6 } : new[] { 2, 1, 4 })
            {
                _fingers.Stick(direction);
                yield return Frames(framesPerStep);
            }
            Assert.IsTrue(_user.MotionJustDone, $"{what}: the quarter circle was not seen, so the stick's rim would not light up");
            _fingers.Down(2, button);
            yield return null;
            Assert.AreEqual(power != null ? 1 : 0, _powers.Count, $"{what}: it should go off right away, once");
            if (power != null) Assert.AreEqual((power, expected), _powers[0], what);
            Assert.AreEqual(full - cost, _me.arcanaGauge, $"{what}: meter");
            if (move != "") Assert.AreEqual(move, _me.animation, what);
            else yield return Until(() => FireballCount > 0, $"{what}: no fireball", 40);
            yield return Frames(4);
            _fingers.AllUp();
            Assert.AreEqual(power != null ? 1 : 0, _powers.Count, $"{what}: one press, one power");
        }
    }

    /// <summary>
    /// Out of a crouch held for long the motion has to begin with down again. A thumb would have to leave the glass for that,
    /// so rolling off quickly counts as well.
    /// </summary>
    [UnityTest]
    public IEnumerator PowersOutOfAHeldCrouch_ByRollingOffIt([Values(1, -1)] int facing)
    {
        foreach (bool uppercut in new[] { true, false })
        {
            yield return ReadyForPowers(FarAway, facing);
            _fingers.Stick(2);
            yield return Frames(60);
            Assert.AreEqual("Crouch", _me.state);
            foreach (int direction in uppercut == (facing > 0) ? new[] { 3, 6 } : new[] { 1, 4 })
            {
                _fingers.Stick(direction);
                yield return Frames(2);
            }
            _fingers.Down(2, TouchButton.Heavy);
            yield return null;
            Assert.AreEqual(1, _powers.Count, uppercut ? "The uppercut" : "The fireball");
            Assert.AreEqual(uppercut ? (PowerItem)_uppercut : SuperFireball, _powers[0].item);
            yield return Frames(3);
            _fingers.AllUp();
        }
    }

    [UnityTest]
    public IEnumerator Burst_FromStanding_AndOutOfAHit()
    {
        yield return Ready(FarAway);
        _fingers.Down(2, TouchButton.Burst);
        yield return null;
        Assert.AreEqual(PsychicBurstState.MoveName, _me.state, "Burst from standing");
        _fingers.Up(2);
        yield return Until(() => _me.state == "Idle", "The burst is over");

        yield return Ready(Close);
        ExternalHits.Queue(_me, SuperFireball.HitFor(_foe.playerStats, AttackButton.Light), _me.position);
        yield return Until(() => _me.state.StartsWith("Hurt"), "He was never hit", 10);
        yield return Frames(3);
        _fingers.Down(2, TouchButton.Burst);
        yield return Frames(2);
        Assert.AreEqual(PsychicBurstState.MoveName, _me.state, "Burst out of a hit");
        _fingers.Up(2);
        yield return Until(() => _me.state == "Idle", "The burst is over");

        yield return Ready(FarAway);
        _me.shadowGauge = GameSimulation.maxShadowGauge / 2;
        _fingers.Down(2, TouchButton.Burst);
        yield return Frames(3);
        Assert.AreEqual("Idle", _me.state, "Without a full gauge there is no burst");
    }

    /// <summary>The button AI: the harpoon. It is dark when he can't pay for it, and pressing it then only says so.</summary>
    [UnityTest]
    public IEnumerator Harpoon_WithItsOwnButton()
    {
        HarpoonPower harpoon = null;
        foreach (PowerItem item in _user.Inventory.Items) harpoon = item as HarpoonPower ?? harpoon;
        yield return ReadyForPowers(FarAway, 1);
        TMPro.TextMeshProUGUI label = null;
        foreach (TMPro.TextMeshProUGUI text in Controls.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
            if (text.text == "AI") label = text;
        Assert.IsNotNull(label, "No button says AI");
        Color on = label.color;
        int health = _me.health;
        _fingers.Down(2, TouchButton.Harpoon);
        yield return Frames(4);
        _fingers.Up(2);
        Assert.AreEqual("Idle", _me.state, "Without the stick the button does nothing");
        Assert.AreEqual(health, _me.health);
        yield return Frames(2);
        _fingers.Stick(6);
        _fingers.Down(2, TouchButton.Harpoon);
        yield return null;
        Assert.AreEqual(HarpoonState.Name, _me.state, "The harpoon, in the next fight frame");
        Assert.AreEqual(health - harpoon.CostAt(health), _me.health);
        Assert.AreEqual(((PowerItem)harpoon, AttackButton.Harpoon), _powers[0]);
        _fingers.AllUp();
        yield return Until(() => _foe.state == HookedState.Name, "Hooked");
        yield return Until(() => _me.state == "Idle" && _foe.state == "Idle", "Both stand again");

        yield return ReadyForPowers(FarAway, 1);
        _me.health = _me.healthRecoverable = 1;
        string why = null;
        _user.OnPowerRefused += (_, reason) => why = reason;
        yield return Frames(2);
        Assert.AreNotEqual(on, label.color, "The button should be dark");
        _fingers.Stick(6);
        _fingers.Down(2, TouchButton.Harpoon);
        yield return Frames(2);
        _fingers.AllUp();
        Assert.AreNotEqual(HarpoonState.Name, _me.state);
        Assert.AreEqual(HarpoonPower.NotEnoughHealth, why);
        Assert.IsEmpty(_powers);
    }

    [UnityTest]
    public IEnumerator Throw_CatchesHim()
    {
        yield return Ready(Close);
        _fingers.Down(2, TouchButton.Grab);
        yield return Frames(3);
        _fingers.Up(2);
        yield return Until(() => _me.state == "Throw", "The grab never turned into a throw", 30);
        yield return Until(() => _me.state == "Idle", "The throw is over");
    }

    [UnityTest]
    public IEnumerator WalksCrouchesAndBlocks_WhileTheThumbHolds()
    {
        foreach ((int direction, string state, string animation) in new[]
        {
            (6, "Walk", "WalkForward"), (4, "Walk", "WalkBackward"), (2, "Crouch", "Crouch"), (1, "Crouch", "Crouch"), (3, "Crouch", "Crouch"),
        })
        {
            yield return Ready(FarAway);
            _fingers.Stick(direction);
            for (int i = 0; i < 25; i++)
            {
                yield return null;
                Assert.AreEqual(state, _me.state, $"Stick at {direction}, frame {i}");
                Assert.AreEqual(animation, _me.animation, $"Stick at {direction}, frame {i}");
            }
            _fingers.Stick(5);
            yield return Frames(2);
            Assert.AreEqual("Idle", _me.state, $"He should stop when the thumb leaves the stick ({direction})");
        }

        // Back = block, down-back = block low.
        foreach ((int direction, string guard) in new[] { (4, "Block"), (1, "BlockLow") })
        {
            yield return Ready(Close);
            _fingers.Stick(direction);
            yield return Frames(3);
            int health = _me.health;
            ExternalHits.Queue(_me, SuperFireball.HitFor(_foe.playerStats, AttackButton.Light), _me.position);
            yield return Until(() => _me.state != "Walk" && _me.state != "Crouch", $"Nothing hit him at {direction}", 10);
            Assert.AreEqual(guard, _me.state, $"Stick at {direction} should block");
            Assert.AreEqual(health, _me.health, "A blocked hit does no damage");
            _fingers.Stick(5);
        }
    }

    // ---------------------------------------------------------------- several fingers

    [UnityTest]
    public IEnumerator TwoButtonsAtOnce_AreTheirTwoButtons()
    {
        foreach ((TouchButton one, TouchButton two, AttackButton together, int[] motion, string state) in new[]
        {
            (TouchButton.Medium, TouchButton.Heavy, AttackButton.MediumHeavy, new[] { 2, 3, 6 }, "Attack"),
            // Not a boosted fireball: that has no input. The plain medium one, and the light attack does not come out as well.
            (TouchButton.Light, TouchButton.Medium, AttackButton.Medium, new[] { 2, 1, 4 }, "Walk"),
        })
        {
            yield return ReadyForPowers(FarAway, 1);
            _me.arcanaGauge = _me.playerStats.Arcana;
            foreach (int direction in motion)
            {
                _fingers.Stick(direction);
                yield return Frames(2);
            }
            _fingers.Down(2, one);
            _fingers.Down(3, two);
            yield return null;
            Assert.AreEqual(1, _powers.Count, $"{one} and {two} with a motion");
            Assert.AreEqual(together, _powers[0].button, $"{one} and {two} at once");
            Assert.AreEqual(state, _me.state, $"{one} and {two} at once");
            _fingers.AllUp();
        }
    }

    [UnityTest]
    public IEnumerator TheThumbKeepsItsDirection_WhateverTheOtherFingersDo()
    {
        yield return Ready(FarAway);
        _fingers.Stick(4);
        yield return Frames(3);
        // A whole hand of buttons, down and up in every order.
        int next = 2;
        foreach (TouchButton button in new[] { TouchButton.Light, TouchButton.Heavy, TouchButton.Grab, TouchButton.Medium, TouchButton.Super })
        {
            _fingers.Down(next, button);
            yield return Frames(2);
            Assert.IsTrue(Down(Key.A), $"{button} took the stick away");
            Assert.IsTrue(Controls.IsPressed(button), $"{button} is not pressed");
            Assert.AreEqual(4, Controls.Stick.Direction);
            if (next > 3) _fingers.Up(next - 2);
            next++;
            yield return null;
            Assert.IsTrue(Down(Key.A));
        }
        // And the other way round: the buttons stay down while the thumb moves and leaves.
        _fingers.Stick(3);
        yield return null;
        Assert.IsTrue(Down(Key.S) && Down(Key.D) && !Down(Key.A));
        _fingers.Stick(5);
        yield return null;
        Assert.IsFalse(Down(Key.S) || Down(Key.D));
        Assert.IsTrue(Controls.IsPressed(TouchButton.Medium) && Controls.IsPressed(TouchButton.Super), "The thumb took the buttons with it");
        Assert.IsTrue(Down(Key.K) && Down(Key.O));
        _fingers.AllUp();
        yield return null;
        AssertNothingHeld("All fingers are up");
    }

    [UnityTest]
    public IEnumerator AttacksWithAHeldDirection_AgainAndAgain()
    {
        yield return Ready(FarAway);
        _fingers.Stick(2);
        yield return Frames(3);
        for (int i = 0; i < 3; i++)
        {
            _fingers.Down(2, TouchButton.Light);
            yield return null;
            Assert.AreEqual("2L", _me.animation, $"Crouching light {i + 1}");
            _fingers.Up(2);
            yield return Until(() => _me.state == "Crouch", "Back to crouching: the thumb still holds the stick");
        }
    }

    // ---------------------------------------------------------------- dashes

    [UnityTest]
    public IEnumerator TwoFlicks_Dash_AndHoldingOn_Runs()
    {
        foreach ((int direction, int gap) in new[] { (6, 4), (6, 9), (4, 4), (4, 9) })
        {
            yield return Ready(FarAway);
            yield return Flick(direction, gap);
            yield return Until(() => _me.state is "Dash" or "DashBack", $"Two flicks to {direction} with {gap} frames between them", 4);
            _fingers.Stick(5);
            yield return Until(() => _me.state == "Idle", "The dash is over");
        }
        yield return Ready(FarAway);
        yield return Flick(6, 4);
        yield return Until(() => _me.state == "Run", "Holding on after the second flick should run", 40);
        _fingers.Stick(5);
        yield return Until(() => _me.state == "Idle", "He runs until the thumb leaves");
    }

    /// <summary>Two taps this many frames apart, from the first press to the second. The second one is held.</summary>
    private IEnumerator Flick(int direction, int apart)
    {
        _fingers.Stick(direction);
        yield return Frames(2);
        _fingers.Stick(5);
        yield return Frames(apart - 2);
        _fingers.Stick(direction);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SlowFlicks_StillDash_ForAThumb_ButNotForever()
    {
        foreach ((int apart, bool dashes) in new[]
        {
            (PlayerController.DashTime, true), (PlayerController.DashTime + 1, true), (TouchControls.SlowDashTime, true), (TouchControls.SlowDashTime + 1, false),
        })
        {
            yield return Ready(FarAway);
            yield return Flick(6, apart);
            bool dashed = false;
            for (int i = 0; i < 4; i++)
            {
                dashed |= _me.state == "Dash";
                yield return null;
            }
            Assert.AreEqual(dashes, dashed, $"Two flicks {apart} frames apart");
            _fingers.Stick(5);
            yield return Until(() => _me.state == "Idle", "He stops");
        }

        // The keyboard has the time it always had.
        yield return Ready(FarAway);
        Controls.Use(false);
        yield return null;
        Keys(Key.D);
        yield return Frames(2);
        Keys();
        yield return Frames(PlayerController.DashTime + 1 - 2);
        Keys(Key.D);
        for (int i = 0; i < 4; i++)
        {
            yield return null;
            Assert.AreNotEqual("Dash", _me.state, "On the keyboard, two taps this far apart are no dash");
        }
        Keys();
    }

    // ---------------------------------------------------------------- the same fight

    private struct Step
    {
        public int frames, direction;
        public TouchButton[] buttons;
    }

    private static Step Hold(int frames, int direction, params TouchButton[] buttons) => new Step { frames = frames, direction = direction, buttons = buttons };

    private static readonly (string name, float distance, bool meter, Step[] steps)[] Fights =
    {
        ("a chain of attacks", Close, false, new[]
        {
            Hold(2, 5, TouchButton.Light), Hold(8, 5), Hold(2, 2, TouchButton.Medium), Hold(12, 5), Hold(2, 5, TouchButton.Heavy), Hold(60, 5),
        }),
        ("a jump attack, then a sweep", 60f, false, new[]
        {
            Hold(3, 9), Hold(20, 5), Hold(3, 5, TouchButton.Heavy), Hold(16, 5), Hold(3, 2, TouchButton.Heavy), Hold(50, 5),
        }),
        ("a fireball", FarAway, false, new[] { Hold(3, 2), Hold(2, 1), Hold(3, 4), Hold(3, 4, TouchButton.Heavy), Hold(70, 5) }),
        ("a super uppercut", Close, true, new[] { Hold(3, 2), Hold(2, 3), Hold(2, 6), Hold(3, 6, TouchButton.Super), Hold(80, 5) }),
        ("a fireball with two buttons at once", FarAway, true, new[] { Hold(3, 2), Hold(2, 1), Hold(3, 4), Hold(3, 4, TouchButton.Light, TouchButton.Medium), Hold(70, 5) }),
        ("a dash and a throw", 60f, false, new[] { Hold(3, 6), Hold(3, 5), Hold(3, 6), Hold(22, 5), Hold(3, 5, TouchButton.Grab), Hold(90, 5) }),
        ("an overhead out of a walk back", 40f, false, new[] { Hold(12, 4), Hold(3, 6, TouchButton.Medium), Hold(50, 6), Hold(10, 5) }),
        ("a back dash and a burst", Close, false, new[] { Hold(3, 4), Hold(3, 5), Hold(3, 4), Hold(25, 1), Hold(3, 1, TouchButton.Burst), Hold(60, 5) }),
        ("a harpoon and a hit", FarAway, false, new[] { Hold(6, 6), Hold(3, 6, TouchButton.Harpoon), Hold(68, 5), Hold(3, 5, TouchButton.Medium), Hold(60, 5) }),
        ("a press too early", FarAway, false, new[] { Hold(2, 5, TouchButton.Heavy), Hold(22, 5), Hold(2, 5, TouchButton.Light), Hold(3, 5), Hold(2, 5, TouchButton.Medium), Hold(50, 5) }),
    };

    /// <summary>
    /// The same presses in the same fight frames, once with keys and once with fingers: he does the same, frame by frame, down
    /// to where he stands, what it costs and what it does to the opponent.
    /// </summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator FingersAndKeys_PlayTheSameFight_FrameByFrame([NUnit.Framework.Range(0, 9)] int fight)
    {
        (string name, float distance, bool meter, Step[] steps) = Fights[fight];
        var keys = new List<string>();
        var fingers = new List<string>();
        yield return Play(distance, meter, steps, keys, touch: false);
        yield return Play(distance, meter, steps, fingers, touch: true);
        Assert.AreEqual(keys.Count, fingers.Count);
        string moves = "";
        for (int i = 0; i < keys.Count; i++)
        {
            Assert.AreEqual(keys[i], fingers[i], $"{name}, frame {i}");
            string move = keys[i].Split(' ')[1];
            if (!moves.EndsWith(move)) moves += " " + move;
        }
        Debug.Log($"[Touch] {name}: {keys.Count} frames the same as with the keyboard:{moves}");
        Assert.Greater(moves.Split(' ').Length, 2, "Nothing happened in this fight");
    }

    private IEnumerator Play(float distance, bool meter, Step[] steps, List<string> seen, bool touch)
    {
        Controls.Use(touch);
        yield return ReadyForPowers(distance, 1);
        Assert.AreEqual(touch, TouchControls.InUse);
        if (meter) _me.arcanaGauge = _me.playerStats.Arcana;
        foreach (Step step in steps)
        {
            if (touch) HoldFingers(step);
            else HoldKeys(step);
            for (int i = 0; i < step.frames; i++)
            {
                yield return null;
                seen.Add($"{_me.state} {_me.animation} {_me.animationFrames} at {(float)_me.position.x:0.000} {(float)_me.position.y:0.000} meter {_me.arcanaGauge} burst {_me.shadowGauge} " +
                         $"fireballs {FireballCount} foe {_foe.state} {_foe.animation} {_foe.health} at {(float)_foe.position.x:0.000} {(float)_foe.position.y:0.000}");
            }
        }
    }

    private void HoldKeys(Step step)
    {
        var keys = new List<Key>();
        int x = (step.direction - 1) % 3 - 1, y = (step.direction - 1) / 3 - 1;
        if (x != 0) keys.Add(x < 0 ? Key.A : Key.D);
        if (y != 0) keys.Add(y < 0 ? Key.S : Key.W);
        foreach (TouchButton button in step.buttons) keys.Add(TouchKeys.KeyOf(button));
        Keys(keys.ToArray());
    }

    private void HoldFingers(Step step)
    {
        _fingers.Stick(step.direction);
        foreach (TouchButton button in Controls.Layout.Buttons.Keys)
        {
            int finger = 10 + (int)button;
            bool wanted = System.Array.IndexOf(step.buttons, button) >= 0;
            if (wanted && !_fingers.IsDown(finger)) _fingers.Down(finger, button);
            else if (!wanted && _fingers.IsDown(finger)) _fingers.Up(finger);
        }
    }

    /// <summary>Ready, with every power's cooldown over.</summary>
    private IEnumerator ReadyForPowers(float distance, int facing)
    {
        GameSimulation.Timer = GameSimulation._timerMax;
        yield return Place(distance, facing);
        yield return Until(() =>
        {
            foreach (PowerItem item in _user.Inventory.Items)
                if (_user.CooldownLeft(item, Time.time) > 0f) return false;
            return true;
        }, "Cooldowns");
        _me.shadowGauge = _foe.shadowGauge = GameSimulation.maxShadowGauge;
        _me.arcanaGauge = 0;
        _foe.hookGuard = 0; // a harpoon can catch him again
        yield return Frames(10);
        _powers.Clear();
    }

    // ---------------------------------------------------------------- the picture

    /// <summary>
    /// What the layout promises is what the fight's camera shows: the feet stand on FloorLine, right above the controls, both
    /// fighters are in the picture, and one who jumps stays below the bars.
    /// </summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator ThePicture_IsWhereTheLayoutSays_OnEveryPhone()
    {
        Camera stage = null;
        foreach (Camera camera in Camera.allCameras)
            if (camera.name == "Stage_camera") stage = camera;
        Assert.IsNotNull(stage, "The fight's camera");
        Vector2 OnTheScreen(float x, float y)
        {
            // As the phone would show it: only the height of the picture is the same for every width.
            Vector3 seen = stage.transform.InverseTransformPoint(new Vector3(x, y, 0f));
            float perUnit = Controls.Page.height * 0.5f / (Mathf.Tan(stage.fieldOfView * 0.5f * Mathf.Deg2Rad) * seen.z);
            return new Vector2(Controls.Page.width * 0.5f + seen.x * perUnit, Controls.Page.height * 0.5f + seen.y * perUnit);
        }

        float ground = (float)DemonicsPhysics.GROUND_POINT;
        yield return Ready(FarAway);
        foreach ((string phone, TouchPage.Info info) in Phones.All)
        {
            GameSimulation.Timer = GameSimulation._timerMax;
            _page = info;
            yield return Frames(2);
            if (Time.timeScale == 0f) GameplayManager.Instance.PlayerOne.PlayerUI.PauseMenu.ClosePause(); // the phone was turned
            foreach ((string what, float half, float middle) in new[] { ("close", 14f, 0f), ("far apart", 100f, 0f), ("in the corner", 14f, 90f) })
            {
                _me.position = new DemonVector2((DemonFloat)(middle - half), DemonicsPhysics.GROUND_POINT);
                _foe.position = new DemonVector2((DemonFloat)(middle + half), DemonicsPhysics.GROUND_POINT);
                yield return Frames(120); // the picture comes to rest
                TouchLayout layout = Controls.Layout;
                string where = $"{phone}, {what}";
                Vector2 one = OnTheScreen(middle - half, ground), two = OnTheScreen(middle + half, ground);
                Assert.AreEqual(layout.FloorLine, one.y, 1.5f, $"{where}: his feet should be right above the controls");
                Assert.AreEqual(layout.FloorLine, two.y, 1.5f, $"{where}: the other one's feet");
                Assert.GreaterOrEqual(one.x, 12f, $"{where}: he is cut off");
                Assert.LessOrEqual(two.x, info.width - 12f, $"{where}: the other one is cut off");
                float highest = OnTheScreen(middle, ground + 73f).y;
                Assert.LessOrEqual(highest, layout.BarsBottom + 1f, $"{where}: his head is behind the bars in a jump");
            }
        }
    }

    // ---------------------------------------------------------------- nothing gets stuck

    public enum Gone { SlidOff, LiftedElsewhere, Cancelled, WindowLostFocus, FingersLost, NoFingersLeft, TabHidden, Turned, Resized }

    [UnityTest]
    public IEnumerator NoButtonStaysDown([Values] Gone how)
    {
        yield return Ready(FarAway);
        _fingers.Stick(6);
        _fingers.Down(2, TouchButton.Heavy);
        _fingers.Down(3, TouchButton.Light);
        yield return Frames(2);
        Assert.IsTrue(Down(Key.D) && Down(Key.L) && Down(Key.J), "Not pressed in the first place");

        bool stillOnTheGlass = false;
        Vector2 picture = new Vector2(_page.width * 0.5f, Controls.Layout.FloorLine + 60f);
        switch (how)
        {
            case Gone.SlidOff:
                _fingers.Move(2, picture);
                _fingers.Move(3, picture + Vector2.up * 20f);
                yield return null;
                Assert.IsFalse(Down(Key.L) || Down(Key.J), "A finger that slid off its button should let go of it");
                Assert.IsTrue(Down(Key.D), "The thumb is still on the stick");
                _fingers.AllUp();
                break;
            case Gone.LiftedElsewhere:
                foreach (int finger in new[] { Fingers.Thumb, 2, 3 }) _fingers.Move(finger, picture + Vector2.right * finger * 9f);
                _fingers.AllUp();
                break;
            case Gone.Cancelled:
                _fingers.Cancel(Fingers.Thumb);
                _fingers.Cancel(2);
                _fingers.Cancel(3);
                break;
            case Gone.WindowLostFocus:
                Controls.SendMessage("OnApplicationFocus", false);
                stillOnTheGlass = true;
                break;
            case Gone.FingersLost: // a phone call, another app: the page only says that they are gone
                _page.lost++;
                stillOnTheGlass = true;
                break;
            case Gone.NoFingersLeft: // the browser never told that they were lifted
                _page.fingers = 0;
                break;
            case Gone.TabHidden:
                _page.lost++;
                _page.hidden++;
                stillOnTheGlass = true;
                break;
            case Gone.Turned:
                _page = Phones.Named("iPhone upright");
                stillOnTheGlass = true;
                break;
            case Gone.Resized: // the browser's bars came up
                _page = Phones.Named("iPhone on its side in Safari");
                stillOnTheGlass = true;
                break;
        }
        yield return Frames(2);
        AssertNothingHeld(how.ToString());

        bool pauses = how is Gone.TabHidden or Gone.Turned;
        Assert.AreEqual(pauses ? 0f : 1f, Time.timeScale, $"{how}: the fight should {(pauses ? "" : "not ")}be paused");
        if (pauses)
        {
            GameplayManager.Instance.PlayerOne.PlayerUI.PauseMenu.ClosePause();
            yield return Frames(3);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(TouchScene.Fight, Controls.Scene, "The controls should be back");
            AssertNothingHeld($"{how}, back in the fight");
        }
        if (stillOnTheGlass)
        {
            // Sliding on does nothing: a finger has to land first.
            _fingers.Move(Fingers.Thumb, Fingers.OnTheRim(4));
            _fingers.Move(2, Controls.Layout.Buttons[TouchButton.Medium].center);
            yield return Frames(2);
            AssertNothingHeld($"{how}, the fingers slide on");
        }
        // The attack he was in ends, and then he just stands there.
        yield return Until(() => _me.state == "Idle", $"{how}: he should stand still");
        for (int i = 0; i < 20; i++)
        {
            Assert.AreEqual("Idle", _me.state, $"{how}: something is still pressed");
            yield return null;
        }
        _fingers.AllUp();
        yield return null;
        _page.fingers = -1;
        yield return null;

        // Landing again works as always.
        _fingers.Stick(2);
        _fingers.Down(2, TouchButton.Medium);
        yield return null;
        Assert.AreEqual("2M", _me.animation, $"{how}: a new touch should work again");
        _fingers.AllUp();
        yield return null;
        AssertNothingHeld("At the end");
    }

    [UnityTest]
    public IEnumerator SlidingFromButtonToButton_LetsGoOfTheOld_AndPressesTheNew()
    {
        yield return Ready(FarAway);
        _fingers.Down(2, TouchButton.Light);
        yield return null;
        Assert.AreEqual("5L", _me.animation);
        _fingers.Move(2, Controls.Layout.Buttons[TouchButton.Medium].center);
        yield return null;
        Assert.IsTrue(Down(Key.K) && !Down(Key.J));
        // Just outside of it the button is still held: fingers roll.
        Rect medium = Controls.Layout.Buttons[TouchButton.Medium];
        _fingers.Move(2, new Vector2(medium.center.x, medium.yMin - TouchLayout.Reach + 1f));
        yield return null;
        Assert.IsTrue(Down(Key.K), "A finger that only rolls off the edge should keep its button");
        _fingers.Move(2, new Vector2(medium.center.x, medium.yMin - TouchLayout.Reach - 2f));
        yield return null;
        Assert.IsFalse(Down(Key.K));
        _fingers.Up(2);
        yield return null;
        AssertNothingHeld("The finger is up");
    }

    [UnityTest]
    public IEnumerator TheFirstTouch_BringsTheControls_AKeyPutsThemAway()
    {
        _page.handheld = false; // a laptop with a touch screen
        Controls.Use(false);
        yield return Ready(FarAway);
        Assert.IsFalse(TouchControls.InUse);
        TouchLayout layout = new TouchLayout(TouchScene.Fight, _page.width, _page.height);
        _fingers.Down(2, layout.Buttons[TouchButton.Heavy].center);
        yield return Frames(2);
        Assert.IsTrue(TouchControls.InUse, "A touch should bring the controls");
        AssertNothingHeld("The first touch only shows the controls");
        Assert.AreEqual("Idle", _me.state, "He could not see what he touched");
        _fingers.Up(2);
        yield return null;
        _fingers.Down(2, TouchButton.Heavy);
        yield return null;
        Assert.AreEqual("5H", _me.animation, "The second one counts");
        yield return Frames(2);
        // A key while the finger is still down.
        Keys(Key.D);
        yield return Frames(2);
        Assert.IsFalse(TouchControls.InUse, "A key on the real keyboard should put the controls away");
        AssertNoFingerCounts("The controls are gone");
        _fingers.Up(2);
        yield return Frames(2);
        Assert.IsFalse(TouchControls.InUse, "Lifting the finger is no touch");
        yield return Until(() => _me.state == "Walk", "The key itself counts");
        Keys();
    }

    private static bool Down(Key key) => TouchKeys.Device != null && TouchKeys.Device[key].isPressed;

    private static void AssertNoFingerCounts(string when)
    {
        if (TouchKeys.Device == null) return;
        foreach (KeyControl key in TouchKeys.Device.allKeys)
            Assert.IsFalse(key != null && key.isPressed, $"{when}: {key?.keyCode} is still down");
        foreach (TouchButton button in System.Enum.GetValues(typeof(TouchButton)))
            Assert.IsFalse(Controls.IsPressed(button), $"{when}: {button} is still pressed");
        Assert.AreEqual(5, Controls.Stick.Direction, $"{when}: the stick is still held");
    }

    private static void AssertNothingHeld(string when)
    {
        AssertNoFingerCounts(when);
        Assert.IsFalse(NetworkInput.ONE_LEFT_INPUT || NetworkInput.ONE_RIGHT_INPUT || NetworkInput.ONE_UP_INPUT || NetworkInput.ONE_DOWN_INPUT
            || NetworkInput.ONE_LIGHT_INPUT || NetworkInput.ONE_MEDIUM_INPUT || NetworkInput.ONE_HEAVY_INPUT || NetworkInput.ONE_GRAB_INPUT, $"{when}: the fight still sees something held");
    }
}
