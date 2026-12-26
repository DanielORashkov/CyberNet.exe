using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class MotionInputReaderTests
{
    [Test]
    public void QuarterCircleBack_IsRecognised_OnlyInOrderAndInTime()
    {
        var r = new MotionInputReader();
        r.Feed(2, 0f); r.Feed(1, 0.05f); r.Feed(4, 0.1f);
        Assert.IsTrue(r.Performed(MotionInput.QuarterCircleBack, 0.15f), "2-1-4 + button");

        r.Clear();
        r.Feed(4, 0f); r.Feed(1, 0.05f); r.Feed(2, 0.1f);
        Assert.IsFalse(r.Performed(MotionInput.QuarterCircleBack, 0.15f), "reversed order");

        r.Clear();
        r.Feed(2, 0f); r.Feed(1, 0.05f); r.Feed(4, 0.1f);
        Assert.IsFalse(r.Performed(MotionInput.QuarterCircleBack, 0.6f), "button too late");

        r.Clear();
        r.Feed(2, 0f); r.Feed(5, 0.1f); r.Feed(1, 0.6f); r.Feed(4, 0.65f);
        Assert.IsFalse(r.Performed(MotionInput.QuarterCircleBack, 0.7f), "motion too slow");

        r.Clear();
        r.Feed(2, 0f); r.Feed(3, 0.05f); r.Feed(6, 0.1f);
        Assert.IsFalse(r.Performed(MotionInput.QuarterCircleBack, 0.15f), "quarter circle forward is not back");
    }

    [Test]
    public void Numpad_IsRelativeToFacing()
    {
        Assert.AreEqual(4, MotionInputReader.ToNumpad(-1, 0, true));   // left while facing right = back
        Assert.AreEqual(4, MotionInputReader.ToNumpad(1, 0, false));   // right while facing left = back
        Assert.AreEqual(1, MotionInputReader.ToNumpad(-1, -1, true));
        Assert.AreEqual(2, MotionInputReader.ToNumpad(0, -1, false));
    }
}

public class FireballPowerTests
{
    [UnityTest]
    public IEnumerator Villain_ShootsFireball_WithQuarterCircleBack_RangeDependsOnButton()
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
            if (user != null && GameplayManager.Instance != null)
            {
                if (GameplayManager.Instance.IsDialogueRunning) GameplayManager.Instance.SkipIntro();
                if (user.CanAct()) break;
            }
            yield return null;
        }
        Assert.IsNotNull(user, "Villain has no PowerUser");
        Assert.IsTrue(user.CanAct(), "Fight never reached a state where the villain can act");
        Assert.IsTrue(user.Player.IsPlayerOne, "Villain should be Player 1");
        Assert.IsTrue(user.Inventory.Items[0] is FireballPower, "First item should be the fireball");
        var power = (FireballPower)user.Inventory.Items[0];

        // Without the motion, the button does nothing.
        Assert.IsFalse(user.HandleButton(AttackButton.Light, Time.time), "Fired without a motion");

        // Light (J): short range.
        Fireball light = Fire(user, AttackButton.Light);
        Assert.IsNotNull(light, "No fireball for J");
        Assert.AreEqual(Color.red, light.GetComponent<SpriteRenderer>().color);
        Assert.AreEqual(power.RangeFor(AttackButton.Light), light.Range);
        float startX = light.transform.position.x;
        yield return null; // the label updates in LateUpdate
        StringAssert.StartsWith("Fireball", user.Skin.LabelText);
        int dir = user.FacingRight ? 1 : -1;
        float lastX = startX;
        while (light != null) { lastX = light.transform.position.x; yield return null; }
        float flown = (lastX - startX) * dir;
        Debug.Log($"[Power] light fireball flew {flown:0.0} (range {power.RangeFor(AttackButton.Light)})");
        Assert.Greater(flown, 0f, "Did not fly forward");
        Assert.LessOrEqual(flown, power.RangeFor(AttackButton.Light) + 0.01f);

        // Anti-spam: the power has a cooldown after each use.
        Assert.Greater(power.Cooldown, 0f, "Fireball should have a cooldown");
        Assert.IsNull(Fire(user, AttackButton.Light), "Fired again during the cooldown");
        while (user.CooldownLeft(power, Time.time) > 0f) yield return null;

        // Only one at a time, and Heavy (L) has the longest range.
        Fireball heavy = Fire(user, AttackButton.Heavy);
        Assert.IsNotNull(heavy, "No fireball for L");
        Assert.AreEqual(power.RangeFor(AttackButton.Heavy), heavy.Range);
        Assert.Greater(power.RangeFor(AttackButton.Heavy), power.RangeFor(AttackButton.Medium));
        Assert.Greater(power.RangeFor(AttackButton.Medium), power.RangeFor(AttackButton.Light));
        Assert.IsNull(Fire(user, AttackButton.Medium), "A second fireball while one is flying");

        // The Darklings normal attack for that press is cancelled.
        while (heavy != null || user.CooldownLeft(power, Time.time) > 0f) yield return null;
        NetworkInput.ONE_MEDIUM_INPUT = true;
        Assert.IsNotNull(Fire(user, AttackButton.Medium), "No fireball for K");
        Assert.IsFalse(NetworkInput.ONE_MEDIUM_INPUT, "Darklings medium attack was not cancelled");
    }

    [Test]
    public void FireballDamage_IsSlightlyLessThanTheMatchingNormal()
    {
        var stats = Resources.FindObjectsOfTypeAll<PlayerStatsSO>();
        PlayerStatsSO fighter = null;
        foreach (var s in stats) if (s.m5L != null && s.m5M != null && s.m5H != null) { fighter = s; break; }
        if (fighter == null)
        {
#if UNITY_EDITOR
            fighter = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerStatsSO>("Assets/Darklings/SciptableObjects/CharacterScriptableObjects/Fighter1.asset");
#endif
        }
        Assert.IsNotNull(fighter, "No Darklings fighter stats found");
        var power = ScriptableObject.CreateInstance<FireballPower>();
        foreach (AttackButton button in new[] { AttackButton.Light, AttackButton.Medium, AttackButton.Heavy })
        {
            int normal = FireballPower.NormalFor(fighter, button).damage;
            int fireball = power.DamageFor(fighter, button);
            Debug.Log($"[Power] {button}: normal {normal}, fireball {fireball}");
            Assert.Less(fireball, normal, $"{button} fireball should hit for less than the normal");
            Assert.GreaterOrEqual(fireball, Mathf.FloorToInt(normal * 0.8f), $"{button} fireball should be only slightly weaker");
            Assert.AreEqual(fireball, power.HitFor(fighter, button).damage);
        }
        Assert.Less(power.DamageFor(fighter, AttackButton.Light), power.DamageFor(fighter, AttackButton.Medium));
        Assert.Less(power.DamageFor(fighter, AttackButton.Medium), power.DamageFor(fighter, AttackButton.Heavy));
        Object.DestroyImmediate(power);
    }

    [UnityTest]
    public IEnumerator Fireball_DamagesTheOpponent_ThroughTheDarklingsHurtState()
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
            if (user != null && GameplayManager.Instance != null)
            {
                if (GameplayManager.Instance.IsDialogueRunning) GameplayManager.Instance.SkipIntro();
                if (user.CanAct()) break;
            }
            yield return null;
        }
        Assert.IsNotNull(user, "Villain has no PowerUser");
        Assert.IsTrue(user.CanAct(), "Fight never started");
        var power = (FireballPower)user.Inventory.Items[0];
        Player opponent = user.Opponent;
        PlayerNetwork target = GameSimulation._players[opponent.IsPlayerOne ? 0 : 1];
        // Darklings divides damage by the target's defense (and scales combos), the same as for normals.
        float defense = opponent.playerStats.Defense;
        int expected = (int)(power.DamageFor(user.Player.playerStats, AttackButton.Medium) / defense);
        int normalExpected = (int)(FireballPower.NormalFor(user.Player.playerStats, AttackButton.Medium).damage / defense);

        // Shoot right next to the opponent (the CPU might block, so retry a few times).
        int dropped = 0;
        for (int attempt = 0; attempt < 8 && dropped == 0; attempt++)
        {
            int before = target.health;
            Vector3 feet = opponent.transform.position;
            int dir = user.FacingRight ? 1 : -1;
            Fireball.Spawn(user, power, new Vector3(feet.x - dir * 8f, feet.y + 16f, 0f), dir, 50f, Color.red,
                power.HitFor(user.Player.playerStats, AttackButton.Medium));
            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until
                && (ExternalHits.HasPending(target) || Object.FindAnyObjectByType<Fireball>() != null))
                yield return null;
            for (int i = 0; i < 5; i++) yield return null;
            dropped = before - target.health;
            Debug.Log($"[Power] fireball attempt {attempt}: opponent health {before} -> {target.health}, state {target.state}");
            // Let the opponent recover before the next try.
            float recover = Time.realtimeSinceStartup + 1.5f;
            while (dropped == 0 && Time.realtimeSinceStartup < recover) yield return null;
        }
        Assert.Greater(dropped, 0, "The fireball never damaged the opponent");
        Assert.LessOrEqual(dropped, expected + 1, "More damage than the fireball deals");
        Assert.Less(dropped, normalExpected, "Should be less than the medium normal on the same opponent");
    }

    [Test]
    public void OKey_IsAMacroForMediumAndHeavy()
    {
#if UNITY_EDITOR
        var actions = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/Darklings/Inputs/DemonInput.inputactions");
        Assert.IsNotNull(actions, "DemonInput.inputactions not found");
        bool Bound(string action, string path)
        {
            foreach (var b in actions.FindAction("Gameplay/" + action, true).bindings)
                if (b.path == path && b.groups.Contains("Keyboard")) return true;
            return false;
        }
        Assert.IsTrue(Bound("Medium", "<Keyboard>/o"), "O should press medium");
        Assert.IsTrue(Bound("Heavy", "<Keyboard>/o"), "O should press heavy");
        Assert.IsTrue(Bound("Medium", "<Keyboard>/k"), "K is still medium");
        Assert.IsTrue(Bound("Heavy", "<Keyboard>/l"), "L is still heavy");
        Assert.IsFalse(Bound("Assist", "<Keyboard>/o"), "O is not assist any more");
        Assert.IsTrue(Bound("Assist", "<Keyboard>/p"), "The burst is on P");
        Assert.IsTrue(Bound("Harpoon", "<Keyboard>/m"), "The harpoon is on M");
        // No key of the fight means two things, except O, and the directions (D is also the dash, W the jump...).
        var used = new System.Collections.Generic.Dictionary<string, string>();
        foreach (var b in actions.FindActionMap("Gameplay", true).bindings)
            if (b.path == "<Keyboard>/p" || b.path == "<Keyboard>/m")
            {
                Assert.IsFalse(used.ContainsKey(b.path), $"{b.path} is {b.action} and {(used.TryGetValue(b.path, out string other) ? other : "")}");
                used[b.path] = b.action;
            }
#else
        Assert.Ignore("Needs the editor's AssetDatabase");
#endif
    }

    [Test]
    public void ArcanaAndFrenzies_HaveNoKeys_BurstIsOnP()
    {
#if UNITY_EDITOR
        var actions = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/Darklings/Inputs/DemonInput.inputactions");
        Assert.IsNotNull(actions, "DemonInput.inputactions not found");
        foreach (string action in new[] { "Arcane", "BlueFrenzy", "RedFrenzy" })
            Assert.AreEqual(0, actions.FindAction("Gameplay/" + action, true).bindings.Count, action + " still has keys");
        bool p = false;
        foreach (var b in actions.FindAction("Gameplay/Assist", true).bindings)
        {
            if (b.path == "<Keyboard>/p") p = true;
            Assert.AreNotEqual("<Keyboard>/m", b.path, "M is the harpoon now");
        }
        Assert.IsTrue(p, "The Psychic Burst is on P");
#else
        Assert.Ignore("Needs the editor's AssetDatabase");
#endif
    }

    [Test]
    public void OnlyTheSuperFireball_CostsSuperMeter()
    {
#if UNITY_EDITOR
        var power = UnityEditor.AssetDatabase.LoadAssetAtPath<FireballPower>("Assets/Powers/Fireball.asset");
        Assert.IsNotNull(power, "Fireball.asset not found");
        Assert.AreEqual(PlayerStatsSO.ARCANA_MULTIPLIER / 2, power.SuperCost, "The super fireball should cost half a bar");
        Assert.AreEqual(power.SuperCost, power.MeterCostFor(AttackButton.MediumHeavy));
        foreach (var button in new[] { AttackButton.Light, AttackButton.Medium, AttackButton.Heavy })
            Assert.AreEqual(0, power.MeterCostFor(button), button + " fireball should be free");
#else
        Assert.Ignore("Needs the editor's AssetDatabase");
#endif
    }

    [Test]
    public void MediumHeavyFireball_KnocksDown_WithHeavyRangeAndDamage()
    {
        PlayerStatsSO fighter = null;
#if UNITY_EDITOR
        fighter = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerStatsSO>("Assets/Darklings/SciptableObjects/CharacterScriptableObjects/Fighter1.asset");
#endif
        Assert.IsNotNull(fighter, "No Darklings fighter stats found");
        var power = ScriptableObject.CreateInstance<FireballPower>();

        AttackNetwork knockdown = power.HitFor(fighter, AttackButton.MediumHeavy);
        Assert.IsTrue(knockdown.hardKnockdown, "M+H fireball should knock down");
        Assert.Greater(knockdown.knockbackArc, 0, "Knockdown needs a launch arc");
        Assert.IsTrue(knockdown.singleHit, "The wall bounce should not deal the damage again");
        Assert.AreEqual(power.DamageFor(fighter, AttackButton.Heavy), knockdown.damage, "M+H uses the heavy damage");
        Assert.AreEqual(power.RangeFor(AttackButton.Heavy), power.RangeFor(AttackButton.MediumHeavy), "M+H uses the heavy range");

        foreach (AttackButton b in new[] { AttackButton.Light, AttackButton.Medium, AttackButton.Heavy })
            Assert.IsFalse(power.HitFor(fighter, b).hardKnockdown, $"Plain {b} fireball should not knock down");
        Object.DestroyImmediate(power);
    }

    [UnityTest]
    public IEnumerator MediumHeavy_WithMotion_FiresKnockdownFireball_ElseHeavyAttack()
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
            if (user != null && GameplayManager.Instance != null)
            {
                if (GameplayManager.Instance.IsDialogueRunning) GameplayManager.Instance.SkipIntro();
                if (user.CanAct()) break;
            }
            yield return null;
        }
        Assert.IsTrue(user != null && user.CanAct(), "Fight never started");
        var power = (FireballPower)user.Inventory.Items[0];

        // No motion: M+H is just the heavy attack (the medium press is dropped).
        user.Motion.Clear();
        NetworkInput.ONE_MEDIUM_INPUT = true;
        NetworkInput.ONE_HEAVY_INPUT = true;
        Assert.IsFalse(user.HandleButton(AttackButton.MediumHeavy, Time.time), "Fired without a motion");
        Assert.IsFalse(NetworkInput.ONE_MEDIUM_INPUT, "Medium should be dropped");
        Assert.IsTrue(NetworkInput.ONE_HEAVY_INPUT, "Heavy attack should go through");
        Assert.IsNull(Object.FindAnyObjectByType<Fireball>(), "No fireball without the motion");
        NetworkInput.ONE_HEAVY_INPUT = false;

        // With the motion but not enough super meter: still just the heavy attack, no meter spent.
        timeout = Time.realtimeSinceStartup + 5f;
        while (!user.CanAct() && Time.realtimeSinceStartup < timeout) yield return null;
        PlayerNetwork me = user.SimPlayer;
        me.arcanaGauge = power.SuperCost - 1;
        NetworkInput.ONE_MEDIUM_INPUT = true;
        NetworkInput.ONE_HEAVY_INPUT = true;
        Assert.IsNull(Fire(user, AttackButton.MediumHeavy), "Super fireball without enough super meter");
        Assert.IsFalse(NetworkInput.ONE_MEDIUM_INPUT, "Medium should be dropped");
        Assert.IsTrue(NetworkInput.ONE_HEAVY_INPUT, "Heavy attack should go through");
        Assert.AreEqual(power.SuperCost - 1, me.arcanaGauge, "Meter spent on a fireball that never fired");
        NetworkInput.ONE_HEAVY_INPUT = false;

        // With the motion and enough meter: the knockdown fireball, and neither normal attack.
        timeout = Time.realtimeSinceStartup + 5f;
        while (!user.CanAct() && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(user.CanAct(), "The heavy attack never ended");
        me.arcanaGauge = power.SuperCost * 2;
        NetworkInput.ONE_MEDIUM_INPUT = true;
        NetworkInput.ONE_HEAVY_INPUT = true;
        Fireball fireball = Fire(user, AttackButton.MediumHeavy);
        Assert.IsNotNull(fireball, "No fireball for M+H");
        Assert.AreEqual(power.SuperCost, me.arcanaGauge, "The super fireball should cost its price once");
        Assert.AreEqual(power.RangeFor(AttackButton.Heavy), fireball.Range);
        Assert.IsFalse(NetworkInput.ONE_MEDIUM_INPUT, "Medium attack not cancelled");
        Assert.IsFalse(NetworkInput.ONE_HEAVY_INPUT, "Heavy attack not cancelled");
        Object.Destroy(fireball.gameObject);

        // The knockdown fireball puts the opponent on the floor.
        Player opponent = user.Opponent;
        PlayerNetwork target = GameSimulation._players[opponent.IsPlayerOne ? 0 : 1];
        bool knockedDown = false;
        for (int attempt = 0; attempt < 8 && !knockedDown; attempt++)
        {
            float settle = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < settle && (target.isAir || target.state.Contains("Knockdown") || target.state.StartsWith("Hurt") || target.state == "Airborne"))
                yield return null;
            Vector3 feet = opponent.transform.position;
            int dir = user.FacingRight ? 1 : -1;
            Fireball.Spawn(user, power, new Vector3(feet.x - dir * 8f, feet.y + 16f, 0f), dir, 50f, Color.red,
                power.HitFor(user.Player.playerStats, AttackButton.MediumHeavy));
            var seen = new System.Collections.Generic.List<string>();
            float watch = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < watch)
            {
                if (seen.Count == 0 || seen[seen.Count - 1] != target.state) seen.Add(target.state);
                if (target.state == "HardKnockdown") { knockedDown = true; break; }
                yield return null;
            }
            Debug.Log($"[Knockdown] attempt {attempt}: states {string.Join(" > ", seen)}");
        }
        Assert.IsTrue(knockedDown, "The M+H fireball never knocked the opponent down");
    }

    [UnityTest]
    public IEnumerator Arcana_Frenzies_AndAssist_CannotBeUsed()
    {
        PlatformerLevel.SkipToBattle = true; // straight into the fight
        SceneManager.LoadScene("FightSpace");
        yield return null;
        yield return null;
        PowerUser user = null;
        float timeout = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < timeout)
        {
            if (user == null) user = PowerUser.Of(playerOne: true);
            if (user != null && GameplayManager.Instance != null)
            {
                if (GameplayManager.Instance.IsDialogueRunning) GameplayManager.Instance.SkipIntro();
                if (user.CanAct()) break;
            }
            yield return null;
        }
        Assert.IsTrue(user != null && user.CanAct(), "Fight never started");
        // In batchmode both fighters are CPUs, and the CPU clears the P1 flags every tick: switch them off.
        foreach (var cpu in Object.FindObjectsByType<CpuController>(FindObjectsSortMode.None))
            cpu.enabled = false;
        timeout = Time.realtimeSinceStartup + 15f;
        while (!GameSimulation.Run && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(GameSimulation.Run, "The round never started");
        PlayerNetwork me = GameSimulation._players[0];
        string[] removed = { "Arcana", "ArcanaEnd", "BlueFrenzy", "RedFrenzy" };
        var seen = new System.Collections.Generic.HashSet<string>();

        // Full meters, then every removed input (and the L>M / H>Special frenzy strings) for a few seconds.
        System.Action<bool>[] presses =
        {
            v => NetworkInput.ONE_ARCANA_INPUT = v,
            v => NetworkInput.ONE_BLUE_FRENZY_INPUT = v,
            v => NetworkInput.ONE_RED_FRENZY_INPUT = v,
            v => NetworkInput.ONE_SHADOW_INPUT = v,
            v => NetworkInput.ONE_LIGHT_INPUT = v,
            v => NetworkInput.ONE_MEDIUM_INPUT = v,
            v => NetworkInput.ONE_HEAVY_INPUT = v,
        };
        float end = Time.realtimeSinceStartup + 4f;
        int step = 0;
        while (Time.realtimeSinceStartup < end)
        {
            me.arcanaGauge = me.playerStats.Arcana;
            me.shadowGauge = GameSimulation.maxShadowGauge;
            presses[step / 6 % presses.Length](step % 6 < 3);
            step++;
            seen.Add(me.state);
            Assert.IsFalse(me.shadow.isOnScreen, "The assist appeared");
            yield return null;
        }
        foreach (var press in presses) press(false);
        Debug.Log("[Removed moves] states seen: " + string.Join(", ", seen));
        Assert.IsTrue(seen.Contains("Attack"), "The test inputs never reached the fighter");
        foreach (string state in removed)
            Assert.IsFalse(seen.Contains(state), state + " is still reachable");
    }

    [UnityTest]
    public IEnumerator PsychicBurst_BreaksCombos_IsInvulnerable_AndLaunchesTheOpponent()
    {
        PlatformerLevel.SkipToBattle = true; // straight into the fight
        SceneManager.LoadScene("FightSpace");
        yield return null;
        yield return null;
        PowerUser user = null;
        float timeout = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < timeout)
        {
            if (user == null) user = PowerUser.Of(playerOne: true);
            if (user != null && GameplayManager.Instance != null)
            {
                if (GameplayManager.Instance.IsDialogueRunning) GameplayManager.Instance.SkipIntro();
                if (user.CanAct()) break;
            }
            yield return null;
        }
        Assert.IsTrue(user != null && user.CanAct(), "Fight never started");
        foreach (var cpu in Object.FindObjectsByType<CpuController>(FindObjectsSortMode.None))
            cpu.enabled = false;
        timeout = Time.realtimeSinceStartup + 15f;
        while (!GameSimulation.Run && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(GameSimulation.Run, "The round never started");
        PlayerNetwork me = GameSimulation._players[0];
        PlayerNetwork foe = GameSimulation._players[1];
        var power = (FireballPower)user.Inventory.Items[0];
        AttackNetwork jab = power.HitFor(foe.playerStats, AttackButton.Light);

        // Taking damage fills the burst gauge.
        me.shadowGauge = 0;
        int health = me.health;
        ExternalHits.Queue(me, jab, me.position);
        timeout = Time.realtimeSinceStartup + 2f;
        while (me.health == health && Time.realtimeSinceStartup < timeout) yield return null;
        int damage = health - me.health;
        Assert.Greater(damage, 0, "The test hit did no damage");
        Assert.GreaterOrEqual(me.shadowGauge, damage / State.BurstGainPerDamageDivisor, "Damage should fill the burst gauge");
        while (me.state.StartsWith("Hurt") && Time.realtimeSinceStartup < timeout + 3f) yield return null;

        // No burst without a full gauge.
        me.shadowGauge = GameSimulation.maxShadowGauge / 2;
        yield return Press(v => NetworkInput.ONE_SHADOW_INPUT = v);
        Assert.AreNotEqual(PsychicBurstState.MoveName, me.state, "Burst with half a gauge");

        // Blue burst: out of hitstun, with the opponent right next to us.
        foe.position = new DemonVector2(me.position.x + (me.flip > 0 ? 25 : -25), foe.position.y);
        me.shadowGauge = GameSimulation.maxShadowGauge;
        ExternalHits.Queue(me, jab, me.position);
        timeout = Time.realtimeSinceStartup + 2f;
        while (!me.state.StartsWith("Hurt") && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(me.state.StartsWith("Hurt"), "Not in hitstun, state " + me.state);
        yield return Press(v => NetworkInput.ONE_SHADOW_INPUT = v);
        Assert.AreEqual(PsychicBurstState.MoveName, me.state, "No burst out of hitstun");
        Assert.AreEqual(0, me.shadowGauge, "The burst should use the whole gauge");

        // Invulnerable while the blast is out.
        health = me.health;
        ExternalHits.Queue(me, jab, me.position);
        for (int i = 0; i < 5; i++) yield return null;
        Assert.AreEqual(health, me.health, "Hit during the burst's invulnerability");
        Assert.AreEqual(PsychicBurstState.MoveName, me.state);

        // The blast launches and knocks the opponent down.
        var seen = new System.Collections.Generic.List<string>();
        timeout = Time.realtimeSinceStartup + 4f;
        bool knockedDown = false;
        while (Time.realtimeSinceStartup < timeout && !knockedDown)
        {
            if (seen.Count == 0 || seen[seen.Count - 1] != foe.state) seen.Add(foe.state);
            knockedDown = foe.state == "HardKnockdown";
            yield return null;
        }
        Debug.Log("[Burst] opponent states: " + string.Join(" > ", seen));
        Assert.IsTrue(seen.Contains("Airborne"), "The burst did not launch the opponent");
        Assert.IsTrue(knockedDown, "The burst did not knock the opponent down");

        // Gold burst: from neutral on the ground.
        timeout = Time.realtimeSinceStartup + 6f;
        while (me.state != "Idle" && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.AreEqual("Idle", me.state, "Never landed after the burst");
        me.shadowGauge = GameSimulation.maxShadowGauge;
        yield return Press(v => NetworkInput.ONE_SHADOW_INPUT = v);
        Assert.AreEqual(PsychicBurstState.MoveName, me.state, "No burst from neutral");
    }

    [UnityTest]
    public IEnumerator Cpu_BurstsOutOfCombos_WhenItDecidesTo()
    {
        PlatformerLevel.SkipToBattle = true; // straight into the fight
        SceneManager.LoadScene("FightSpace");
        yield return null;
        yield return null;
        PowerUser user = null;
        float timeout = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < timeout)
        {
            if (user == null) user = PowerUser.Of(playerOne: true);
            if (user != null && GameplayManager.Instance != null)
            {
                if (GameplayManager.Instance.IsDialogueRunning) GameplayManager.Instance.SkipIntro();
                if (user.CanAct()) break;
            }
            yield return null;
        }
        Assert.IsTrue(user != null && user.CanAct(), "Fight never started");
        timeout = Time.realtimeSinceStartup + 15f;
        while (!GameSimulation.Run && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(GameSimulation.Run, "The round never started");
        PlayerNetwork villain = GameSimulation._players[0];
        PlayerNetwork cpu = GameSimulation._players[1];
        CpuController cpuController = cpu.player.GetComponent<CpuController>();
        // Only the opponent's CPU runs (in batchmode the villain is a CPU too).
        villain.player.GetComponent<CpuController>().enabled = false;
        AttackNetwork jab = ((FireballPower)user.Inventory.Items[0]).HitFor(villain.playerStats, AttackButton.Light);

        // Decides not to burst: takes the whole combo.
        cpuController.BurstChance = 0f;
        yield return Combo(cpu, jab, 7);
        Assert.AreNotEqual(PsychicBurstState.MoveName, cpu.state, "The CPU burst with a 0% chance");
        timeout = Time.realtimeSinceStartup + 4f;
        while (cpu.combo > 0 && Time.realtimeSinceStartup < timeout) yield return null;

        // Decides to burst: breaks the combo by its 5th hit.
        cpuController.BurstChance = 1f;
        var seen = new System.Collections.Generic.List<string>();
        yield return Combo(cpu, jab, 7, seen);
        Debug.Log("[CPU burst] states: " + string.Join(" > ", seen));
        Assert.IsTrue(seen.Contains(PsychicBurstState.MoveName), "The CPU never burst out of the combo");
        Assert.Less(cpu.shadowGauge, GameSimulation.maxShadowGauge, "The burst should use the gauge");
    }

    /// <summary>Hits the target again each time it is in hitstun, up to the given number of hits.</summary>
    private static IEnumerator Combo(PlayerNetwork target, AttackNetwork hit, int hits, System.Collections.Generic.List<string> seen = null)
    {
        int landed = 0;
        bool burst = false;
        float timeout = Time.realtimeSinceStartup + 10f;
        void Watch()
        {
            if (target.state == PsychicBurstState.MoveName) burst = true;
            if (seen != null && (seen.Count == 0 || seen[seen.Count - 1] != target.state)) seen.Add(target.state);
        }
        while (landed < hits && !burst && Time.realtimeSinceStartup < timeout)
        {
            target.shadowGauge = GameSimulation.maxShadowGauge;
            int health = target.health;
            ExternalHits.Queue(target, hit, target.position);
            float wait = Time.realtimeSinceStartup + 1f;
            while (target.health == health && !burst && Time.realtimeSinceStartup < wait)
            {
                Watch();
                yield return null;
            }
            if (burst) break; // invulnerable now
            if (target.health == health) continue; // blocked (the CPU was walking back): try again
            landed++;
            for (int i = 0; i < 4 && !burst; i++)
            {
                Watch();
                yield return null;
            }
        }
        for (int i = 0; i < 20 && seen != null; i++)
        {
            Watch();
            yield return null;
        }
    }

    private static IEnumerator Press(System.Action<bool> set)
    {
        set(true);
        yield return null;
        yield return null;
        set(false);
        yield return null;
    }

    private static Fireball Fire(PowerUser user, AttackButton button)
    {
        float t = Time.time;
        user.Motion.Clear();
        user.Motion.Feed(2, t - 0.15f);
        user.Motion.Feed(1, t - 0.1f);
        user.Motion.Feed(4, t - 0.05f);
        if (!user.HandleButton(button, t)) return null;
        Fireball newest = null;
        foreach (var f in Object.FindObjectsByType<Fireball>(FindObjectsSortMode.None))
            if (f.Travelled == 0f) newest = f;
        return newest;
    }
}
