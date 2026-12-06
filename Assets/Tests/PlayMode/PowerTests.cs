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
        SceneManager.LoadScene("FightSpace");
        yield return null; // let the previous test's scenes unload first
        yield return null;
        PowerUser user = null;
        float timeout = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < timeout)
        {
            if (user == null) user = Object.FindAnyObjectByType<PowerUser>();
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

        // Only one at a time, and Heavy (L) has the longest range.
        Fireball heavy = Fire(user, AttackButton.Heavy);
        Assert.IsNotNull(heavy, "No fireball for L");
        Assert.AreEqual(power.RangeFor(AttackButton.Heavy), heavy.Range);
        Assert.Greater(power.RangeFor(AttackButton.Heavy), power.RangeFor(AttackButton.Medium));
        Assert.Greater(power.RangeFor(AttackButton.Medium), power.RangeFor(AttackButton.Light));
        Assert.IsNull(Fire(user, AttackButton.Medium), "A second fireball while one is flying");

        // The Darklings normal attack for that press is cancelled.
        while (heavy != null) yield return null;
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
        SceneManager.LoadScene("FightSpace");
        yield return null; // let the previous test's scenes unload first
        yield return null;
        PowerUser user = null;
        float timeout = Time.realtimeSinceStartup + 20f;
        while (Time.realtimeSinceStartup < timeout)
        {
            if (user == null) user = Object.FindAnyObjectByType<PowerUser>();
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
