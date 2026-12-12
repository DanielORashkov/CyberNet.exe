using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// How the fighters are drawn (FighterPose): every pose goes over into the next one without a jump, the strike of an
/// attack and the reaction to it are there when it hits, and he is pushed back in one smooth move.
/// </summary>
public class SmoothDrawingTests : FightTestBase
{
    /// <summary>How far any point of the drawing may move from one picture to the next (battle units, he is about 40 tall): in normal movement, and in a strike, a fall or a turn.</summary>
    public const float Gentle = 5f, Strike = 13f;
    /// <summary>The same for how far he may lean over.</summary>
    public const float GentleDegrees = 9f, StrikeDegrees = 23f;
    /// <summary>How far he himself may come from one picture to the next: the fastest are the burst's blast (10) and the slam of a throw (12).</summary>
    public const float Way = 13f;

    private DrawnFighter _player, _opponent;

    private IEnumerator Start(float distance)
    {
        yield return Ready(distance);
        _player = new DrawnFighter(_me, GameplayManager.Instance.PlayerOne);
        _opponent = new DrawnFighter(_foe, GameplayManager.Instance.PlayerTwo);
        Look();
    }

    private void Look()
    {
        _player.Look();
        _opponent.Look();
    }

    /// <summary>Plays for this many frames and checks every picture.</summary>
    private IEnumerator Play(string what, int frames, Action<int> act, float step, float degrees)
    {
        for (int i = 0; i < frames; i++)
        {
            act(i);
            yield return null;
            Look();
            foreach (DrawnFighter drawn in new[] { _player, _opponent })
            {
                string where = $"{what}, frame {i}, {(drawn == _player ? "player" : "opponent")} in {drawn.Fighter.state}";
                Assert.Less(drawn.Step, drawn.TurningAround ? Strike : step, $"{where}: the drawing jumps");
                Assert.Less(drawn.Turn, degrees, $"{where}: the drawing turns too fast");
                Assert.Less(drawn.Way, Way, $"{where}: he jumps through the stage");
                Assert.AreEqual(0f, drawn.Gap, 0.05f, $"{where}: is drawn above or below his place");
            }
        }
        Keys();
        yield return FoeHolds(Vector2Int.zero);
    }

    /// <summary>Keys held from one frame to another.</summary>
    private void Hold(int i, int from, int to, params Key[] keys)
    {
        if (i == from) Keys(keys);
        if (i == to) Keys();
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator Moving_GoesOverSmoothly_FromEveryPoseToTheNext()
    {
        yield return Start(OutOfRange);
        yield return Play("walks, turns back, crouches and walks on", 110, i =>
        {
            Hold(i, 0, 20, Key.D); Hold(i, 22, 42, Key.A); Hold(i, 46, 60, Key.S); Hold(i, 60, 75, Key.D); Hold(i, 75, 85, Key.S); Hold(i, 90, 100, Key.A);
        }, Gentle, GentleDegrees);
        yield return Start(OutOfRange);
        yield return Play("dashes, runs, jumps and lands", 150, i =>
        {
            Hold(i, 0, 2, Key.D); Hold(i, 4, 24, Key.D); Hold(i, 24, 27, Key.D, Key.W); Hold(i, 100, 102, Key.A); Hold(i, 104, 106, Key.A);
        }, Gentle, GentleDegrees);
        yield return Start(Close);
        yield return Play("jumps over him", 110, i => Hold(i, 0, 4, Key.W, Key.D), Gentle, GentleDegrees);
        Assert.AreEqual(-1f, _player.Facing, "Should have turned around");
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator Fighting_GoesOverSmoothly_WhateverHappens()
    {
        foreach ((string what, float distance, int frames, Action<int> act) in new (string, float, int, Action<int>)[]
        {
            ("light, medium", Close, 90, i => { Hold(i, 0, 3, Key.J); Hold(i, 12, 15, Key.K); }),
            ("crouching light, medium", Close, 90, i => { Hold(i, 0, 3, Key.S, Key.J); Hold(i, 14, 17, Key.S, Key.K); }),
            ("crouching heavy and a jump after it", Close, 130, i => { Hold(i, 0, 3, Key.S, Key.L); Hold(i, 20, 30, Key.W); Hold(i, 40, 43, Key.J); }),
            ("heavy", Close, 110, i => Hold(i, 0, 3, Key.L)),
            ("blocked", Close, 90, i => { if (i == 0) { ReleaseFoe(); NetworkInput.TWO_RIGHT_INPUT = true; } Hold(i, 2, 5, Key.K); }),
            ("blocked low", Close, 90, i => { if (i == 0) { ReleaseFoe(); NetworkInput.TWO_RIGHT_INPUT = NetworkInput.TWO_DOWN_INPUT = true; } Hold(i, 2, 5, Key.S, Key.K); }),
            ("throw", Close - 2f, 190, i => Hold(i, 0, 3, Key.I)),
            ("air attack", 30f, 90, i => { Hold(i, 0, 3, Key.W, Key.D); Hold(i, 20, 23, Key.L); }),
            ("uppercut", Close, 130, i => { if (i == 0) Cast(); }),
            ("super uppercut", Close, 190, i => { if (i == 0) CastSuperUppercut(); }),
            ("super fireball", OutOfRange, 160, i => { if (i == 0) CastSuperFireball(); }),
            ("overhead", Close, 110, i => Hold(i, 0, 3, Key.D, Key.K)),
            ("boosted uppercut", Close, 130, i => { if (i == 0) CastBoostedUppercut(); }),
            ("uppercut, super cancelled", Close, 220, i => { if (i == 0) Cast(); else if (_me.animation == Attack && _foe.state == "Airborne") CastSuperUppercut(); }),
            ("burst out of a hit", Close, 190, i => { if (i == 0) NetworkInput.TWO_MEDIUM_INPUT = true; if (i == 3) NetworkInput.TWO_MEDIUM_INPUT = false; Hold(i, 24, 27, Key.M); }),
            ("hit in the middle of an attack", Close, 90, i => { Hold(i, 0, 3, Key.K); if (i == 8) ExternalHits.Queue(_me, State.SetAttack(InputEnum.Medium, _foe.playerStats.m5M), _me.position); }),
            ("hit in the air", 50f, 130, i => { Hold(i, 0, 4, Key.W); if (i == 25) ExternalHits.Queue(_me, State.SetAttack(InputEnum.Medium, _foe.playerStats.m5M), _me.position); }),
        })
        {
            yield return Start(distance);
            yield return Play(what, frames, act, Strike, StrikeDegrees);
            yield return Until(() => _me.state == "Idle" && _foe.state == "Idle", what);
        }
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator TheStrike_IsThere_WhenTheAttackHits()
    {
        foreach ((string attack, Key[] keys) in new[]
        {
            ("5L", new[] { Key.J }), ("5M", new[] { Key.K }), ("5H", new[] { Key.L }), ("2L", new[] { Key.S, Key.J }), ("2M", new[] { Key.S, Key.K }),
            ("6M", new[] { Key.D, Key.K }),
        })
        {
            yield return Start(OutOfRange);
            Keys(keys);
            float most = 0f, back = 0f, atFirst = float.NaN;
            bool wasActive = false;
            for (int i = 0; i < 90 && (i < 3 || _me.state == "Attack"); i++)
            {
                yield return null;
                if (i == 2) Keys();
                Look(); // what was drawn for the fight frame before
                if (wasActive && float.IsNaN(atFirst)) atFirst = _player.Lean;
                wasActive = _me.hitbox.active;
                most = Mathf.Max(most, _player.Lean);
                back = Mathf.Min(back, _player.Lean);
            }
            Debug.Log($"[Drawing] {attack}: winds up {-back:0.0} degrees, strikes {most:0.0}, {atFirst:0.0} of it on the first frame that can hit");
            Assert.Less(back, -1.5f, $"{attack}: no wind-up");
            Assert.Greater(most, 5f, $"{attack}: no strike");
            Assert.Greater(atFirst, most * 0.95f, $"{attack}: the strike comes later than the hit");
            yield return Until(() => IsFree(_me), attack);
            yield return Frames(8);
            Look();
            Assert.AreEqual(0f, _player.Lean, 0.01f, $"{attack}: should stand upright again");
        }
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator AHit_ThrowsHimBackAtOnce_AndHeStandsWhenHeCanAct()
    {
        foreach (InputEnum strength in new[] { InputEnum.Light, InputEnum.Medium, InputEnum.Heavy })
        {
            PlayerStatsSO stats = _me.playerStats;
            yield return Start(OutOfRange);
            ExternalHits.Queue(_foe, State.SetAttack(strength, strength == InputEnum.Light ? stats.m5L : strength == InputEnum.Medium ? stats.m5M : stats.m5H), _foe.position);
            yield return Frames(1);
            Assert.AreEqual("Hurt", _foe.state);
            yield return Frames(2);
            Look();
            Assert.Less(_opponent.Lean, -6f, $"{strength}: two frames after the hit he should already be thrown back");
            Assert.IsTrue(_foe.hitstop, $"{strength}: the impact should still be frozen");
            yield return Until(() => _foe.state == "Idle", "he can act", 120);
            yield return Frames(1);
            Look();
            Assert.AreEqual(0f, _opponent.Lean, 2f, $"{strength}: should stand when he can act");
        }
    }

    /// <summary>Pushed back hard at first, then slower and slower, over the same way as before.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator Knockback_SlowsDownEvenly_AndGoesAsFarAsBefore([Values(false, true)] bool blocked)
    {
        foreach ((InputEnum button, Key key) in new[] { (InputEnum.Light, Key.J), (InputEnum.Medium, Key.K) })
        {
            yield return Ready(Close);
            AttackSO attack = button == InputEnum.Light ? _me.playerStats.m5L : _me.playerStats.m5M;
            if (blocked) yield return FoeHolds(new Vector2Int(1, 0));
            Keys(key);
            yield return Until(() => _foe.state == (blocked ? "Block" : "Hurt"), "the hit", 30);
            Keys();
            yield return FoeHolds(Vector2Int.zero);
            float start = (float)_foe.position.x, x = start, last = float.MaxValue, first = 0f, slowest = 0f;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                float step = (float)_foe.position.x - x;
                x = (float)_foe.position.x;
                if (step == 0f && last == float.MaxValue) continue; // still frozen by the impact
                Assert.GreaterOrEqual(step, -0.001f, $"{attack.name}: slides back");
                Assert.LessOrEqual(step, last + 0.02f, $"{attack.name}: gets faster on the way, frame {i}");
                if (first == 0f) first = step;
                if (step > 0.001f) slowest = step;
                last = step;
            }
            Assert.AreEqual(0f, last, 0.001f, "Should stand");
            Assert.Less(slowest, first * 0.25f, $"{attack.name}: should slow down until he stands, not stop dead");
            Assert.AreEqual(attack.knockbackForce.x, x - start, 0.1f, $"{attack.name}: distance");
            yield return Until(() => IsFree(_me) && IsFree(_foe), "both free");
        }
    }

    /// <summary>The thrown one is on his back when he hits the floor, and gets up from there.</summary>
    [UnityTest]
    public IEnumerator Thrown_LandsOnTheBack_WithTheSlam()
    {
        yield return Start(Close - 2f);
        int health = _foe.health;
        yield return Tap(Key.I);
        yield return Until(() => _foe.state == "Grabbed", "the throw", 30);
        float highest = 0f;
        while (_foe.health == health)
        {
            yield return null;
            highest = Mathf.Max(highest, (float)(_foe.position.y - DemonicsPhysics.GROUND_POINT));
        }
        yield return null;
        Look();
        Assert.Greater(highest, 15f, "Should be lifted over the head");
        Assert.AreEqual(0f, (float)(_foe.position.y - DemonicsPhysics.GROUND_POINT), 0.01f, "Should be on the floor when the slam hurts him");
        Assert.AreEqual(-90f, _opponent.Lean, 1f, "Should be on his back when the slam hurts him");
        yield return Until(() => _foe.state == "HardKnockdown", "down", 40);
        for (int i = 0; i < 50; i++)
        {
            yield return null;
            Look();
            Assert.AreEqual(-90f, _opponent.Lean, 1f, $"Should stay on his back, frame {i}");
        }
        yield return Until(() => _foe.state == "Idle", "back on his feet", 60);
        yield return Frames(8);
        Look();
        Assert.AreEqual(0f, _opponent.Lean, 0.01f, "Should stand again");
    }

    /// <summary>Forwards and backwards, in the open and with one of them at the wall: no jumps, nobody behind the wall and the same distance afterwards. The camera only moves when they change sides.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator Throws_StaySmooth_InBothDirections_AndAtTheWalls([Values(Key.None, Key.A, Key.D)] Key direction, [Values("open", "his wall", "my wall")] string where)
    {
        float wall = (float)DemonicsPhysics.ARENA_HALF_WIDTH, distance = Close - 2f;
        yield return Start(distance);
        if (where != "open")
        {
            yield return Place(distance, 1, where == "his wall" ? wall : -wall + distance);
            yield return Frames(20);
        }
        Look();
        float camera = CameraTarget.x, aside = 0f;
        Keys(Key.I, direction);
        for (int i = 0; i < 70 && _foe.state != "HardKnockdown"; i++)
        {
            yield return null;
            if (i == 2) Keys(direction); // the direction counts when he gets hold of him
            if (i == 10) Keys();
            Look();
            string what = $"frame {i}, {_me.state} {_me.animationFrames}";
            foreach (DrawnFighter drawn in new[] { _player, _opponent })
            {
                Assert.Less(drawn.Way, Way, $"{what}: {(drawn == _player ? "the thrower" : "the thrown one")} jumps through the stage");
                AssertInBounds(drawn.Fighter);
            }
            aside = Mathf.Max(aside, Mathf.Abs(CameraTarget.x - camera));
        }
        Assert.AreEqual("HardKnockdown", _foe.state, "Should have been thrown");
        int side = direction == Key.A ? -1 : 1; // he stood on the left
        Assert.AreEqual(side, System.Math.Sign((float)(_foe.position.x - _me.position.x)), "Thrown to the wrong side");
        Assert.AreEqual(21f, Mathf.Abs((float)(_foe.position.x - _me.position.x)), 1.5f, "The distance after a throw");
        Debug.Log($"[Drawing] throw, {direction} held, {where}: the camera goes {aside:0.0} to the side");
        if (direction != Key.A) Assert.Less(aside, 2f, "The camera swings along");
        yield return Until(() => _foe.state == "Idle", "back on his feet");
    }

    private static Vector2 CameraTarget => GameplayManager.Instance.TargetGroup.transform.position;

    /// <summary>The whole picture glides after the fighters instead of jerking with every hit, dash and landing. (Not counting the shake of a hit, which is meant to.)</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator TheCamera_GlidesAfterThem()
    {
        foreach ((string what, float distance, int frames, Action<int> act) in new (string, float, int, Action<int>)[]
        {
            ("walk", OutOfRange, 70, i => Hold(i, 0, 25, Key.D)),
            ("dash", FarAway, 90, i => { Hold(i, 0, 2, Key.D); Hold(i, 4, 7, Key.D); }),
            ("jump", OutOfRange, 110, i => Hold(i, 0, 4, Key.W, Key.A)),
            ("medium", Close, 90, i => Hold(i, 0, 3, Key.K)),
            ("crouching medium", Close, 90, i => Hold(i, 0, 3, Key.S, Key.K)),
            ("throw", Close - 2f, 170, i => Hold(i, 0, 3, Key.I)),
            ("throw backwards", Close - 2f, 170, i => Hold(i, 0, 10, Key.I, Key.A)),
            ("uppercut", Close, 130, i => { if (i == 0) Cast(); }),
            ("super uppercut", Close, 190, i => { if (i == 0) CastSuperUppercut(); }),
            ("uppercut, super cancelled", Close, 220, i => { if (i == 0) Cast(); else if (_me.animation == Attack && _foe.state == "Airborne") CastSuperUppercut(); }),
            ("burst", Close, 190, i => { if (i == 0) NetworkInput.TWO_MEDIUM_INPUT = true; if (i == 3) NetworkInput.TWO_MEDIUM_INPUT = false; Hold(i, 24, 27, Key.M); }),
        })
        {
            yield return Start(distance);
            yield return Frames(30);
            Vector2 at = CameraTarget, last = Vector2.zero;
            float zoom = CameraShake.Instance.ZoomNow, most = 0f, jerk = 0f, closer = 0f;
            for (int i = 0; i < frames; i++)
            {
                act(i);
                yield return null;
                Vector2 step = CameraTarget - at;
                at = CameraTarget;
                most = Mathf.Max(most, step.magnitude);
                jerk = Mathf.Max(jerk, (step - last).magnitude);
                last = step;
                closer = Mathf.Max(closer, Mathf.Abs(CameraShake.Instance.ZoomNow - zoom));
                zoom = CameraShake.Instance.ZoomNow;
            }
            Keys();
            Debug.Log($"[Drawing] camera, {what}: at most {most:0.00} a frame, {jerk:0.00} more or less than the frame before, zoom {closer:0.00} a frame");
            Assert.Less(most, 4f, $"{what}: the camera is too fast");
            Assert.Less(jerk, 1f, $"{what}: the camera jerks");
            Assert.Less(closer, 1.5f, $"{what}: the zoom jumps");
            yield return Until(() => _me.state == "Idle" && _foe.state == "Idle", what);
            yield return Frames(60);
            Assert.AreEqual((float)(_me.position.x + _foe.position.x) / 2f, CameraTarget.x, 0.1f, $"{what}: should look at the middle again");
            Assert.AreEqual(0f, CameraShake.Instance.ZoomNow, 0.01f, $"{what}: should be at its usual distance again");
        }
    }

    [UnityTest]
    public IEnumerator WhilePaused_NothingMoves()
    {
        yield return Start(Close);
        Keys(Key.L);
        yield return Frames(12);
        Keys();
        Time.timeScale = 0f;
        try
        {
            yield return Frames(2);
            Look();
            Vector2 camera = CameraTarget;
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                Look();
                Assert.AreEqual(0f, _player.Step + _player.Way, 0.0001f, "Moves while the game is paused");
                Assert.AreEqual(0f, _opponent.Step + _opponent.Way, 0.0001f, "Moves while the game is paused");
                Assert.AreEqual(0f, (CameraTarget - camera).magnitude, 0.0001f, "The camera moves while the game is paused");
            }
        }
        finally { Time.timeScale = 1f; }
        yield return Until(() => IsFree(_me), "and goes on");
    }
}
