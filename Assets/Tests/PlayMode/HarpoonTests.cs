using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// The harpoon (forward and M) in the real fight: what it costs and when it can't be paid, that it goes through every block, the pull,
/// what the hooked one can and can't do, every way it can go wrong, and that nobody ever stays hooked or unable to block.
/// </summary>
public class HarpoonTests : FightTestBase
{
    private const string Harpooning = HarpoonState.Name, Hooked = HookedState.Name;

    private HarpoonPower _harpoon;
    private readonly List<string> _refused = new List<string>();

    private HarpoonMove Move => _harpoon.Move;
    private int Full => _me.playerStats.maxHealth;
    /// <summary>What is left of full health after one throw.</summary>
    private int AfterOne => Full - Mathf.RoundToInt(Full * 0.15f);
    /// <summary>The key that goes towards him.</summary>
    private Key Forward => _foe.position.x > _me.position.x ? Key.D : Key.A;

    [UnitySetUp]
    public IEnumerator FindTheHarpoon()
    {
        _harpoon = null;
        foreach (PowerItem item in _user.Inventory.Items)
            if (item is HarpoonPower harpoon) _harpoon = harpoon;
        Assert.IsNotNull(_harpoon, "The villain has no harpoon");
        _refused.Clear();
        _user.OnPowerRefused += Refused;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Forget()
    {
        if (_user != null) _user.OnPowerRefused -= Refused;
        yield return null;
    }

    private void Refused(PowerItem item, string why) => _refused.Add(why);

    // ---------------------------------------------------------------- the button

    /// <summary>Only with forward, whichever side he is on. M alone or with any other direction does nothing at all.</summary>
    [UnityTest]
    public IEnumerator OnlyTowardsHim([Values(1, -1)] int facing)
    {
        Key forward = facing > 0 ? Key.D : Key.A, back = facing > 0 ? Key.A : Key.D;
        foreach (Key[] held in new[]
        {
            new Key[0], new[] { back }, new[] { Key.S }, new[] { Key.S, forward }, new[] { Key.S, back }, new[] { Key.W }, new[] { Key.W, forward },
        })
        {
            yield return Get(120f, facing);
            string what = $"M with {(held.Length == 0 ? "nothing" : string.Join(" and ", held))}";
            Keys(held);
            yield return Frames(2);
            Keys(new List<Key>(held) { Key.M }.ToArray());
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                if (i == 1) Keys(held);
                Assert.AreNotEqual(Harpooning, _me.state, $"{what} threw it");
            }
            Assert.AreEqual(Full, _me.health, $"{what} cost health");
            Assert.IsEmpty(_refused, $"{what}: there is nothing to refuse");
            Assert.IsNull(Line, what);
        }
        foreach ((string what, int before) in new[] { ("both at once", 0), ("while he walks to him", 15) })
        {
            yield return Get(120f, facing);
            if (before > 0)
            {
                Keys(forward);
                yield return Frames(before);
                Assert.AreEqual("WalkForward", _me.animation, "He should be walking to him");
            }
            Keys(forward, Key.M);
            yield return null;
            Assert.AreEqual(Harpooning, _me.state, $"Forward and M, {what}");
            Keys();
            yield return Until(() => _foe.state == Hooked, "Hooked");
            yield return UntilBothStand();
        }
        // Out of a dash, still holding forward.
        yield return Get(180f, facing);
        Keys(forward);
        yield return Frames(2);
        Keys();
        yield return Frames(2);
        Keys(forward);
        yield return Until(() => _me.state == "Run", "He runs", 40);
        Keys(forward, Key.M);
        yield return null;
        Assert.AreEqual(Harpooning, _me.state, "Out of a run");
        Keys();
        yield return Until(() => _me.state == "Idle", "It is over");
    }

    // ---------------------------------------------------------------- the cost

    /// <summary>15 percent of the health he has then, not of his full health.</summary>
    [UnityTest]
    public IEnumerator ItCosts15PercentOfTheHealthHeHas_AndTheBarShowsItAtOnce([Values(10000, 6000, 2500, 1000, 7)] int before)
    {
        yield return Get(FarAway);
        CyberNetBattleLoader battle = Object.FindAnyObjectByType<CyberNetBattleLoader>();
        _me.health = _me.healthRecoverable = before;
        yield return Frames(2);
        int after = before - Mathf.RoundToInt(before * 0.15f);
        yield return PressM();
        Assert.AreEqual(Harpooning, _me.state, "It can be thrown with any health like this");
        Assert.AreEqual(after, _me.health, "The cost");
        yield return null;
        Assert.AreEqual(after / (float)Full, battle.PlayerOneHealthFill.fillAmount, 0.001f, "The health bar");
        yield return Until(() => _me.state != Harpooning, "The throw is over");
        Assert.AreEqual(after, _me.health, "It costs that once, and gives nothing back");
        Assert.IsEmpty(_refused);
    }

    /// <summary>However often he throws it, it never knocks him out. With the very last point nothing happens but the sign.</summary>
    [UnityTest]
    public IEnumerator ItNeverKnocksTheThrowerOut_AndTheLastPointIsNotEnough()
    {
        for (int health = Full; health > 1; health -= _harpoon.CostAt(health))
        {
            Assert.GreaterOrEqual(_harpoon.CostAt(health), 1, $"At {health} it is free");
            Assert.Less(_harpoon.CostAt(health), health, $"At {health} it knocks him out");
        }
        yield return Get(FarAway);
        CyberNetBattleLoader battle = Object.FindAnyObjectByType<CyberNetBattleLoader>();
        _me.health = _me.healthRecoverable = 2;
        yield return PressM();
        Assert.AreEqual(Harpooning, _me.state);
        Assert.AreEqual(1, _me.health);
        yield return Until(() => _foe.state == Hooked, "It still catches him");
        yield return UntilBothStand();

        yield return Get(FarAway);
        _me.health = _me.healthRecoverable = 1;
        yield return Frames(2);
        Color bar = battle.PlayerOneHealthFill.color;
        yield return PressM();
        yield return null;
        for (int i = 0; i < 40; i++)
        {
            Assert.AreNotEqual(Harpooning, _me.state, "Nothing may fire");
            Assert.AreEqual(1, _me.health, "It may cost nothing");
            Assert.IsNull(Line, "No harpoon");
            if (i == 2)
            {
                CollectionAssert.AreEqual(new[] { HarpoonPower.NotEnoughHealth }, _refused, "The sign");
                Assert.AreEqual(HarpoonPower.NotEnoughHealth, _user.Skin.LabelText, "The letters above his head");
                Assert.AreNotEqual(bar, battle.PlayerOneHealthFill.color, "The health bar blinks");
            }
            yield return null;
        }
        yield return Frames(30);
        Assert.AreEqual(bar, battle.PlayerOneHealthFill.color, "The bar has its own colour again");
        Assert.AreNotEqual(HarpoonPower.NotEnoughHealth, _user.Skin.LabelText, "The letters go away again");
    }

    // ---------------------------------------------------------------- hitting

    /// <summary>He holds back, and does block a normal attack like that. Then the harpoon.</summary>
    [UnityTest]
    public IEnumerator ItGoesThroughBlock([Values(0, -1)] int down, [Values(1, -1)] int facing)
    {
        yield return Get(Close, facing);
        FoeHoldsNow(new Vector2Int(facing, down));
        yield return Frames(3);
        ExternalHits.Queue(_foe, SuperFireball.HitFor(_me.playerStats, AttackButton.Medium), _foe.position);
        yield return Until(() => _foe.state != "Walk" && _foe.state != "Crouch", "The fireball reaches him", 10);
        Assert.AreEqual(down < 0 ? "BlockLow" : "Block", _foe.state, "He should be blocking like this");

        yield return Get(70f, facing);
        FoeHoldsNow(new Vector2Int(facing, down));
        yield return Frames(3);
        yield return PressM();
        int health = _foe.health;
        yield return Until(() => _foe.state == Hooked || _me.state != Harpooning, "The harpoon arrives");
        Assert.AreEqual(Hooked, _foe.state, "He blocked the harpoon");
        Assert.AreEqual((int)(Move.damage / _foe.playerStats.Defense), health - _foe.health, 1, "The damage");
        yield return Until(() => _foe.state != Hooked, "He gets free");
    }

    /// <summary>Also out of the middle of blocking something else, and out of an attack with super armor.</summary>
    [UnityTest]
    public IEnumerator ItHooksHimOutOfWhateverHeDoes([Values("Block", "Attack", "Hurt", "Dash", "Grab")] string doing)
    {
        yield return Get(70f);
        yield return PressM();
        yield return Until(() => _me.harpoon.phase == HarpoonPhase.Flying, "It flies");
        switch (doing)
        {
            case "Block":
                FoeHoldsNow(Vector2Int.right);
                yield return Frames(2);
                ExternalHits.Queue(_foe, SuperFireball.HitFor(_me.playerStats, AttackButton.Heavy), _foe.position);
                break;
            case "Hurt": ExternalHits.Queue(_foe, SuperFireball.HitFor(_me.playerStats, AttackButton.Medium), _foe.position); break;
            case "Attack": NetworkInput.TWO_HEAVY_INPUT = true; break;
            case "Grab": NetworkInput.TWO_GRAB_INPUT = true; break;
            case "Dash": NetworkInput.TWO_DASH_BACKWARD_INPUT = true; break;
        }
        string last = "";
        yield return Until(() =>
        {
            if (_foe.state == Hooked) return true;
            last = _foe.state;
            return false;
        }, "He is hooked", 60);
        ReleaseFoe();
        Assert.AreEqual(doing, last, "He was doing something else when it caught him");
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
    }

    [UnityTest]
    public IEnumerator ItNeverKnocksHimOut()
    {
        yield return Get(70f);
        _foe.health = _foe.healthRecoverable = 20;
        yield return PressM();
        yield return Until(() => _foe.state == Hooked, "Hooked");
        Assert.AreEqual(1, _foe.health);
        yield return UntilBothStand();
        Assert.IsTrue(GameSimulation.Run, "The round goes on");
    }

    // ---------------------------------------------------------------- the pull

    /// <summary>From everywhere he ends up right in front of me, on the floor, without a jerk.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator ThePull_BringsHimCloseInFrontOfMe([Values(24f, 60f, 120f, 195f)] float distance, [Values(1, -1)] int facing)
    {
        yield return Get(distance, facing);
        yield return PressM();
        yield return Until(() => _foe.state == Hooked, "Hooked");
        float mine = (float)_me.position.x, last = Mathf.Abs((float)_foe.position.x - mine), fastest = 0f;
        int frames = 0;
        while (_harpoonIsPulling)
        {
            yield return null;
            float now = Mathf.Abs((float)_foe.position.x - mine);
            Assert.LessOrEqual(now, last + 0.001f, "He only ever comes closer");
            fastest = Mathf.Max(fastest, last - now);
            last = now;
            if (!_foe.hitstop) frames++;
            Assert.AreEqual(Hooked, _foe.state, "He stays hooked while he is pulled");
            Assert.Less(frames, 60, "The pull never ends");
        }
        Assert.AreEqual(Mathf.Min(distance, Move.pullTo), last, 0.6f, "How close he ends up");
        Assert.AreEqual(facing, (float)_foe.position.x > mine ? 1 : -1, "In front of me");
        Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, (float)_foe.position.y, 0.01f, "On the floor");
        Assert.AreEqual(mine, (float)_me.position.x, 0.01f, "I stay where I am");
        Assert.Less(fastest, 16f, "The pull should be smooth");
        Debug.Log($"[Harpoon] pulled from {distance}: {frames} frames, at most {fastest:0.0} units a frame");
    }

    private bool _harpoonIsPulling => _me.state == Harpooning && _me.harpoon.phase == HarpoonPhase.Pulling && _me.harpoon.frame < _me.harpoon.pullFrames;

    [UnityTest]
    public IEnumerator AtTheWalls([Values("he", "I")] string who, [Values(1, -1)] int facing)
    {
        float wall = (float)DemonicsPhysics.ARENA_HALF_WIDTH;
        // He with his back to it, or I with mine.
        yield return Get(100f, facing, who == "he" ? facing * wall : facing * (100f - wall));
        yield return PressM();
        yield return Until(() => _foe.state == Hooked, "Hooked");
        yield return Until(() => _foe.state != Hooked, "He gets free");
        Assert.AreEqual(Move.pullTo, Mathf.Abs((float)(_foe.position.x - _me.position.x)), 1f, "Close in front of me");
        AssertInBounds(_me);
        AssertInBounds(_foe);
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
    }

    // ---------------------------------------------------------------- on the hook

    /// <summary>He tries everything he has. He stays hooked, does nothing, and any attack of mine hits him.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator OnTheHook_HeCantBlock_AndMyAttacksHit(
        [Values(Key.J, Key.K, Key.L, Key.O)] Key button, [Values(0, -1)] int down)
    {
        yield return Get(90f);
        yield return PressM();
        yield return Until(() => _foe.state == Hooked, "Hooked");
        yield return HeTriesEverythingUntil(() => _me.state == "Idle", down);
        Assert.AreEqual(Hooked, _foe.state, "I should be free before he is");
        int health = _foe.health;
        Keys(button);
        yield return HeTriesEverythingUntil(() => _foe.state != Hooked, down);
        Keys();
        Assert.Contains(_foe.state, new[] { "Hurt", "HurtAir", "Airborne" }, $"{button} should hit him");
        Assert.Less(_foe.health, health, "Damage");
        Assert.AreEqual(2, _foe.combo, "A combo: the harpoon and the hit");
        ReleaseFoe();
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
    }

    [UnityTest]
    public IEnumerator OnTheHook_ThrowAndUppercutWorkToo([Values("throw", "uppercut", "super uppercut", "fireball")] string what)
    {
        yield return Get(90f);
        yield return PressM();
        yield return Until(() => _foe.state == Hooked, "Hooked");
        yield return Until(() => _me.state == "Idle", "I am free");
        Assert.AreEqual(Hooked, _foe.state);
        int health = _foe.health;
        if (what == "throw") yield return Tap(Key.I);
        else Assert.IsTrue(what == "uppercut" ? Cast() : what == "fireball" ? CastFireball(AttackButton.Medium) : CastSuperUppercut(), what);
        yield return Until(() => _foe.state != Hooked, what, 45);
        Assert.AreEqual(what == "throw" ? "Grabbed" : what == "fireball" ? "Hurt" : "Airborne", _foe.state, what);
        yield return Until(() => _foe.health < health, $"{what}: damage", 90);
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
    }

    /// <summary>Nobody touches him: the hook lets go by itself, on time, and he can do everything again at once.</summary>
    [UnityTest]
    public IEnumerator ItLetsGoByItself_AndHeIsFree()
    {
        yield return Get(120f);
        yield return PressM();
        yield return Until(() => _foe.state == Hooked, "Hooked");
        int pull = _me.harpoon.pullFrames, held = 0, free = 0;
        while (_foe.state == Hooked)
        {
            if (!_foe.hitstop) held++;
            if (_me.state == "Idle") free++;
            Assert.Less(held, 200, "He never gets off the hook");
            yield return null;
        }
        Assert.AreEqual(pull + Move.hold, held, 1, "How long he hangs");
        Assert.AreEqual(Move.hold - Move.recovery, free, 2, "How long I am free before he is");
        Assert.AreEqual("Idle", _foe.state);
        Assert.AreEqual(0, _foe.combo);
        yield return HeCanDoEverythingAgain();
        yield return Frames(20);
        Assert.IsNull(Line, "The harpoon is still drawn");
    }

    /// <summary>A second harpoon right after the first is refused, and costs nothing, until he has been free long enough.</summary>
    [UnityTest]
    public IEnumerator HarpoonsCantBeChained([Values("nothing", "a combo")] string between)
    {
        yield return Get(120f);
        yield return PressM();
        yield return Until(() => _foe.state == Hooked, "Hooked");
        int health = _me.health, hooks = 0, free = 0;
        bool on = true;
        for (int i = 0; i < 600 && hooks == 0; i++)
        {
            // M again and again, and a hit in between.
            Key hit = between == "a combo" && i % 24 == 6 && free == 0 ? Key.K : Key.None;
            Keys(Forward, i % 4 == 0 ? Key.M : hit); // held: tapped, he would dash
            yield return null;
            if (_foe.state != Hooked) on = false;
            else if (!on) hooks++;
            if (IsFree(_foe)) free++;
            if (_me.state == Harpooning && !on) Assert.GreaterOrEqual(free, Move.hookAgainAfter, "Thrown again too early");
            if (on || free < Move.hookAgainAfter) Assert.AreEqual(health, _me.health, "A refused harpoon costs nothing");
        }
        Keys();
        Assert.AreEqual(1, hooks, "Later it works again");
        Assert.Contains(HarpoonPower.TooSoon, _refused);
        Debug.Log($"[Harpoon] after {between} he was free for {free} frames before the next one caught him");
    }

    // ---------------------------------------------------------------- what can go wrong

    /// <summary>Out of range: it comes back, I am open all that time, and what it cost is gone.</summary>
    [UnityTest]
    public IEnumerator AMiss_ComesBack_AndLeavesMeOpen()
    {
        yield return Get(215f);
        yield return PressM();
        int frames = 1;
        float farthest = 0f;
        while (_me.state == Harpooning)
        {
            farthest = Mathf.Max(farthest, (float)_me.harpoon.reach);
            yield return null;
            Assert.AreNotEqual(Hooked, _foe.state, "He is too far away");
            Assert.Less(++frames, 200, "I am stuck");
        }
        Assert.AreEqual(Move.range, farthest, 0.1f, "How far it flies");
        int flight = Mathf.CeilToInt((Move.range - Move.hand.x) / (Move.speed / 60f));
        Assert.AreEqual(Move.windUp + flight + Move.missRecovery, frames, 3, "How long a miss takes");
        Assert.AreEqual(AfterOne, _me.health);
        yield return Frames(12);
        Assert.IsNull(Line, "The harpoon is still drawn");
        yield return MeCanDoEverythingAgain();
        Debug.Log($"[Harpoon] a miss takes {frames} frames");
    }

    /// <summary>He jumps a little earlier or later: he is over it, or it catches him in the air and pulls him down to the floor.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator InTheAir_ItMissesOrPullsHimDown()
    {
        int over = 0, caught = 0;
        for (int jump = 10; jump <= 30; jump += 2)
        {
            yield return Get(100f);
            yield return PressM();
            yield return Frames(jump);
            FoeHoldsNow(Vector2Int.up);
            bool air = false, hooked = false;
            for (int i = 0; i < 160 && !(i > 10 && _me.state == "Idle" && _foe.state == "Idle"); i++)
            {
                if (_foe.state == "PreJump") FoeHoldsNow(Vector2Int.zero);
                if (_foe.state == Hooked && !hooked)
                {
                    hooked = true;
                    air = _foe.position.y > DemonicsPhysics.GROUND_POINT;
                }
                if (hooked && _foe.state == Hooked && _me.state == "Idle")
                    Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, (float)_foe.position.y, 0.01f, "He hangs in the air");
                yield return null;
            }
            FoeHoldsNow(Vector2Int.zero);
            if (!hooked) over++;
            else if (air) caught++;
            yield return UntilBothStand();
        }
        Debug.Log($"[Harpoon] jumping: {over} times over it, {caught} times caught in the air");
        Assert.Greater(over, 0, "A jump at the right moment should get him over it");
        Assert.Greater(caught, 0, "He should be caught in the air sometimes");
        yield return HeCanDoEverythingAgain();
    }

    /// <summary>Lying on the floor or getting up nothing can hit him, and the harpoon neither.</summary>
    [UnityTest]
    public IEnumerator KnockedDown_ItGoesOverHim()
    {
        yield return Get(60f);
        ExternalHits.Queue(_foe, HitOf(global::Move.SuperFireball), _foe.position);
        yield return Until(() => _foe.state == "HardKnockdown", "Knocked down", 120);
        yield return PressM();
        while (_me.state == Harpooning && _me.harpoon.phase != HarpoonPhase.Returning)
        {
            if (_foe.state is "HardKnockdown" or "WakeUp") Assert.AreNotEqual(HarpoonPhase.Pulling, _me.harpoon.phase);
            yield return null;
        }
        Assert.AreNotEqual(Hooked, _foe.state);
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
    }

    /// <summary>His fireball on the same line: the flying harpoon cuts through it and still hooks him. In the wind-up it hits me.</summary>
    [UnityTest]
    public IEnumerator HisFireball_IsCutInFlight_ButStopsTheWindUp([Values(1, -1)] int facing)
    {
        PowerUser his = PowerUser.Of(playerOne: false);
        void Shoot(float from) => Fireball.Spawn(his, SuperFireball, new Vector3((float)_me.position.x + from * facing, (float)_me.position.y + 16f, 0f), -facing,
            180f, Color.red, SuperFireball.HitFor(_foe.playerStats, AttackButton.Heavy));

        yield return Get(140f, facing);
        yield return PressM();
        Shoot(120f); // it would hit me while the harpoon is on its way
        bool hit = false;
        int cut = 0;
        for (int i = 0; i < 60 && _foe.state != Hooked; i++)
        {
            if (_me.harpoon.phase == HarpoonPhase.Flying && FireballCount == 0 && cut == 0) cut = i;
            hit |= _me.state == "Hurt";
            yield return null;
        }
        Assert.IsFalse(hit, "The fireball hit me");
        Assert.Greater(cut, 0, "The harpoon should cut the fireball before it gets to him");
        Assert.AreEqual(Hooked, _foe.state, "And still hook him");
        yield return Until(() => _foe.state != Hooked, "Free");
        Assert.AreEqual("Idle", _me.state);
        yield return UntilBothStand();

        // One he got out just as it hooked him: the chain cuts it, or it would hit me while he hangs there.
        yield return Get(140f, facing);
        yield return PressM();
        yield return Until(() => _foe.state == Hooked, "Hooked");
        Shoot(110f);
        yield return Until(() => _foe.state != Hooked, "Free");
        Assert.AreEqual("Idle", _me.state, "The late fireball hit me");
        Assert.AreEqual(AfterOne, _me.health);
        yield return UntilBothStand();

        yield return Get(140f, facing);
        yield return PressM();
        Shoot(30f); // this one is there before he throws
        yield return Until(() => _me.state == "Hurt", "It stops the wind-up", 19);
        yield return Frames(40);
        Assert.AreNotEqual(Hooked, _foe.state);
        yield return UntilBothStand();
    }

    /// <summary>Something hits one of us in the middle of it: the line is gone, and both can go on.</summary>
    [UnityTest]
    public IEnumerator AHitInTheMiddleOfIt([Values("wind-up", "flight", "impact", "pull")] string when, [Values("me", "him")] string who)
    {
        yield return Get(150f);
        yield return PressM();
        yield return UntilPhase(when);
        PlayerNetwork hit = who == "me" ? _me : _foe, by = hit.otherPlayer;
        ExternalHits.Queue(hit, SuperFireball.HitFor(by.playerStats, AttackButton.Medium), hit.position);
        yield return Until(() => hit.state is "Hurt" or "HurtAir", "The hit counts", 14);
        if (who == "me")
        {
            // At once (the impact freeze aside): nobody holds the line any more.
            yield return Until(() => _foe.state != Hooked, "He is still hooked", 16);
            Assert.AreNotEqual(Harpooning, _me.state);
        }
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
        yield return MeCanDoEverythingAgain();
        Assert.IsNull(Line, "The harpoon is still drawn");
    }

    /// <summary>The round ends in the middle of it, in every way there is. In the next one nothing of it is left.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator TheRoundEndsInTheMiddleOfIt(
        [Values("I am knocked out", "he is knocked out", "the time is up")] string how, [Values("wind-up", "pull", "hold")] string when)
    {
        yield return Get(150f);
        if (when == "pull") _foe.position = new DemonVector2(_foe.position.x, _foe.position.y); // on the floor, like always
        yield return PressM();
        yield return UntilPhase(when);
        if (how == "the time is up")
        {
            GameSimulation.Timer = 1;
            yield return Until(() => GameSimulation.Timer == 0, "The time is up", 70);
        }
        else
        {
            PlayerNetwork hit = how.StartsWith("I") ? _me : _foe;
            hit.health = hit.healthRecoverable = 1;
            ExternalHits.Queue(hit, SuperFireball.HitFor(hit.otherPlayer.playerStats, AttackButton.Medium), hit.position);
            yield return Until(() => hit.health <= 0, "Knocked out", 20);
        }
        yield return Until(() => !GameSimulation.Run, "The round is over", 30);
        yield return Until(() => _foe.state != Hooked && _me.state != Harpooning, "It is over with the round", 500); // a knockout is in slow motion
        yield return Until(() => GameSimulation.Run && _me.state == "Idle" && _foe.state == "Idle", "The next round begins", 1600);
        Assert.AreEqual(Full, _me.health, "A new round, full health");
        Assert.AreEqual(0, _foe.combo);
        Assert.AreEqual(0, _me.combo);
        Assert.AreEqual(0, _foe.hookGuard);
        Assert.IsNull(Line, "The harpoon is still drawn");
        yield return Frames(5);
        yield return HeCanDoEverythingAgain();
        yield return MeCanDoEverythingAgain();
        // And it works like new.
        yield return Get(100f);
        yield return PressM();
        yield return Until(() => _foe.state == Hooked, "The harpoon of the new round");
    }

    /// <summary>
    /// Both do whatever comes, with a lot of harpoons, bursts, throws, fireballs, jumps and knockouts in between: nobody ever
    /// hangs on a hook, or stays in any state, longer than it can last, and afterwards both can do everything.
    /// </summary>
    [UnityTest, Timeout(900000)]
    public IEnumerator WhateverHappens_NobodyStaysHooked([Values(1, 2, 3)] int seed)
    {
        yield return Get(80f);
        var random = new System.Random(seed);
        Key[] buttons = { Key.None, Key.J, Key.K, Key.L, Key.I, Key.O, Key.P, Key.M, Key.M, Key.M };
        int hookedFor = 0, throwing = 0, hooks = 0, throws = 0, rounds = 0, longest = 0;
        var freedBy = new SortedDictionary<string, int>();
        var knockouts = new List<string>(); // what both did around them
        string last = "";
        for (int tick = 0; tick < 5000; tick++)
        {
            if (tick % 9 == 0)
            {
                int x = random.Next(-1, 2), y = random.Next(6);
                Key button = buttons[random.Next(buttons.Length)];
                if (button == Key.M) Keys(Forward, Key.M);
                else Keys(x > 0 ? Key.D : x < 0 ? Key.A : Key.None, y == 0 ? Key.W : y == 1 ? Key.S : Key.None, button);
            }
            if (tick % 11 == 0)
            {
                ReleaseFoe();
                FoeHoldsNow(new Vector2Int(random.Next(-1, 2), random.Next(5) == 0 ? 1 : random.Next(-1, 1)));
                int button = random.Next(9);
                NetworkInput.TWO_LIGHT_INPUT = button == 1;
                NetworkInput.TWO_MEDIUM_INPUT = button == 2;
                NetworkInput.TWO_HEAVY_INPUT = button == 3;
                NetworkInput.TWO_GRAB_INPUT = button == 4;
                NetworkInput.TWO_SHADOW_INPUT = button == 5;
            }
            // A fireball now and then, for either of them.
            if (GameSimulation.Run && random.Next(150) == 0)
            {
                PlayerNetwork hit = random.Next(2) == 0 ? _me : _foe;
                ExternalHits.Queue(hit, SuperFireball.HitFor(hit.otherPlayer.playerStats, (AttackButton)random.Next(4)), hit.position);
            }
            if (tick % 400 == 0)
            {
                _me.shadowGauge = _foe.shadowGauge = GameSimulation.maxShadowGauge;
                _me.arcanaGauge = _uppercut.SuperCost;
            }
            if (GameSimulation.Run)
            {
                GameSimulation.Timer = GameSimulation._timerMax;
                _foe.hookGuard = Mathf.Min(_foe.hookGuard, 20); // more of them than there could be
                // One round ends with him knocked out, a later one with me: whatever is going on then.
                bool hisTurn = tick >= 1500 && rounds == 0, myTurn = tick >= 3200 && rounds == 1;
                _foe.health = _foe.healthRecoverable = hisTurn ? 1 : Mathf.Max(_foe.health, Full / 2);
                _me.health = _me.healthRecoverable = myTurn ? 1 : Mathf.Max(_me.health, Full / 2);
            }
            bool ran = GameSimulation.Run;
            string before = _foe.state;
            yield return null;
            if (ran && !GameSimulation.Run)
            {
                rounds++;
                knockouts.Add($"\nknockout at {tick}:");
            }
            string both = $" {_me.state}/{_foe.state}";
            if (!GameSimulation.Run && both != last) knockouts.Add(both);
            last = both;
            if (_foe.state == Hooked && before != Hooked) hooks++;
            if (_foe.state != Hooked && before == Hooked) freedBy[_foe.state] = (freedBy.TryGetValue(_foe.state, out int n) ? n : 0) + 1;
            if (_me.state == Harpooning && throwing == 0) throws++;
            hookedFor = _foe.state == Hooked ? hookedFor + 1 : 0;
            throwing = _me.state == Harpooning ? throwing + 1 : 0;
            longest = Mathf.Max(longest, hookedFor);
            string where = $"Seed {seed}, frame {tick} ({_me.state}, {_foe.state})";
            Assert.Less(hookedFor, Move.pullFrames.y + Move.hold + Move.hitstop + 5, $"{where}: he hangs on the hook too long");
            Assert.Less(throwing, 110, $"{where}: I am stuck in the throw");
            Assert.GreaterOrEqual((float)_foe.position.y, (float)DemonicsPhysics.GROUND_POINT - 0.01f, where);
            AssertInBounds(_foe);
            AssertInBounds(_me);
        }
        Keys();
        FoeHoldsNow(Vector2Int.zero);
        ReleaseFoe();
        Debug.Log($"[Harpoon] any buttons, seed {seed}: {throws} thrown, {hooks} hooked, at most {longest} frames, then {string.Join(", ", freedBy)}");
        Assert.Greater(hooks, 2, "It hardly ever caught him");
        Debug.Log($"[Harpoon] seed {seed}:{string.Concat(knockouts)}; now {_me.state} {_me.health}, {_foe.state} {_foe.health}, running {GameSimulation.Run}");
        Assert.AreEqual(2, rounds, "Both should have been knocked out once");
        yield return Until(() => GameSimulation.Run && _me.state == "Idle" && _foe.state == "Idle", "Both stand again", 1600);
        yield return HeCanDoEverythingAgain();
        yield return MeCanDoEverythingAgain();
    }

    // ---------------------------------------------------------------- the CPU

    [UnityTest, Timeout(300000)]
    public IEnumerator TheCpu_JumpsOverIt_OnlyIfItShould_AndNotFromCloseUp([Values(0f, 1f)] float chance)
    {
        HarpoonDodge dodge = _foe.player.GetComponent<BotAbilities>().Harpoons;
        dodge.Chance = chance;
        dodge.Reaction = BotLevel.Second.harpoonReaction;
        foreach (float distance in new[] { 150f, 100f, 30f })
        {
            int hooked = 0;
            for (int i = 0; i < 4; i++)
            {
                yield return Get(distance);
                yield return PressM();
                bool caught = false;
                yield return BeforeEachFightFrame(() =>
                {
                    dodge.Think(_foe);
                    caught |= _foe.state == Hooked;
                    return _me.state != Harpooning;
                }, 200, "The harpoon is over");
                dodge.Stop(false);
                if (caught) hooked++;
                yield return UntilBothStand();
            }
            Debug.Log($"[Harpoon] the CPU with a chance of {chance} from {distance}: hooked {hooked} of 4 times");
            if (chance <= 0f || distance < 50f) Assert.AreEqual(4, hooked, $"From {distance}");
            else Assert.AreEqual(0, hooked, $"From {distance} it has the time to jump");
        }
        yield return HeCanDoEverythingAgain();
    }

    [Test]
    public void OnlyTheSecondOpponent_TriesToAvoidIt()
    {
        Assert.AreEqual(0f, BotLevel.First.harpoonJumpChance);
        Assert.AreEqual(0f, new BotLevel().harpoonJumpChance, "A fight on its own");
        Assert.That(BotLevel.Second.harpoonJumpChance, Is.InRange(0.2f, 0.6f));
    }

    /// <summary>Both levels fight for a while: they never throw it.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator TheCpu_NeverThrowsOne([Values(1, 2)] int fight)
    {
        yield return Get(FarAway);
        CpuController cpu = _foe.player.GetComponent<CpuController>();
        (fight == 1 ? BotLevel.First : BotLevel.Second).Apply(cpu, cpu.GetComponent<BotAbilities>());
        cpu.enabled = true;
        for (int i = 0; i < 900; i++)
        {
            GameSimulation.Timer = GameSimulation._timerMax;
            _me.health = _me.healthRecoverable = Full;
            Assert.AreNotEqual(Harpooning, _foe.state);
            yield return null;
        }
        cpu.enabled = false;
    }

    // ---------------------------------------------------------------- pictures

    /// <summary>What is on screen at every step (the pictures are saved if CYBERNET_SHOT_DIR is set).</summary>
    [UnityTest]
    public IEnumerator TheDrawing_ShowsWindUpHarpoonChainAndHook([Values(1, -1)] int facing)
    {
        yield return Get(120f, facing);
        yield return Frames(40); // the camera comes to rest
        int shot = 0;
        string side = facing > 0 ? "right" : "left";
        FighterAnimation drawn = _user.Skin.GetComponent<FighterAnimation>();
        yield return PressM();
        yield return Frames(12);
        Assert.IsTrue(Line.Head.enabled, "He should hold the harpoon while he winds up");
        Assert.AreEqual(FighterSheet.Harpoon, drawn.ClipName, "His own clip");
        Shot($"harpoon_{side}_1_windup", ref shot);
        yield return Until(() => _me.harpoon.phase == HarpoonPhase.Flying, "It flies");
        float last = 0f;
        for (int i = 0; i < 8; i++)
        {
            yield return null;
            float reach = (Line.Point.x - (float)_me.position.x) * facing;
            Assert.Greater(reach, last, "It flies away from him");
            last = reach;
        }
        Assert.IsTrue(Line.Chain.enabled, "The chain");
        // The picture seen from here is the one of the frame before.
        Assert.AreEqual((float)_me.harpoon.reach, last, Move.speed / 60f + 0.5f, "It is drawn where it is");
        Shot($"harpoon_{side}_2_flight", ref shot);
        yield return Until(() => _foe.state == Hooked, "Hooked");
        yield return Frames(4);
        Shot($"harpoon_{side}_3_impact", ref shot);
        yield return Until(() => _me.harpoon.frame >= _me.harpoon.pullFrames / 2, "Halfway");
        Assert.AreEqual((float)_foe.position.x, Line.Point.x, 13f, "It sticks in him"); // drawn a frame earlier, and he is fast now
        Assert.IsTrue(Line.Chain.enabled, "The chain");
        Shot($"harpoon_{side}_4_pull", ref shot);
        yield return Until(() => _me.state == "Idle", "Pulled");
        yield return Frames(6);
        Assert.IsTrue(Line.Head.enabled, "It still sticks in him");
        Shot($"harpoon_{side}_5_hooked", ref shot);
        yield return Until(() => _foe.state != Hooked, "Free");
        yield return Frames(14);
        Assert.IsNull(Line, "Gone");
    }

    /// <summary>From the button until both stand again nobody's drawing jumps, turns over or hovers.</summary>
    [UnityTest]
    public IEnumerator TheDrawing_NeverJumps([Values("hooked", "hit off the hook", "missed", "I am hit")] string how)
    {
        yield return Get(how == "missed" ? 215f : 150f);
        var drawn = new[] { new DrawnFighter(_me, GameplayManager.Instance.PlayerOne), new DrawnFighter(_foe, GameplayManager.Instance.PlayerTwo) };
        foreach (DrawnFighter d in drawn) d.Look();
        float step = 0f, turn = 0f, way = 0f;
        string stepAt = "", turnAt = "", wayAt = "";
        Keys(Forward, Key.M);
        for (int i = 0; i < 260; i++)
        {
            yield return null;
            Keys();
            if (how == "hit off the hook" && _foe.state == Hooked && _me.state == "Idle") Keys(Key.K);
            if (how == "I am hit" && _harpoonIsPulling && _me.harpoon.frame == 9)
                ExternalHits.Queue(_me, SuperFireball.HitFor(_foe.playerStats, AttackButton.Medium), _me.position);
            for (int n = 0; n < 2; n++)
            {
                DrawnFighter d = drawn[n];
                string what = $"frame {i}, {(n == 0 ? "me" : "him")} in {d.Fighter.state} {d.Fighter.animationFrames}";
                d.Look();
                if (d.Step > step) (step, stepAt) = (d.Step, what);
                if (d.Turn > turn) (turn, turnAt) = (d.Turn, what);
                if (d.Way > way) (way, wayAt) = (d.Way, what);
            }
        }
        Debug.Log($"[Harpoon] drawing, {how}: largest step {step:0.0} ({stepAt}), largest turn {turn:0.0} ({turnAt}), furthest {way:0.0} ({wayAt})");
        Assert.Less(step, SmoothDrawingTests.Strike, stepAt);
        Assert.Less(turn, 1.5f * FightTiming.PoseTurn, turnAt);
        Assert.Less(way, SmoothDrawingTests.Way, wayAt);
        Assert.AreEqual("Idle", _me.state);
        Assert.AreEqual("Idle", _foe.state);
    }

    // ---------------------------------------------------------------- helpers

    private static HarpoonLine Line => Object.FindAnyObjectByType<HarpoonLine>();

    /// <summary>Ready, and nothing left of the harpoon before: no cooldown, and he can be hooked again.</summary>
    private IEnumerator Get(float distance, int facing = 1, float? foeX = null)
    {
        GameSimulation.Timer = GameSimulation._timerMax;
        yield return Until(() => _user.CooldownLeft(_harpoon, Time.time) <= 0f, "The harpoon's cooldown", 200);
        yield return Place(distance, facing, foeX);
        _foe.hookGuard = _me.hookGuard = 0;
        _me.shadowGauge = _foe.shadowGauge = GameSimulation.maxShadowGauge;
        _me.arcanaGauge = 0;
        _refused.Clear();
        yield return Frames(4);
    }

    private IEnumerator PressM()
    {
        Keys(Forward, Key.M);
        yield return null;
        Keys();
    }

    private static void FoeHoldsNow(Vector2Int direction)
    {
        NetworkInput.HoldDirection(false, Vector2Int.zero);
        if (direction != Vector2Int.zero) NetworkInput.HoldDirection(false, direction);
    }

    private IEnumerator UntilPhase(string when)
    {
        switch (when)
        {
            case "wind-up": yield return Frames(8); break;
            case "flight": yield return Until(() => _me.harpoon.phase == HarpoonPhase.Flying && _me.harpoon.frame > 4, when); break;
            case "impact": yield return Until(() => _foe.state == Hooked, when); yield return Frames(3); break;
            case "pull": yield return Until(() => _me.harpoon.phase == HarpoonPhase.Pulling && _me.harpoon.frame > 8, when); break;
            case "hold": yield return Until(() => _foe.state == Hooked && _me.state == "Idle", when); break;
        }
    }

    private IEnumerator UntilBothStand()
    {
        FoeHoldsNow(Vector2Int.zero);
        return Until(() => _me.state == "Idle" && _foe.state == "Idle", "Both stand again", 500);
    }

    /// <summary>He holds back (or down and back) and hits every button, the burst too.</summary>
    private IEnumerator HeTriesEverythingUntil(System.Func<bool> done, int down)
    {
        _foe.shadowGauge = GameSimulation.maxShadowGauge;
        for (int i = 0; i < 90 && !done(); i++)
        {
            FoeHoldsNow(new Vector2Int(-_foe.flip, down));
            NetworkInput.TWO_LIGHT_INPUT = i % 8 == 0;
            NetworkInput.TWO_HEAVY_INPUT = i % 8 == 2;
            NetworkInput.TWO_GRAB_INPUT = i % 8 == 4;
            NetworkInput.TWO_SHADOW_INPUT = i % 8 == 6 && _foe.state == Hooked;
            yield return null;
            Assert.IsFalse(_foe.state.StartsWith("Block") || _foe.state is "Attack" or "Grab" or "PsychicBurst", $"He got into {_foe.state} on the hook");
        }
        Assert.IsTrue(done(), $"Not within 90 frames ({_me.state}, {_foe.state})");
        ReleaseFoe();
    }

    private IEnumerator HeCanDoEverythingAgain() => CanDoEverythingAgain(_foe);
    private IEnumerator MeCanDoEverythingAgain() => CanDoEverythingAgain(_me);

    /// <summary>He walks, blocks high and low, jumps and attacks.</summary>
    private IEnumerator CanDoEverythingAgain(PlayerNetwork who)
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
