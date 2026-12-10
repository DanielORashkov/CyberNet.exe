using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Records one fighter after every rendered frame: what the simulation says and what is really drawn.</summary>
[DefaultExecutionOrder(1000)] // after everything that moves or poses the fighters
public class MotionRecorder : MonoBehaviour
{
    public struct Sample
    {
        public string state;
        public bool isShort;
        public int stateFrame, health;
        /// <summary>Feet, height above the ground.</summary>
        public float x, height;
        /// <summary>The drawing's lowest pixel, height above the ground.</summary>
        public float lowest;
        public float degrees;
        /// <summary>The turn on top of that in a big launch.</summary>
        public float spin;
        /// <summary>Share of the screen height: his feet, the top of the label above his head, and the other fighter's.</summary>
        public float screenFeet, screenTop, otherFeet, otherTop;
        /// <summary>Share of a 16:9 screen's width.</summary>
        public float screenX, otherX;
        /// <summary>The other fighter's height above the ground.</summary>
        public float otherHeight;
        public bool hitstop;
        /// <summary>Where his head points, and where his face points.</summary>
        public Vector2 head, face;
    }

    public readonly List<Sample> Samples = new List<Sample>();
    /// <summary>Photograph every n-th frame for a contact sheet (0 = off). Needs CYBERNET_SHOT_DIR.</summary>
    public int FilmEvery;
    /// <summary>The whole screen instead of a close-up of the two fighters on the ground.</summary>
    public bool FilmWhole;
    private readonly List<Color32[]> _film = new List<Color32[]>();
    private int CellWidth => FilmWhole ? 480 : 380;
    private int CellHeight => FilmWhole ? 270 : 200;

    private PlayerNetwork _fighter;
    private FighterSkin _skin;
    private KnockdownPose _pose;
    private Camera _camera;

    public static MotionRecorder Follow(PlayerNetwork fighter, Player player)
    {
        var recorder = new GameObject("MotionRecorder").AddComponent<MotionRecorder>();
        recorder._fighter = fighter;
        foreach (FighterSkin skin in FindObjectsByType<FighterSkin>(FindObjectsSortMode.None))
            if (skin.name.StartsWith(player.name)) recorder._skin = skin;
        recorder._pose = recorder._skin.GetComponent<KnockdownPose>();
        foreach (Camera camera in Camera.allCameras)
            if ((camera.cullingMask & 1 << recorder._skin.Renderer.gameObject.layer) != 0) recorder._camera = camera;
        return recorder;
    }

    private void LateUpdate()
    {
        SpriteRenderer drawn = _skin.Renderer;
        float ground = (float)DemonicsPhysics.GROUND_POINT, lowest = float.MaxValue;
        foreach (Vector2 v in drawn.sprite.vertices)
            lowest = Mathf.Min(lowest, drawn.transform.TransformPoint(drawn.flipX ? -v.x : v.x, v.y, 0f).y);
        Vector2 feet = OnScreen(_fighter, 0f), top = OnScreen(_fighter, _skin.TotalHeight);
        Vector2 otherFeet = OnScreen(_fighter.otherPlayer, 0f), otherTop = OnScreen(_fighter.otherPlayer, _skin.TotalHeight);
        Samples.Add(new Sample
        {
            spin = _pose.Spin,
            screenX = feet.x, screenFeet = feet.y, screenTop = top.y,
            otherX = otherFeet.x, otherFeet = otherFeet.y, otherTop = otherTop.y,
            otherHeight = (float)_fighter.otherPlayer.position.y - ground,
            hitstop = _fighter.hitstop,
            state = _fighter.state,
            isShort = _fighter.attackHurtNetwork.IsShortKnockdown,
            stateFrame = _fighter.animationFrames,
            health = _fighter.health,
            x = (float)_fighter.position.x,
            height = (float)_fighter.position.y - ground,
            lowest = lowest - ground,
            degrees = _pose.Degrees,
            head = drawn.transform.up,
            // This opponent is drawn facing left unless flipped.
            face = drawn.flipX ? drawn.transform.right : -drawn.transform.right,
        });
        if (FilmEvery > 0 && (Samples.Count - 1) % FilmEvery == 0 && !string.IsNullOrEmpty(ShotDir))
        {
            int width = FilmWhole ? CellWidth : 800, height = FilmWhole ? CellHeight : 450;
            int left = FilmWhole ? 0 : 210, bottom = FilmWhole ? 0 : 25;
            Texture2D frame = FightSpaceSceneTests.RenderAllCameras(width, height);
            var cell = new Color32[CellWidth * CellHeight];
            Color32[] pixels = frame.GetPixels32();
            for (int y = 0; y < CellHeight; y++)
                System.Array.Copy(pixels, (y + bottom) * width + left, cell, y * CellWidth, CellWidth);
            _film.Add(cell);
            Destroy(frame);
        }
    }

    private Vector2 OnScreen(PlayerNetwork fighter, float up)
    {
        Vector3 p = _camera.WorldToViewportPoint(new Vector3((float)fighter.position.x, (float)fighter.position.y + up, 0f));
        return new Vector2(0.5f + (p.x - 0.5f) * _camera.aspect / (16f / 9f), p.y);
    }

    private static string ShotDir => System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");

    /// <summary>Writes the film as one picture, left to right and top to bottom.</summary>
    public void SaveFilm(string name)
    {
        if (_film.Count == 0 || string.IsNullOrEmpty(ShotDir)) return;
        int columns = FilmWhole ? 4 : 5;
        int rows = (_film.Count + columns - 1) / columns;
        var sheet = new Texture2D(columns * CellWidth, rows * CellHeight, TextureFormat.RGB24, false);
        for (int i = 0; i < _film.Count; i++)
            sheet.SetPixels32(i % columns * CellWidth, (rows - 1 - i / columns) * CellHeight, CellWidth, CellHeight, _film[i]);
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(ShotDir, name + ".png"), sheet.EncodeToPNG());
        Destroy(sheet);
    }
}
