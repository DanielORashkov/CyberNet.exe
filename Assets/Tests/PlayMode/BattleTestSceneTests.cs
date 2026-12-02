using System.Collections;
using NUnit.Framework;
using SharedGame;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class BattleTestSceneTests
{
    [UnityTest]
    public IEnumerator BattleStartsAutomatically_WithCpuOpponent()
    {
        bool hadKeyboard = UnityEngine.InputSystem.Keyboard.current != null;
        SceneManager.LoadScene("BattleTest");
        yield return null;
        yield return null;

        Assert.IsNotNull(GameplayManager.Instance, "GameplayManager missing");
        Assert.IsNotNull(GameManager.Instance, "SimulationManager missing");

        // Let intro / countdown run for a while.
        float end = Time.realtimeSinceStartup + 12f;
        while (Time.realtimeSinceStartup < end)
            yield return null;

        Assert.IsTrue(GameManager.Instance.IsRunning, "Local simulation is not running");
        Assert.IsFalse(SceneSettings.IsOnline, "Should be offline");
        Assert.IsNotNull(GameplayManager.Instance.PlayerOne, "Player one not spawned");
        Assert.IsNotNull(GameplayManager.Instance.PlayerTwo, "Player two not spawned");
        Assert.AreEqual("Cpu", GameplayManager.Instance.PlayerTwoController.ControllerInputName, "Player two should be CPU");
        // Batchmode has no keyboard device; in the editor/player Player 1 is the keyboard.
        if (hadKeyboard)
            Assert.AreNotEqual("Cpu", GameplayManager.Instance.PlayerOneController.ControllerInputName, $"Player one should be human (P1={GameplayManager.Instance.PlayerOne.name}, kb={UnityEngine.InputSystem.Keyboard.current}, scheme={SceneSettings.ControllerOneScheme}, decide={SceneSettings.SceneSettingsDecide})");
        else
            Debug.Log("[BattleTest] No keyboard in this run (batchmode) - Player 1 fell back to CPU.");
        Debug.Log($"[BattleTest] HasGameStarted={GameplayManager.Instance.HasGameStarted} frame={DemonicsWorld.Frame} " +
                  $"P1={GameplayManager.Instance.PlayerOne.name} P2={GameplayManager.Instance.PlayerTwo.name}");
        Assert.Greater(DemonicsWorld.Frame, 60, "Simulation frames are not advancing");
    }
}
