using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>The fight has the same speed on every screen, moves evenly on all of them, and no button gets lost on any.</summary>
public class FightSpeedTests : FightTestBase
{
    private const float FightFrame = 1f / FightTiming.FramesPerSecond;

    [TearDown]
    public void BackToNormal() => Time.captureDeltaTime = OneFightFramePerDrawnFrame.Seconds;

    [UnityTest, Timeout(300000)]
    public IEnumerator EveryMove_TakesTheSameTime_AtAnyFrameRate([Values(24, 30, 45, 75, 144, 240)] int fps)
    {
        yield return Place(OutOfRange);
        Time.captureDeltaTime = 1f / fps;
        yield return Seconds(0.3f);
        // When something starts and ends is only seen in the next drawn frame, and on a fight frame.
        float close = 1f / fps + 1.1f * FightFrame;

        int frames = DemonicsWorld.Frame;
        float time = Time.time;
        yield return Seconds(2f);
        Assert.AreEqual((Time.time - time) * 60f, DemonicsWorld.Frame - frames, 1.2f, "Fight frames in two seconds");

        yield return Lasts("light attack", 21, close, () => Keys(Key.J), () => _me.state == "Attack");
        yield return Lasts("uppercut", 43, close, () => Assert.IsTrue(Cast()), () => _me.state == "Attack");
        float highest = 0f;
        yield return Lasts("jump", 4 + JumpFrames(), close, () => Keys(Key.W), () =>
        {
            highest = Mathf.Max(highest, (float)(_me.position.y - DemonicsPhysics.GROUND_POINT));
            return _me.state is "PreJump" or "Jump" or "Fall";
        });
        Assert.AreEqual(JumpHeight(), highest, 3f, "Height of the jump");

        // Walking and a fireball get as far in the same time.
        yield return Place(OutOfRange);
        float x = _me.DrawnPosition.x;
        time = Time.time;
        Keys(Key.A);
        yield return Seconds(0.5f);
        float speed = (float)_me.playerStats.SpeedWalkBackwards;
        Assert.AreEqual(speed * (Time.time - time) * 60f, x - _me.DrawnPosition.x, speed * close * 60f + 0.1f, "Way he walks in half a second");
        Keys();
        yield return Place(OutOfRange);
        _user.Motion.Clear();
        _user.Motion.Feed(2, Time.time - 0.15f);
        _user.Motion.Feed(1, Time.time - 0.1f);
        _user.Motion.Feed(4, Time.time - 0.05f);
        Assert.IsTrue(_user.HandleButton(AttackButton.Light, Time.time), "fireball");
        yield return null;
        Fireball ball = Object.FindAnyObjectByType<Fireball>();
        x = ball.transform.position.x;
        time = Time.time;
        yield return Seconds(0.15f);
        float ballSpeed = (ball.transform.position.x - x) / (Time.time - time);
        Assert.AreEqual(BallSpeed(), ballSpeed, BallSpeed() * 0.02f, "Speed of the fireball");
    }

    private static float BallSpeed()
    {
        FireballPower power = null;
        foreach (PowerItem item in Object.FindAnyObjectByType<PowerUser>().Inventory.Items) if (item is FireballPower fireball) power = fireball;
        return power.Speed;
    }

    // The jump as the simulation calculates it, frame by frame.
    private int JumpFrames()
    {
        float height = 0f, up = (float)_me.playerStats.JumpForce;
        int frames = 0;
        do { height += up; up -= (float)DemonicsPhysics.GRAVITY; frames++; } while (height > 0f);
        return frames;
    }

    private float JumpHeight()
    {
        float height = 0f;
        for (float up = (float)_me.playerStats.JumpForce; up > 0f; up -= (float)DemonicsPhysics.GRAVITY) height += up;
        return height;
    }

    private IEnumerator Lasts(string what, int fightFrames, float close, System.Action start, System.Func<bool> running)
    {
        start();
        float timeout = Time.time + 1f;
        while (!running() && Time.time < timeout) yield return null;
        float began = Time.time;
        timeout = Time.time + 4f;
        while (running() && Time.time < timeout) { Keys(); yield return null; }
        Assert.AreEqual(fightFrames * FightFrame, Time.time - began, close, $"Seconds the {what} lasts");
        yield return Seconds(1f);
    }

    /// <summary>On a fast screen he is drawn a bit further in every picture, not every second or third one.</summary>
    [UnityTest]
    public IEnumerator OnAFastScreen_EveryPictureMoves([Values(100, 144, 240)] int fps)
    {
        yield return Place(OutOfRange);
        Time.captureDeltaTime = 1f / fps;
        var drawn = new DrawnFighter(_me, GameplayManager.Instance.PlayerOne);
        Keys(Key.A);
        yield return Seconds(0.2f);
        drawn.Look();
        float before = drawn.X, step = (float)_me.playerStats.SpeedWalkBackwards * 60f / fps;
        for (int i = 0; i < 60; i++)
        {
            yield return null;
            drawn.Look();
            Assert.AreEqual(step, before - drawn.X, 0.12f * (float)_me.playerStats.SpeedWalkBackwards, $"Picture {i} at {fps} Hz");
            before = drawn.X;
        }
    }

    /// <summary>A button that is down only between two fight frames still counts, and only once.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator AQuickTap_IsNeverLost([Values(24, 60, 144, 240)] int fps)
    {
        for (int offset = 0; offset < 5; offset++)
        {
            yield return Place(OutOfRange);
            Time.captureDeltaTime = 1f / fps;
            yield return Frames(offset + 1);
            int attacks = 0;
            string last = _me.state;
            Keys(Key.J);
            yield return null;
            Keys();
            for (float end = Time.time + 1f; Time.time < end;)
            {
                yield return null;
                if (_me.state == "Attack" && last != "Attack") attacks++;
                last = _me.state;
            }
            Assert.AreEqual(1, attacks, $"Attacks from one tap at {fps} fps");
            Time.captureDeltaTime = OneFightFramePerDrawnFrame.Seconds;
        }
    }
}
