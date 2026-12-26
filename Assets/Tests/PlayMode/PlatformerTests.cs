using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

/// <summary>
/// The platformer around the fight: Part1, then Part2, whose enemy starts the fight; winning it goes on at Part3.
/// </summary>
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
        Time.timeScale = 1f; // a lost match leaves the game paused behind its menu
        ScreenFade.Clear();
    }

    [UnityTest]
    public IEnumerator Starts_AtTheLeftOfPart1_StandingOnTheGround_WithoutTheFight()
    {
        Assert.AreEqual(3, _level.PartCount, "Expected Part1, Part2 and Part3");
        Assert.IsFalse(_level.Locked, "Nothing should hold him at the start of the game");
        Assert.AreEqual(0f, ScreenFade.Alpha, "The screen should not be faded at the start of the game");
        Assert.AreEqual(0, _level.CurrentPart);
        Assert.AreEqual("Part1", _level.CurrentTilemap.name);
        Assert.IsTrue(_level.CurrentTilemap.gameObject.activeInHierarchy, "Part1 is not shown");
        Assert.IsNull(GameObject.Find("Part2"), "Part2 should be hidden in Part1");
        Assert.IsFalse(SceneManager.GetSceneByName("BattleTest").isLoaded, "The fight started too early");
        Assert.IsNull(Object.FindAnyObjectByType<CyberNetBattleLoader>(), "The Battle object should be off");
        foreach (Transform enemy in _level.Enemies)
            Assert.IsFalse(enemy.gameObject.activeInHierarchy, $"{enemy.name} belongs to a later part");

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
        Assert.IsNotEmpty(_level.EnemiesIn(1), "Part2 should have its enemy");
        foreach (Transform enemy in _level.EnemiesIn(1))
            Assert.IsTrue(enemy.gameObject.activeInHierarchy, $"{enemy.name} should wait in Part2");
        foreach (Transform enemy in _level.EnemiesIn(2))
            Assert.IsFalse(enemy.gameObject.activeInHierarchy, $"{enemy.name} belongs to Part3");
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

    [UnityTest]
    public IEnumerator TouchingTheEnemy_FreezesHim_ThenTheFightComesUpOutOfTheBlack()
    {
        _level.EnterPart(1);
        Transform enemy = _level.EnemiesIn(1)[0];
        _level.Player.position = enemy.position + Vector3.left * 1.5f;
        Keys(Key.D);
        float end = Time.time + 2f;
        while (Time.time < end && !_level.Locked && !_level.InBattle) yield return null;
        Assert.IsTrue(_level.Locked, "Touching the enemy should hold him while the screen goes black");
        Assert.IsFalse(_level.InBattle, "The fight should wait for the black screen");

        Vector3 frozen = _level.Player.position;
        Keys(Key.D, Key.W); // running and jumping do nothing now
        yield return null;
        yield return null;
        Assert.Greater(ScreenFade.Alpha, 0f, "The screen should be going black");
        end = Time.realtimeSinceStartup + 2f;
        while (Time.realtimeSinceStartup < end && !_level.InBattle)
        {
            Assert.AreEqual(frozen, _level.Player.position, "He moved while the screen was going black");
            yield return null;
        }
        Keys();
        Assert.IsTrue(_level.InBattle, "The fight never started");
        Assert.AreEqual(1f, ScreenFade.Alpha, 0.001f, "The platformer should be swapped for the fight behind a black screen");

        // Black until the fighters wear the CyberNet characters, then the fight comes up out of it.
        CyberNetBattleLoader loader = Object.FindAnyObjectByType<CyberNetBattleLoader>();
        Assert.IsNotNull(loader, "The Battle object should be on");
        end = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < end && !loader.Ready)
        {
            Assert.AreEqual(1f, ScreenFade.Alpha, 0.001f, "The fight showed before its fighters were dressed");
            yield return null;
        }
        Assert.IsTrue(loader.Ready, "The fight was never ready");
        end = Time.realtimeSinceStartup + 3f;
        while (Time.realtimeSinceStartup < end && ScreenFade.Alpha > 0f) yield return null;
        Assert.AreEqual(0f, ScreenFade.Alpha, "The fight never came out of the black");
    }

    [UnityTest]
    public IEnumerator RightEdgeOfPart2_IsAWall_TheWayOnIsThroughTheFight()
    {
        _level.EnterPart(1);
        yield return null;
        // High above the enemy's block, behind him, running into the right edge.
        _level.Player.position = new Vector3(_level.Playfield.xMax - 0.3f, 3f, _level.Player.position.z);
        Keys(Key.D);
        yield return Wait(1f);
        Keys();
        yield return null;
        Assert.AreEqual(1, _level.CurrentPart, "He should not get to Part3 without the fight");
        Assert.LessOrEqual(_level.Player.position.x, _level.Playfield.xMax, "He went through the right edge");
    }

    [UnityTest]
    public IEnumerator Part3_StartsOnTheTiles_AndItsCyborgStandsOnThemAtTheSameScale()
    {
        _level.EnterPart(2);
        Assert.AreEqual("Part3", _level.CurrentTilemap.name);
        Assert.IsTrue(_level.CurrentTilemap.gameObject.activeInHierarchy, "Part3 is not shown");
        Assert.IsNull(GameObject.Find("Part2"), "Part2 should be hidden in Part3");
        foreach (Transform beaten in _level.EnemiesIn(1))
            Assert.IsFalse(beaten.gameObject.activeInHierarchy, $"{beaten.name} belongs to Part2");
        float y = _level.Player.position.y;
        Assert.Less(_level.Player.position.x, _level.Playfield.xMin + 1.5f, "Part3 starts at the left of the part");
        yield return Wait(0.3f);
        Assert.IsTrue(_level.Grounded, "He should land on the start of Part3");
        Assert.AreEqual(2, _level.CurrentPart, "Part3 starts on the ground, not over a pit");
        Assert.AreEqual(y, _level.Player.position.y, 0.01f, "He should start standing on the tiles, not above or in them");

        Tilemap map = _level.CurrentTilemap;
        List<Transform> enemies = _level.EnemiesIn(2);
        Assert.IsNotEmpty(enemies, "Part3 should have its enemy");
        Transform part2Cyborg = _level.EnemiesIn(1)[0];
        SpriteRenderer part2Look = part2Cyborg.GetComponent<SpriteRenderer>();
        foreach (Transform enemy in enemies)
        {
            Assert.IsTrue(enemy.gameObject.activeInHierarchy, $"{enemy.name} should be shown in Part3");
            SpriteRenderer look = enemy.GetComponent<SpriteRenderer>();
            Assert.AreEqual(part2Look.sprite, look.sprite, $"{enemy.name} should be drawn like Part2's Cyborg");
            Assert.AreEqual(part2Cyborg.lossyScale.x, enemy.lossyScale.x, 0.0001f, $"{enemy.name} should be as big as Part2's Cyborg");
            float feet = look.bounds.min.y;
            foreach (float x in new[] { enemy.position.x - 0.3f, enemy.position.x, enemy.position.x + 0.3f })
            {
                Vector3Int below = map.WorldToCell(new Vector3(x, feet - 0.05f, 0f));
                Assert.IsTrue(map.HasTile(below), $"{enemy.name} has no tile under his feet at x = {x}");
                Assert.AreEqual(map.CellToWorld(below).y + map.layoutGrid.cellSize.y, feet, 0.02f,
                    $"{enemy.name} should stand on the tiles, not sink into or float above them");
            }
        }
    }

    [UnityTest]
    public IEnumerator WinningTheFight_GoesOnAtTheStartOfPart3_OutOfTheBlack()
    {
        yield return FightEnemyOf(1);
        CpuController first = GameplayManager.Instance.PlayerTwo.GetComponent<CpuController>();
        float firstPace = first.AttackEvery.x, firstBurst = first.BurstChance, firstThrows = first.GetComponent<BotAbilities>().ThrowBreakChance;
        Assert.AreEqual(1, PlatformerLevel.FightNumber);
        Assert.AreEqual(0f, first.BlockChance, "The first opponent does not block");
        PlatformerLevel before = _level;
        yield return EndTheMatch(GameplayManager.Instance, playerOneWins: true);

        // No match-over menu: the screen goes black and FightSpace loads again, at Part3.
        PlatformerLevel after = null;
        float end = Time.realtimeSinceStartup + 10f;
        while (Time.realtimeSinceStartup < end)
        {
            Assert.IsNull(GameObject.Find("Rematch_button"), "A won fight should not show the match-over menu");
            after = Object.FindAnyObjectByType<PlatformerLevel>();
            if (after != null && after != before) break;
            yield return null;
        }
        Assert.IsTrue(before == null, "FightSpace should have been loaded again");
        Assert.IsNotNull(after, "No platformer after the fight");
        _level = after;
        Assert.AreEqual(2, _level.CurrentPart, "A won fight should go on at Part3");
        Assert.AreEqual("Part3", _level.CurrentTilemap.name);
        Assert.IsFalse(_level.InBattle, "The fight should be over");
        Assert.IsFalse(SceneManager.GetSceneByName("BattleTest").isLoaded, "The fight's scene should be gone");
        Assert.IsNull(Object.FindAnyObjectByType<CyberNetBattleLoader>(), "The Battle object should be off");
        Assert.AreEqual(1f, Time.timeScale, "The platformer should run at normal speed");
        Assert.AreEqual(1, CountNamed("player-plat"), "There should be exactly one player");
        Assert.Less(_level.Player.position.x, _level.Playfield.xMin + 1.5f, "Part3 starts at the left of the part");
        Assert.IsTrue(_level.Locked, "He should wait while the picture comes back");
        Assert.Greater(ScreenFade.Alpha, 0f, "The picture should come back out of the black");

        // The keys do nothing until the picture is back.
        Vector3 start = _level.Player.position;
        Keys(Key.D);
        end = Time.realtimeSinceStartup + 3f;
        while (Time.realtimeSinceStartup < end && _level.Locked)
        {
            Assert.AreEqual(start.x, _level.Player.position.x, 0.001f, "He moved before the picture was back");
            yield return null;
        }
        Keys();
        Assert.IsFalse(_level.Locked, "He should be free once the picture is back");
        Assert.AreEqual(0f, ScreenFade.Alpha, "The picture should be fully back");
        Assert.IsTrue(_level.Grounded, "He should stand on the tiles at the start of Part3");
        Assert.AreEqual(start.y, _level.Player.position.y, 0.01f, "He should neither sink nor fall at the start of Part3");
        foreach (Transform enemy in _level.EnemiesIn(2))
            Assert.IsTrue(enemy.gameObject.activeInHierarchy, $"{enemy.name} should wait in Part3");

        // The second opponent is the harder one.
        yield return FightEnemyOf(2);
        CpuController second = GameplayManager.Instance.PlayerTwo.GetComponent<CpuController>();
        Assert.AreEqual(2, PlatformerLevel.FightNumber);
        Assert.Less(second.AttackEvery.x, firstPace, "It should attack more often");
        Assert.Greater(second.BlockChance, 0f, "It should block");
        Assert.Greater(second.BurstChance, firstBurst, "It should burst more often");
        Assert.Greater(second.GetComponent<BotAbilities>().ThrowBreakChance, firstThrows, "It should break more throws");
    }

    [UnityTest]
    public IEnumerator LosingTheFight_ShowsTheMatchOverMenu_NotPart3()
    {
        yield return FightEnemyOf(1);
        PlatformerLevel before = _level;
        yield return EndTheMatch(GameplayManager.Instance, playerOneWins: false);

        GameObject rematch = null;
        float end = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < end)
        {
            rematch = GameObject.Find("Rematch_button");
            if (rematch != null && Time.timeScale == 0f) break;
            yield return null;
        }
        Assert.IsNotNull(rematch, "A lost fight should show the match-over menu (Rematch / Quit)");
        Assert.IsTrue(before != null && before.InBattle, "A lost fight should stay in the fight");
        Assert.AreEqual(1, before.CurrentPart, "A lost fight should not go on to Part3");
        Assert.AreEqual(0f, ScreenFade.Alpha, "A lost fight should not fade out");
    }

    /// <summary>Runs into the enemy of a part (1 = Part2) and waits until the fight's first round has started (the intro skipped).</summary>
    private IEnumerator FightEnemyOf(int part)
    {
        _level.EnterPart(part);
        _level.Player.position = _level.EnemiesIn(part)[0].position + Vector3.left * 1.5f;
        Keys(Key.D);
        float end = Time.realtimeSinceStartup + 5f;
        while (Time.realtimeSinceStartup < end && !_level.InBattle) yield return null;
        Keys();
        Assert.IsTrue(_level.InBattle, "Touching the enemy should start the fight");
        end = Time.realtimeSinceStartup + 30f;
        while (Time.realtimeSinceStartup < end)
        {
            GameplayManager g = GameplayManager.Instance;
            if (g != null && g.PlayerOne != null)
            {
                if (g.IsDialogueRunning) g.SkipIntro();
                if (g.HasGameStarted) break;
            }
            yield return null;
        }
        Assert.IsTrue(GameplayManager.Instance != null && GameplayManager.Instance.HasGameStarted, "The fight never started");
    }

    /// <summary>Two rounds end on time with the loser on less health: the match is over.</summary>
    private static IEnumerator EndTheMatch(GameplayManager gm, bool playerOneWins)
    {
        for (int round = 1; round <= 2; round++)
        {
            float end = Time.realtimeSinceStartup + 20f;
            while (!gm.HasGameStarted && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(gm.HasGameStarted, $"Round {round} never started");
            GameSimulation._players[playerOneWins ? 1 : 0].health = 4000;
            gm.RoundOver(true);
            end = Time.realtimeSinceStartup + 20f;
            while (gm.HasGameStarted && Time.realtimeSinceStartup < end) yield return null;
        }
    }

    private static int CountNamed(string objectName)
    {
        int count = 0;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == objectName) count++;
        return count;
    }

    private void Keys(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
    }
}
