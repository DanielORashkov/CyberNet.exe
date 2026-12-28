using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>What the tests of the attacks on M share: what the opponent tries meanwhile, and that both are free again afterwards.</summary>
public abstract class MAttackTestBase : FightTestBase
{
    /// <summary>The signs shown when an attack could not be used.</summary>
    protected readonly List<string> _refused = new List<string>();

    /// <summary>What they cost: this share of full health, but never more than 30 percent of what he has left.</summary>
    protected const float HookShare = 0.04f, VineShare = 0.03f, TruckShare = 0.14f, AtMostOfWhatHeHas = 0.3f;

    protected static int Price(float share, int health) => Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(10000 * share, health * AtMostOfWhatHeHas)));

    /// <summary>The key that goes towards him, and the one away from him.</summary>
    protected Key Forward => _foe.position.x > _me.position.x ? Key.D : Key.A;
    protected Key Back => _foe.position.x > _me.position.x ? Key.A : Key.D;

    [UnitySetUp]
    public IEnumerator Listen()
    {
        _refused.Clear();
        _user.OnPowerRefused += Refused;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator StopListening()
    {
        if (_user != null) _user.OnPowerRefused -= Refused;
        yield return null;
    }

    private void Refused(PowerItem item, string why) => _refused.Add(why);

    protected static void FoeHoldsNow(Vector2Int direction)
    {
        NetworkInput.HoldDirection(false, Vector2Int.zero);
        if (direction != Vector2Int.zero) NetworkInput.HoldDirection(false, direction);
    }

    protected IEnumerator UntilBothStand()
    {
        FoeHoldsNow(Vector2Int.zero);
        return Until(() => _me.state == "Idle" && _foe.state == "Idle", "Both stand again", 500);
    }

    /// <summary>He holds back (or down and back) and hits every button, the burst too, while he is held (in this state).</summary>
    protected IEnumerator HeTriesEverythingUntil(string caught, System.Func<bool> done, int down)
    {
        _foe.shadowGauge = GameSimulation.maxShadowGauge;
        for (int i = 0; i < 90 && !done(); i++)
        {
            FoeHoldsNow(new Vector2Int(-_foe.flip, down));
            NetworkInput.TWO_LIGHT_INPUT = i % 8 == 0;
            NetworkInput.TWO_HEAVY_INPUT = i % 8 == 2;
            NetworkInput.TWO_GRAB_INPUT = i % 8 == 4;
            NetworkInput.TWO_SHADOW_INPUT = i % 8 == 6 && _foe.state == caught;
            yield return null;
            Assert.IsFalse(_foe.state.StartsWith("Block") || _foe.state is "Attack" or "Grab" or "PsychicBurst", $"He got into {_foe.state} while he is held");
        }
        Assert.IsTrue(done(), $"Not within 90 frames ({_me.state}, {_foe.state})");
        ReleaseFoe();
    }

    protected IEnumerator HeCanDoEverythingAgain() => CanDoEverythingAgain(_foe);
    protected IEnumerator MeCanDoEverythingAgain() => CanDoEverythingAgain(_me);

    /// <summary>He walks, blocks high and low, jumps and attacks.</summary>
    protected IEnumerator CanDoEverythingAgain(PlayerNetwork who)
    {
        bool one = who == _me;
        string name = one ? "I" : "He";
        void Hold(Vector2Int direction)
        {
            if (!one) { FoeHoldsNow(direction); return; }
            var keys = new List<Key>();
            if (direction.x != 0) keys.Add(direction.x > 0 ? Key.D : Key.A);
            if (direction.y != 0) keys.Add(direction.y > 0 ? Key.W : Key.S);
            Keys(keys.ToArray());
        }
        ReleaseFoe();
        yield return Until(() => who.state == "Idle", $"{name} stands", 400);
        foreach (int down in new[] { 0, -1 })
        {
            Hold(new Vector2Int(-who.flip, down));
            yield return Until(() => who.state == (down < 0 ? "Crouch" : "Walk"), $"{name} can move", 12);
            int health = who.health;
            ExternalHits.Queue(who, SuperFireball.HitFor(who.otherPlayer.playerStats, AttackButton.Medium), who.position);
            yield return Until(() => who.state == (down < 0 ? "BlockLow" : "Block"), $"{name} can block", 12);
            Assert.AreEqual(health, who.health, $"{name}: a blocked hit does no damage");
            yield return Until(() => IsFree(who), $"{name} is done blocking", 90);
        }
        Hold(Vector2Int.zero);
        yield return Until(() => who.state == "Idle", $"{name} stands", 30);
        Hold(Vector2Int.up);
        yield return Until(() => who.state == "Jump", $"{name} can jump", 20);
        Hold(Vector2Int.zero);
        yield return Until(() => who.state == "Idle", $"{name} lands", 90);
        if (one) Keys(Key.J);
        else NetworkInput.TWO_LIGHT_INPUT = true;
        yield return Until(() => who.state == "Attack", $"{name} can attack", 12);
        if (one) Keys();
        else NetworkInput.TWO_LIGHT_INPUT = false;
        yield return UntilBothStand();
    }
}
