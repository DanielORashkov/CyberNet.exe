using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The fight runs at 60 frames a second, however fast the game is drawn. The tests count drawn frames, so while they
/// run every drawn frame lasts exactly one fight frame, on every computer. (No namespace: it counts for all tests.)
/// </summary>
[SetUpFixture]
public class OneFightFramePerDrawnFrame
{
    public const float Seconds = 1f / FightTiming.FramesPerSecond;

    [OneTimeSetUp]
    public void Begin() => Time.captureDeltaTime = Seconds;

    [OneTimeTearDown]
    public void End() => Time.captureDeltaTime = 0f;
}
