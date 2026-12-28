using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace CyberNetExamples.Tests
{
    /// <summary>A test in a real fight with an example on it, played with the keys of a real keyboard.</summary>
    public abstract class ExampleTestBase
    {
        protected Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _oldBackground;
        private InputSettings.EditorInputBehaviorInPlayMode _oldEditorBehavior;

        protected static ExampleFight Fight => ExampleDirector.Instance != null ? ExampleDirector.Instance.Fight : null;
        protected static PlayerNetwork Me => GameSimulation._players[0];
        protected static PlayerNetwork Foe => GameSimulation._players[1];

        /// <summary>
        /// One fight frame for every drawn one, as fast as they can be drawn: the same fight frames in less time. Not for tests of
        /// what goes by the real clock (slow motion, words that disappear).
        /// </summary>
        protected virtual bool Quick => false;
        private int _oldRate, _oldSync;

        [SetUp]
        public void PlugIn()
        {
            (_oldRate, _oldSync) = (Application.targetFrameRate, QualitySettings.vSyncCount);
            InputSettings settings = InputSystem.settings;
            _oldBackground = settings.backgroundBehavior;
            _oldEditorBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _keyboard.MakeCurrent();
        }

        [UnityTearDown]
        public IEnumerator Leave()
        {
            Hold();
            yield return null;
            ExampleDirector.Leave();
            Time.captureFramerate = 0;
            (Application.targetFrameRate, QualitySettings.vSyncCount) = (_oldRate, _oldSync);
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = _oldEditorBehavior;
        }

        /// <param name="alone">The opponent does nothing by himself.</param>
        protected IEnumerator Play(ExampleKind kind, bool alone = true)
        {
            Material flash = null;
#if UNITY_EDITOR
            flash = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Examples/Art/Flash.mat");
#endif
            ExampleDirector.Play(kind, flash);
            yield return null;
            yield return null;
            float timeout = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < timeout && (Fight == null || !Fight.Ready)) yield return null;
            Assert.IsTrue(Fight != null && Fight.Ready, "The example never started");
            Assert.IsFalse(Me.isAi, "Player 1 should be on the keyboard");
            if (Quick)
            {
                (Application.targetFrameRate, QualitySettings.vSyncCount) = (-1, 0);
                Time.captureFramerate = FightTiming.FramesPerSecond;
            }
            if (Fight.Part<ParryPractice>() != null) Fight.Part<ParryPractice>().Set(Practice.Fights); // he doesn't hit by himself
            if (alone) Fight.Cpu.enabled = false;
            yield return Frames(3);
        }

        /// <summary>These keys are down from now on (none: he lets go).</summary>
        protected void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

        protected IEnumerator Tap(params Key[] keys)
        {
            Hold(keys);
            yield return Frames(3);
            Hold();
            yield return Frames(2);
        }

        /// <summary>One direction after the other, then the last one with the button.</summary>
        protected IEnumerator Motion(Key first, Key then, params Key[] buttons)
        {
            Hold(first);
            yield return Frames(3);
            Hold(first, then);
            yield return Frames(2);
            Hold(then);
            yield return Frames(3);
            var keys = new Key[buttons.Length + 1];
            keys[0] = then;
            buttons.CopyTo(keys, 1);
            Hold(keys);
            yield return Frames(3);
            Hold();
        }

        protected static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        protected static IEnumerator Until(Func<bool> condition, string what, int frames = 400)
        {
            for (int i = 0; i < frames && !condition(); i++) yield return null;
            Assert.IsTrue(condition(), $"{what}: not within {frames} frames ({Me.state}, {Foe.state})");
        }

        protected static bool Free(PlayerNetwork p) => ExampleFight.IsFree(p);

        /// <summary>Both free, healthy and this far apart, the player on the left.</summary>
        protected IEnumerator Place(float apart)
        {
            Hold();
            NetworkInput.HoldDirection(false, Vector2Int.zero);
            yield return Until(() => Free(Me) && Free(Foe) && UnityEngine.Object.FindAnyObjectByType<Fireball>() == null, "Both free");
            Me.position = new DemonVector2((DemonFloat)(-apart / 2f), DemonicsPhysics.GROUND_POINT);
            Foe.position = new DemonVector2((DemonFloat)(apart / 2f), DemonicsPhysics.GROUND_POINT);
            foreach (PlayerNetwork fighter in new[] { Me, Foe }) fighter.health = fighter.healthRecoverable = fighter.playerStats.maxHealth;
            yield return Frames(12);
        }

        /// <summary>The opponent presses these in the next fight frame (NetworkInput's bytes).</summary>
        protected static void FoePresses(int bits) => NetworkInput.Press(false, bits);

        /// <summary>Calls step right before every fight frame until it says it is done.</summary>
        protected static IEnumerator EveryFightFrame(Func<bool> step, int most, string what)
        {
            int seen = 0;
            bool done = false;
            Exception wrong = null;
            void Before()
            {
                if (done || wrong != null || seen >= most) return;
                seen++;
                try { done = step(); }
                catch (Exception e) { wrong = e; } // it must not stop the game's own frame, and not the tests after this one
            }
            SharedGame.GameManager.BeforeFrame += Before;
            try
            {
                float timeout = Time.realtimeSinceStartup + 60f;
                while (!done && wrong == null && seen < most && Time.realtimeSinceStartup < timeout) yield return null;
            }
            finally
            {
                SharedGame.GameManager.BeforeFrame -= Before;
            }
            if (wrong != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(wrong).Throw();
            Assert.IsTrue(done, $"{what}: not within {most} fight frames ({Me.state}, {Foe.state})");
        }

        /// <summary>A picture of the whole screen, if someone wants to see them (CYBERNET_SHOT_DIR).</summary>
        protected static void Shot(string name, int width = 1600, int height = 900)
        {
            string dir = Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");
            if (string.IsNullOrEmpty(dir)) return;
            // The game's own tests know how to draw everything into one picture; only they can call it directly.
            var draw = typeof(FightSpaceSceneTests).GetMethod("RenderAllCameras", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var picture = (Texture2D)draw.Invoke(null, new object[] { width, height });
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
        }
    }
}
