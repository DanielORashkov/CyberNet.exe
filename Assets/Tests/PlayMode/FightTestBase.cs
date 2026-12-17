using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>The three moves that end in a short knockdown.</summary>
public enum Move { Uppercut, SuperFireball, SuperUppercut }

/// <summary>A test in the real fight (FightSpace), the player on a keyboard and the CPU switched off.</summary>
public abstract class FightTestBase
{
    protected const string Attack = "6H", SuperAttack = "8H";
    /// <summary>The uppercuts don't reach him out of range; far away no attack at all does (the medium ones slide forward).</summary>
    protected const float Close = 24f, OutOfRange = 60f, FarAway = 100f;

    protected Keyboard _keyboard;
    protected InputSettings.BackgroundBehavior _oldBackground;
    protected InputSettings.EditorInputBehaviorInPlayMode _oldEditorBehavior;
    protected PowerUser _user;
    protected PlayerNetwork _me, _foe;
    protected UppercutPower _uppercut;
    protected MotionRecorder _recorder;

    [UnitySetUp]
    public IEnumerator StartFight()
    {
        // A keyboard before the fight loads makes player 1 a human. (Batchmode has no window focus: let input through.)
        InputSettings settings = InputSystem.settings;
        _oldBackground = settings.backgroundBehavior;
        _oldEditorBehavior = settings.editorInputBehaviorInPlayMode;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>();
        _keyboard.MakeCurrent();

        PlatformerLevel.SkipToBattle = true; // straight into the fight
        SceneManager.LoadScene("FightSpace");
        yield return null; // let the previous test's scenes unload first
        yield return null;
        _user = null;
        float started = Time.realtimeSinceStartup, timeout = started + 60f;
        int firstFrame = Time.frameCount;
        while (Time.realtimeSinceStartup < timeout)
        {
            if (_user == null) _user = PowerUser.Of(playerOne: true);
            if (_user != null && GameplayManager.Instance != null)
            {
                if (GameplayManager.Instance.IsDialogueRunning) GameplayManager.Instance.SkipIntro();
                if (_user.CanAct() && GameSimulation.Run) break;
                // The simulation counts the intro in rendered frames (880 of them): don't sit through it.
                if (GameplayManager.Instance.HasGameStarted && !GameSimulation._introPlayed && GameSimulation.IntroFrame > 1)
                    GameSimulation.IntroFrame = 1;
            }
            yield return null;
        }
        string progress = $"{Time.frameCount - firstFrame} frames in {Time.realtimeSinceStartup - started:0.0}s, user={_user != null}, " +
            $"started={GameplayManager.Instance?.HasGameStarted}, dialogue={GameplayManager.Instance?.IsDialogueRunning}, run={GameSimulation.Run}, " +
            $"intro frame={GameSimulation.IntroFrame} played={GameSimulation._introPlayed}, timeScale={Time.timeScale}, P1={GameSimulation._players?[0]?.state}";
        Debug.Log($"[Fight] start: {progress}");
        Assert.IsTrue(_user != null && _user.CanAct() && GameSimulation.Run, $"Fight never started: {progress}");
        foreach (var cpu in Object.FindObjectsByType<CpuController>(FindObjectsSortMode.None))
            cpu.enabled = false;
        _me = GameSimulation._players[0];
        _foe = GameSimulation._players[1];
        Assert.IsFalse(_me.isAi, "Player 1 should be on the keyboard");
        _uppercut = null;
        foreach (PowerItem item in _user.Inventory.Items)
            if (item is UppercutPower power) _uppercut = power;
        Assert.IsNotNull(_uppercut, "The villain does not have the uppercut");
        Assert.AreEqual(Attack, _uppercut.Attack.name);
        Assert.AreEqual(SuperAttack, _uppercut.SuperAttack.name);
        yield return FoeHolds(Vector2Int.zero);
    }

    [UnityTearDown]
    public IEnumerator EndFight()
    {
        Keys();
        yield return null;
        ReleaseFoe();
        TrainingSettings.ShowHurtboxes = false;
        InputSystem.RemoveDevice(_keyboard);
        InputSystem.settings.backgroundBehavior = _oldBackground;
        InputSystem.settings.editorInputBehaviorInPlayMode = _oldEditorBehavior;
    }

    protected int ExpectedDamage() => (int)(_uppercut.Attack.damage / _foe.playerStats.Defense);

    /// <summary>A single hit takes 120 less from the recoverable health than from the health (State.CalculateRecoverableDamage).</summary>
    protected int RecoverableLoss(int damage) => (int)(damage / _foe.playerStats.Defense - 120f);

    /// <summary>Down, forward and the button, as PowerUser sees them.</summary>
    protected bool Cast(AttackButton button = AttackButton.Heavy)
    {
        float t = Time.time;
        _user.Motion.Clear();
        _user.Motion.Feed(2, t - 0.1f);
        _user.Motion.Feed(6, t - 0.05f);
        return _user.HandleButton(button, t);
    }

    /// <summary>Down, down-back, back and O, with the super meter for it.</summary>
    protected bool CastSuperFireball()
    {
        float t = Time.time;
        _me.arcanaGauge = SuperFireball.SuperCost;
        _user.Motion.Clear();
        _user.Motion.Feed(2, t - 0.15f);
        _user.Motion.Feed(1, t - 0.1f);
        _user.Motion.Feed(4, t - 0.05f);
        return _user.HandleButton(AttackButton.MediumHeavy, t);
    }

    /// <summary>Down, forward and O, with the super meter for it.</summary>
    protected bool CastSuperUppercut()
    {
        _me.arcanaGauge = _uppercut.SuperCost;
        return Cast(AttackButton.MediumHeavy);
    }

    /// <summary>Down, forward and U (J + K), with the super meter for it.</summary>
    protected bool CastBoostedUppercut()
    {
        _me.arcanaGauge = _uppercut.BoostCost;
        return Cast(AttackButton.LightMedium);
    }

    /// <summary>Down, down-back, back and the button, as PowerUser sees them (no meter added).</summary>
    protected bool CastFireball(AttackButton button)
    {
        float t = Time.time;
        _user.Motion.Clear();
        _user.Motion.Feed(2, t - 0.15f);
        _user.Motion.Feed(1, t - 0.1f);
        _user.Motion.Feed(4, t - 0.05f);
        return _user.HandleButton(button, t);
    }

    protected static int FireballCount => Object.FindObjectsByType<Fireball>(FindObjectsSortMode.None).Length;

    protected AttackNetwork HitOf(Move move) => move == Move.SuperFireball
        ? SuperFireball.HitFor(_me.playerStats, AttackButton.MediumHeavy)
        : State.SetAttack(InputEnum.Heavy, move == Move.SuperUppercut ? _uppercut.SuperAttack : _uppercut.Attack);

    protected bool CastMove(Move move) => move == Move.Uppercut ? Cast() : move == Move.SuperUppercut ? CastSuperUppercut() : CastSuperFireball();

    /// <summary>Damage of one clean hit.</summary>
    protected int DamageOf(Move move) => (int)(HitOf(move).damage / _foe.playerStats.Defense);

    protected void Record(int filmEvery = 0, bool whole = false)
    {
        if (_recorder != null) Object.Destroy(_recorder.gameObject);
        _recorder = MotionRecorder.Follow(_foe, GameplayManager.Instance.PlayerTwo);
        _recorder.FilmEvery = filmEvery;
        _recorder.FilmWhole = whole;
    }

    /// <summary>Until he was hit and is back on his feet.</summary>
    protected IEnumerator UntilRecovered(float seconds = 12f)
    {
        bool wasHit = false;
        float timeout = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < timeout && !(wasHit && _foe.state == "Idle"))
        {
            wasHit |= _foe.state != "Idle";
            yield return null;
        }
        Assert.IsTrue(wasHit, "Never hit");
        Assert.AreEqual("Idle", _foe.state, "Stuck: never got back up");
        yield return Frames(2); // and the drawing with him
    }

    protected IEnumerator UntilState(string state, float seconds = 4f)
    {
        float timeout = Time.realtimeSinceStartup + seconds;
        while (_foe.state != state && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.AreEqual(state, _foe.state);
    }

    protected FireballPower SuperFireball => (FireballPower)_user.Inventory.Items[0];

    /// <summary>Both idle, healthy and ready, this far apart, with the villain facing that way.</summary>
    protected IEnumerator Place(float distance, int facing = 1, float? foeX = null)
    {
        Keys();
        yield return FoeHolds(Vector2Int.zero);
        float timeout = Time.realtimeSinceStartup + 10f;
        while (Time.realtimeSinceStartup < timeout &&
               (_me.state != "Idle" || _foe.state != "Idle" || _user.CooldownLeft(_uppercut, Time.time) > 0f
                || Object.FindAnyObjectByType<Fireball>() != null))
            yield return null;
        Assert.AreEqual("Idle", _me.state);
        Assert.AreEqual("Idle", _foe.state);
        float x = foeX ?? facing * distance / 2f;
        _foe.position = new DemonVector2((DemonFloat)x, DemonicsPhysics.GROUND_POINT);
        _me.position = new DemonVector2((DemonFloat)(x - facing * distance), DemonicsPhysics.GROUND_POINT);
        _me.health = _me.healthRecoverable = _me.playerStats.maxHealth;
        _foe.health = _foe.healthRecoverable = _foe.playerStats.maxHealth;
        _user.Motion.Clear();
        yield return Frames(4); // face each other
        Assert.AreEqual(facing, _me.flip, "Facing");
        Assert.AreEqual(facing > 0, _user.FacingRight, "Facing");
    }

    /// <summary>Fight frames so far.</summary>
    protected static int Now => DemonicsWorld.Frame;

    protected static bool IsFree(PlayerNetwork p) => p.state is "Idle" or "Walk" or "Crouch";

    /// <summary>Place, for the tests that do it many times: with a full burst gauge, no super meter and the clock wound back.</summary>
    protected IEnumerator Ready(float distance)
    {
        GameSimulation.Timer = GameSimulation._timerMax;
        yield return Place(distance);
        _me.shadowGauge = _foe.shadowGauge = GameSimulation.maxShadowGauge;
        _me.arcanaGauge = 0;
        yield return Frames(10);
    }

    protected IEnumerator Until(System.Func<bool> condition, string what, int frames = 400)
    {
        for (int i = 0; i < frames && !condition(); i++) yield return null;
        Assert.IsTrue(condition(), $"{what}: not within {frames} frames ({_me.state}, {_foe.state})");
    }

    /// <summary>
    /// Calls step right before each fight frame until it returns true. Frame-exact, where a coroutine can see several fight
    /// frames go by between two of its steps: what step presses counts in the very next fight frame. Fails after this many.
    /// </summary>
    protected IEnumerator BeforeEachFightFrame(System.Func<bool> step, int fightFrames, string what)
    {
        int seen = 0;
        bool done = false;
        void Before()
        {
            if (done || seen >= fightFrames) return;
            seen++;
            done = step();
        }
        SharedGame.GameManager.BeforeFrame += Before;
        try
        {
            float timeout = Time.realtimeSinceStartup + 30f;
            while (!done && seen < fightFrames && Time.realtimeSinceStartup < timeout) yield return null;
        }
        finally
        {
            SharedGame.GameManager.BeforeFrame -= Before;
        }
        Assert.IsTrue(done, $"{what}: not within {fightFrames} fight frames ({_me.state}, {_foe.state})");
    }

    protected static void ReleaseFoe()
    {
        NetworkInput.TWO_UP_INPUT = NetworkInput.TWO_DOWN_INPUT = NetworkInput.TWO_LEFT_INPUT = NetworkInput.TWO_RIGHT_INPUT = false;
        NetworkInput.TWO_UP_LEFT_INPUT = NetworkInput.TWO_UP_RIGHT_INPUT = NetworkInput.TWO_DOWN_LEFT_INPUT = NetworkInput.TWO_DOWN_RIGHT_INPUT = false;
        NetworkInput.TWO_LIGHT_INPUT = NetworkInput.TWO_MEDIUM_INPUT = NetworkInput.TWO_HEAVY_INPUT = false;
        NetworkInput.TWO_ARCANA_INPUT = NetworkInput.TWO_GRAB_INPUT = NetworkInput.TWO_SHADOW_INPUT = false;
        NetworkInput.TWO_NEUTRAL_INPUT = false;
    }

    protected static IEnumerator FoeHolds(Vector2Int direction)
    {
        ReleaseFoe();
        yield return Frames(2);
        if (direction.x > 0) NetworkInput.TWO_RIGHT_INPUT = true;
        else if (direction.x < 0) NetworkInput.TWO_LEFT_INPUT = true;
        else NetworkInput.TWO_NEUTRAL_INPUT = true;
        yield return Frames(2);
    }

    protected static void AssertInBounds(PlayerNetwork p)
    {
        float limit = (float)DemonicsPhysics.ARENA_HALF_WIDTH + 0.01f;
        Assert.LessOrEqual(Mathf.Abs((float)p.position.x), limit, "Outside the stage");
        Assert.GreaterOrEqual((float)p.position.y, (float)DemonicsPhysics.GROUND_POINT - 0.01f, "Below the ground");
    }

    protected void Keys(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

    protected IEnumerator Tap(Key key)
    {
        Keys(key);
        yield return Frames(3);
        Keys();
        yield return Frames(2);
    }

    /// <summary>The attack that comes out of the keys just pressed ("" if none).</summary>
    protected IEnumerator NextAttack(System.Action<string> result)
    {
        string attack = "";
        for (int i = 0; i < 8 && attack == ""; i++)
        {
            yield return null;
            if (_me.state == "Attack") attack = _me.attackNetwork.name;
        }
        result(attack);
        Keys();
    }

    protected static IEnumerator Frames(int count)
    {
        for (int i = 0; i < count; i++) yield return null;
    }

    protected static IEnumerator Seconds(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
    }

    protected static void Shot(string name, ref int count)
    {
        count++;
        string dir = System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");
        if (!string.IsNullOrEmpty(dir))
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), FightSpaceSceneTests.RenderAllCameras(1600, 900).EncodeToPNG());
    }
}
