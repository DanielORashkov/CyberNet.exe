using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>The platformer before the fight: Part1, then Part2, then the enemy starts the fight.</summary>
public class PlatformerTests
{
    private Keyboard _keyboard;
    private InputSettings.BackgroundBehavior _oldBackground;
    private InputSettings.EditorInputBehaviorInPlayMode _oldEditorBehavior;
    private PlatformerLevel _level;

    [UnitySetUp]
    public IEnumerator LoadLevel()
    {
        InputSettings settings = InputSystem.settings;
        _oldBackground = settings.backgroundBehavior;
        _oldEditorBehavior = settings.editorInputBehaviorInPlayMode;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>();
        _keyboard.MakeCurrent();

        PlatformerLevel.PlayFromTheStart();
        SceneManager.LoadScene("FightSpace");
        yield return null; // let the previous test's scenes unload first
        yield return null;
        _level = Object.FindAnyObjectByType<PlatformerLevel>();
        Assert.IsNotNull(_level, "FightSpace has no platformer");
        yield return Wait(0.3f); // he lands
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        Keys();
        yield return null;
        InputSystem.RemoveDevice(_keyboard);
        InputSystem.settings.backgroundBehavior = _oldBackground;
        InputSystem.settings.editorInputBehaviorInPlayMode = _oldEditorBehavior;
        PlatformerLevel.PlayFromTheStart();
    }

    [UnityTest]
    public IEnumerator Starts_AtTheLeftOfPart1_StandingOnTheGround_WithoutTheFight()
    {
        Assert.AreEqual(2, _level.PartCount, "Expected Part1 and Part2");
        Assert.AreEqual(0, _level.CurrentPart);
        Assert.AreEqual("Part1", _level.CurrentTilemap.name);
        Assert.IsTrue(_level.CurrentTilemap.gameObject.activeInHierarchy, "Part1 is not shown");
        Assert.IsNull(GameObject.Find("Part2"), "Part2 should be hidden in Part1");
        Assert.IsFalse(SceneManager.GetSceneByName("BattleTest").isLoaded, "The fight started too early");
        Assert.IsNull(Object.FindAnyObjectByType<CyberNetBattleLoader>(), "The Battle object should be off");
        foreach (Transform enemy in _level.Enemies)
            Assert.IsFalse(enemy.gameObject.activeInHierarchy, $"{enemy.name} belongs to the last part");

        Vector3 p = _level.Player.position;
        Debug.Log($"[Platformer] start {p} part start {_level.PartStart} grounded={_level.Grounded}");
        Assert.Less(p.x, _level.Playfield.xMin + 1.5f, "He should start at the left of the part");
        Assert.IsTrue(_level.Grounded, "He should stand on the ground");
        yield return Wait(0.3f);
        Assert.AreEqual(p.y, _level.Player.position.y, 0.01f, "Standing still he should neither sink nor float");
    }

    [UnityTest]
    public IEnumerator D_RunsRight_A_RunsLeft_OnTheGround()
    {
        float x = _level.Player.position.x, y = _level.Player.position.y;
        Keys(Key.D);
        yield return Wait(0.3f);
        Keys();
        yield return null;
        float right = _level.Player.position.x;
        Assert.Greater(right, x + 1f, "D should run right");
        Assert.AreEqual(y, _level.Player.position.y, 0.01f, "Running on flat ground keeps him on it");
        Assert.IsFalse(_level.Player.GetComponent<SpriteRenderer>().flipX, "Running right he looks right");

        Keys(Key.A);
        yield return Wait(0.2f);
        Keys();
        yield return null;
        Assert.Less(_level.Player.position.x, right - 0.5f, "A should run left");
        Assert.IsTrue(_level.Player.GetComponent<SpriteRenderer>().flipX, "Running left he looks left");
    }

    [UnityTest]
    public IEnumerator LeftEdgeOfThePart_IsAWall()
    {
        Keys(Key.A);
        yield return Wait(0.5f);
        Keys();
        yield return null;
        Assert.Greater(_level.Player.position.x, _level.Playfield.xMin, "He walked off the left of the part");
        Assert.AreEqual(0, _level.CurrentPart);
    }

    [UnityTest]
    public IEnumerator W_Jumps()
    {
        float y = _level.Player.position.y, top = y;
        Keys(Key.W);
        float end = Time.time + 0.6f;
        while (Time.time < end)
        {
            top = Mathf.Max(top, _level.Player.position.y);
            yield return null;
        }
        Keys();
        Debug.Log($"[Platformer] jump from {y} to {top}");
        Assert.Greater(top, y + 2f, "W should jump high enough to climb the steps");
        yield return Wait(1f);
        Assert.AreEqual(y, _level.Player.position.y, 0.01f, "He should land where he jumped");
        Assert.IsTrue(_level.Grounded);
    }

    [UnityTest]
    public IEnumerator FallingIntoAPit_StartsThePartOver()
    {
        // Above the gap in the middle of Part1.
        _level.Player.position = new Vector3(0f, -1f, _level.Player.position.z);
        float end = Time.time + 2f;
        while (Time.time < end && _level.Player.position.y > -6f && Vector2.Distance(_level.Player.position, _level.PartStart) > 0.01f)
            yield return null;
        yield return null;
        Assert.AreEqual(0, _level.CurrentPart);
        Assert.Less(_level.Player.position.x, _level.Playfield.xMin + 1.5f, "After the fall he should be back at the start of Part1");
    }

    [UnityTest]
    public IEnumerator WalkingOffTheRightOfPart1_GoesToTheLeftOfPart2()
    {
        _level.Player.position = new Vector3(_level.Playfield.xMax - 0.6f, -1f, _level.Player.position.z);
        Keys(Key.D);
        float end = Time.time + 1f;
        while (Time.time < end && _level.CurrentPart == 0) yield return null;
        Keys();
        Assert.AreEqual(1, _level.CurrentPart, "He should be in Part2");
        Assert.AreEqual("Part2", _level.CurrentTilemap.name);
        Assert.IsNull(GameObject.Find("Part1"), "Part1 should be hidden in Part2");
        Assert.Less(_level.Player.position.x, _level.Playfield.xMin + 1.5f, "Part2 starts at the left of the part");
        foreach (Transform enemy in _level.Enemies)
            Assert.IsTrue(enemy.gameObject.activeInHierarchy, $"{enemy.name} should wait in Part2");
        yield return Wait(0.5f);
        Assert.IsTrue(_level.Grounded, "He should land on the start of Part2");
        Assert.AreEqual(1, _level.CurrentPart, "Part2 starts on the ground, not over a pit");
    }

    [UnityTest]
    public IEnumerator ReachingTheEnemy_HidesThePlatformer_AndStartsTheFight()
    {
        _level.EnterPart(1);
        Transform enemy = _level.Enemies[0];
        _level.Player.position = enemy.position + Vector3.left * 1.5f;
        Keys(Key.D);
        float end = Time.time + 2f;
        while (Time.time < end && !_level.InBattle) yield return null;
        Keys();
        Assert.IsTrue(_level.InBattle, "Touching the enemy should start the fight");
        Assert.IsFalse(_level.CurrentTilemap.layoutGrid.gameObject.activeSelf, "The tiles should be hidden in the fight");
        Assert.IsFalse(_level.Player.gameObject.activeSelf, "The platformer player should be hidden in the fight");
        Assert.IsFalse(enemy.gameObject.activeInHierarchy, "The platformer enemy should be hidden in the fight");
        Assert.IsNotNull(Object.FindAnyObjectByType<CyberNetBattleLoader>(), "The Battle object should be on");

        end = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < end &&
               (GameplayManager.Instance == null || GameplayManager.Instance.PlayerOne == null || Object.FindObjectsByType<FighterSkin>(FindObjectsSortMode.None).Length < 2))
            yield return null;
        Assert.IsTrue(SceneManager.GetSceneByName("BattleTest").isLoaded, "The fight scene was not loaded");
        Assert.AreEqual(2, Object.FindObjectsByType<FighterSkin>(FindObjectsSortMode.None).Length, "The fighters should wear the CyberNet characters");
    }

    private void Keys(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
    }
}
