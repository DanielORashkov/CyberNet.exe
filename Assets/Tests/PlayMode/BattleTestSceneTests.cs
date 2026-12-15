using System.Collections;
using NUnit.Framework;
using SharedGame;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class BattleTestSceneTests
{
    [UnityTest]
    public IEnumerator BattleTestOnItsOwn_HandsOverToFightSpace()
    {
        // The game is played only from FightSpace: starting the battle scene by itself goes there.
        PlatformerLevel.SkipToBattle = true; // straight into the fight
        SceneManager.LoadScene("BattleTest");
        float timeout = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < timeout && !(SceneManager.GetSceneByName(BattleBootstrap.EntryScene).isLoaded
                   && SceneManager.GetSceneByName("BattleTest").isLoaded && GameplayManager.Instance != null))
            yield return null;
        Assert.IsTrue(SceneManager.GetSceneByName(BattleBootstrap.EntryScene).isLoaded, "FightSpace was not loaded");
        Assert.AreEqual(BattleBootstrap.EntryScene, SceneManager.GetActiveScene().name, "FightSpace should be the main scene");
        Assert.IsNotNull(Object.FindAnyObjectByType<CyberNetBattleLoader>(), "Not the FightSpace level");
        Assert.IsTrue(SceneManager.GetSceneByName("BattleTest").isLoaded, "FightSpace should load the fight on top of itself");
        Assert.AreEqual(1, Object.FindObjectsByType<GameplayManager>(FindObjectsSortMode.None).Length, "Exactly one fight should run");

        // ...and the fight runs there.
        float end = Time.realtimeSinceStartup + 12f;
        while (Time.realtimeSinceStartup < end)
            yield return null;
        Assert.IsTrue(GameManager.Instance.IsRunning, "Local simulation is not running");
        Assert.IsFalse(SceneSettings.IsOnline, "Should be offline");
        Assert.IsNotNull(GameplayManager.Instance.PlayerOne, "Player one not spawned");
        Assert.IsNotNull(GameplayManager.Instance.PlayerTwo, "Player two not spawned");
        Assert.AreEqual("Cpu", GameplayManager.Instance.PlayerTwoController.ControllerInputName, "Player two should be CPU");
        Assert.Greater(DemonicsWorld.Frame, 60, "Simulation frames are not advancing");
    }

    [Test]
    public void Build_StartsInFightSpace_AndIncludesTheFight()
    {
#if UNITY_EDITOR
        var enabled = new System.Collections.Generic.List<string>();
        foreach (var scene in UnityEditor.EditorBuildSettings.scenes)
            if (scene.enabled) enabled.Add(scene.path);
        Assert.IsNotEmpty(enabled, "No scenes in the build");
        Assert.AreEqual("Assets/Scenes/FightSpace.unity", enabled[0], "The build should start in FightSpace");
        Assert.Contains("Assets/Scenes/BattleTest.unity", enabled, "The fight FightSpace loads must be in the build");
#else
        Assert.Ignore("Needs the editor's build settings");
#endif
    }
}
