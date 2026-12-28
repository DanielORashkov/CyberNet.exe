using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// The moments in which a fight could get stuck: both at once, hit in the middle of a move, right after getting up, both
/// knocked out, and just any buttons on both sides.
/// </summary>
public class AwkwardMomentsTests : FightTestBase
{
    [UnityTest, Timeout(300000)]
    public IEnumerator BothAttackAtOnce_OneIsHitOnce_AndBothAreFreeAgain()
    {
        int hurtsMe = (int)(_foe.playerStats.m5L.damage / _me.playerStats.Defense), hurtsHim = (int)(_me.playerStats.m5L.damage / _foe.playerStats.Defense);
        foreach (int later in new[] { -3, -2, -1, 0, 1, 2, 3 })
        {
            yield return Ready(Close);
            int mine = _me.health, his = _foe.health;
            for (int i = -4; i < 30; i++)
            {
                if (i == 0) Keys(Key.J);
                if (i == 3) Keys();
                if (i == later) NetworkInput.TWO_LIGHT_INPUT = true;
                if (i == later + 3) NetworkInput.TWO_LIGHT_INPUT = false;
                yield return null;
            }
            mine -= _me.health;
            his -= _foe.health;
            string what = $"opponent {later} frames later: -{mine} and -{his}";
            Debug.Log($"[Awkward] both press light, {what}");
            Assert.IsTrue(mine == hurtsMe && his == 0 || mine == 0 && his == hurtsHim, $"{what}: should be one hit, by the one who was first");
            yield return Until(() => _me.state == "Idle" && _foe.state == "Idle", what, 60);
            yield return BothCanAct(what);
        }
    }

    /// <summary>
    /// Both hit each other while one has his back to the wall. The other one is then pushed back by the hit that he gave: if
    /// that one doesn't push, he goes nowhere. That stopped the whole fight for good (a division by the distance).
    /// </summary>
    [UnityTest]
    public IEnumerator BothAreHitAtTheWall_ByAHitThatDoesNotPush_TheFightGoesOn([Values(1, -1)] int facing, [Values(0, 1, 2)] int later, [Values(0, 7)] int arc)
    {
        AttackNetwork pushes = State.SetAttack(InputEnum.Medium, _foe.playerStats.m5M), stays = State.SetAttack(InputEnum.Medium, _me.playerStats.m5M);
        pushes.knockbackArc = arc;
        stays.knockbackForce = (DemonFloat)0;
        yield return Ready(Close);
        DemonFloat wall = facing > 0 ? DemonicsPhysics.WALL_RIGHT_POINT : DemonicsPhysics.WALL_LEFT_POINT;
        _foe.position = new DemonVector2(wall, DemonicsPhysics.GROUND_POINT);
        _me.position = new DemonVector2(wall - (DemonFloat)(Close * facing), DemonicsPhysics.GROUND_POINT);
        yield return Frames(4);
        ExternalHits.Queue(_me, pushes, _me.position);
        yield return Frames(later);
        ExternalHits.Queue(_foe, stays, _foe.position);
        yield return Until(() => _me.state is "Hurt" or "HurtAir" && _foe.state == "Hurt", "Both are hit", 12);
        yield return Until(() => _me.state == "Idle" && _foe.state == "Idle", "Both stand again", 300);
        yield return BothCanAct("After it");
    }

    /// <summary>Both attack in the next fight frame when told to.</summary>
    private IEnumerator BothCanAct(string what)
    {
        Keys(Key.J);
        NetworkInput.TWO_LIGHT_INPUT = true;
        yield return null;
        Assert.AreEqual("Attack", _me.state, $"{what}: the player can't act");
        Assert.AreEqual("Attack", _foe.state, $"{what}: the opponent can't act");
        yield return Frames(2);
        Keys();
        NetworkInput.TWO_LIGHT_INPUT = false;
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator HitInTheMiddleOfAMove_TheMoveIsOver_AndHeIsFreeAgain()
    {
        AttackNetwork hit = State.SetAttack(InputEnum.Medium, _foe.playerStats.m5M);
        foreach ((string what, Key[] keys) in new[]
        {
            ("5L", new[] { Key.J }), ("5M", new[] { Key.K }), ("2L", new[] { Key.S, Key.J }), ("2M", new[] { Key.S, Key.K }), ("2H", new[] { Key.S, Key.L }), ("Grab", new[] { Key.I }),
        })
            foreach (int frame in new[] { 1, 5, 15 })
            {
                yield return Ready(FarAway);
                Keys(keys);
                yield return Frames(frame);
                Keys();
                Assert.AreEqual(what, _me.animation);
                ExternalHits.Queue(_me, hit, _me.position);
                yield return null;
                Assert.AreEqual("Hurt", _me.state, $"{what} frame {frame}");
                Assert.AreEqual("Hurt", _me.animation, $"{what} frame {frame}: the first frame still shows the attack");
                Assert.IsFalse(_me.hitbox.active, $"{what} frame {frame}: the attack can still hit");
                yield return Until(() => IsFree(_me), $"{what} frame {frame}: free again", hit.hitstop + hit.hitStun + 5);
                yield return Frames(1);
                yield return BothCanAct($"{what} frame {frame}");
            }
    }

    [UnityTest]
    public IEnumerator HitInTheMiddleOfTheHeavyAttack_ItsArmorTakesIt_AndItGoesOn()
    {
        yield return Ready(OutOfRange);
        Keys(Key.L);
        yield return Frames(10);
        Keys();
        int health = _me.health;
        ExternalHits.Queue(_me, State.SetAttack(InputEnum.Light, _foe.playerStats.m5L), _me.position);
        yield return Frames(3);
        Assert.AreEqual("5H", _me.animation, "The armor should take the hit");
        Assert.Less(_me.health, health, "The hit still hurts");
        yield return Until(() => IsFree(_me), "the heavy attack is over", 100);
        yield return Frames(1);
        yield return BothCanAct("after the armor");
    }

    /// <summary>Right after getting up: the very next button counts. (The player, also a little too early: ResponsivenessTests.)</summary>
    [UnityTest]
    public IEnumerator TheOpponent_CanAttack_RightAfterGettingUp([Values(false, true)] bool thrown)
    {
        yield return Ready(Close - 2f);
        if (thrown)
        {
            yield return Tap(Key.I);
            yield return Until(() => _foe.state == "Grabbed", "the throw", 30);
        }
        else Assert.IsTrue(Cast());
        yield return Until(() => _foe.state == "WakeUp", "getting up");
        yield return Until(() => _foe.state == "Idle", "back on his feet", 40);
        yield return BothCanAct("after getting up");
    }

    /// <summary>After he had been thrown once, hits passed through him in the air for the rest of the fight.</summary>
    [UnityTest]
    public IEnumerator HitInTheAir_StillCounts_AfterAThrow()
    {
        yield return Ready(Close - 2f);
        yield return Tap(Key.I);
        yield return Until(() => _foe.state == "Grabbed", "the throw", 30);
        yield return Until(() => _foe.state == "Idle", "back on his feet");
        yield return Ready(OutOfRange);
        ReleaseFoe();
        NetworkInput.TWO_UP_INPUT = true;
        yield return Until(() => _foe.state == "Fall", "his jump", 60);
        ReleaseFoe();
        int health = _foe.health;
        ExternalHits.Queue(_foe, State.SetAttack(InputEnum.Light, _me.playerStats.m5L), _foe.position);
        yield return null;
        Assert.AreEqual("HurtAir", _foe.state, "The hit passes through him");
        Assert.Less(_foe.health, health);
        yield return Until(() => _foe.state == "Idle", "back on his feet");
    }

    [UnityTest, Timeout(180000)]
    public IEnumerator BothKnockedOutAtOnce_TheNextRoundStarts()
    {
        yield return Ready(OutOfRange);
        _me.health = _me.healthRecoverable = _foe.health = _foe.healthRecoverable = 100;
        AttackNetwork hit = State.SetAttack(InputEnum.Medium, _me.playerStats.m5M);
        ExternalHits.Queue(_me, hit, _me.position);
        ExternalHits.Queue(_foe, hit, _foe.position);
        yield return Until(() => _me.state == "Death" && _foe.state == "Death", "both knocked out");
        yield return NextRound();
    }

    /// <summary>A throw that takes the last health ends the round like every other hit. (He used to get up with an empty bar and fight on.)</summary>
    [UnityTest, Timeout(180000)]
    public IEnumerator KnockedOutByAThrow_StaysDown_AndTheNextRoundStarts()
    {
        yield return Ready(Close - 2f);
        _foe.health = _foe.healthRecoverable = 100;
        yield return Tap(Key.I);
        yield return Until(() => _foe.state == "Grabbed", "the throw", 30);
        yield return Until(() => _foe.state == "Death", "knocked out", 80);
        yield return NextRound();
    }

    private IEnumerator NextRound()
    {
        yield return Until(() => GameSimulation.Run && _me.state == "Idle" && _foe.state == "Idle", "the next round", 2500);
        Assert.AreEqual(_me.playerStats.maxHealth, _me.health);
        Assert.AreEqual(_foe.playerStats.maxHealth, _foe.health);
        yield return Frames(10);
        yield return BothCanAct("in the next round");
    }

    /// <summary>It used to keep its last direction pressed for ever.</summary>
    [UnityTest]
    public IEnumerator TheCpu_LetsGoOfEverything_WhenItIsSwitchedOff()
    {
        CpuController cpu = _foe.player.GetComponent<CpuController>();
        yield return Ready(OutOfRange);
        cpu.enabled = true;
        yield return Until(() => _foe.state == "Walk", "the CPU walks", 1800);
        cpu.enabled = false;
        yield return Frames(2);
        for (int i = 0; i < 30; i++)
        {
            Assert.AreEqual("Idle", _foe.state, "Walks on by himself");
            yield return null;
        }
    }

    /// <summary>
    /// Walking into someone who jumps pushes him along, but he rises and falls as always. (He used to hang in the air for some
    /// frames, or to be pressed into the floor for one.)
    /// </summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator WalkingIntoAJump_DoesNotDisturbIt([Values(true, false)] bool iJump)
    {
        PlayerNetwork jumper = iJump ? _me : _foe;
        void Hold(bool mine, int x, int y)
        {
            if (mine) Keys(x > 0 ? Key.D : x < 0 ? Key.A : Key.None, y > 0 ? Key.W : Key.None);
            else NetworkInput.HoldDirection(false, new Vector2Int(x, y));
        }
        foreach ((string what, float distance, int walkAt, int jumpAt, bool forward) in new[]
        {
            ("pushed before he jumps", 23f, 0, 10, false), ("he walks under him", 60f, 0, 0, false), ("jumps at him", 40f, 8, 0, true),
        })
        {
            yield return Ready(distance);
            int towardsJumper = iJump ? -1 : 1, jumps = 0;
            float y = (float)jumper.position.y, last = float.NaN;
            for (int i = 0; i < 70; i++)
            {
                if (i == walkAt) Hold(!iJump, towardsJumper, 0);
                if (i == jumpAt) Hold(iJump, forward ? -towardsJumper : 0, 1);
                if (i == jumpAt + 4) Hold(iJump, 0, 0);
                yield return null;
                float step = (float)jumper.position.y - y;
                y += step;
                Assert.GreaterOrEqual(y, (float)DemonicsPhysics.GROUND_POINT - 0.01f, $"{what}, frame {i}: below the ground");
                bool flies = jumper.state is "Jump" or "JumpForward" or "Fall" && y > (float)DemonicsPhysics.GROUND_POINT;
                if (flies && !float.IsNaN(last)) Assert.AreEqual(last - (float)DemonicsPhysics.GRAVITY, step, 0.02f, $"{what}, frame {i} in {jumper.state}: hangs in the air or falls too fast");
                last = flies ? step : float.NaN;
                if (flies) jumps++;
            }
            Assert.Greater(jumps, 30, $"{what}: should have jumped");
            Keys();
            ReleaseFoe();
            yield return Until(() => IsFree(_me) && IsFree(_foe), what);
        }
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator PushedAtTheWall_NobodyLeavesTheStage()
    {
        float wall = (float)DemonicsPhysics.ARENA_HALF_WIDTH;
        foreach ((string what, float distance, System.Action<int> act) in new (string, float, System.Action<int>)[]
        {
            ("walks into him", 35f, i => { if (i == 0) Keys(Key.D); }),
            ("dashes into him", 50f, i => { if (i == 0 || i == 4) Keys(Key.D); if (i == 2 || i == 20) Keys(); }),
            ("attacks him", 24f, i => { if (i == 0) Keys(Key.K); if (i == 3) Keys(); }),
            ("jumps onto him", 30f, i => { if (i == 0) Keys(Key.W, Key.D); if (i == 4) Keys(); }),
        })
        {
            yield return Ready(distance);
            yield return Place(distance, 1, wall - 1f);
            for (int i = 0; i < 60; i++)
            {
                act(i);
                yield return null;
                AssertInBounds(_me);
                AssertInBounds(_foe);
            }
            Keys();
            yield return Until(() => IsFree(_me) && IsFree(_foe), what);
            yield return Frames(10);
            Assert.Greater(Mathf.Abs((float)(_me.position.x - _foe.position.x)), 18f, $"{what}: should stand next to each other");
        }
    }

    // ---------------------------------------------------------------- just any buttons

    /// <summary>What has to be shown from the first frame of a state on.</summary>
    /// <summary>
    /// A burst pressed a moment before the hit that knocks him out comes too late. (It used to go off after the knockout: he
    /// stood there without health, and the next round never began.)
    /// </summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator ABurstJustBeforeTheKnockout_ComesTooLate_AndTheNextRoundBegins([Values(1, 3, 5)] int before)
    {
        yield return Ready(FarAway);
        _me.health = _me.healthRecoverable = 1;
        Keys(Key.J);
        yield return Until(() => _me.state == "Attack", "An attack", 12);
        Keys(Key.P); // he can't burst out of his own attack, so the press waits
        yield return Frames(before);
        ExternalHits.Queue(_me, SuperFireball.HitFor(_foe.playerStats, AttackButton.Heavy), _me.position);
        yield return Until(() => _me.health <= 0, "Knocked out", 12);
        Keys();
        yield return Until(() =>
        {
            Assert.AreNotEqual(PsychicBurstState.MoveName, _me.state, "He burst after he was knocked out");
            return _me.state == "Death";
        }, "Down", 400);
        yield return Until(() => GameSimulation.Run && _me.state == "Idle" && _foe.state == "Idle", "The next round", 1600);
        Assert.AreEqual(_me.playerStats.maxHealth, _me.health);
    }

    private static readonly Dictionary<string, string> Shows = new Dictionary<string, string>
    {
        { "Idle", "Idle" }, { "Walk", "WalkForward WalkBackward" }, { "Run", "Run" }, { "Dash", "Dash" }, { "DashAir", "DashAir" }, { "Crouch", "Crouch" },
        { "PreJump", "Crouch" }, { "Jump", "Jump" }, { "JumpForward", "JumpForward" }, { "Fall", "Fall" },
        { "Attack", "5L 5M 5H 2L 2M 2H JL JM JH 6M 6H 8H 9H" }, { "Grab", "Grab" }, { "Throw", "Throw" }, { "Grabbed", "HurtAir" },
        { "Hurt", "Hurt" }, { "HurtAir", "HurtAir" }, { "Airborne", "HurtAir" }, { "Knockback", "HurtAir" }, { "WallSplat", "Wallsplat" },
        { "Block", "Block" }, { "BlockLow", "BlockLow" }, { "BlockAir", "BlockAir" },
        { "HardKnockdown", "Knockdown" }, { "SoftKnockdown", "Knockdown" }, { "WakeUp", "WakeUp" }, { "PsychicBurst", "Shadowbreak" },
        { HarpoonState.Name, "Taunt" }, { HookedState.Name, "HurtAir" },
        { VinesState.Name, "Taunt" }, { TruckState.Name, "Taunt" }, { RootedState.Name, "Hurt HurtAir" },
    };

    /// <summary>
    /// Two minutes of fighting in which both do whatever comes: nobody hangs in a state or in the air, every state shows
    /// its own animation from its first frame on, nobody leaves the stage and the drawing never jumps.
    /// </summary>
    [UnityTest, Timeout(900000)]
    public IEnumerator AnyButtons_NeverGetAnyoneStuck_AndNothingJumps([Values(1, 2, 3)] int seed)
    {
        yield return Ready(40f);
        var random = new System.Random(seed);
        var drawn = new[] { new DrawnFighter(_me, GameplayManager.Instance.PlayerOne), new DrawnFighter(_foe, GameplayManager.Instance.PlayerTwo) };
        Key[] buttons = { Key.None, Key.J, Key.K, Key.L, Key.I, Key.O, Key.P, Key.M };
        // Mostly towards each other, or they would only hit the air.
        Vector2Int Direction(PlayerNetwork p)
        {
            int forward = p.otherPlayer.position.x > p.position.x ? 1 : -1, pick = random.Next(12);
            return pick < 5 ? new Vector2Int(forward, 0) : pick < 7 ? new Vector2Int(-forward, 0) : pick < 9 ? Vector2Int.down : pick < 10 ? Vector2Int.up : Vector2Int.zero;
        }
        int[] entered = new int[2], since = new int[2], left = new int[2], flying = new int[2];
        float[] height = new float[2], rise = new float[2];
        bool[] held = new bool[2];
        var states = new SortedDictionary<string, int>();
        float step = 0f, turn = 0f, way = 0f;
        string stepAt = "", turnAt = "", wayAt = "";
        for (int tick = 0; tick < 2400; tick++)
        {
            if (--left[0] <= 0)
            {
                left[0] = random.Next(2, 14);
                Vector2Int direction = Direction(_me), second = Direction(_me);
                int x = direction.x != 0 ? direction.x : second.x, y = direction.y != 0 ? direction.y : second.y;
                Keys(x > 0 ? Key.D : x < 0 ? Key.A : Key.None, y > 0 ? Key.W : y < 0 ? Key.S : Key.None, buttons[random.Next(buttons.Length)]);
            }
            if (--left[1] <= 0)
            {
                left[1] = random.Next(2, 14);
                ReleaseFoe();
                Vector2Int direction = Direction(_foe);
                int button = random.Next(7);
                NetworkInput.TWO_LEFT_INPUT = direction.x < 0;
                NetworkInput.TWO_RIGHT_INPUT = direction.x > 0;
                NetworkInput.TWO_DOWN_INPUT = direction.y < 0;
                NetworkInput.TWO_UP_INPUT = direction.y > 0;
                NetworkInput.TWO_NEUTRAL_INPUT = direction == Vector2Int.zero;
                NetworkInput.TWO_LIGHT_INPUT = button == 1;
                NetworkInput.TWO_MEDIUM_INPUT = button == 2;
                NetworkInput.TWO_HEAVY_INPUT = button == 3;
                NetworkInput.TWO_GRAB_INPUT = button == 4;
                NetworkInput.TWO_SHADOW_INPUT = button == 5;
            }
            GameSimulation.Timer = GameSimulation._timerMax;
            foreach (DrawnFighter d in drawn) // nobody is knocked out, and now and then there is a super and a burst
            {
                d.Fighter.health = d.Fighter.healthRecoverable = d.Fighter.playerStats.maxHealth;
                if (tick % 300 == 0) { d.Fighter.arcanaGauge = _uppercut.SuperCost; d.Fighter.shadowGauge = GameSimulation.maxShadowGauge; }
            }
            yield return null;
            for (int i = 0; i < 2; i++)
            {
                PlayerNetwork p = drawn[i].Fighter;
                string what = $"Seed {seed}, frame {tick}, {(i == 0 ? "player" : "opponent")} in {p.state} ({p.animation} {p.animationFrames})";
                float risen = (float)p.position.y - height[i];
                height[i] = (float)p.position.y;
                bool holds = p.hitstop || p.rise > (DemonFloat)0; // frozen by the impact, or the extra hop of an attack out of a jump cancel
                bool flies = !holds && !held[i] && p.position.y > DemonicsPhysics.GROUND_POINT && (p.state is "Jump" or "JumpForward" or "Fall" || p.state == "Attack" && p.animation.StartsWith("J"));
                held[i] = holds;
                flying[i] = flies && p.statesEntered == entered[i] ? flying[i] + 1 : 0;
                if (flying[i] > 1) Assert.AreEqual(rise[i] - (float)DemonicsPhysics.GRAVITY, risen, 0.02f, $"{what}: hangs in the air or falls too fast");
                rise[i] = risen;
                if (p.statesEntered != entered[i])
                {
                    entered[i] = p.statesEntered;
                    since[i] = 0;
                    states[p.state] = (states.TryGetValue(p.state, out int n) ? n : 0) + 1;
                    Assert.IsTrue(Shows.TryGetValue(p.state, out string shows) && System.Array.IndexOf(shows.Split(' '), p.animation) >= 0, $"{what}: shows the wrong animation first");
                }
                else if (!IsFree(p) && p.state != "Run") Assert.Less(++since[i], 160, $"{what}: stuck");
                Assert.LessOrEqual(Mathf.Abs((float)p.position.x), (float)DemonicsPhysics.ARENA_HALF_WIDTH + 0.01f, $"{what}: outside the stage");
                Assert.GreaterOrEqual((float)p.position.y, (float)DemonicsPhysics.GROUND_POINT - 0.01f, $"{what}: below the ground");
                drawn[i].Look();
                if (drawn[i].Step > step) (step, stepAt) = (drawn[i].Step, what);
                if (drawn[i].Turn > turn) (turn, turnAt) = (drawn[i].Turn, what);
                if (drawn[i].Way > way) (way, wayAt) = (drawn[i].Way, what);
                Assert.AreEqual(0f, drawn[i].Gap, 0.05f, $"{what}: is drawn above or below his place");
            }
        }
        Debug.Log($"[Awkward] any buttons, seed {seed}: largest step {step:0.0} ({stepAt}), largest turn {turn:0.0} ({turnAt}), furthest through the stage {way:0.0} ({wayAt}); {string.Join(", ", states)}");
        Assert.Less(step, SmoothDrawingTests.Strike, stepAt);
        Assert.Less(turn, 1.5f * FightTiming.PoseTurn, turnAt); // hit while he is upside down: takes longer, but is at its fastest in the middle
        Assert.Less(way, SmoothDrawingTests.Way, wayAt);
        Keys();
        yield return FoeHolds(Vector2Int.zero);
        yield return Until(() => _me.state == "Idle" && _foe.state == "Idle", "both stand again", 300);
        yield return Frames(2);
        yield return BothCanAct("after all that");
    }
}
