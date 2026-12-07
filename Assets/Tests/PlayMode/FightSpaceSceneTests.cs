using System.Collections;
using System.IO;
using NUnit.Framework;
using SharedGame;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class FightSpaceSceneTests
{
    [UnityTest]
    public IEnumerator LevelLoadsBattle_WithCyberNetSkinsAndHud()
    {
        SceneManager.LoadScene("FightSpace");
        float end = Time.realtimeSinceStartup + 15f;
        while (Time.realtimeSinceStartup < end)
            yield return null;

        Assert.IsTrue(SceneManager.GetSceneByName("BattleTest").isLoaded, "Battle scene not loaded additively");
        Assert.IsNotNull(GameManager.Instance, "SimulationManager missing");
        Assert.IsTrue(GameManager.Instance.IsRunning, "Local simulation is not running");

        var skins = Object.FindObjectsByType<FighterSkin>(FindObjectsSortMode.None);
        Assert.AreEqual(2, skins.Length, "Expected a CyberNet skin on each fighter");
        foreach (var skin in skins)
        {
            var label = skin.GetComponentInChildren<TMPro.TextMeshPro>();
            var sr = skin.GetComponentInChildren<SpriteRenderer>();
            Debug.Log($"[FightSpace] {skin.name} pos={skin.transform.position} label='{label.text}' sprite={sr.sprite?.name} flip={sr.flipX} bounds={sr.bounds}");
            Assert.IsNotNull(sr.sprite, "Skin has no sprite");
            Assert.IsFalse(string.IsNullOrEmpty(label.text), "Animation label is empty");
        }

        var env = GameObject.Find("environment");
        float half = (float)DemonicsPhysics.ARENA_HALF_WIDTH;
        Debug.Log($"[FightSpace] arena half width={half} walls=({(float)DemonicsPhysics.WALL_LEFT_POINT},{(float)DemonicsPhysics.WALL_RIGHT_POINT}) loopCopies={env.GetComponentsInChildren<SpriteRenderer>().Length}");
        Assert.Less(half, 169f, "Walls should follow the map width");
        Assert.Greater(env.GetComponentsInChildren<SpriteRenderer>().Length, 4, "Background should be repeated");
        foreach (var skin in skins)
            Assert.LessOrEqual(Mathf.Abs(skin.transform.position.x), half + 0.01f, "Fighter outside the map");
        Debug.Log($"[FightSpace] environment pos={env.transform.position} scale={env.transform.localScale}");

        yield return null;
        Assert.AreEqual(FighterSkin.HiddenLayer, GameplayManager.Instance.PlayerOne.PlayerAnimator.SpriteRenderer.gameObject.layer, "Darklings sprite should be on the hidden layer");
        foreach (var cam in Camera.allCameras)
            Assert.AreEqual(0, cam.cullingMask & (1 << FighterSkin.HiddenLayer), $"{cam.name} renders the hidden layer");
        Debug.Log($"[FightSpace] P1 hp fill={GameObject.Find("HPbar_P1 (1)").GetComponent<UnityEngine.UI.Image>().fillAmount}");

        string dir = System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");
        if (!string.IsNullOrEmpty(dir))
            File.WriteAllBytes(Path.Combine(dir, "fightspace.png"), RenderAllCameras(1600, 900).EncodeToPNG());
    }

    [UnityTest]
    public IEnumerator RematchButton_AtMatchEnd_StartsANewMatch()
    {
        SceneManager.LoadScene("FightSpace");
        yield return null; // let the previous test's scenes unload first
        yield return null;
        float timeout = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < timeout)
        {
            var g = GameplayManager.Instance;
            if (g != null && g.PlayerOne != null)
            {
                if (g.IsDialogueRunning) g.SkipIntro();
                if (g.HasGameStarted) break;
            }
            yield return null;
        }
        GameplayManager gm = GameplayManager.Instance;
        Assert.IsTrue(gm.HasGameStarted, "Fight never started");

        // Player 1 wins two rounds on time (the CPU has less health) -> match over.
        for (int round = 1; round <= 2; round++)
        {
            timeout = Time.realtimeSinceStartup + 20f;
            while (!gm.HasGameStarted && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsTrue(gm.HasGameStarted, $"Round {round} never started");
            GameSimulation._players[1].health = 4000;
            gm.RoundOver(true);
            timeout = Time.realtimeSinceStartup + 20f;
            while (gm.HasGameStarted && Time.realtimeSinceStartup < timeout) yield return null;
            if (round == 1)
            {
                while (!gm.HasGameStarted && Time.timeScale > 0f && Time.realtimeSinceStartup < timeout) yield return null;
                Debug.Log($"[Rematch] after round 1: started={gm.HasGameStarted} lives={gm.PlayerOne.Lives}-{gm.PlayerTwo.Lives}");
            }
        }
        timeout = Time.realtimeSinceStartup + 20f;
        GameObject rematch = null;
        while (Time.realtimeSinceStartup < timeout)
        {
            rematch = GameObject.Find("Rematch_button");
            if (rematch != null && Time.timeScale == 0f) break;
            yield return null;
        }
        Assert.IsNotNull(rematch, "Match-over menu with the Rematch button never showed");
        Debug.Log($"[Rematch] match over: lives={gm.PlayerOne.Lives}-{gm.PlayerTwo.Lives} timeScale={Time.timeScale} eventSystem={UnityEngine.EventSystems.EventSystem.current?.name}");

        // Click it like a player (pointer click on the button).
        var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
        UnityEngine.EventSystems.ExecuteEvents.Execute(rematch, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
        UnityEngine.EventSystems.ExecuteEvents.Execute(rematch, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
        UnityEngine.EventSystems.ExecuteEvents.Execute(rematch, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);

        timeout = Time.realtimeSinceStartup + 20f;
        while (!gm.HasGameStarted && Time.realtimeSinceStartup < timeout) yield return null;
        Debug.Log($"[Rematch] after click: started={gm.HasGameStarted} timeScale={Time.timeScale} lives={gm.PlayerOne.Lives}-{gm.PlayerTwo.Lives} hp={GameSimulation._players[0].health}/{GameSimulation._players[1].health} menu={(GameObject.Find("Rematch_button") != null)}");
        Assert.IsTrue(gm.HasGameStarted, "Rematch did not start a new match");
        Assert.AreEqual(1f, Time.timeScale, "Game still paused after rematch");
        Assert.IsNull(GameObject.Find("Rematch_button"), "Match-over menu still showing");
        Assert.AreEqual(2, gm.PlayerOne.Lives);
        Assert.AreEqual(2, gm.PlayerTwo.Lives);
        Assert.AreEqual(GameSimulation._players[1].playerStats.maxHealth, GameSimulation._players[1].health, "CPU health not reset");

        // And the new match plays: rounds still end normally.
        GameSimulation._players[1].health = 4000;
        gm.RoundOver(true);
        timeout = Time.realtimeSinceStartup + 20f;
        while (gm.HasGameStarted && Time.realtimeSinceStartup < timeout) yield return null;
        while (!gm.HasGameStarted && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(gm.HasGameStarted, "Next round after the rematch never started");
        Assert.AreEqual(1, gm.PlayerTwo.Lives);
    }

    // Batchmode has no end-of-frame screen, so draw every camera (and overlay canvases) into a texture.
    private static Texture2D RenderAllCameras(int w, int h)
    {
        var rt = new RenderTexture(w, h, 24);
        var cams = new System.Collections.Generic.List<Camera>(Camera.allCameras);
        cams.Sort((a, b) => a.depth.CompareTo(b.depth));
        Camera top = cams[cams.Count - 1];
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        var changed = new System.Collections.Generic.List<Canvas>();
        foreach (var c in canvases)
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = top; c.planeDistance = top.nearClipPlane + 1f; changed.Add(c); }
        Canvas.ForceUpdateCanvases();
        foreach (var cam in cams)
        {
            var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        }
        foreach (var c in changed) c.renderMode = RenderMode.ScreenSpaceOverlay;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        return tex;
    }
}
