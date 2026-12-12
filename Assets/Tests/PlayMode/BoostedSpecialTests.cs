using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>The U key presses light and medium together, the boosted specials' button.</summary>
public class BoostKeyTests
{
    [Test]
    public void UKey_IsAMacroForLightAndMedium()
    {
#if UNITY_EDITOR
        var actions = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Darklings/Inputs/DemonInput.inputactions");
        Assert.IsNotNull(actions, "DemonInput.inputactions not found");
        bool Bound(string action, string path)
        {
            foreach (var b in actions.FindAction("Gameplay/" + action, true).bindings)
                if (b.path == path && b.groups.Contains("Keyboard")) return true;
            return false;
        }
        Assert.IsTrue(Bound("Light", "<Keyboard>/u"), "U should press light");
        Assert.IsTrue(Bound("Medium", "<Keyboard>/u"), "U should press medium");
        Assert.IsFalse(Bound("Heavy", "<Keyboard>/u"), "U should not press heavy");
        Assert.IsTrue(Bound("Light", "<Keyboard>/j"), "J is still light");
        Assert.IsTrue(Bound("Medium", "<Keyboard>/k"), "K is still medium");
#else
        Assert.Ignore("Needs the editor's AssetDatabase");
#endif
    }

    [Test]
    public void BoostedSpecials_CostAQuarterBar_LessThanTheSupers()
    {
#if UNITY_EDITOR
        var fireball = UnityEditor.AssetDatabase.LoadAssetAtPath<FireballPower>("Assets/Powers/Fireball.asset");
        var uppercut = UnityEditor.AssetDatabase.LoadAssetAtPath<UppercutPower>("Assets/Powers/Uppercut.asset");
        Assert.IsNotNull(fireball, "Fireball.asset not found");
        Assert.IsNotNull(uppercut, "Uppercut.asset not found");
        Assert.AreEqual(PlayerStatsSO.ARCANA_MULTIPLIER / 4, fireball.MeterCostFor(AttackButton.LightMedium), "Boosted fireball");
        Assert.AreEqual(PlayerStatsSO.ARCANA_MULTIPLIER / 4, uppercut.MeterCostFor(AttackButton.LightMedium), "Boosted uppercut");
        Assert.Less(fireball.MeterCostFor(AttackButton.LightMedium), fireball.MeterCostFor(AttackButton.MediumHeavy));
        Assert.Less(uppercut.MeterCostFor(AttackButton.LightMedium), uppercut.MeterCostFor(AttackButton.MediumHeavy));
        Assert.IsNotNull(uppercut.BoostAttack, "No boosted uppercut attack");
        Assert.Greater(uppercut.BoostAttack.invulnerableFrames, 0, "The boosted uppercut should be invulnerable at its start");
        Assert.AreEqual(0, uppercut.Attack.invulnerableFrames, "The plain uppercut stays as it was");
        Assert.AreEqual(0, uppercut.SuperAttack.invulnerableFrames, "The super uppercut stays as it was");
#else
        Assert.Ignore("Needs the editor's AssetDatabase");
#endif
    }
}

/// <summary>
/// The boosted specials in the real fight: motion + U (J and K together) for a quarter of a bar. The boosted fireball
/// is faster, flies further, hits a little harder and keeps the opponent busy longer. The boosted uppercut comes out
/// faster and harder, and at its start nothing can hit or throw him. Without the meter U is just the medium attack.
/// </summary>
public class BoostedSpecialTests : FightTestBase
{
    private string Boosted => _uppercut.BoostAttack.name;

    [UnityTest]
    public IEnumerator BoostedFireball_IsFasterFurtherAndStronger_ForAQuarterBar()
    {
        yield return Place(FarAway);
        FireballPower power = SuperFireball;
        _me.arcanaGauge = power.BoostCost;
        Assert.IsTrue(CastFireball(AttackButton.LightMedium), "No boosted fireball");
        Assert.AreEqual(0, _me.arcanaGauge, "It should cost a quarter of a bar");
        Fireball shot = Object.FindAnyObjectByType<Fireball>();
        Assert.IsNotNull(shot, "No fireball");
        AttackNetwork heavy = power.HitFor(_me.playerStats, AttackButton.Heavy);
        Assert.Greater(shot.Speed, power.Speed * 1.5f, "Faster");
        Assert.Greater(shot.Range, power.RangeFor(AttackButton.Heavy), "Further");
        Assert.Greater(shot.Radius, power.Radius, "Bigger");
        Assert.Greater(shot.Damage, heavy.damage, "Stronger");
        Assert.AreEqual(heavy.hitStun + power.BoostExtraStun, shot.Hit.hitStun, "Keeps him busy longer on hit");
        Assert.AreEqual(heavy.blockStun + power.BoostExtraStun, shot.Hit.blockStun, "And on block");
        Assert.IsFalse(shot.Hit.hardKnockdown, "Only the super fireball knocks down");
        float before = shot.Travelled;
        yield return Frames(10);
        Assert.AreEqual(power.SpeedFor(AttackButton.LightMedium) / 6f, shot.Travelled - before, 2f, "Should fly at its speed (10 frames)");
    }

    [UnityTest]
    public IEnumerator BoostedFireball_KeepsHimInHisBlockLonger_ThanTheHeavyOne()
    {
        int heavyStun = 0, boostedStun = 0;
        foreach (AttackButton button in new[] { AttackButton.Heavy, AttackButton.LightMedium })
        {
            yield return Place(OutOfRange);
            yield return Until(() => _user.CooldownLeft(SuperFireball, Time.time) <= 0f, "The fireball's cooldown", 120);
            yield return FoeHolds(new Vector2Int(_me.flip, 0));
            _me.arcanaGauge = SuperFireball.BoostCost;
            Assert.IsTrue(CastFireball(button), $"No {button} fireball");
            yield return Until(() => _foe.state == "Block", $"The {button} fireball was never blocked", 90);
            int frames = 0;
            while (_foe.state == "Block" && frames < 120) { frames++; yield return null; }
            if (button == AttackButton.Heavy) heavyStun = frames; else boostedStun = frames;
        }
        Debug.Log($"[Boost] blocked fireball: heavy {heavyStun} frames in the block, boosted {boostedStun}");
        Assert.AreEqual(heavyStun + SuperFireball.BoostExtraStun, boostedStun, 1, "The boosted one should hold him that much longer");
        ReleaseFoe();
    }

    [UnityTest]
    public IEnumerator BoostedUppercut_GoesThroughHisJabOrThrow_ThePlainOneDoesNot([Values("jab", "throw")] string his, [Values(false, true)] bool boosted)
    {
        yield return Place(his == "throw" ? Close - 2f : Close);
        int myHealth = _me.health, foeHealth = _foe.health;
        ReleaseFoe();
        // He goes first, so that his jab or throw is out while the uppercut winds up (a jab is quicker than any uppercut anyway).
        if (his == "jab") NetworkInput.TWO_LIGHT_INPUT = true;
        else NetworkInput.TWO_GRAB_INPUT = true;
        yield return Until(() => _foe.state == (his == "jab" ? "Attack" : "Grab"), $"He never started his {his}", 5);
        ReleaseFoe();
        if (his == "jab") yield return Frames(2);
        Assert.IsTrue(boosted ? CastBoostedUppercut() : Cast(), "No uppercut");
        bool hurt = false, hit = false;
        for (int i = 0; i < 40; i++)
        {
            yield return null;
            hurt |= _me.state is "Hurt" or "Grabbed" or "Airborne" or "HurtAir";
            hit |= _foe.state == "Airborne" && _foe.attackHurtNetwork.name == _me.attackNetwork.name;
        }
        Debug.Log($"[Boost] {(boosted ? "boosted" : "plain")} uppercut against his {his}: villain hit {hurt}, opponent hit {hit}; health {myHealth} -> {_me.health}, {foeHealth} -> {_foe.health}");
        if (boosted)
        {
            Assert.IsFalse(hurt, $"The boosted uppercut lost to his {his}");
            Assert.AreEqual(myHealth, _me.health, "The villain took damage");
            Assert.IsTrue(hit, "The boosted uppercut should hit him");
        }
        else
            Assert.IsTrue(hurt, $"The plain uppercut should lose to his {his}");
        yield return Until(() => IsFree(_me) && IsFree(_foe), "Both free again", 300);
    }

    [UnityTest]
    public IEnumerator BoostedUppercut_IsFasterAndStronger_AndOpenAfterItsStart()
    {
        Assert.IsTrue(UppercutPower.Timing.TryRead(_me.playerStats._animation, Attack, out UppercutPower.Timing plain), "No uppercut animation");
        Assert.IsTrue(UppercutPower.Timing.TryRead(_me.playerStats._animation, Boosted, out UppercutPower.Timing boost), "No boosted uppercut animation");
        Assert.Less(boost.startup, plain.startup, "Should come out faster");
        Assert.Greater(_uppercut.BoostAttack.damage, _uppercut.Attack.damage, "Should hit harder");
        Assert.Less(_uppercut.BoostAttack.damage, _uppercut.SuperAttack.damage, "But less than the super");
        Assert.GreaterOrEqual(_uppercut.BoostAttack.invulnerableFrames, boost.startup + 1, "Invulnerable until it can hit");
        Assert.Less(_uppercut.BoostAttack.invulnerableFrames, boost.Total, "Not for the whole move");

        // Clean hit: its damage, knocked down like the uppercut.
        yield return Place(Close);
        int health = _foe.health;
        Assert.IsTrue(CastBoostedUppercut(), "No boosted uppercut");
        Assert.AreEqual(0, _me.arcanaGauge, "It should cost a quarter of a bar");
        Assert.AreEqual(Boosted, _me.animation);
        yield return UntilRecovered();
        Assert.AreEqual((int)(_uppercut.BoostAttack.damage / _foe.playerStats.Defense), health - _foe.health, 1, "Damage");

        // Missed: once its start is over he can be hit.
        yield return Place(FarAway);
        Assert.IsTrue(CastBoostedUppercut(), "No boosted uppercut");
        yield return Until(() => _me.animationFrames >= _uppercut.BoostAttack.invulnerableFrames + 2, "Past its start", 60);
        Assert.AreEqual(Boosted, _me.animation);
        ExternalHits.Queue(_me, State.SetAttack(InputEnum.Light, _foe.playerStats.m5L), _me.position);
        yield return Until(() => _me.state == "Hurt", "After its start the boosted uppercut should be open", 10);
    }

    [UnityTest]
    public IEnumerator OnTheKeyboard_U_IsBoosted_OrTheMediumAttackWithoutMeter([Values(1, -1)] int facing)
    {
        Key forward = facing > 0 ? Key.D : Key.A, back = facing > 0 ? Key.A : Key.D;
        string seen = "";

        // Down, forward + U.
        yield return Place(Close, facing);
        _me.arcanaGauge = _uppercut.BoostCost;
        Keys(Key.S); yield return Frames(3); Keys(Key.S, forward); yield return Frames(3); Keys(forward); yield return Frames(3); Keys(forward, Key.U);
        yield return NextAttack(s => seen = s);
        Assert.AreEqual(Boosted, seen, "Down, forward + U");
        Assert.AreEqual(0, _me.arcanaGauge);

        // Down, back + U.
        yield return Place(FarAway, facing);
        yield return Until(() => _user.CooldownLeft(SuperFireball, Time.time) <= 0f, "The fireball's cooldown", 120);
        _me.arcanaGauge = SuperFireball.BoostCost;
        Keys(Key.S); yield return Frames(3); Keys(Key.S, back); yield return Frames(3); Keys(back); yield return Frames(3); Keys(back, Key.U);
        yield return Frames(3);
        Keys();
        Fireball shot = Object.FindAnyObjectByType<Fireball>();
        Assert.IsNotNull(shot, "Down, back + U: no fireball");
        Assert.Greater(shot.Speed, SuperFireball.Speed, "Down, back + U: not the boosted fireball");
        Assert.AreEqual(0, _me.arcanaGauge);

        // Without the meter: the medium attack, and nothing is spent.
        foreach ((string motion, Key last) in new[] { ("uppercut", forward), ("fireball", back) })
        {
            yield return Place(OutOfRange, facing);
            _me.arcanaGauge = 0;
            Keys(Key.S); yield return Frames(3); Keys(Key.S, last); yield return Frames(3); Keys(last); yield return Frames(3); Keys(Key.U);
            yield return NextAttack(s => seen = s);
            Assert.AreEqual("5M", seen, $"U after the {motion} motion without meter");
            Assert.AreEqual(0, FireballCount, "A fireball came out without meter");
        }
    }
}
