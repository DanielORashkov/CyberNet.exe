using NUnit.Framework;
using UnityEngine;

/// <summary>The clock that gives the fight the same speed on every computer (FightClock).</summary>
public class FightClockTests
{
    private readonly FightClock _clock = new FightClock();

    [SetUp]
    public void Reset() => _clock.Reset();

    [TestCase(24f)]
    [TestCase(30f)]
    [TestCase(45f)]
    [TestCase(60f)]
    [TestCase(75f)]
    [TestCase(100f)]
    [TestCase(120f)]
    [TestCase(144f)]
    [TestCase(165f)]
    [TestCase(240f)]
    [TestCase(1000f)]
    public void TenSeconds_Are600FightFrames_AtAnyFrameRate(float fps)
    {
        int ran = 0;
        for (int i = 0; i < Mathf.RoundToInt(fps * 10f); i++) ran += _clock.Advance(1.0 / fps);
        Assert.AreEqual(600, ran, 1, $"{fps} fps");
    }

    [Test]
    public void A60HzScreen_GetsExactlyOneFightFrameEach([Values(59.94f, 60f, 60.3f)] float hertz)
    {
        for (int i = 0; i < 2000; i++)
        {
            Assert.AreEqual(1, _clock.Advance(1.0 / hertz), $"Drawn frame {i}: a double or missing fight frame is a hiccup");
            Assert.AreEqual(1f, _clock.Alpha, "Draws something old");
        }
    }

    /// <summary>What is on the screen moves on by as much time as has passed, whatever the frame times are.</summary>
    [TestCase(144f, 0f)]
    [TestCase(75f, 0f)]
    [TestCase(45f, 0f)]
    [TestCase(100f, 0.3f)]
    [TestCase(50f, 0.3f)]
    public void TheDrawing_MovesEvenly(float fps, float uneven)
    {
        Random.InitState(5);
        double ran = 0, before = 0;
        for (int i = 0; i < 1000; i++)
        {
            double seconds = (1f + Random.Range(-uneven, uneven)) / fps;
            ran += _clock.Advance(seconds);
            double shown = ran - 1 + _clock.Alpha;
            // It may run up to a tenth of a frame ahead of the fight; then it waits there.
            if (i > 0) Assert.AreEqual(seconds * 60, shown - before, 0.11, $"Drawn frame {i}");
            before = shown;
        }
    }

    [Test]
    public void AfterAHitch_ItDoesNotRace()
    {
        for (int i = 0; i < 10; i++) _clock.Advance(1.0 / 60);
        Assert.AreEqual(FightTiming.MaxCatchUp, _clock.Advance(0.5), 1, "Half a second must not be fought out in one picture");
        int ran = 0;
        for (int i = 0; i < 60; i++)
        {
            int frames = _clock.Advance(1.0 / 60);
            Assert.AreEqual(1, frames, $"Frame {i} after the hitch");
            ran += frames;
        }
        Assert.AreEqual(60, ran);
        Assert.AreEqual(1f, _clock.Alpha, 0.001f, "It should be back in step with the screen within a second");
    }

    [Test]
    public void WhilePaused_NothingHappens()
    {
        _clock.Advance(1.0 / 144);
        float alpha = _clock.Alpha;
        for (int i = 0; i < 100; i++)
        {
            Assert.AreEqual(0, _clock.Advance(0));
            Assert.AreEqual(0f, _clock.Frames);
            Assert.AreEqual(alpha, _clock.Alpha, "The picture moves");
        }
    }
}
