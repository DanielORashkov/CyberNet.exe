using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// The short knockdown of the uppercut, the super fireball and the super uppercut: up and back, flat on the back, up again.
/// Checked on every rendered frame, in the simulation and in what is drawn.
/// </summary>
public class ShortKnockdownTests : FightTestBase
{
    [UnityTest]
    public IEnumerator PopsUp_LandsOnTheBack_AndGetsUp([Values] Move move, [Values(1, -1)] int facing)
    {
        yield return Place(Close, facing);
        int health = _foe.health;
        Record(facing <= 0 ? 0 : move == Move.SuperUppercut ? 3 : 2, move == Move.SuperUppercut);
        Assert.IsTrue(CastMove(move), "Did not come out");
        yield return UntilRecovered();
        _recorder.SaveFilm($"short_knockdown_{move}");
        AssertShortKnockdown(_recorder.Samples, HitOf(move), facing, $"{move} facing {facing}");
        int damage = (int)(HitOf(move).damage / _foe.playerStats.Defense);
        Assert.AreEqual(damage, health - _foe.health, 1, "Should be hit exactly once");

        // Full control: he walks when told to.
        float x = (float)_foe.position.x;
        yield return FoeHolds(new Vector2Int(facing, 0));
        yield return Frames(10);
        Assert.AreEqual("Walk", _foe.state, "Can't move after getting up");
        Assert.Greater(((float)_foe.position.x - x) * facing, 1f, "Can't move after getting up");
    }

    [UnityTest]
    public IEnumerator HitInTheAir_FallsNaturally_OntoTheBack([Values] Move move)
    {
        yield return Place(50f);
        ReleaseFoe();
        NetworkInput.TWO_UP_INPUT = true;
        float timeout = Time.realtimeSinceStartup + 3f, last = 0f;
        while (Time.realtimeSinceStartup < timeout)
        {
            float height = (float)(_foe.position.y - DemonicsPhysics.GROUND_POINT);
            if (height > 20f && height <= last) break; // the top of the jump
            last = height;
            yield return null;
        }
        Assert.Greater(last, 20f, "Never jumped");
        ReleaseFoe();
        NetworkInput.TWO_NEUTRAL_INPUT = true;
        Record(move == Move.SuperFireball ? 0 : 4, move == Move.SuperUppercut);
        ExternalHits.Queue(_foe, HitOf(move), _foe.position);
        yield return UntilState("Airborne");
        yield return UntilRecovered();
        _recorder.SaveFilm($"short_knockdown_{move}_air");
        List<MotionRecorder.Sample> samples = _recorder.Samples.FindAll(s => s.isShort);
        AssertShortKnockdown(samples, HitOf(move), 1, $"{move} in the air");
        float fastest = 0f;
        for (int i = 1; i < samples.Count; i++) fastest = Mathf.Max(fastest, samples[i - 1].height - samples[i].height);
        Debug.Log($"[Knockdown] {move} in the air: hit at {samples[0].height:0.0}, fastest fall {fastest:0.0} per frame");
        Assert.Less(fastest, move == Move.SuperUppercut ? 8.5f : 7f, "Should fall, not snap to the ground");
    }

    [UnityTest]
    public IEnumerator AtTheWall_DropsDownTheWall([Values] Move move, [Values(1, -1)] int facing)
    {
        foreach (float fromWall in new[] { 0f, 8f })
        {
            yield return Place(Close + 2f, facing, facing * ((float)DemonicsPhysics.ARENA_HALF_WIDTH - fromWall));
            int health = _foe.health;
            bool film = move != Move.SuperFireball && facing > 0 && fromWall == 0f;
            Record(film ? 4 : 0, move == Move.SuperUppercut);
            Assert.IsTrue(CastMove(move), "Did not come out");
            yield return UntilRecovered();
            if (film) _recorder.SaveFilm($"short_knockdown_{move}_wall");
            foreach (MotionRecorder.Sample s in _recorder.Samples)
                Assert.LessOrEqual(Mathf.Abs(s.x), (float)DemonicsPhysics.ARENA_HALF_WIDTH + 0.01f, "Outside the stage");
            AssertShortKnockdown(_recorder.Samples, HitOf(move), facing, $"{move} {fromWall} from the wall, facing {facing}", fromWall);
            Assert.AreEqual((int)(HitOf(move).damage / _foe.playerStats.Defense), health - _foe.health, 1, "Should be hit exactly once");
        }
    }

    [UnityTest]
    public IEnumerator KnockedOut_StaysOnTheBack_UntilTheNextRound([Values] Move move)
    {
        yield return Place(Close);
        _foe.health = _foe.healthRecoverable = 100;
        Record();
        Assert.IsTrue(CastMove(move), "Did not come out");
        yield return UntilState("Death", 10f);
        yield return null;
        List<MotionRecorder.Sample> samples = _recorder.Samples;
        int landed = samples.FindIndex(s => s.state == "Death");
        yield return Seconds(2f);
        for (int i = landed; i < samples.Count; i++)
        {
            Assert.AreEqual("Death", samples[i].state);
            AssertFlat(samples[i], 1);
            Assert.AreEqual(samples[landed].x, samples[i].x, 0.01f, "Slides on the ground");
        }
        float timeout = Time.realtimeSinceStartup + 25f;
        while (!(GameSimulation.Run && _foe.health > 5000 && _foe.state == "Idle") && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(GameSimulation.Run, "The next round never started");
        yield return Frames(2);
        Assert.AreEqual(0f, samples[samples.Count - 1].degrees, "Should stand in the next round");
    }

    [UnityTest]
    public IEnumerator HitAgainWhileFalling_IsJuggledAsBefore_AndNeverGetsStuck([Values] Move move)
    {
        // Another knockdown: pops up again and still ends on his back.
        yield return Place(50f);
        yield return HitWhileFalling(move, HitOf(move));
        yield return UntilRecovered();
        AssertSmoothDrawing(_recorder.Samples);
        Assert.IsTrue(_recorder.Samples.Exists(s => s.state == "HardKnockdown" && s.degrees == 90f), "Should still land on the back");
        Assert.IsFalse(_recorder.Samples.Exists(s => s.state == "HurtAir"), "Should stay knocked down");
        Assert.AreEqual(2, CountHits(_recorder.Samples), "Should be hit twice");

        // A normal attack: the usual air hit, out of which he recovers standing.
        yield return Place(50f);
        yield return HitWhileFalling(move, State.SetAttack(InputEnum.Light, _me.playerStats.m5L));
        yield return UntilRecovered();
        yield return Frames(8);
        AssertSmoothDrawing(_recorder.Samples);
        Assert.IsTrue(_recorder.Samples.Exists(s => s.state == "HurtAir"), "Should be juggled like any other airborne opponent");
        Assert.AreEqual(2, CountHits(_recorder.Samples), "Should be hit twice");
        Assert.AreEqual(0f, _recorder.Samples[_recorder.Samples.Count - 1].degrees, "Should stand again");
    }

    [UnityTest]
    public IEnumerator DownedOrGettingUp_CannotBeHit_AndIsNotHeldDown()
    {
        yield return Place(50f);
        Record();
        ExternalHits.Queue(_foe, HitOf(Move.Uppercut), _foe.position);
        yield return UntilState("HardKnockdown");
        int health = _foe.health;
        // Every frame a fireball touches him, and the villain is suddenly on his other side.
        _me.position = new DemonVector2(_foe.position.x + (DemonFloat)24, DemonicsPhysics.GROUND_POINT);
        AttackNetwork fireball = SuperFireball.HitFor(_me.playerStats, AttackButton.Light);
        while (_foe.state == "HardKnockdown" || _foe.state == "WakeUp")
        {
            // Not on the very last frame: that one would touch him standing.
            bool lastFrame = _foe.state == "WakeUp" && _foe.animationFrames >= WakeUpState.GetUpFrames(_foe) - 1;
            if (!lastFrame) ExternalHits.Queue(_foe, fireball, _foe.position);
            Assert.AreEqual(health, _foe.health, $"Hit in {_foe.state}");
            yield return null;
        }
        Assert.AreEqual("Idle", _foe.state, "Should be standing freely");
        yield return Frames(15);
        Assert.AreEqual(health, _foe.health, "Hit later by something that touched him while he was down");
        foreach (MotionRecorder.Sample s in _recorder.Samples)
            if (s.state == "HardKnockdown") AssertFlat(s, 1); // not mirrored when the villain changes sides
        AssertSmoothDrawing(_recorder.Samples);
        AssertDuration(_recorder.Samples, "HardKnockdown", _uppercut.Attack.knockdownFrames);
        AssertDuration(_recorder.Samples, "WakeUp", _uppercut.Attack.getUpFrames);
        // Up again, he can be hit as always.
        ExternalHits.Queue(_foe, fireball, _foe.position);
        yield return Frames(4);
        Assert.Less(_foe.health, health, "Invulnerable after getting up");
    }

    [UnityTest]
    public IEnumerator NormalKnockdowns_AreUnchanged_AndTheWallBounceStillDamagesOnce()
    {
        // The launch the uppercut had before: every other knockdown still works like this.
        AttackNetwork launch = HitOf(Move.Uppercut);
        launch.knockbackArc = 60;
        launch.knockbackForce = (DemonFloat)50;
        launch.knockbackDuration = 36;
        launch.knockdownFrames = launch.getUpFrames = 0;

        yield return Place(50f);
        Record();
        ExternalHits.Queue(_foe, launch, _foe.position);
        yield return UntilRecovered();
        AssertDuration(_recorder.Samples, "HardKnockdown", 60);
        AssertDuration(_recorder.Samples, "WakeUp", 20);
        float launched = 0f, bounce = 0f;
        foreach (MotionRecorder.Sample s in _recorder.Samples)
        {
            if (s.state == "Airborne") launched = Mathf.Max(launched, s.height);
            if (s.state == "HardKnockdown") bounce = Mathf.Max(bounce, s.height);
            Assert.AreEqual(0f, s.degrees, "The fast fall (KnockdownPose) is only for short knockdowns, the rest is FighterPose's");
        }
        Assert.AreEqual(60f, launched, 1f, "Launch height");
        Assert.AreEqual(10.4f, bounce, 1f, "Floor bounce");

        yield return Place(50f, 1, (float)DemonicsPhysics.ARENA_HALF_WIDTH);
        int health = _foe.health;
        Record();
        ExternalHits.Queue(_foe, launch, _foe.position);
        yield return UntilRecovered();
        Assert.IsTrue(_recorder.Samples.Exists(s => s.state == "WallSplat"), "Should bounce off the wall");
        Assert.AreEqual((int)(launch.damage / _foe.playerStats.Defense), health - _foe.health, 1, "The wall bounce should not do the damage again");
        Assert.AreEqual(health - RecoverableLoss(launch.damage), _foe.healthRecoverable, 1, "The wall bounce should not change the recoverable health");

        // A knockdown without a hit (a broken throw) does not take over the last hit's short timings.
        yield return Place(50f);
        ExternalHits.Queue(_foe, HitOf(Move.Uppercut), _foe.position);
        yield return UntilRecovered();
        Record();
        _foe.CurrentState.EnterState(_foe, "Knockback");
        yield return UntilRecovered();
        AssertDuration(_recorder.Samples, "HardKnockdown", 60);
    }

    [UnityTest]
    [Timeout(360000)]
    public IEnumerator AgainstTheCpu_EveryHitEndsTheSameWay()
    {
        yield return Place(Close);
        foreach (var cpu in Object.FindObjectsByType<CpuController>(FindObjectsSortMode.None))
            cpu.enabled = true;
        ReleaseFoe();
        var wanted = new Dictionary<Move, int> { { Move.Uppercut, 5 }, { Move.SuperFireball, 4 }, { Move.SuperUppercut, 5 } };
        var hitIn = new List<string>();
        var notHit = new List<string>();
        float timeout = Time.realtimeSinceStartup + 270f;
        foreach (Move move in new[] { Move.Uppercut, Move.SuperFireball, Move.SuperUppercut })
        {
            int landed = 0;
            while (landed < wanted[move])
            {
                Assert.Less(Time.realtimeSinceStartup, timeout, $"Only {landed} {move} hits ({string.Join(", ", hitIn)})");
                yield return null;
                GameSimulation.Timer = GameSimulation._timerMax;
                _me.health = _me.healthRecoverable = _me.playerStats.maxHealth;
                _foe.health = _foe.healthRecoverable = _foe.playerStats.maxHealth;
                if (!_user.CanAct() || !GameSimulation.Run) continue;
                if (_foe.state == "HardKnockdown" || _foe.state == "WakeUp" || _foe.state == "Airborne") continue;
                // Step in and swing, whatever the CPU is doing: mostly towards the middle of the stage, sometimes into the wall.
                float wall = (float)DemonicsPhysics.ARENA_HALF_WIDTH, at = (float)_foe.position.x;
                int side = (at > 0f ? 1 : -1) * (Mathf.Abs(at) > wall - 30f ? -1 : 1);
                _me.position = new DemonVector2(_foe.position.x + (DemonFloat)(side * 26), DemonicsPhysics.GROUND_POINT);
                yield return Frames(2);
                if (!_user.CanAct() || !CastMove(move)) continue;
                Record(landed == 0 ? 3 : 0, true);
                string before = _foe.state;
                for (int wait = 0; wait < 40 && !(_foe.state == "Airborne" && _foe.attackHurtNetwork.IsShortKnockdown); wait++)
                {
                    if (_foe.state != "Airborne") before = _foe.state;
                    yield return null;
                }
                if (_foe.state != "Airborne") { notHit.Add($"{move}: {_foe.state}"); continue; } // blocked, jumped over or beaten to it
                int direction = -_foe.flip;
                float up = Time.realtimeSinceStartup + 6f;
                while ((_foe.state == "Airborne" || _foe.state == "HardKnockdown" || _foe.state == "WakeUp") && Time.realtimeSinceStartup < up)
                    yield return null;
                Assert.IsFalse(_foe.state == "Airborne" || _foe.state == "HardKnockdown" || _foe.state == "WakeUp", $"The CPU is stuck in {_foe.state}");
                List<MotionRecorder.Sample> samples = _recorder.Samples.FindAll(s => s.isShort && (s.state == "Airborne" || s.state == "HardKnockdown" || s.state == "WakeUp"));
                AssertShortKnockdown(samples, HitOf(move), direction, $"{move} against the CPU in {before}", null, false);
                if (landed == 0) _recorder.SaveFilm($"cpu_{move}");
                hitIn.Add($"{move} in {before}");
                landed++;
            }
        }
        Debug.Log($"[Knockdown] against the CPU: {string.Join(", ", hitIn)}; not hit: {string.Join(", ", notHit)}");
        // And the CPU is still playing.
        bool acts = false;
        timeout = Time.realtimeSinceStartup + 10f;
        while (!acts && Time.realtimeSinceStartup < timeout)
        {
            acts = _foe.state == "Walk" || _foe.state == "Attack" || _foe.state == "Run" || _foe.state == "PreJump";
            yield return null;
        }
        Assert.IsTrue(acts, "The CPU does nothing after getting up");
    }

    // ---- checks ----

    /// <summary>Knocked down by the move, then hit by another attack halfway to the ground.</summary>
    private IEnumerator HitWhileFalling(Move move, AttackNetwork second)
    {
        Record();
        ExternalHits.Queue(_foe, HitOf(move), _foe.position);
        yield return UntilState("Airborne");
        while (_foe.state == "Airborne" && _foe.knockback < 9) yield return null;
        Assert.AreEqual("Airborne", _foe.state);
        ExternalHits.Queue(_foe, second, _foe.position);
        yield return Frames(2);
    }

    private static int CountHits(List<MotionRecorder.Sample> samples)
    {
        int hits = 0;
        for (int i = 1; i < samples.Count; i++) if (samples[i].health < samples[i - 1].health) hits++;
        return hits;
    }

    private static void AssertDuration(List<MotionRecorder.Sample> samples, string state, int frames) =>
        Assert.AreEqual(frames, samples.FindAll(s => s.state == state).Count, 1, $"Frames in {state}");

    /// <summary>Flat on his back on the floor: face up, head away from the attacker, lowest pixel on the ground.</summary>
    private static void AssertFlat(MotionRecorder.Sample s, int awayFromAttacker)
    {
        string at = $"({s.state} frame {s.stateFrame})";
        Assert.AreEqual(90f, s.degrees, 0.01f, $"Not flat {at}");
        Assert.Greater(s.face.y, 0.99f, $"Not on his back {at}");
        Assert.Greater(s.head.x * awayFromAttacker, 0.99f, $"His head should point away from the attacker {at}");
        Assert.AreEqual(0f, s.height, 0.01f, $"Hovers {at}");
        Assert.AreEqual(0f, s.lowest, 0.1f, $"Drawn off the ground {at}");
    }

    private static void AssertSmoothDrawing(List<MotionRecorder.Sample> samples)
    {
        for (int i = 0; i < samples.Count; i++)
        {
            string at = $"({samples[Mathf.Max(0, i - 1)].state} > {samples[i].state} frame {samples[i].stateFrame})";
            if (i > 0) Assert.LessOrEqual(Mathf.Abs(samples[i].degrees - samples[i - 1].degrees), 15.01f, $"The drawing snaps {at}");
            // A full turn and none look the same.
            if (i > 0) Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(samples[i].spin, samples[i - 1].spin)), 15.01f, $"The drawing snaps round {at}");
            Assert.AreEqual(samples[i].height, samples[i].lowest, 0.1f, $"Drawn off his position {at}");
        }
    }

    /// <summary>The whole reaction, frame by frame. Room: how far he can be pushed before the wall (null = don't check).</summary>
    private static void AssertShortKnockdown(List<MotionRecorder.Sample> samples, AttackNetwork hit, int direction, string what,
        float? room = float.MaxValue, bool checkEnd = true)
    {
        var states = new List<string>();
        foreach (MotionRecorder.Sample s in samples)
            if (s.state != "Idle" && (states.Count == 0 || states[states.Count - 1] != s.state)) states.Add(s.state);
        CollectionAssert.AreEqual(new[] { "Airborne", "HardKnockdown", "WakeUp" }, states, what);

        int first = samples.FindIndex(s => s.state == "Airborne"), down = samples.FindIndex(s => s.state == "HardKnockdown");
        int up = samples.FindIndex(s => s.state == "WakeUp"), end = samples.FindLastIndex(s => s.state == "WakeUp");
        float start = samples[first].height, x = samples[first].x, top = 0f;
        for (int i = first; i < down; i++) top = Mathf.Max(top, samples[i].height - start);
        float back = (samples[down].x - x) * direction;
        Debug.Log($"[Knockdown] {what}: up {top:0.0}, back {back:0.0}, in the air {down - first} (with hitstop), down {up - down}, getting up {end - up + 1}");

        // A big launch ends at the same height above the floor, however high up he was hit.
        float pop = hit.IsBigLaunch ? Mathf.Max(hit.knockbackArc - start, hit.knockbackArc / 4f) : hit.knockbackArc;
        Assert.AreEqual(pop, top, 1.5f, $"{what}: pop height");
        if (room.HasValue) Assert.AreEqual(Mathf.Min((float)hit.knockbackForce, room.Value), back, 1.5f, $"{what}: pushed back");
        for (int i = first + 1; i < down; i++)
            Assert.GreaterOrEqual(samples[i].degrees, samples[i - 1].degrees, $"{what}: should only tip over backwards while falling");
        AssertDuration(samples, "HardKnockdown", hit.knockdownFrames);
        AssertDuration(samples, "WakeUp", hit.getUpFrames);
        for (int i = down; i < up; i++)
        {
            AssertFlat(samples[i], direction);
            if (room.HasValue) Assert.AreEqual(samples[down].x, samples[i].x, 0.01f, $"{what}: slides on the ground");
        }
        for (int i = up; i <= end; i++)
        {
            Assert.AreEqual(0f, samples[i].height, 0.01f, $"{what}: hovers while getting up");
            Assert.LessOrEqual(samples[i].degrees, samples[i - 1].degrees, $"{what}: should only rise while getting up");
        }
        Assert.Less(samples[end].degrees, 5f, $"{what}: should be standing when he is free to move");
        if (checkEnd) Assert.AreEqual(0f, samples[samples.Count - 1].degrees, $"{what}: should stand straight again");
        AssertSmoothDrawing(samples);
    }
}
