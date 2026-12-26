using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>The boosted specials have no key any more: U does nothing.</summary>
public class BoostKeyTests
{
    [Test]
    public void UKey_IsNotBoundToAnything()
    {
#if UNITY_EDITOR
        var actions = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Darklings/Inputs/DemonInput.inputactions");
        Assert.IsNotNull(actions, "DemonInput.inputactions not found");
        foreach (InputActionMap map in actions.actionMaps)
            foreach (InputBinding b in map.bindings)
                Assert.AreNotEqual("<Keyboard>/u", b.path, $"U is still bound to {map.name}/{b.action}");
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
/// The boosted specials in the real fight: for a quarter of a bar. Only the CPU uses them, the player has no input for them. The boosted fireball
/// is faster, flies further, hits a little harder and keeps the opponent busy longer. The boosted uppercut comes out
/// faster and harder, and at its start nothing can hit or throw him.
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

    /// <summary>With all the meter there is: U does nothing, and J and K in the same frame are just K.</summary>
    [UnityTest]
    public IEnumerator OnTheKeyboard_NothingGivesABoostedSpecial([Values(1, -1)] int facing)
    {
        Key forward = facing > 0 ? Key.D : Key.A, back = facing > 0 ? Key.A : Key.D;
        foreach (Key last in new[] { forward, back })
            foreach (Key[] buttons in new[] { new[] { Key.U }, new[] { Key.J, Key.K } })
            {
                string what = $"Down, {(last == forward ? "forward" : "back")} + {string.Join(" and ", buttons)}";
                yield return Place(FarAway, facing);
                yield return Until(() => _user.CooldownLeft(SuperFireball, Time.time) <= 0f, "The fireball's cooldown", 120);
                int meter = _me.arcanaGauge = _me.playerStats.Arcana;
                Keys(Key.S); yield return Frames(3); Keys(Key.S, last); yield return Frames(3); Keys(last); yield return Frames(3);
                Keys(buttons.Length == 1 ? new[] { last, buttons[0] } : new[] { last, buttons[0], buttons[1] });
                yield return Frames(3);
                Assert.AreEqual(meter, _me.arcanaGauge, $"{what} cost meter");
                Fireball shot = Object.FindAnyObjectByType<Fireball>();
                bool fireball = last == back && buttons.Length == 2;
                Assert.AreEqual(fireball, shot != null, $"{what}: fireball");
                if (fireball) Assert.AreEqual(SuperFireball.RangeFor(AttackButton.Medium), shot.Range, 0.01f, $"{what}: the plain medium fireball");
                if (last == forward && buttons.Length == 2) Assert.AreEqual("6M", _me.animation, $"{what}: the medium attack");
                else Assert.AreNotEqual("Attack", _me.state, $"{what}: an attack came out");
                Keys();
                yield return Until(() => IsFree(_me), $"{what} is over", 300);
            }
    }
}
