using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CyberNetExamples.Tests
{
    /// <summary>The examples with fingers, on a phone held either way.</summary>
    public class PhoneTests : ExampleTestBase
    {
        private Fingers _fingers;
        private TouchPage.Info _page;
        protected override bool Quick => true;

        private static ExampleTouch Touch => Fight.Ui.Touch;

        private IEnumerator OnThe(string phone, ExampleKind kind)
        {
            Take(phone);
            yield return Play(kind);
            yield return Until(() => Touch.Shown, "The buttons are there");
            yield return Frames(3);
        }

        private void Take(string phone)
        {
            _page = Phones.Named(phone);
            TouchPage.Override = () => _page;
            _fingers ??= new Fingers();
            TouchControls.Instance.Use(true);
        }

        [UnityTearDown]
        public IEnumerator PutItAway()
        {
            _fingers?.Remove();
            _fingers = null;
            yield return null;
            TouchControls.Instance.Use(false);
            TouchPage.Override = null;
        }

        private static ExampleTouch.Knob KnobOf(Key key)
        {
            foreach (ExampleTouch.Knob knob in Touch.Knobs)
                if (knob.key == key) return knob;
            Assert.Fail($"No button for {key}");
            return null;
        }

        private IEnumerator Press(Key key)
        {
            _fingers.Down(7, KnobOf(key).Place.center);
            yield return Frames(3);
            _fingers.Up(7);
            yield return Frames(3);
        }

        private IEnumerator Press(TouchButton button)
        {
            _fingers.Down(3, button);
            yield return Frames(3);
            _fingers.Up(3);
            yield return Frames(2);
        }

        private static void PhoneShot(string name, TouchPage.Info page) => Shot(name, Mathf.RoundToInt(page.width * page.pixelsPerPoint), Mathf.RoundToInt(page.height * page.pixelsPerPoint));

        /// <summary>Nothing of it is under a button of the game, on the stick's half, off the screen or over the fighters, on any phone.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator OnEveryPhone_ThereIsRoomForIt([Values(ExampleKind.Training, ExampleKind.Parry, ExampleKind.Everything)] ExampleKind kind)
        {
            yield return OnThe("iPhone on its side", kind);
            var wrong = new List<string>();
            foreach ((string name, TouchPage.Info info) in Phones.All)
            {
                _page = info;
                yield return Frames(4);
                if (TouchControls.Instance.Scene != TouchScene.Fight)
                {
                    // Turning a phone opens the pause menu: go on.
                    GameplayManager.Instance.PlayerOne.PlayerUI.PauseMenu.ClosePause();
                    yield return Until(() => TouchControls.Instance.Scene == TouchScene.Fight && Touch.Shown, name);
                    yield return Frames(3);
                }
                TouchLayout layout = TouchControls.Instance.Layout;
                float heads = layout.FloorLine + 28f * Mathf.Min(layout.FarScale * 1.05f, layout.CloseScale);
                foreach (ExampleTouch.Knob knob in Touch.Knobs)
                {
                    Rect at = knob.Place;
                    if (at.xMin < layout.Safe.xMin - 0.5f || at.xMax > layout.Safe.xMax + 0.5f || at.width < 40f) wrong.Add($"{name}: {knob.label} at {at}");
                    if (layout.StickArea.Overlaps(at)) wrong.Add($"{name}: {knob.label} is where the thumb lands");
                    foreach (KeyValuePair<TouchButton, Rect> button in layout.Buttons)
                        if (new Rect(button.Value.x - TouchLayout.Reach, button.Value.y - TouchLayout.Reach, button.Value.width + 2f * TouchLayout.Reach, button.Value.height + 2f * TouchLayout.Reach).Overlaps(at))
                            wrong.Add($"{name}: {knob.label} is too close to {button.Key}");
                }
                // For playing the web version in a phone browser: where a finger has to go (points from the top left).
                if (name.Contains("in Safari"))
                {
                    var places = new List<string>();
                    foreach (ExampleTouch.Knob knob in Touch.Knobs) places.Add($"{knob.key}={knob.Place.center.x:0},{layout.Height - knob.Place.center.y:0}");
                    foreach (KeyValuePair<TouchButton, Rect> button in layout.Buttons) places.Add($"{button.Key}={button.Value.center.x:0},{layout.Height - button.Value.center.y:0}");
                    Debug.Log($"[Places] {kind}|{info.width}x{info.height}|stick={layout.StickHome.x:0},{layout.Height - layout.StickHome.y:0},{layout.StickRadius:0}|{string.Join("|", places)}");
                }
                if (Touch.InfoPlace.Overlaps(layout.Wins)) wrong.Add($"{name}: the text is over the score");
                if (Touch.Bottom < heads) wrong.Add($"{name}: down to {Touch.Bottom:0}, heads are at {heads:0}");
                if (name is "iPhone on its side in Safari" or "iPhone upright in Safari" or "small Android on its side in Chrome" or "small Android upright in Chrome" or "iPad upright") PhoneShot($"phone_{kind}_{name.Replace(' ', '_')}", info);
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [UnityTest]
        public IEnumerator TheFirstLesson_WithFingers()
        {
            yield return OnThe("iPhone on its side in Safari", ExampleKind.Training);
            var trials = Fight.Part<Trials>();
            StringAssert.Contains("MEDIUM", Touch.Info, "It names the buttons of the phone");
            StringAssert.DoesNotContain("{", Touch.Info);
            foreach (var text in Fight.Ui.Root.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
                Assert.IsEmpty(text.text.Trim(), "Nothing of the computer's panels is left on the phone");
            yield return Press(TouchButton.Light);
            yield return Until(() => Me.canChainAttack, "It hits", 60);
            yield return Press(TouchButton.Medium);
            yield return Until(() => trials.Finished == 1, "Done", 90);
            PhoneShot("phone_lesson_done", _page);
            yield return Until(() => trials.Index == 1, "And on to the next");
            yield return Press(Key.N);
            Assert.AreEqual(2, trials.Index);
            yield return Press(Key.B);
            Assert.AreEqual(1, trials.Index);
            Dummy before = Fight.Part<TrainingRoom>().Dummy;
            yield return Press(Key.C);
            Assert.AreNotEqual(before, Fight.Part<TrainingRoom>().Dummy);
            yield return Press(Key.V);
            PhoneShot("phone_moves", _page);
            Assert.IsNotNull(Touch.Canvas.transform.Find("Moves"));
            yield return Press(Key.V);
            Assert.IsNull(Touch.Canvas.transform.Find("Moves"));
        }

        /// <summary>The thumb on the stick, against what he does by himself in the practice.</summary>
        [UnityTest]
        public IEnumerator AParry_WithTheThumb([Values("iPhone on its side in Safari", "iPhone upright in Safari")] string phone)
        {
            yield return OnThe(phone, ExampleKind.Parry);
            var rule = Fight.Part<Parry>();
            Fight.Part<ParryPractice>().Set(Practice.Heavy);
            yield return Until(() => Foe.state == "Attack", "He attacks", 900);
            int startup = 0;
            while (Me.combo == 0 && startup < 90) { startup++; yield return null; }
            Assert.Greater(Me.combo, 0, "Without a tap it hits him");
            yield return Until(() => Free(Me) && Free(Foe), "Over");
            yield return Until(() => Foe.state == "Attack", "Again", 900);
            yield return Frames(Mathf.Max(0, startup - 6));
            _fingers.Stick(6);
            yield return Frames(3);
            _fingers.Stick(5);
            yield return Until(() => rule.Count == 1, "Parried", 20);
            yield return Frames(3);
            PhoneShot("phone_parry_" + (phone.Contains("upright") ? "upright" : "side"), _page);
            StringAssert.Contains("Parries: <color=#73FFFF>1", Touch.Info);
            yield return Press(TouchButton.Medium);
            yield return Until(() => Foe.combo == 1, "And he hits him", 60);
        }

        [UnityTest]
        public IEnumerator TheEffects_AreInThePhonesOwnBars_AndGoWithTheExample()
        {
            yield return OnThe("iPhone on its side in Safari", ExampleKind.Everything);
            yield return Place(22f);
            Fight.Part<BossFight>().enabled = false;
            Transform his = BarStripe.PhoneBar(playerOne: false), mine = BarStripe.PhoneBar(playerOne: true);
            Assert.IsTrue(his != null && mine != null);
            yield return Press(TouchButton.Light);
            yield return Until(() => Me.canChainAttack, "It hits", 60);
            yield return Press(TouchButton.Medium);
            yield return Until(() => Foe.combo == 2, "Two hits", 60);
            yield return Frames(4);
            PhoneShot("phone_combo", _page);
            Assert.IsNotNull(his.Find("What the hit took"));
            Assert.IsNotNull(his.Find("Phase"));
            string counter = "";
            foreach (var text in Touch.Canvas.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
                if (text.text.Contains("HITS")) counter = text.text;
            StringAssert.StartsWith("2 HITS", counter, "The game's own counter is hidden on a phone");
            yield return Until(() => Free(Me) && Free(Foe), "Over");
            yield return Press(TouchButton.Harpoon);
            yield return Until(() => Fight.Part<RiskAndReward>().Owed > 0f, "It cost health", 60);
            yield return Frames(3);
            Assert.IsNotNull(mine.Find(RiskAndReward.BarName));
            Object.Destroy(Fight.gameObject);
            yield return Frames(3);
            foreach (string piece in new[] { "What the hit took", "Phase", RiskAndReward.BarName })
                Assert.IsTrue(his.Find(piece) == null && mine.Find(piece) == null, $"{piece} stays in the game's bar");
        }

        [UnityTest]
        public IEnumerator TheMenu_IsForFingers([Values("iPhone on its side in Safari", "iPhone upright in Safari", "small Android on its side in Chrome")] string phone)
        {
            Take(phone);
            // The menu's own scene, in place of everything that was there: what Backspace does.
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode("Assets/Examples/Scenes/ExamplesMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<ExampleMenu>();
            Assert.IsNotNull(menu);
            yield return new WaitForSecondsRealtime(0.6f);
            PhoneShot("phone_menu_" + phone.Replace(' ', '_'), _page);
            Transform list = menu.transform.Find("ExampleMenu_phone");
            Assert.IsNotNull(list);
            var rows = new List<RectTransform>();
            foreach (Transform child in list)
                if (child.name == "Row") rows.Add((RectTransform)child);
            Assert.AreEqual(5, rows.Count);
            foreach (RectTransform row in rows)
            {
                Assert.GreaterOrEqual(row.sizeDelta.y, 44f, "Big enough for a finger");
                Assert.GreaterOrEqual(row.anchoredPosition.y, TouchControls.Instance.Layout.Safe.yMin - 1f);
            }
            _fingers.Down(1, rows[1].anchoredPosition + rows[1].sizeDelta / 2f);
            yield return null;
            _fingers.Up(1);
            float timeout = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < timeout && (Fight == null || !Fight.Ready)) yield return null;
            Assert.AreEqual(ExampleKind.Parry, Fight.Kind);
        }
    }
}
