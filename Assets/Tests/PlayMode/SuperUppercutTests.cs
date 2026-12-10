using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// The super uppercut (down, forward + O) in the real fight: what it costs, that it never gets mixed up with the super
/// fireball, that it is faster and launches higher than the uppercut, and that both fighters stay on the screen.
/// How the opponent falls, lands and gets up: ShortKnockdownTests.
/// </summary>
public class SuperUppercutTests : FightTestBase
{
    private const int Bar = PlayerStatsSO.ARCANA_MULTIPLIER;
    /// <summary>Where the round clock, the lowest thing at the top, ends on a 16:9 screen.</summary>
    private const float HudBottom = 0.81f;
    /// <summary>The super uppercut's launch.</summary>
    private const float Launch = 70f;

    private static LaunchCamera FrameFor16By9()
    {
        var launch = Object.FindAnyObjectByType<LaunchCamera>();
        Assert.IsNotNull(launch, "No launch camera");
        launch.HudBottomOverride = HudBottom;
        return launch;
    }

    /// <summary>What the purple bar shows: full bars, and how full the next one is.</summary>
    private static void AssertMeterShows(int gauge)
    {
        PlayerUI hud = GameplayManager.Instance.PlayerOne.PlayerUI;
        Assert.AreEqual((gauge / Bar).ToString(), hud.ArcanaAmountText.text, $"Full bars shown for {gauge}");
        Assert.AreEqual(gauge == 3 * Bar ? Bar : gauge % Bar, hud.ArcanaSlider.value, 1f, $"Slider for {gauge}");
        Assert.AreEqual(Bar, hud.ArcanaSlider.maxValue, "One bar");
    }

    [UnityTest]
    public IEnumerator Costs_AndTheMeterShowsThem()
    {
        Assert.AreEqual(Bar, _uppercut.SuperCost, "The super uppercut should cost one bar");
        Assert.AreEqual(Bar / 2, SuperFireball.SuperCost, "The super fireball should cost half a bar");
        Assert.AreEqual(0, _uppercut.MeterCostFor(AttackButton.Heavy), "The uppercut should be free");

        int shot = 0;
        foreach ((Move move, int gauge, int left) in new[]
        {
            (Move.SuperUppercut, Bar, 0), (Move.SuperUppercut, Bar + Bar / 2, Bar / 2), (Move.SuperUppercut, 3 * Bar, 2 * Bar),
            (Move.SuperFireball, Bar / 2, 0), (Move.SuperFireball, Bar, Bar / 2), (Move.SuperFireball, Bar + Bar / 2, Bar), (Move.SuperFireball, 3 * Bar, 2 * Bar + Bar / 2),
            (Move.Uppercut, Bar, Bar), (Move.Uppercut, 0, 0),
        })
        {
            yield return Place(OutOfRange + 30f);
            while (_user.CooldownLeft(SuperFireball, Time.time) > 0f) yield return null;
            _me.arcanaGauge = gauge;
            yield return Frames(2);
            AssertMeterShows(gauge);
            Assert.IsTrue(CastWithMeter(move, gauge), $"{move} with {gauge}");
            Assert.AreEqual(left, _me.arcanaGauge, $"{move} with {gauge}");
            yield return Frames(2);
            AssertMeterShows(left);
            if (move == Move.SuperFireball && gauge == Bar) Shot("meter_half", ref shot);
            foreach (Fireball fireball in Object.FindObjectsByType<Fireball>(FindObjectsSortMode.None)) Object.Destroy(fireball.gameObject);
        }
        // Two super fireballs from one bar.
        yield return Place(OutOfRange + 30f);
        _me.arcanaGauge = Bar;
        for (int i = 0; i < 2; i++)
        {
            while (_user.CooldownLeft(SuperFireball, Time.time) > 0f || !_user.CanAct()) yield return null;
            Assert.IsTrue(CastWithMeter(Move.SuperFireball, _me.arcanaGauge), $"Super fireball {i + 1} of 2");
            foreach (Fireball fireball in Object.FindObjectsByType<Fireball>(FindObjectsSortMode.None)) Object.Destroy(fireball.gameObject);
            yield return null;
        }
        Assert.AreEqual(0, _me.arcanaGauge);
    }

    private bool CastWithMeter(Move move, int gauge)
    {
        _me.arcanaGauge = gauge;
        float t = Time.time;
        _user.Motion.Clear();
        _user.Motion.Feed(2, t - 0.15f);
        if (move == Move.SuperFireball) _user.Motion.Feed(1, t - 0.1f);
        _user.Motion.Feed(move == Move.SuperFireball ? 4 : 6, t - 0.05f);
        return _user.HandleButton(move == Move.Uppercut ? AttackButton.Heavy : AttackButton.MediumHeavy, t);
    }

    [UnityTest]
    public IEnumerator OnTheKeyboard_EachSuperComesOut_FacingEitherWay([Values(1, -1)] int facing)
    {
        Key forward = facing > 0 ? Key.D : Key.A, back = facing > 0 ? Key.A : Key.D;
        string seen = null;

        // Every way a hand does down, forward, O.
        yield return PlaceWithMeter(facing, Bar);
        yield return Tap(Key.S); yield return Tap(forward); Keys(Key.O);
        yield return NextMove(s => seen = s);
        Assert.AreEqual(SuperAttack, seen, "one after the other");
        Assert.AreEqual(0, _me.arcanaGauge);
        yield return PlaceWithMeter(facing, Bar);
        Keys(Key.S); yield return Frames(3); Keys(Key.S, forward); yield return Frames(3); Keys(forward); yield return Frames(3); Keys(forward, Key.O);
        yield return NextMove(s => seen = s);
        Assert.AreEqual(SuperAttack, seen, "rolled");
        yield return PlaceWithMeter(facing, Bar);
        Keys(Key.S); yield return Frames(3); Keys(Key.S, forward); yield return Frames(3); Keys(Key.S, forward, Key.O);
        yield return NextMove(s => seen = s);
        Assert.AreEqual(SuperAttack, seen, "down still held");
        // K and L in the same frame are O.
        yield return PlaceWithMeter(facing, Bar);
        yield return Tap(Key.S); yield return Tap(forward); Keys(Key.K, Key.L);
        yield return NextMove(s => seen = s);
        Assert.AreEqual(SuperAttack, seen, "K + L");

        // Down, back, O is always the super fireball.
        for (int i = 0; i < 2; i++)
        {
            yield return PlaceWithMeter(facing, 3 * Bar);
            Keys(Key.S); yield return Frames(3); Keys(Key.S, back); yield return Frames(3); Keys(back); yield return Frames(3); Keys(back, Key.O);
            yield return NextMove(s => seen = s);
            Assert.AreEqual("Super fireball", seen);
            Assert.AreEqual(3 * Bar - Bar / 2, _me.arcanaGauge);
        }

        // Both motions in one go: the one finished last.
        yield return PlaceWithMeter(facing, 3 * Bar);
        Keys(Key.S); yield return Frames(2); Keys(Key.S, back); yield return Frames(2); Keys(back); yield return Frames(2);
        Keys(Key.S); yield return Frames(2); Keys(Key.S, forward); yield return Frames(2); Keys(forward); yield return Frames(2); Keys(forward, Key.O);
        yield return NextMove(s => seen = s);
        Assert.AreEqual(SuperAttack, seen, "fireball motion, then uppercut motion");
        yield return PlaceWithMeter(facing, 3 * Bar);
        Keys(Key.S); yield return Frames(2); Keys(Key.S, forward); yield return Frames(2); Keys(forward); yield return Frames(2);
        Keys(Key.S); yield return Frames(2); Keys(Key.S, back); yield return Frames(2); Keys(back); yield return Frames(2); Keys(back, Key.O);
        yield return NextMove(s => seen = s);
        Assert.AreEqual("Super fireball", seen, "uppercut motion, then fireball motion");

        // L is still the normal uppercut, free of charge.
        yield return PlaceWithMeter(facing, Bar);
        yield return Tap(Key.S); yield return Tap(forward); Keys(Key.L);
        yield return NextMove(s => seen = s);
        Assert.AreEqual(Attack, seen, "L");
        Assert.AreEqual(Bar, _me.arcanaGauge);
        // O without a motion is a heavy attack, as before.
        yield return PlaceWithMeter(facing, Bar);
        Keys(Key.O);
        yield return NextMove(s => seen = s);
        Assert.AreEqual("5H", seen, "O alone");
        Assert.AreEqual(Bar, _me.arcanaGauge);
    }

    [UnityTest]
    public IEnumerator NotEnoughMeter_IsJustTheHeavyAttack_LikeTheSuperFireball()
    {
        string seen = null;
        yield return PlaceWithMeter(1, Bar - 1);
        yield return Tap(Key.S); yield return Tap(Key.D); Keys(Key.O);
        yield return NextMove(s => seen = s);
        Assert.AreEqual("5H", seen, "One short of a bar");
        Assert.AreEqual(Bar - 1, _me.arcanaGauge, "Meter spent on nothing");

        yield return PlaceWithMeter(1, Bar / 2 - 1);
        Keys(Key.S); yield return Frames(3); Keys(Key.S, Key.A); yield return Frames(3); Keys(Key.A); yield return Frames(3); Keys(Key.A, Key.O);
        yield return NextMove(s => seen = s);
        StringAssert.EndsWith("H", seen, "One short of half a bar");
        Assert.AreEqual(Bar / 2 - 1, _me.arcanaGauge, "Meter spent on nothing");

        // Half a bar is enough for the other super. He did not ask for that one.
        yield return PlaceWithMeter(1, Bar / 2);
        Keys(Key.S); yield return Frames(2); Keys(Key.S, Key.A); yield return Frames(2); Keys(Key.A); yield return Frames(2);
        Keys(Key.S); yield return Frames(2); Keys(Key.S, Key.D); yield return Frames(2); Keys(Key.D); yield return Frames(2); Keys(Key.D, Key.O);
        yield return NextMove(s => seen = s);
        Assert.AreEqual("5H", seen, "Half a bar, fireball motion, then uppercut motion");
        Assert.AreEqual(Bar / 2, _me.arcanaGauge, "Paid for a fireball he did not ask for");
    }

    [UnityTest]
    public IEnumerator IsFaster_AndLaunchesMuchHigher_ThanTheUppercut()
    {
        var speed = new Dictionary<Move, int>();
        var height = new Dictionary<Move, float>();
        var damage = new Dictionary<Move, int>();
        foreach (Move move in new[] { Move.Uppercut, Move.SuperUppercut, Move.SuperFireball })
        {
            yield return Place(Close);
            int health = _foe.health;
            Record();
            Assert.IsTrue(CastMove(move), $"{move} did not come out");
            int frames = 0;
            while (_foe.health == health && frames < 60) { frames++; yield return null; }
            speed[move] = frames;
            yield return UntilRecovered();
            float top = 0f;
            foreach (MotionRecorder.Sample s in _recorder.Samples) top = Mathf.Max(top, s.height);
            height[move] = top;
            damage[move] = health - _foe.health;
        }
        foreach (string attack in new[] { Attack, SuperAttack })
        {
            Assert.IsTrue(UppercutPower.Timing.TryRead(_me.playerStats._animation, attack, out UppercutPower.Timing timing));
            Debug.Log($"[SuperUppercut] {attack}: startup {timing.startup}, active {timing.active}, recovery {timing.recovery}, total {timing.Total}");
        }
        foreach (Move move in speed.Keys) Debug.Log($"[SuperUppercut] {move}: hits after {speed[move]} frames, {height[move]:0.0} high, damage {damage[move]}");
        UppercutPower.Timing.TryRead(_me.playerStats._animation, Attack, out UppercutPower.Timing normal);
        UppercutPower.Timing.TryRead(_me.playerStats._animation, SuperAttack, out UppercutPower.Timing super);
        Assert.Less(super.startup, normal.startup, "Should start faster");
        Assert.Less(super.Total, normal.Total, "Should be over faster");
        Assert.AreEqual(normal.startup - super.startup, speed[Move.Uppercut] - speed[Move.SuperUppercut], 1, "Should also hit faster in the fight");
        Assert.AreEqual(18f, height[Move.Uppercut], 1f, "A small but clearly visible pop-up");
        Assert.AreEqual(10f, height[Move.SuperFireball], 1f, "The super fireball's hop");
        Assert.AreEqual(Launch, height[Move.SuperUppercut], 1f, "Almost to the top of the screen");
        Assert.Greater(damage[Move.SuperUppercut], damage[Move.Uppercut], "Should be the stronger one");
    }

    [UnityTest]
    public IEnumerator BothFightersStayOnTheScreen_ClearOfTheHud([Values("open", "wall", "villain at the wall", "far", "air")] string where)
    {
        LaunchCamera launch = FrameFor16By9();
        float wall = (float)DemonicsPhysics.ARENA_HALF_WIDTH;
        foreach (int facing in new[] { 1, -1 })
        {
            string what = $"{where}, facing {facing}";
            float distance = where == "far" || where == "air" ? 50f : Close;
            float foeX = where == "wall" ? wall : where == "villain at the wall" ? -wall + Close : where == "far" ? -20f : 12f;
            yield return Place(distance, facing, facing * foeX);
            yield return Seconds(0.8f); // the camera settles
            Assert.IsFalse(launch.IsFraming, "Only during a big launch");
            if (where == "air")
            {
                ReleaseFoe();
                NetworkInput.TWO_UP_INPUT = true;
                float limit = Time.realtimeSinceStartup + 3f;
                while (_foe.position.y < DemonicsPhysics.GROUND_POINT + (DemonFloat)25 && Time.realtimeSinceStartup < limit) yield return null;
                ReleaseFoe();
                NetworkInput.TWO_NEUTRAL_INPUT = true;
            }
            Record(facing > 0 ? 4 : 0, true);
            if (where == "far" || where == "air") ExternalHits.Queue(_foe, HitOf(Move.SuperUppercut), _foe.position);
            else Assert.IsTrue(CastSuperUppercut(), "No super uppercut");
            yield return UntilState("Airborne");
            bool framed = false;
            int shot = 0;
            float last = -1f;
            while (_foe.state == "Airborne")
            {
                yield return null;
                framed |= launch.IsFraming;
                float y = (float)_foe.position.y;
                if (shot == 0 && !_foe.hitstop && y < last) Shot($"launch_top_{where.Replace(' ', '_')}_{(facing > 0 ? "right" : "left")}", ref shot);
                last = y;
            }
            Assert.IsTrue(framed, "The camera did not follow");
            yield return UntilRecovered();
            _recorder.SaveFilm($"launch_{where.Replace(' ', '_')}");

            float highest = 0f, lowest = 1f, height = 0f, left = 1f, right = 0f;
            foreach (MotionRecorder.Sample s in _recorder.Samples)
            {
                height = Mathf.Max(height, s.height);
                if (s.state != "Airborne" && s.state != "HardKnockdown") continue;
                highest = Mathf.Max(highest, s.screenTop, s.otherTop);
                lowest = Mathf.Min(lowest, s.screenFeet, s.otherFeet);
                left = Mathf.Min(left, s.screenX, s.otherX);
                right = Mathf.Max(right, s.screenX, s.otherX);
            }
            Debug.Log($"[Launch] {what}: {height:0.0} high; on the screen from {lowest:0.000} to {highest:0.000} (clock at {HudBottom}), x {left:0.00}-{right:0.00}");
            Assert.AreEqual(Launch, height, 1.5f, $"{what}: always the same height");
            Assert.LessOrEqual(highest, HudBottom, $"{what}: behind the round clock");
            Assert.Greater(highest, HudBottom - 0.06f, $"{what}: should go almost to the top");
            Assert.GreaterOrEqual(lowest, 0f, $"{what}: feet below the screen");
            Assert.GreaterOrEqual(left, 0.05f, $"{what}: off the side");
            Assert.LessOrEqual(right, 0.95f, $"{what}: off the side");

            // And back to the normal picture.
            yield return Seconds(0.5f);
            Assert.IsFalse(launch.IsFraming, "Still framing after the landing");
        }
    }

    [UnityTest]
    public IEnumerator OnAnotherScreenShape_StaysBelowTheHud()
    {
        // The tests' own 4:3 window, measured from the real health bar and clock.
        var launch = Object.FindAnyObjectByType<LaunchCamera>();
        yield return Place(Close);
        Debug.Log($"[Launch] {Screen.width}x{Screen.height}: the HUD ends at {launch.HudBottom():0.000}");
        if (Screen.width == 640 && Screen.height == 480) Assert.AreEqual(0.788f, launch.HudBottom(), 0.01f, "There the health bars hang lower than the clock");
        Record();
        Assert.IsTrue(CastSuperUppercut(), "No super uppercut");
        yield return UntilRecovered();
        float highest = 0f, lowest = 1f;
        foreach (MotionRecorder.Sample s in _recorder.Samples)
        {
            highest = Mathf.Max(highest, s.screenTop);
            lowest = Mathf.Min(lowest, s.screenFeet, s.otherFeet);
        }
        Debug.Log($"[Launch] {Screen.width}x{Screen.height}: from {lowest:0.000} to {highest:0.000}");
        Assert.LessOrEqual(highest, launch.HudBottom(), "Behind the HUD");
        Assert.GreaterOrEqual(lowest, 0f, "Feet below the screen");
    }

    [UnityTest]
    public IEnumerator OtherMoves_DoNotTouchTheCamera([Values(Move.Uppercut, Move.SuperFireball)] Move move)
    {
        LaunchCamera launch = FrameFor16By9();
        yield return Place(Close);
        Assert.IsTrue(CastMove(move), "Did not come out");
        bool dimmed = false;
        yield return UntilState("Airborne");
        while (_foe.state != "Idle")
        {
            Assert.IsFalse(launch.IsFraming, "Only the big launch moves the camera");
            dimmed |= Object.FindAnyObjectByType<StageDim>() != null;
            yield return null;
        }
        Assert.IsFalse(dimmed, "Only the super uppercut darkens the stage");
    }

    [UnityTest]
    public IEnumerator LooksAndFeels_Stronger()
    {
        // What the uppercut does, then the same for the super: the freeze, the swing, the leap, the trail, the dark stage.
        var freeze = new Dictionary<Move, int>();
        foreach (Move move in new[] { Move.Uppercut, Move.SuperUppercut })
        {
            bool super = move == Move.SuperUppercut;
            yield return Place(Close);
            Record(super ? 2 : 0, true);
            Assert.IsTrue(CastMove(move), "Did not come out");
            UppercutSwing swing = Object.FindAnyObjectByType<UppercutSwing>();
            Assert.AreEqual(super, swing.Core != null, "Only the super's swing has a bright core");
            bool trail = false, dim = false, core = false, launchSound = false;
            AudioSource hitSound = SoundNamed("Shadowbreak");
            while (_me.state == "Attack" || _foe.state == "Airborne")
            {
                trail |= Object.FindAnyObjectByType<Afterimage>() != null;
                StageDim dark = Object.FindAnyObjectByType<StageDim>();
                dim |= dark != null && dark.Renderer.color.a > 0.5f;
                core |= swing != null && swing.Core != null && swing.Core.enabled;
                launchSound |= hitSound.isPlaying;
                yield return null;
            }
            yield return UntilIdle();
            _recorder.SaveFilm("super_uppercut_close");
            float leap = 0f;
            int frozen = 0;
            foreach (MotionRecorder.Sample s in _recorder.Samples)
            {
                leap = Mathf.Max(leap, s.otherHeight);
                if (s.state == "Airborne" && s.hitstop) frozen++;
            }
            freeze[move] = frozen;
            Debug.Log($"[SuperUppercut] {move}: freeze {frozen} frames, leaps {leap:0.0}, trail {trail}, dark stage {dim}, own sound {launchSound}");
            Assert.AreEqual(super, trail, "Trail");
            Assert.AreEqual(super, dim, "Dark stage");
            Assert.AreEqual(super, core, "Bright core");
            if (!Application.isBatchMode || launchSound) Assert.AreEqual(super, launchSound, "Own sound");
            Assert.AreEqual(super ? 26f : 0f, leap, 1f, "The villain's leap");
            yield return Seconds(0.7f);
            Assert.IsNull(Object.FindAnyObjectByType<Afterimage>(), "The trail stays");
            Assert.IsNull(Object.FindAnyObjectByType<StageDim>(), "The stage stays dark");
            Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, (float)_me.position.y, 0.01f, "He should have landed");
            Assert.AreEqual(Quaternion.identity, _user.Skin.Renderer.transform.localRotation, "He should stand straight again");
        }
        Assert.Greater(freeze[Move.SuperUppercut], freeze[Move.Uppercut], "A longer impact freeze");
        Assert.Greater(_uppercut.SuperAttack.cameraShaker.intensity, _uppercut.Attack.cameraShaker.intensity, "A stronger shake");
    }

    [UnityTest]
    public IEnumerator Blocked_OnlyChips_CostsTheBar_AndIsPunishable()
    {
        yield return Place(Close + 4f);
        int health = _foe.health;
        yield return FoeHolds(new Vector2Int(_me.flip, 0)); // away from us = block
        _me.arcanaGauge = Bar;
        Record(3, true);
        Assert.IsTrue(Cast(AttackButton.MediumHeavy), "No super uppercut");
        Assert.AreEqual(0, _me.arcanaGauge, "Costs the bar, blocked or not");
        var states = new HashSet<string>();
        int foeFreeFor = 0;
        bool dark = false;
        while (_me.state == "Attack")
        {
            states.Add(_foe.state);
            if (states.Contains("Block") && _foe.state != "Block") foeFreeFor++;
            dark |= Object.FindAnyObjectByType<StageDim>() != null;
            yield return null;
        }
        _recorder.SaveFilm("super_uppercut_blocked");
        Debug.Log($"[SuperUppercut] blocked: {string.Join(", ", states)}; chip {health - _foe.health}; opponent free {foeFreeFor} frames earlier");
        Assert.IsTrue(states.Contains("Block"), "Not blocked");
        Assert.IsFalse(states.Contains("Airborne"), "Launched through the block");
        Assert.IsFalse(dark, "The stage should only go dark on a hit");
        Assert.Less(health - _foe.health, DamageOf(Move.SuperUppercut) / 2, "A block should only chip");
        Assert.Greater(foeFreeFor, 5, "Should be punishable");
        Assert.AreEqual("Idle", _me.state);
        Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, (float)_me.position.y, 0.01f, "He should have landed");
    }

    [UnityTest]
    public IEnumerator Whiffed_CostsTheBar_AndLeavesHimOpen()
    {
        yield return Place(OutOfRange);
        int health = _foe.health;
        _me.arcanaGauge = Bar;
        Record(3, true);
        Assert.IsTrue(Cast(AttackButton.MediumHeavy), "No super uppercut");
        UppercutPower.Timing.TryRead(_me.playerStats._animation, SuperAttack, out UppercutPower.Timing timing);
        int frames = 0;
        float leap = 0f;
        while (_me.state == "Attack" && frames < 200)
        {
            Assert.AreEqual(SuperAttack, _me.animation, "Cancelled into something else");
            NetworkInput.ONE_LIGHT_INPUT = frames % 4 < 2;
            leap = Mathf.Max(leap, (float)(_me.position.y - DemonicsPhysics.GROUND_POINT));
            frames++;
            yield return null;
        }
        NetworkInput.ONE_LIGHT_INPUT = false;
        _recorder.SaveFilm("super_uppercut_whiff");
        Assert.AreEqual(timing.Total, frames, 2, "Busy for the whole move");
        Assert.AreEqual(26f, leap, 1f, "Leaps without a hit too");
        Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, (float)_me.position.y, 0.01f, "He should have landed");
        Assert.AreEqual(health, _foe.health, "Hit from out of range");
        Assert.AreEqual("Idle", _foe.state);
        Assert.AreEqual(0, _me.arcanaGauge, "The bar is gone");
        Assert.Greater(timing.recovery, timing.startup + timing.active, "A whiff should leave him open");
    }

    [UnityTest]
    public IEnumerator HitOutOfTheLeap_HeFallsToTheGround([Values("5L", "fireball", "knockdown")] string by)
    {
        yield return Place(OutOfRange);
        Assert.IsTrue(CastSuperUppercut(), "No super uppercut");
        while (_me.state == "Attack" && _me.position.y < DemonicsPhysics.GROUND_POINT + (DemonFloat)20) yield return null;
        Assert.AreEqual("Attack", _me.state);
        int health = _me.health;
        AttackNetwork hit = by == "5L" ? State.SetAttack(InputEnum.Light, _foe.playerStats.m5L)
            : by == "fireball" ? SuperFireball.HitFor(_foe.playerStats, AttackButton.Light) : HitOf(Move.Uppercut);
        ExternalHits.Queue(_me, hit, _me.position);
        yield return Frames(3);
        Assert.Less(_me.health, health, "Not hit");
        Assert.AreNotEqual("Attack", _me.state, "The leap should not be safe");
        float timeout = Time.realtimeSinceStartup + 8f;
        while (_me.state != "Idle" && Time.realtimeSinceStartup < timeout)
        {
            AssertInBounds(_me);
            yield return null;
        }
        Assert.AreEqual("Idle", _me.state, "Stuck after being hit out of the leap");
        Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, (float)_me.position.y, 0.01f, "Hovers");
        Assert.IsNull(Object.FindAnyObjectByType<UppercutSwing>(), "The swing outlived the move");
    }

    [UnityTest]
    public IEnumerator KnocksOut_OnTheScreen_AndTheNextRoundStarts()
    {
        FrameFor16By9();
        yield return Place(Close);
        _foe.health = _foe.healthRecoverable = 100;
        Record(6, true);
        Assert.IsTrue(CastSuperUppercut(), "No super uppercut");
        float timeout = Time.realtimeSinceStartup + 10f;
        while (_foe.state != "Death" && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.AreEqual("Death", _foe.state, "Not knocked out");
        yield return Seconds(0.4f);
        _recorder.SaveFilm("super_uppercut_ko");
        _recorder.FilmEvery = 0;
        float highest = 0f, lowest = 1f;
        int frozen = _recorder.Samples.FindAll(s => s.state == "Airborne" && s.hitstop).Count;
        foreach (MotionRecorder.Sample s in _recorder.Samples)
        {
            if (s.state != "Airborne") continue;
            highest = Mathf.Max(highest, s.screenTop);
            lowest = Mathf.Min(lowest, Mathf.Min(s.screenFeet, s.otherFeet));
        }
        Assert.AreEqual(64, frozen, 4, "The knockout's freeze should be as long as after any heavy attack");
        Debug.Log($"[Launch] knockout: freeze {frozen} frames, on the screen from {lowest:0.000} to {highest:0.000}");
        Assert.LessOrEqual(highest, HudBottom + 0.02f, "Behind the round clock");
        Assert.GreaterOrEqual(lowest, 0f, "Feet below the screen");
        timeout = Time.realtimeSinceStartup + 25f;
        while (!(GameSimulation.Run && _foe.health > 5000) && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(GameSimulation.Run, "The next round never started");
        Assert.AreEqual(_foe.playerStats.maxHealth, _foe.health);
        Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, (float)_me.position.y, 0.01f, "Hovers in the next round");
    }

    // ---- helpers ----

    private IEnumerator PlaceWithMeter(int facing, int gauge)
    {
        foreach (Fireball fireball in Object.FindObjectsByType<Fireball>(FindObjectsSortMode.None)) Object.Destroy(fireball.gameObject);
        yield return null;
        yield return Place(OutOfRange + 30f, facing);
        while (_user.CooldownLeft(SuperFireball, Time.time) > 0f) yield return null;
        _me.arcanaGauge = gauge;
    }

    /// <summary>The attack that comes out of the keys just pressed, or "Super fireball".</summary>
    private IEnumerator NextMove(System.Action<string> result)
    {
        string move = "";
        for (int i = 0; i < 8 && move == ""; i++)
        {
            yield return null;
            if (_me.state == "Attack") move = _me.attackNetwork.name;
            else if (Object.FindAnyObjectByType<Fireball>() != null) move = "Super fireball";
        }
        result(move);
        Keys();
    }

    private IEnumerator UntilIdle()
    {
        float timeout = Time.realtimeSinceStartup + 8f;
        while ((_foe.state != "Idle" || _me.state != "Idle") && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.AreEqual("Idle", _foe.state);
        Assert.AreEqual("Idle", _me.state);
        yield return Frames(2);
    }

    private AudioSource SoundNamed(string name) => _user.Player.GetComponentInChildren<Audio>().Sound(name).source;
}
