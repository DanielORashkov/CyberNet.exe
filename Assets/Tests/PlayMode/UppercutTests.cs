using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>The uppercut's motion (down, forward + button), without a fight.</summary>
public class UppercutMotionTests
{
    private static MotionInputReader Enter(params (int dir, float time)[] inputs)
    {
        var r = new MotionInputReader();
        foreach ((int dir, float time) in inputs) r.Feed(dir, time);
        return r;
    }

    [Test]
    public void DownForward_WithinTheTimeFrame_IsRecognised()
    {
        Assert.IsTrue(Enter((2, 0f), (6, 0.1f)).Performed(MotionInput.DownForward, 0.2f), "down, forward");
        Assert.IsTrue(Enter((2, 0f), (3, 0.05f), (6, 0.1f)).Performed(MotionInput.DownForward, 0.2f), "rolled over the diagonal");
        Assert.IsTrue(Enter((2, 0f), (5, 0.05f), (6, 0.1f)).Performed(MotionInput.DownForward, 0.2f), "down released before forward");
        Assert.IsTrue(Enter((2, 0f), (3, 0.1f)).Performed(MotionInput.DownForward, 0.2f), "down still held");
        Assert.IsTrue(Enter((2, 0f), (6, 0.1f), (5, 0.15f)).Performed(MotionInput.DownForward, 0.2f), "forward released just before the button");
    }

    [Test]
    public void DownForward_TooSlow_IsNotRecognised()
    {
        var r = new MotionInputReader();
        float lateButton = 0.1f + r.ButtonWindow + 0.01f, lateForward = r.MotionWindow + 0.01f;
        Assert.IsFalse(Enter((2, 0f), (6, 0.1f)).Performed(MotionInput.DownForward, lateButton), "button too late");
        Assert.IsFalse(Enter((2, 0f), (3, 0.1f)).Performed(MotionInput.DownForward, lateButton), "button too late, down held");
        Assert.IsFalse(Enter((2, 0f), (6, lateForward)).Performed(MotionInput.DownForward, lateForward + 0.01f), "forward too late");
    }

    [Test]
    public void DownForward_InTheWrongOrder_IsNotRecognised()
    {
        Assert.IsFalse(Enter((6, 0f), (2, 0.1f)).Performed(MotionInput.DownForward, 0.15f), "forward, down");
        Assert.IsFalse(Enter((6, 0f), (3, 0.05f), (2, 0.1f)).Performed(MotionInput.DownForward, 0.15f), "forward rolled to down");
        Assert.IsFalse(Enter((2, 0f)).Performed(MotionInput.DownForward, 0.05f), "only down");
        Assert.IsFalse(Enter((6, 0f)).Performed(MotionInput.DownForward, 0.05f), "only forward");
        Assert.IsFalse(Enter((2, 0f), (4, 0.1f)).Performed(MotionInput.DownForward, 0.15f), "away from the opponent");
    }

    [Test]
    public void Forward_IsTowardsTheOpponent_OnBothSides()
    {
        foreach (bool facingRight in new[] { true, false })
        {
            int towards = facingRight ? 1 : -1;
            var r = Enter((MotionInputReader.ToNumpad(0, -1, facingRight), 0f), (MotionInputReader.ToNumpad(towards, 0, facingRight), 0.1f));
            Assert.IsTrue(r.Performed(MotionInput.DownForward, 0.15f), $"towards, facing right = {facingRight}");
            r = Enter((MotionInputReader.ToNumpad(0, -1, facingRight), 0f), (MotionInputReader.ToNumpad(-towards, 0, facingRight), 0.1f));
            Assert.IsFalse(r.Performed(MotionInput.DownForward, 0.15f), $"away, facing right = {facingRight}");
        }
    }

    [Test]
    public void UppercutAndFireballMotions_DoNotOverlap_AndTheLastOneIsLater()
    {
        var fireball = Enter((2, 0f), (1, 0.05f), (4, 0.1f));
        Assert.IsTrue(fireball.Performed(MotionInput.QuarterCircleBack, 0.15f));
        Assert.IsFalse(fireball.Performed(MotionInput.DownForward, 0.15f), "the fireball motion is not an uppercut");
        var uppercut = Enter((2, 0f), (3, 0.05f), (6, 0.1f));
        Assert.IsFalse(uppercut.Performed(MotionInput.QuarterCircleBack, 0.15f), "the uppercut motion is not a fireball");

        // Both, one right after the other: PowerUser fires the one finished last.
        var both = Enter((2, 0f), (1, 0.03f), (4, 0.06f), (2, 0.12f), (6, 0.18f));
        Assert.Greater(both.CompletedAt(MotionInput.DownForward, 0.2f), both.CompletedAt(MotionInput.QuarterCircleBack, 0.2f));
        both = Enter((2, 0f), (6, 0.03f), (2, 0.06f), (1, 0.12f), (4, 0.18f));
        Assert.Greater(both.CompletedAt(MotionInput.QuarterCircleBack, 0.2f), both.CompletedAt(MotionInput.DownForward, 0.2f));
    }
}

/// <summary>The uppercut in the real fight (FightSpace), the player on a keyboard and the CPU switched off.</summary>
public class UppercutFightTests : FightTestBase
{
    [UnityTest]
    public IEnumerator OnTheKeyboard_DownForwardHeavy_IsTheUppercut_AndEverythingElseStaysTheSame()
    {
        string seen = null;
        yield return Place(OutOfRange);

        // Down, right, L: every way a hand does it.
        yield return Tap(Key.S); yield return Tap(Key.D); Keys(Key.L);
        yield return NextAttack(s => seen = s);
        Assert.AreEqual(Attack, seen, "S, D, L one after the other");
        yield return Place(OutOfRange);
        Keys(Key.S); yield return Frames(3); Keys(Key.S, Key.D); yield return Frames(3); Keys(Key.D); yield return Frames(3); Keys(Key.D, Key.L);
        yield return NextAttack(s => seen = s);
        Assert.AreEqual(Attack, seen, "rolled S > S+D > D, L");
        yield return Place(OutOfRange);
        Keys(Key.S); yield return Frames(3); Keys(Key.S, Key.D); yield return Frames(3); Keys(Key.S, Key.D, Key.L);
        yield return NextAttack(s => seen = s);
        Assert.AreEqual(Attack, seen, "S and D still held with L");

        // Not the combo: the same heavies as before.
        yield return Place(OutOfRange);
        Keys(Key.L);
        yield return NextAttack(s => seen = s);
        Assert.AreEqual("5H", seen, "L alone");
        yield return Place(OutOfRange);
        Keys(Key.S); yield return Seconds(0.5f); Keys(Key.S, Key.L);
        yield return NextAttack(s => seen = s);
        Assert.AreEqual("2H", seen, "S + L");
        yield return Place(OutOfRange);
        yield return Tap(Key.D); Keys(Key.S); yield return Frames(3); Keys(Key.S, Key.L);
        yield return NextAttack(s => seen = s);
        Assert.AreEqual("2H", seen, "wrong order: D, S, L");
        yield return Place(OutOfRange);
        yield return Tap(Key.S); Keys(Key.D); yield return Seconds(_user.Motion.ButtonWindow + 0.1f); Keys(Key.D, Key.L);
        yield return NextAttack(s => seen = s);
        Assert.AreEqual("5H", seen, "L too late");
        // The other buttons have no uppercut.
        yield return Place(OutOfRange);
        yield return Tap(Key.S); yield return Tap(Key.D); Keys(Key.K);
        yield return NextAttack(s => seen = s);
        StringAssert.EndsWith("M", seen, "K after the motion is still a medium");

        // And the fireball still comes out with down, back + L (down-back on the way).
        yield return Place(OutOfRange);
        Assert.IsNull(Object.FindAnyObjectByType<Fireball>());
        Keys(Key.S); yield return Frames(3); Keys(Key.S, Key.A); yield return Frames(3); Keys(Key.A); yield return Frames(3); Keys(Key.A, Key.L);
        yield return Frames(3);
        Assert.IsNotNull(Object.FindAnyObjectByType<Fireball>(), "No fireball");
        Assert.AreNotEqual("Attack", _me.state, "The fireball's L also did an attack");
    }

    [UnityTest]
    public IEnumerator UpClose_HitsOnce_KnocksBackAndDown_AndTheOpponentRecovers([Values(1, -1)] int facing)
    {
        yield return Place(Close, facing);
        float startX = (float)_foe.position.x;
        int health = _foe.health;
        Assert.IsTrue(Cast(), "No uppercut");
        Assert.AreEqual(facing, _me.flip);
        UppercutSwing swing = Object.FindAnyObjectByType<UppercutSwing>();
        Assert.IsNotNull(swing, "No swing drawn");
        var states = new List<string>();
        float highest = 0f, furthest = 0f;
        bool swingSeen = false;
        int shot = 0;
        float timeout = Time.realtimeSinceStartup + 8f;
        while (Time.realtimeSinceStartup < timeout && !(states.Count > 1 && _foe.state == "Idle"))
        {
            if (states.Count == 0 || states[states.Count - 1] != _foe.state) states.Add(_foe.state);
            highest = Mathf.Max(highest, (float)(_foe.position.y - DemonicsPhysics.GROUND_POINT));
            furthest = Mathf.Max(furthest, ((float)_foe.position.x - startX) * facing);
            AssertInBounds(_foe);
            if (swing != null && swing.Renderer.enabled)
            {
                swingSeen = true;
                Assert.Greater((swing.transform.position.x - (float)_me.position.x) * facing + swing.Renderer.bounds.extents.x, 15f, "Swing should be in front of him");
            }
            if (facing > 0 && shot == 0 && _me.animationFrames == 7) Shot("uppercut_1_windup", ref shot);
            if (facing > 0 && shot == 1 && swingSeen && _me.animationFrames >= 9) Shot("uppercut_2_hit", ref shot);
            if (facing > 0 && shot == 2 && _foe.state == "HardKnockdown" && _foe.animationFrames == 12) Shot("uppercut_3_down", ref shot);
            yield return null;
        }
        Debug.Log($"[Uppercut] facing {facing}: {string.Join(" > ", states)}; health {health} -> {_foe.health}; pushed {furthest:0.0}, {highest:0.0} high");
        CollectionAssert.AreEqual(new[] { "Idle", "Airborne", "HardKnockdown", "WakeUp" }, states, "Hit, popped up, knocked down, up again");
        Assert.AreEqual("Idle", _foe.state, "The opponent never recovered");
        Assert.AreEqual(ExpectedDamage(), health - _foe.health, 1, "Should be hit exactly once");
        Assert.AreEqual(_uppercut.Attack.knockbackForce.x, furthest, 1.5f, "Should be knocked back a little");
        Assert.AreEqual(_uppercut.Attack.knockbackArc, highest, 1f, "Should only pop up a little");
        Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, (float)_foe.position.y, 0.01f, "Should be back on the ground");
        Assert.IsTrue(swingSeen, "The swing was never visible");
        Assert.IsTrue(swing == null, "The swing should be gone");
        Assert.AreEqual(Quaternion.identity, _user.Skin.Renderer.transform.localRotation, "The villain should stand straight again");
    }

    [UnityTest]
    public IEnumerator AtRange_Whiffs_AndLeavesHimOpen()
    {
        Assert.IsTrue(UppercutPower.Timing.TryRead(_me.playerStats._animation, Attack, out UppercutPower.Timing timing));
        Debug.Log($"[Uppercut] startup {timing.startup}, active {timing.active}, recovery {timing.recovery}");
        Assert.Greater(timing.startup, 0);
        Assert.Greater(timing.recovery, timing.startup + timing.active, "A whiff should leave him open");

        yield return Place(OutOfRange);
        int health = _foe.health;
        Assert.IsTrue(Cast(), "No uppercut");
        // Mash through it: nothing comes out until he has recovered.
        int frames = 0;
        bool wasActive = false;
        while (_me.state == "Attack" && frames < 200)
        {
            Assert.AreEqual(Attack, _me.animation, "Cancelled into something else");
            Assert.IsFalse(_user.HandleButton(AttackButton.Heavy, Time.time), "A power came out during the uppercut");
            wasActive |= _me.hitbox.active;
            NetworkInput.ONE_LIGHT_INPUT = frames % 4 < 2;
            frames++;
            yield return null;
        }
        NetworkInput.ONE_LIGHT_INPUT = false;
        Assert.IsTrue(wasActive, "The hitbox never came out");
        Assert.AreEqual(timing.Total, frames, 2, "He should be busy for the whole move");
        Assert.AreEqual(health, _foe.health, "Hit from out of range");
        Assert.AreEqual("Idle", _foe.state);

        // Where the reach ends: hits right in front, misses a step further away.
        bool hit = false;
        float reach = 0f, miss = 0f;
        for (float distance = Close; distance <= OutOfRange; distance += 4f)
        {
            yield return Place(distance);
            yield return Uppercut(h => hit = h);
            if (hit) reach = distance;
            else { miss = distance; break; }
        }
        Debug.Log($"[Uppercut] hits up to {reach}, misses from {miss} (bodies touch at 22)");
        Assert.GreaterOrEqual(reach, Close + 4f, "Should reach an opponent right in front");
        Assert.LessOrEqual(miss, 48f, "Should only reach an opponent right in front");
        Assert.Greater(miss, reach);
    }

    [UnityTest]
    public IEnumerator Hit_IsInterruptible_AndThePowerNeedsNeutral()
    {
        // Hit out of the wind-up: no uppercut, and the swing and pose go away.
        yield return Place(Close);
        Assert.IsTrue(Cast(), "No uppercut");
        yield return Frames(2);
        AttackNetwork jab = State.SetAttack(InputEnum.Light, _foe.playerStats.m5L);
        ExternalHits.Queue(_me, jab, _me.position);
        int health = _foe.health;
        float timeout = Time.realtimeSinceStartup + 2f;
        while (_me.state != "Hurt" && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.AreEqual("Hurt", _me.state, "The wind-up should not be safe");
        // Not out of hitstun either.
        Assert.IsFalse(Cast(), "Uppercut out of hitstun");
        yield return Frames(2);
        Assert.IsNull(Object.FindAnyObjectByType<UppercutSwing>(), "The swing outlived the move");
        yield return Frames(20);
        Assert.AreEqual(health, _foe.health, "The interrupted uppercut still hit");
    }

    [UnityTest]
    public IEnumerator Blocked_OnlyChips_AndCannotBeCancelledToSafety()
    {
        yield return Place(Close + 4f);
        int health = _foe.health;
        yield return FoeHolds(new Vector2Int(_me.flip, 0)); // away from us = block
        Assert.IsTrue(Cast(), "No uppercut");
        var states = new HashSet<string>();
        int foeFreeFor = 0;
        float timeout = Time.realtimeSinceStartup + 5f;
        while (_me.state == "Attack" && Time.realtimeSinceStartup < timeout)
        {
            Assert.AreEqual(Attack, _me.animation, "Cancelled into something else");
            NetworkInput.ONE_LIGHT_INPUT = !NetworkInput.ONE_LIGHT_INPUT;
            states.Add(_foe.state);
            if (states.Contains("Block") && _foe.state != "Block") foeFreeFor++;
            yield return null;
        }
        NetworkInput.ONE_LIGHT_INPUT = false;
        Debug.Log($"[Uppercut] blocked: {string.Join(", ", states)}; chip {health - _foe.health}; opponent free {foeFreeFor} frames earlier");
        Assert.IsTrue(states.Contains("Block"), "Not blocked");
        Assert.IsFalse(states.Contains("Airborne"), "Launched through the block");
        Assert.Less(health - _foe.health, ExpectedDamage() / 2, "A block should only chip");
        Assert.Greater(foeFreeFor, 5, "A blocked uppercut should be punishable");
    }

    [UnityTest]
    public IEnumerator AtTheWall_StaysInTheStage_AndIsStillOneHit()
    {
        float wall = (float)DemonicsPhysics.ARENA_HALF_WIDTH;
        foreach (float fromWall in new[] { 0f, 20f })
        {
            yield return Place(Close, 1, wall - fromWall);
            int health = _foe.health;
            Assert.IsTrue(Cast(), "No uppercut");
            var states = new List<string>();
            float timeout = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < timeout && !(states.Count > 1 && _foe.state == "Idle"))
            {
                if (states.Count == 0 || states[states.Count - 1] != _foe.state) states.Add(_foe.state);
                AssertInBounds(_foe);
                AssertInBounds(_me);
                yield return null;
            }
            Debug.Log($"[Uppercut] {fromWall} from the wall: {string.Join(" > ", states)}; health {health} -> {_foe.health}");
            Assert.AreEqual("Idle", _foe.state, "The opponent never recovered");
            CollectionAssert.AreEqual(new[] { "Idle", "Airborne", "HardKnockdown", "WakeUp" }, states, "Should just drop down the wall");
            Assert.AreEqual(ExpectedDamage(), health - _foe.health, 1, "Should be hit exactly once");
            Assert.AreEqual(health - RecoverableLoss(_uppercut.Attack.damage), _foe.healthRecoverable, 1, "Recoverable health");
        }
    }

    [UnityTest]
    public IEnumerator SuperFireball_AtTheWall_DamagesOnce()
    {
        yield return Place(50f, 1, (float)DemonicsPhysics.ARENA_HALF_WIDTH);
        int health = _foe.health;
        Assert.IsTrue(CastSuperFireball(), "No super fireball");
        var states = new List<string>();
        float timeout = Time.realtimeSinceStartup + 10f;
        while (Time.realtimeSinceStartup < timeout && !(states.Count > 1 && _foe.state == "Idle"))
        {
            if (states.Count == 0 || states[states.Count - 1] != _foe.state) states.Add(_foe.state);
            AssertInBounds(_foe);
            yield return null;
        }
        Assert.AreEqual(_foe.playerStats.maxHealth - RecoverableLoss(SuperFireball.DamageFor(_me.playerStats, AttackButton.MediumHeavy)), _foe.healthRecoverable, 1, "Recoverable health");
        int expected = (int)(SuperFireball.DamageFor(_me.playerStats, AttackButton.MediumHeavy) / _foe.playerStats.Defense);
        Debug.Log($"[SuperFireball] at the wall: {string.Join(" > ", states)}; damage {health - _foe.health}, one hit is {expected}");
        Assert.AreEqual("Idle", _foe.state, "The opponent never recovered");
        CollectionAssert.AreEqual(new[] { "Idle", "Airborne", "HardKnockdown", "WakeUp" }, states, "Should just drop down the wall");
        Assert.AreEqual(expected, health - _foe.health, 1, "Should be hit exactly once");
    }

    [UnityTest]
    public IEnumerator KnocksOut_AndTheNextRoundStarts()
    {
        yield return Place(Close);
        _foe.health = _foe.healthRecoverable = 100;
        Assert.IsTrue(Cast(), "No uppercut");
        float timeout = Time.realtimeSinceStartup + 8f;
        while (_foe.state != "Death" && Time.realtimeSinceStartup < timeout)
        {
            // No second one into the slow-motion knockout.
            if (_foe.health <= 0) Assert.IsFalse(Cast(), "Uppercut after the knockout");
            yield return null;
        }
        Assert.AreEqual("Death", _foe.state, "Not knocked out");
        timeout = Time.realtimeSinceStartup + 25f;
        while (!(GameSimulation.Run && _foe.health > 5000) && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(GameSimulation.Run, "The next round never started");
        Assert.AreEqual(_foe.playerStats.maxHealth, _foe.health);
    }

    [UnityTest]
    public IEnumerator HitboxView_ShowsTheUppercut()
    {
        TrainingSettings.ShowHurtboxes = true;
        yield return Place(OutOfRange);
        Assert.IsTrue(Cast(), "No uppercut");
        SpriteRenderer box = _user.Player.PlayerSimulation.HitboxVisualizer.Outline;
        int drawn = 0, shot = 0;
        while (_me.state == "Attack")
        {
            if (_me.hitbox.active)
            {
                drawn++;
                Assert.IsTrue(box.enabled, "Hitbox not drawn");
                Assert.AreEqual(CollisionVisualizer.AttackboxColor, box.color);
                Assert.AreEqual((float)_me.hitbox.position.x, box.bounds.center.x, 0.05f);
                Assert.AreEqual((float)_me.hitbox.size.y, box.bounds.size.y, 0.05f);
                if (drawn == 4) Shot("uppercut_hitbox", ref shot);
            }
            yield return null;
        }
        Assert.IsTrue(UppercutPower.Timing.TryRead(_me.playerStats._animation, Attack, out UppercutPower.Timing timing));
        Assert.AreEqual(timing.active, drawn, 1, "Drawn exactly while it can hit");
    }

    [UnityTest]
    public IEnumerator HasACooldown()
    {
        yield return Place(OutOfRange);
        NetworkInput.ONE_HEAVY_INPUT = true;
        Assert.IsTrue(Cast(), "No uppercut");
        Assert.IsFalse(NetworkInput.ONE_HEAVY_INPUT, "The normal attack was not cancelled");
        while (_me.state == "Attack") yield return null;
        // Still cooling down: the combo is just a heavy then.
        while (!_user.CanAct()) yield return null;
        if (_user.CooldownLeft(_uppercut, Time.time) > 0f) Assert.IsFalse(Cast(), "Uppercut during its cooldown");
        while (_user.CooldownLeft(_uppercut, Time.time) > 0f) yield return null;
        Assert.IsTrue(Cast(), "Never ready again");
    }

    /// <summary>
    /// However the uppercut ended: for a moment he can do everything but another uppercut, so the opponent can go at him
    /// without running into the next one.
    /// </summary>
    [UnityTest]
    public IEnumerator BetweenTwoUppercuts_TheOpponentGetsAMoment([Values(Move.Uppercut, Move.SuperUppercut)] Move move, [Values("missed", "blocked", "hit")] string how)
    {
        yield return Place(how == "missed" ? FarAway : Close);
        if (how == "blocked") yield return FoeHolds(new Vector2Int(_me.flip, 0)); // away from us = block
        int health = _foe.health;
        bool blocked = false;
        Assert.IsTrue(CastMove(move), "No uppercut");
        int busy = 0, pause = 0;
        for (; !_user.CanAct() && busy < 200; busy++)
        {
            blocked |= _foe.state == "Block";
            yield return null;
        }
        Assert.AreEqual(how, blocked ? "blocked" : _foe.health < health ? "hit" : "missed");
        for (; !Cast() && pause < 200; pause++)
        {
            Assert.IsTrue(_user.CanAct(), "He should be free to do something else");
            yield return null;
        }
        Debug.Log($"[Uppercut] {move}, {how}: busy for {busy} frames, the next uppercut {pause} frames later");
        Assert.That(pause, Is.InRange(20, 50), "Frames without an uppercut once he can act");
    }

    // ---- helpers ----

    private IEnumerator Uppercut(System.Action<bool> hit)
    {
        int health = _foe.health;
        Assert.IsTrue(Cast(), "No uppercut");
        while (_me.state == "Attack") yield return null;
        hit(_foe.health < health);
    }
}
