using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>What AnyButtons_NeverGetAnyoneStuck_AndNothingJumps never gets to, because it stops at the first drawing that is a hair off its place.</summary>
public class LongFightTests : MAttackTestBase
{
    /// <summary>
    /// The same fight of 2400 frames with any buttons on both sides (the attacks on M too), played to its end: nobody hangs in a state, leaves
    /// the stage or sinks into the floor, and afterwards both can do everything again. How far off its place a fighter is drawn is only written down.
    /// </summary>
    [UnityTest, Timeout(900000)]
    public IEnumerator AnyButtons_ToTheEnd_NobodyGetsStuck([Values(1, 2, 3)] int seed)
    {
        yield return Ready(40f);
        var random = new System.Random(seed);
        var drawn = new[] { new DrawnFighter(_me, GameplayManager.Instance.PlayerOne), new DrawnFighter(_foe, GameplayManager.Instance.PlayerTwo) };
        Key[] buttons = { Key.None, Key.J, Key.K, Key.L, Key.I, Key.O, Key.P, Key.M };
        Vector2Int Direction(PlayerNetwork p)
        {
            int forward = p.otherPlayer.position.x > p.position.x ? 1 : -1, pick = random.Next(12);
            return pick < 4 ? new Vector2Int(forward, 0) : pick < 7 ? new Vector2Int(-forward, 0) : pick < 9 ? Vector2Int.down : pick < 10 ? Vector2Int.up : Vector2Int.zero;
        }
        int[] entered = new int[2], since = new int[2], left = new int[2];
        int longest = 0, off = 0, looked = 0;
        float furthestOff = 0f;
        string longestAt = "", offAt = "";
        var states = new SortedDictionary<string, int>();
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
                FoeHoldsNow(Direction(_foe));
                int button = random.Next(7);
                NetworkInput.TWO_LIGHT_INPUT = button == 1;
                NetworkInput.TWO_MEDIUM_INPUT = button == 2;
                NetworkInput.TWO_HEAVY_INPUT = button == 3;
                NetworkInput.TWO_GRAB_INPUT = button == 4;
                NetworkInput.TWO_SHADOW_INPUT = button == 5;
            }
            GameSimulation.Timer = GameSimulation._timerMax;
            foreach (DrawnFighter d in drawn)
            {
                d.Fighter.health = d.Fighter.healthRecoverable = d.Fighter.playerStats.maxHealth;
                if (tick % 300 == 0) { d.Fighter.arcanaGauge = _uppercut.SuperCost; d.Fighter.shadowGauge = GameSimulation.maxShadowGauge; }
            }
            yield return null;
            for (int i = 0; i < 2; i++)
            {
                PlayerNetwork p = drawn[i].Fighter;
                string what = $"Seed {seed}, frame {tick}, {(i == 0 ? "player" : "opponent")} in {p.state} ({p.animation} {p.animationFrames})";
                if (p.statesEntered != entered[i])
                {
                    entered[i] = p.statesEntered;
                    since[i] = 0;
                    states[p.state] = (states.TryGetValue(p.state, out int n) ? n : 0) + 1;
                }
                else if (!IsFree(p) && p.state != "Run") Assert.Less(++since[i], 160, $"{what}: stuck");
                if (since[i] > longest) (longest, longestAt) = (since[i], what);
                Assert.LessOrEqual(Mathf.Abs((float)p.position.x), (float)DemonicsPhysics.ARENA_HALF_WIDTH + 0.01f, $"{what}: outside the stage");
                Assert.GreaterOrEqual((float)p.position.y, (float)DemonicsPhysics.GROUND_POINT - 0.01f, $"{what}: below the ground");
                drawn[i].Look();
                looked++;
                float gap = Mathf.Abs(drawn[i].Gap);
                if (gap > 0.05f) off++;
                if (gap > furthestOff) (furthestOff, offAt) = (gap, what);
            }
        }
        Debug.Log($"[Long] seed {seed}: longest in one state {longest} frames ({longestAt}); drawn more than 0.05 off his place in {off} of {looked} looks, furthest {furthestOff:0.000} ({offAt}); {string.Join(", ", states)}");
        foreach (string state in new[] { "Attack", "Hurt" }) Assert.IsTrue(states.ContainsKey(state), $"Never saw {state}: that was no fight"); // a block needs luck here
        Keys();
        ReleaseFoe();
        FoeHoldsNow(Vector2Int.zero); // a direction ends only with the next one, also with none
        yield return Frames(3);
        yield return HeCanDoEverythingAgain();
        yield return MeCanDoEverythingAgain();
    }

    /// <summary>The vines catch him in the air, from both sides: what that looks like (saved if CYBERNET_SHOT_DIR is set), and that no drawing jumps.</summary>
    [UnityTest]
    public IEnumerator TheVinesInTheAir_LookRight([Values(1, -1)] int facing)
    {
        yield return Ready(40f);
        yield return Place(90f, facing);
        yield return Frames(60); // the camera comes to rest
        var drawn = new[] { new DrawnFighter(_me, GameplayManager.Instance.PlayerOne), new DrawnFighter(_foe, GameplayManager.Instance.PlayerTwo) };
        foreach (DrawnFighter d in drawn) d.Look();
        FoeHoldsNow(Vector2Int.up);
        yield return Until(() => _foe.state == "PreJump", "He jumps", 12);
        FoeHoldsNow(Vector2Int.zero);
        Keys(Key.M);
        float height = 0f, caughtAt = 0f, step = 0f, turn = 0f;
        string stepAt = "", turnAt = "";
        int held = -1, shot = 0;
        for (int i = 0; i < 160; i++)
        {
            yield return null;
            Keys();
            float now = (float)(_foe.position.y - DemonicsPhysics.GROUND_POINT);
            if (_foe.state == RootedState.Name && held++ < 0) caughtAt = height;
            height = now;
            if (held is 0 or 3 or 8 or 30 or 80) Shot($"long_vines_in_the_air_{(facing > 0 ? "right" : "left")}_{held}", ref shot);
            foreach (DrawnFighter d in drawn)
            {
                d.Look();
                string at = $"frame {i}, {(d.Fighter == _me ? "me" : "him")} in {d.Fighter.state} {d.Fighter.animationFrames}";
                if (d.Step > step) (step, stepAt) = (d.Step, at);
                if (d.Turn > turn) (turn, turnAt) = (d.Turn, at);
            }
        }
        Debug.Log($"[Long] vines in the air: caught {caughtAt:0.0} above the floor, held {held} looks, largest step {step:0.0} ({stepAt}), largest turn {turn:0.0} ({turnAt})");
        Assert.Greater(held, 60, "They held him");
        Assert.Greater(caughtAt, 3f, "He should have been in the air");
        Assert.Less(step, SmoothDrawingTests.Strike + 2f, stepAt);
        Assert.Less(turn, 1.5f * FightTiming.PoseTurn, turnAt);
    }
}
