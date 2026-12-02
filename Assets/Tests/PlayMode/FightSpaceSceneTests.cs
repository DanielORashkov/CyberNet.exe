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
