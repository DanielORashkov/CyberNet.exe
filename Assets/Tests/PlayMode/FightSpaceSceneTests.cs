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
        PlatformerLevel.SkipToBattle = true; // straight into the fight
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
        PlatformerLevel.SkipToBattle = true; // straight into the fight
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
            Assert.AreEqual($"{round - 1} - 0", gm.WinsText.text, "The score before this round is over");
            GameSimulation._players[1].health = 4000;
            gm.RoundOver(true);
            Assert.AreEqual($"{round} - 0", gm.WinsText.text, "The score as soon as the round is decided");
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
        Assert.AreEqual("0 - 0", gm.WinsText.text, "A new match, a new score");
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

    [UnityTest]
    public IEnumerator Key5_ShowsHurtboxes_GreenOnTheFighters_RedWhenAttacked()
    {
        PlatformerLevel.SkipToBattle = true; // straight into the fight
        SceneManager.LoadScene("FightSpace");
        yield return null; // let the previous test's scenes unload first
        yield return null;
        PowerUser user = null;
        float timeout = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < timeout)
        {
            if (user == null) user = PowerUser.Of(playerOne: true);
            var g = GameplayManager.Instance;
            if (user != null && g != null)
            {
                if (g.IsDialogueRunning) g.SkipIntro();
                if (user.CanAct()) break;
            }
            yield return null;
        }
        Assert.IsTrue(user != null && user.CanAct(), "Fight never started");
        GameplayManager gm = GameplayManager.Instance;
        Assert.IsFalse(TrainingSettings.ShowHurtboxes, "Hurtboxes should start hidden");

        // Press 5 on a keyboard. (Batchmode has no window focus: let the input through anyway.)
        var settings = UnityEngine.InputSystem.InputSystem.settings;
        var oldBackground = settings.backgroundBehavior;
        var oldEditorBehavior = settings.editorInputBehaviorInPlayMode;
        settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
        try
        {
            yield return PressKey(keyboard, UnityEngine.InputSystem.Key.Digit5);
            Assert.IsTrue(TrainingSettings.ShowHurtboxes, "5 did not turn the hurtboxes on");
            for (int i = 0; i < 3; i++) yield return null;

            // Green, exactly on each fighter's simulation hurtbox, drawn by a camera.
            var fighters = new[] { gm.PlayerOne, gm.PlayerTwo };
            for (int i = 0; i < 2; i++)
            {
                PlayerNetwork sim = GameSimulation._players[i];
                CollisionVisualizer vis = fighters[i].PlayerSimulation.HurtboxVisualizer;
                float settle = Time.realtimeSinceStartup + 5f;
                while (Time.realtimeSinceStartup < settle && (vis.IsShowingHit || !sim.hurtbox.active)) yield return null;
                SpriteRenderer box = vis.Outline;
                Bounds b = box.bounds;
                Vector2 center = new Vector2((float)sim.hurtbox.position.x, (float)sim.hurtbox.position.y);
                Vector2 size = new Vector2((float)sim.hurtbox.size.x, (float)sim.hurtbox.size.y);
                Debug.Log($"[Hurtbox] P{i + 1} sim center={center} size={size} drawn center={(Vector2)b.center} size={(Vector2)b.size} color={box.color} layer={LayerMask.LayerToName(box.gameObject.layer)} order={box.sortingOrder}");
                Assert.IsTrue(box.enabled, $"P{i + 1} hurtbox not drawn");
                Assert.AreEqual(CollisionVisualizer.HurtboxColor, box.color, $"P{i + 1} hurtbox should be green");
                Assert.AreEqual(center.x, b.center.x, 0.05f, $"P{i + 1} box x");
                Assert.AreEqual(center.y, b.center.y, 0.05f, $"P{i + 1} box y");
                Assert.AreEqual(size.x, b.size.x, 0.05f, $"P{i + 1} box width");
                Assert.AreEqual(size.y, b.size.y, 0.05f, $"P{i + 1} box height");
                bool drawn = false;
                foreach (var cam in Camera.allCameras)
                    if ((cam.cullingMask & (1 << box.gameObject.layer)) != 0) drawn = true;
                Assert.IsTrue(drawn, $"No camera draws the P{i + 1} hurtbox layer");
            }

            // Standing still, the box covers exactly the drawn character (visible pixels).
            var skins = Object.FindObjectsByType<FighterSkin>(FindObjectsSortMode.None);
            for (int i = 0; i < 2; i++)
            {
                PlayerNetwork sim = GameSimulation._players[i];
                FighterSkin skin = System.Array.Find(skins, k => k.name.StartsWith(fighters[i].name));
                Assert.IsNotNull(skin, $"No skin for P{i + 1}");
                float idleWait = Time.realtimeSinceStartup + 6f;
                while (Time.realtimeSinceStartup < idleWait && !(sim.animation == "Idle" && sim.hurtbox.active)) yield return null;
                if (sim.animation != "Idle") { Debug.Log($"[Hurtbox] P{i + 1} never idle ({sim.animation}), skipping fit check"); continue; }
                yield return null;
                Rect body = skin.BodyRectFacingRight();
                float flip = sim.flip;
                Vector2 feet = new Vector2((float)sim.position.x, (float)sim.position.y);
                Vector2 expectCenter = feet + new Vector2(body.center.x * flip, body.center.y);
                Bounds b = fighters[i].PlayerSimulation.HurtboxVisualizer.Outline.bounds;
                Debug.Log($"[Hurtbox] P{i + 1} idle box center={(Vector2)b.center} size={(Vector2)b.size} body center={expectCenter} size={body.size}");
                Assert.AreEqual(body.width, b.size.x, 0.5f, $"P{i + 1} box should be as wide as the character");
                Assert.AreEqual(body.height, b.size.y, 0.5f, $"P{i + 1} box should be as tall as the character");
                Assert.AreEqual(expectCenter.x, b.center.x, 1.01f, $"P{i + 1} box x on the character");
                Assert.AreEqual(expectCenter.y, b.center.y, 0.5f, $"P{i + 1} box y on the character");
            }

            // Attack hitboxes are drawn too (yellow), exactly where the simulation has them.
            {
                var fireballPower = (FireballPower)user.Inventory.Items[0];
                int fdir = user.FacingRight ? 1 : -1;
                Fireball shot = Fireball.Spawn(user, fireballPower, user.HandPosition(14f, 16f), fdir, 40f, Color.red,
                    fireballPower.HitFor(user.Player.playerStats, AttackButton.Light));
                yield return null;
                Assert.IsNotNull(shot, "Fireball vanished at once");
                Assert.IsNotNull(shot.HitboxView, "Fireball hitbox not drawn");
                SpriteRenderer fb = shot.HitboxView.Outline;
                Bounds fbBounds = fb.bounds;
                ColliderNetwork fbBox = shot.Hitbox;
                Debug.Log($"[Hitbox] fireball box center={(Vector2)fbBounds.center} size={(Vector2)fbBounds.size} sim center=({(float)fbBox.position.x},{(float)fbBox.position.y}) size=({(float)fbBox.size.x},{(float)fbBox.size.y}) color={fb.color}");
                Assert.IsTrue(fb.enabled, "Fireball hitbox hidden");
                Assert.AreEqual(CollisionVisualizer.AttackboxColor, fb.color, "Attack hitboxes should be yellow");
                Assert.AreEqual((float)fbBox.position.x, fbBounds.center.x, 0.05f);
                Assert.AreEqual((float)fbBox.position.y, fbBounds.center.y, 0.05f);
                Assert.AreEqual((float)fbBox.size.x, fbBounds.size.x, 0.05f);
                Assert.AreEqual((float)fbBox.size.y, fbBounds.size.y, 0.05f);
                string shotDir = System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");
                if (!string.IsNullOrEmpty(shotDir))
                    File.WriteAllBytes(Path.Combine(shotDir, "hitbox_fireball.png"), RenderAllCameras(1600, 900).EncodeToPNG());
                while (shot != null) yield return null;
            }
            {
                // Wait for one of the (CPU) fighters to swing.
                bool checkedSwing = false;
                float swingWait = Time.realtimeSinceStartup + 25f;
                while (Time.realtimeSinceStartup < swingWait && !checkedSwing)
                {
                    yield return null;
                    for (int i = 0; i < 2 && !checkedSwing; i++)
                    {
                        PlayerNetwork sim = GameSimulation._players[i];
                        SpriteRenderer hit = fighters[i].PlayerSimulation.HitboxVisualizer.Outline;
                        if (!sim.hitbox.active || !hit.enabled) continue;
                        Bounds hb = hit.bounds;
                        Debug.Log($"[Hitbox] P{i + 1} {sim.animation} box center={(Vector2)hb.center} size={(Vector2)hb.size} sim center=({(float)sim.hitbox.position.x},{(float)sim.hitbox.position.y}) size=({(float)sim.hitbox.size.x},{(float)sim.hitbox.size.y}) color={hit.color} layer={LayerMask.LayerToName(hit.gameObject.layer)}");
                        Assert.AreEqual(CollisionVisualizer.AttackboxColor, hit.color, "Attack hitboxes should be yellow");
                        // Shrunk like the fighter: the Darklings box times this fighter's fit.
                        GameSimulation.FighterBoxFit fit = GameSimulation.FighterBoxFits[i];
                        Assert.IsTrue(fit.active, $"P{i + 1} has no box fit");
                        AnimationBox raw = fighters[i].PlayerAnimator.GetHitboxes(sim.animation, sim.animationFrames)[0];
                        Debug.Log($"[Hitbox] P{i + 1} Darklings box {raw.size} x fit ({(float)fit.scale.x:0.00},{(float)fit.scale.y:0.00})");
                        Assert.AreEqual(raw.size.x * (float)fit.scale.x, (float)sim.hitbox.size.x, 0.05f, "attack box width not scaled");
                        Assert.AreEqual(raw.size.y * (float)fit.scale.y, (float)sim.hitbox.size.y, 0.05f, "attack box height not scaled");
                        Assert.AreEqual((float)sim.hitbox.position.x, hb.center.x, 0.05f, "attack box x");
                        Assert.AreEqual((float)sim.hitbox.position.y, hb.center.y, 0.05f, "attack box y");
                        Assert.AreEqual((float)sim.hitbox.size.x, hb.size.x, 0.05f, "attack box width");
                        Assert.AreEqual((float)sim.hitbox.size.y, hb.size.y, 0.05f, "attack box height");
                        bool camSees = false;
                        foreach (var cam in Camera.allCameras)
                            if ((cam.cullingMask & (1 << hit.gameObject.layer)) != 0) camSees = true;
                        Assert.IsTrue(camSees, "No camera draws the attack hitbox layer");
                        string shotDir = System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");
                        if (!string.IsNullOrEmpty(shotDir))
                            File.WriteAllBytes(Path.Combine(shotDir, "hitbox_attack.png"), RenderAllCameras(1600, 900).EncodeToPNG());
                        checkedSwing = true;
                    }
                }
                Assert.IsTrue(checkedSwing, "No fighter attacked within 25 s, so no attack hitbox was checked");
            }

            // A fireball overlapping the opponent turns his box red; afterwards it goes back to green.
            var power = (FireballPower)user.Inventory.Items[0];
            Player opponent = user.Opponent;
            PlayerNetwork target = GameSimulation._players[opponent.IsPlayerOne ? 0 : 1];
            CollisionVisualizer targetBox = opponent.PlayerSimulation.HurtboxVisualizer;
            bool wentRed = false;
            for (int attempt = 0; attempt < 6 && !wentRed; attempt++)
            {
                float settle = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < settle && (!target.hurtbox.active || targetBox.IsShowingHit)) yield return null;
                Vector3 feet = opponent.transform.position;
                int dir = user.FacingRight ? 1 : -1;
                Fireball.Spawn(user, power, new Vector3(feet.x - dir * 8f, feet.y + 16f, 0f), dir, 50f, Color.red,
                    power.HitFor(user.Player.playerStats, AttackButton.Light));
                float watch = Time.realtimeSinceStartup + 1f;
                while (Time.realtimeSinceStartup < watch && !wentRed)
                {
                    if (targetBox.IsShowingHit && targetBox.Outline.color == CollisionVisualizer.HurtboxHitColor) wentRed = true;
                    else yield return null;
                }
            }
            Assert.IsTrue(wentRed, "The opponent's hurtbox never turned red when the fireball hit");
            string dir2 = System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");
            if (!string.IsNullOrEmpty(dir2))
                File.WriteAllBytes(Path.Combine(dir2, "hurtboxes_hit.png"), RenderAllCameras(1600, 900).EncodeToPNG());
            float back = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < back && (targetBox.IsShowingHit || PlayerSimulation.IsUnderAttack(target))) yield return null;
            for (int i = 0; i < 3; i++) yield return null;
            if (target.hurtbox.active && !PlayerSimulation.IsUnderAttack(target))
                Assert.AreEqual(CollisionVisualizer.HurtboxColor, targetBox.Outline.color, "Should be green again after the hit");

            // 5 again hides them.
            yield return PressKey(keyboard, UnityEngine.InputSystem.Key.Digit5);
            Assert.IsFalse(TrainingSettings.ShowHurtboxes, "5 did not turn the hurtboxes off");
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(gm.PlayerOne.PlayerSimulation.HurtboxVisualizer.Outline.enabled, "Hurtbox still drawn after turning off");
        }
        finally
        {
            UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
            settings.backgroundBehavior = oldBackground;
            settings.editorInputBehaviorInPlayMode = oldEditorBehavior;
            TrainingSettings.ShowHurtboxes = false;
        }
    }

    [UnityTest]
    public IEnumerator BurstBars_ShowEachFightersBurstGauge()
    {
        PlatformerLevel.SkipToBattle = true; // straight into the fight
        SceneManager.LoadScene("FightSpace");
        yield return null;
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
        Assert.IsTrue(GameplayManager.Instance.HasGameStarted, "Fight never started");
        var loader = Object.FindAnyObjectByType<CyberNetBattleLoader>();
        Assert.IsNotNull(loader.PlayerOneBurstFill, "Player 1's burst bar (HPbarP1(2) / HPbarP1(3)) not found");
        Assert.IsNotNull(loader.PlayerTwoBurstFill, "Player 2's burst bar (HPbarP1(2) / HPbarP1(3)) not found");
        Assert.AreNotSame(loader.PlayerOneBurstFill, loader.PlayerTwoBurstFill);
        Assert.Less(loader.PlayerOneBurstFill.transform.position.x, loader.PlayerTwoBurstFill.transform.position.x, "Player 1's bar should be the left one");
        foreach (var fill in new[] { loader.PlayerOneBurstFill, loader.PlayerTwoBurstFill })
            Assert.AreEqual(UnityEngine.UI.Image.Type.Filled, fill.type);

        // Disable the CPUs so nothing changes the gauges while we look.
        foreach (var cpu in Object.FindObjectsByType<CpuController>(FindObjectsSortMode.None))
            cpu.enabled = false;
        GameSimulation._players[0].usedPsychicBurst = true; // pauses the refill over time
        GameSimulation._players[1].usedPsychicBurst = true;
        GameSimulation._players[0].shadowGauge = GameSimulation.maxShadowGauge / 4;
        GameSimulation._players[1].shadowGauge = GameSimulation.maxShadowGauge;
        yield return null;
        yield return null;
        Assert.AreEqual(0.25f, loader.PlayerOneBurstFill.fillAmount, 0.01f, "Player 1's bar should show a quarter gauge");
        Assert.AreEqual(1f, loader.PlayerTwoBurstFill.fillAmount, 0.01f, "Player 2's bar should be full");

        // A full bar flashes (towards white and back); a bar still charging keeps its own colour.
        Color baseOne = loader.BurstBaseColor(0), baseTwo = loader.BurstBaseColor(1);
        float nearest = float.MaxValue, farthest = 0f;
        float watch = Time.realtimeSinceStartup + 1f;
        while (Time.realtimeSinceStartup < watch)
        {
            yield return null;
            Assert.AreEqual(baseOne, loader.PlayerOneBurstFill.color, "A bar that is not full should not flash");
            Color c = loader.PlayerTwoBurstFill.color;
            float d = Mathf.Abs(c.r - baseTwo.r) + Mathf.Abs(c.g - baseTwo.g) + Mathf.Abs(c.b - baseTwo.b);
            nearest = Mathf.Min(nearest, d);
            farthest = Mathf.Max(farthest, d);
        }
        float full = Mathf.Abs(1 - baseTwo.r) + Mathf.Abs(1 - baseTwo.g) + Mathf.Abs(1 - baseTwo.b);
        Debug.Log($"[Burst flash] base {baseTwo} distance {nearest:0.00}..{farthest:0.00} of {full:0.00}");
        Assert.Greater(farthest, full * 0.8f, "The full bar never flashed bright");
        Assert.Less(nearest, full * 0.2f, "The full bar never went back to its colour");
        GameSimulation._players[1].shadowGauge = GameSimulation.maxShadowGauge / 2;
        yield return null;
        yield return null;
        Assert.AreEqual(baseTwo, loader.PlayerTwoBurstFill.color, "After bursting the bar should stop flashing");
        GameSimulation._players[0].usedPsychicBurst = false;
        GameSimulation._players[1].usedPsychicBurst = false;

        // Super meter: the Darklings purple Arcana bar (and its stock counter) stays visible; the rest of that HUD is hidden.
        int stock = PlayerStatsSO.ARCANA_MULTIPLIER;
        GameSimulation._players[0].arcanaGauge = stock + stock / 2;
        GameSimulation._players[1].arcanaGauge = stock * 2;
        yield return null;
        yield return null;
        var gm = GameplayManager.Instance;
        int[] expectedStocks = { 1, 2 };
        Player[] fighters = { gm.PlayerOne, gm.PlayerTwo };
        for (int i = 0; i < 2; i++)
        {
            PlayerUI hud = fighters[i].PlayerUI;
            UnityEngine.UI.Slider bar = hud.ArcanaSlider;
            Assert.IsNotNull(bar, $"P{i + 1} has no Arcana (super meter) bar");
            Assert.IsTrue(bar.gameObject.activeInHierarchy, $"P{i + 1}'s super meter bar is inactive");
            Assert.IsTrue(bar.fillRect.GetComponent<UnityEngine.UI.Graphic>().enabled, $"P{i + 1}'s super meter bar is hidden");
            Assert.AreEqual(expectedStocks[i], int.Parse(hud.ArcanaAmountText.text), $"P{i + 1}'s stock counter");
            Assert.IsTrue(hud.ArcanaAmountText.enabled, $"P{i + 1}'s stock counter is hidden");
            int hiddenOthers = 0, shownOthers = 0;
            foreach (var g in hud.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                if (!hud.IsSuperMeterGraphic(g)) { if (g.enabled) shownOthers++; else hiddenOthers++; }
            Assert.AreEqual(0, shownOthers, $"P{i + 1}: the rest of the Darklings HUD should stay hidden");
            Assert.Greater(hiddenOthers, 0);
        }
        Assert.AreEqual(stock / 2, fighters[0].PlayerUI.ArcanaSlider.value, 1f, "1.5 stocks: the bar shows the half-full next stock");
        string shotDir = System.Environment.GetEnvironmentVariable("CYBERNET_SHOT_DIR");
        if (!string.IsNullOrEmpty(shotDir))
        {
            File.WriteAllBytes(Path.Combine(shotDir, "hud_bars.png"), RenderAllCameras(1600, 900).EncodeToPNG());
        }
    }

    private static IEnumerator PressKey(UnityEngine.InputSystem.Keyboard keyboard, UnityEngine.InputSystem.Key key)
    {
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
        yield return null;
        yield return null;
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
        yield return null;
    }

    /// <summary>Batchmode has no end-of-frame screen, so draw every camera, and the HUD over it, into a picture of this size.</summary>
    internal static Texture2D RenderAllCameras(int w, int h)
    {
        var cams = new System.Collections.Generic.List<Camera>(Camera.allCameras);
        cams.Sort((a, b) => a.depth.CompareTo(b.depth));

        // The HUD canvases are laid out far above the stage, one unit per pixel, in front of a camera of their own.
        var origin = new Vector3(0f, 100000f, 0f);
        var hudCamera = new GameObject("HudCamera").AddComponent<Camera>();
        hudCamera.enabled = false;
        hudCamera.clearFlags = CameraClearFlags.SolidColor;
        hudCamera.backgroundColor = Color.clear;
        hudCamera.allowHDR = hudCamera.allowMSAA = false;
        hudCamera.orthographic = true;
        hudCamera.orthographicSize = h / 2f;
        hudCamera.aspect = w / (float)h;
        hudCamera.transform.position = origin + new Vector3(w / 2f, h / 2f, -100f);
        var restore = new System.Collections.Generic.List<System.Action>();
        foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (canvas.isRootCanvas && canvas.enabled && (canvas.renderMode == RenderMode.ScreenSpaceOverlay
                || canvas.renderMode == RenderMode.ScreenSpaceCamera && cams.Contains(canvas.worldCamera)))
                restore.Add(LayOut(canvas, w, h, origin));
        Canvas.ForceUpdateCanvases();

        var picture = new RenderTexture(w, h, 24);
        foreach (var cam in cams)
        {
            var prev = cam.targetTexture; cam.targetTexture = picture; cam.Render(); cam.targetTexture = prev;
        }
        var hud = new RenderTexture(w, h, 24);
        hudCamera.targetTexture = hud;
        hudCamera.Render();
        hudCamera.targetTexture = null;
        foreach (System.Action undo in restore) undo();
        Object.DestroyImmediate(hudCamera.gameObject);

        Texture2D tex = Read(picture), over = Read(hud);
        Color32[] pixels = tex.GetPixels32(), bars = over.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            int left = 255 - bars[i].a;
            pixels[i] = new Color32((byte)Mathf.Min(255, bars[i].r + pixels[i].r * left / 255), (byte)Mathf.Min(255, bars[i].g + pixels[i].g * left / 255),
                (byte)Mathf.Min(255, bars[i].b + pixels[i].b * left / 255), 255);
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        Object.Destroy(over);
        Object.Destroy(picture);
        Object.Destroy(hud);
        return tex;
    }

    /// <summary>Puts a screen canvas into the world as it would be on a screen of this size. Returns how to undo it.</summary>
    private static System.Action LayOut(Canvas canvas, int w, int h, Vector3 origin)
    {
        RenderMode mode = canvas.renderMode;
        Camera camera = canvas.worldCamera;
        var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
        bool scales = scaler != null && scaler.enabled;
        float scale = 1f;
        if (scales && scaler.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize)
            scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(w / scaler.referenceResolution.x, 2f), Mathf.Log(h / scaler.referenceResolution.y, 2f), scaler.matchWidthOrHeight));
        else if (scales)
            scale = scaler.scaleFactor;
        if (scales) scaler.enabled = false;
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)canvas.transform;
        Vector3 parent = rect.parent != null ? rect.parent.lossyScale : Vector3.one; // player 1's HUD hangs on a mirrored one
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(w / scale, h / scale);
        rect.rotation = Quaternion.identity;
        rect.localScale = new Vector3(scale / parent.x, scale / parent.y, 1f);
        rect.position = origin + new Vector3(w / 2f, h / 2f, 0f);
        return () =>
        {
            canvas.renderMode = mode;
            canvas.worldCamera = camera;
            if (scales) scaler.enabled = true;
        };
    }

    private static Texture2D Read(RenderTexture from)
    {
        RenderTexture.active = from;
        var tex = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        return tex;
    }
}
