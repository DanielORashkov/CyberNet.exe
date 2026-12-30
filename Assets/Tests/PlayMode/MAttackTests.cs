using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

/// <summary>
/// The three attacks on M next to each other: which one comes out, what they cost, the vine trap (M alone) and the truck (back
/// and M) in every situation, and that nobody stays held and nothing of them is left, also when the round ends in the middle.
/// </summary>
public class MAttackTests : MAttackTestBase
{
    private const string Vining = VinesState.Name, Rooted = RootedState.Name, Calling = TruckState.Name;

    private HarpoonPower _harpoon;
    private VinePower _vines;
    private TruckPower _truck;

    private int Full => _me.playerStats.maxHealth;
    private int HookCost => Price(HookShare, Full);
    private int VineCost => Price(VineShare, Full);
    private int TruckCost => Price(TruckShare, Full);

    private int TruckDamage => _foe.playerStats.maxHealth * 3 / 10;

    [UnitySetUp]
    public IEnumerator FindThem()
    {
        foreach (PowerItem item in _user.Inventory.Items)
        {
            _harpoon = item as HarpoonPower ?? _harpoon;
            _vines = item as VinePower ?? _vines;
            _truck = item as TruckPower ?? _truck;
        }
        Assert.IsTrue(_harpoon != null && _vines != null && _truck != null, "The villain should have all three");
        yield return null;
    }

    // ---------------------------------------------------------------- which one

    /// <summary>Every direction gives its own attack, or none, for its own price: standing on either side, at once or held before.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator EveryDirection_ItsOwnAttack_AndNoOther([Values(1, -1)] int facing)
    {
        Key forward = facing > 0 ? Key.D : Key.A, back = facing > 0 ? Key.A : Key.D;
        foreach ((Key[] held, string state, int cost) in new[]
        {
            (new Key[0], Vining, VineCost), (new[] { back }, Calling, TruckCost), (new[] { forward }, HarpoonState.Name, HookCost),
            (new[] { Key.S }, "", 0), (new[] { Key.S, forward }, "", 0), (new[] { Key.S, back }, "", 0), (new[] { Key.W }, "", 0),
        })
            foreach (int before in new[] { 0, 9 })
            {
                yield return Get(120f, facing);
                string what = $"M with {(held.Length == 0 ? "nothing" : string.Join(" and ", held))}, held for {before} frames before";
                if (before > 0)
                {
                    Keys(held);
                    yield return Frames(before);
                }
                Keys(new List<Key>(held) { Key.M }.ToArray());
                var seen = new HashSet<string>();
                for (int i = 0; i < 30; i++)
                {
                    yield return null;
                    if (i == 1) Keys();
                    if (CastState.IsMAttack(_me.state)) seen.Add(_me.state);
                }
                Assert.AreEqual(state, string.Join(", ", seen), what);
                Assert.AreEqual(Full - cost, _me.health, $"{what}: the cost");
                Assert.IsEmpty(_refused, what);
            }
    }

    /// <summary>Pressed together, but M arrives a moment before the direction: still the attack he meant, and only that one is paid.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator ADirectionThatComesAMomentLate_StillCounts([Values(1, -1)] int facing)
    {
        Key forward = facing > 0 ? Key.D : Key.A, back = facing > 0 ? Key.A : Key.D;
        int hook = HookCost;
        foreach ((Key direction, int late, string state, int cost) in new[]
        {
            (forward, 1, HarpoonState.Name, hook), (back, 1, Calling, TruckCost), (forward, 2, HarpoonState.Name, hook), (back, 2, Calling, TruckCost),
            (forward, 6, Vining, VineCost), (back, 6, Vining, VineCost), (Key.S, 1, Vining, VineCost), (Key.W, 1, "", 0),
        })
        {
            yield return Get(120f, facing);
            Keys(Key.M);
            yield return Frames(late);
            Keys(direction, Key.M);
            var seen = new HashSet<string>();
            for (int i = 0; i < 30; i++)
            {
                if (CastState.IsMAttack(_me.state)) seen.Add(_me.state);
                yield return null;
                if (i == 3) Keys();
            }
            Assert.LessOrEqual(seen.Count, 1, $"{direction} {late} frames after M: {string.Join(", ", seen)}");
            if (direction == Key.W) continue; // he jumps away with it or not: it only must not be another attack
            Assert.AreEqual(state, string.Join(", ", seen), $"{direction} {late} frames after M");
            Assert.AreEqual(Full - cost, _me.health, $"{direction} {late} frames after M: the cost");
        }
    }

    /// <summary>They change sides while he is busy. Forward is where the opponent is now, not where he still looks.</summary>
    [UnityTest]
    public IEnumerator AfterChangingSides_ForwardAndBackAreRight([Values(1, -1)] int facing, [Values("forward", "back", "none")] string held)
    {
        yield return Get(60f, facing);
        Keys(Key.J);
        yield return Until(() => _me.state == "Attack", "A jab", 12);
        Keys();
        yield return Until(() => _me.attackFrames <= 6, "Nearly over", 40);
        _foe.position = new DemonVector2(_me.position.x - (DemonFloat)(60 * facing), DemonicsPhysics.GROUND_POINT);
        yield return null;
        Assert.AreEqual("Attack", _me.state, "He is still in the jab, looking the old way");
        Assert.AreEqual(facing, _me.flip);
        if (held == "none") Keys(Key.M);
        else Keys(held == "forward" ? Forward : Back, Key.M);
        yield return Frames(2);
        Keys();
        yield return Until(() => CastState.IsMAttack(_me.state), "The attack after the jab", 14);
        Assert.AreEqual(held == "forward" ? HarpoonState.Name : held == "back" ? Calling : Vining, _me.state, $"M with {held}");
        Assert.AreEqual(-facing, _me.flip, "And he turns to him");
    }

    // ---------------------------------------------------------------- what they cost

    /// <summary>So he can use them however little he has left, and pays less then. Only the very last point is not enough.</summary>
    [UnityTest]
    public IEnumerator TheCost_IsAShareOfFullHealth_ButAtMost30PercentOfWhatHeHas([Values("vines", "truck")] string which, [Values(10000, 5000, 1500, 100, 2, 1)] int health)
    {
        HealthPower power = which == "vines" ? _vines : _truck;
        int cost = Price(which == "vines" ? VineShare : TruckShare, health);
        yield return Get(120f);
        CyberNetBattleLoader battle = Object.FindAnyObjectByType<CyberNetBattleLoader>();
        _me.health = _me.healthRecoverable = health;
        yield return Frames(2);
        int before = _me.health;
        yield return Press(power);
        if (health > 1)
        {
            Assert.IsTrue(CastState.IsMAttack(_me.state), "He can pay for it");
            Assert.AreEqual(before - cost, _me.health, "The cost");
            yield return null;
            Assert.AreEqual((before - cost) / (float)Full, battle.PlayerOneHealthFill.fillAmount, 0.001f, "The health bar");
            Assert.IsEmpty(_refused);
            yield break;
        }
        for (int i = 0; i < 30; i++)
        {
            Assert.IsFalse(CastState.IsMAttack(_me.state), "Nothing may fire");
            Assert.AreEqual(before, _me.health, "It may cost nothing");
            yield return null;
        }
        CollectionAssert.AreEqual(new[] { HealthPower.NotEnoughHealth }, _refused, "The sign");
        Assert.AreEqual(HealthPower.NotEnoughHealth, battle.Hud.Message(0));
    }

    // ---------------------------------------------------------------- the vines

    /// <summary>A little longer than the uppercut takes to hit, and then they hold him for exactly 1.5 seconds, whatever he was doing.</summary>
    [UnityTest]
    public IEnumerator TheVines_StopAndHoldHim_For90Frames(
        [Values("stands", "walks", "crouches", "dashes in", "dashes away", "attacks", "jumps low", "is pulled by the harpoon", "throws")] string doing)
    {
        Assert.IsTrue(UppercutPower.Timing.TryRead(_me.playerStats._animation, _uppercut.Attack.name, out UppercutPower.Timing uppercut));
        Assert.That(_vines.Move.cast, Is.InRange(uppercut.startup + 1, uppercut.startup * 2), $"The uppercut hits on frame {uppercut.startup}");

        yield return Get(doing == "is pulled by the harpoon" ? 190f : 90f);
        if (doing == "is pulled by the harpoon")
        {
            yield return Press(_harpoon);
            yield return Until(() => _foe.state == HookedState.Name && !_foe.hitstop && _me.harpoon.frame >= 2, "He is being pulled");
        }
        else if (doing == "jumps low")
        {
            FoeHoldsNow(Vector2Int.up);
            yield return Until(() => _foe.state == "PreJump", "He jumps", 12);
            FoeHoldsNow(Vector2Int.zero);
        }
        int pressed = Now;
        yield return Press(_vines);
        Assert.AreEqual(Vining, _me.state);
        int wait = pressed + _vines.Move.cast - (doing.StartsWith("dashes") ? 5 : 3) - Now;
        if (doing == "walks") FoeHoldsNow(new Vector2Int(-1, 0));
        else if (doing == "crouches") FoeHoldsNow(new Vector2Int(0, -1));
        else if (doing != "stands" && doing != "jumps low" && doing != "is pulled by the harpoon")
        {
            yield return Frames(wait);
            if (doing == "dashes in") NetworkInput.Press(false, NetworkInput.DASH_BACKWARD_BYTE);
            if (doing == "dashes away") NetworkInput.Press(false, NetworkInput.DASH_FORWARD_BYTE);
            if (doing == "attacks") NetworkInput.TWO_HEAVY_INPUT = true;
            if (doing == "throws") NetworkInput.TWO_GRAB_INPUT = true;
        }
        string last = "";
        float speed = 0f, was = (float)_foe.position.x, lastHeight = 0f;
        int healthThen = 0, floorAt = 0; // the fight frame in which the vines have him on the floor
        yield return Until(() =>
        {
            if (_foe.state == Rooted)
            {
                if (floorAt == 0 && _foe.position.y <= DemonicsPhysics.GROUND_POINT) floorAt = Now;
                healthThen = _foe.health;
                return true;
            }
            last = _foe.state;
            speed = Mathf.Abs((float)_foe.position.x - was);
            was = (float)_foe.position.x;
            lastHeight = (float)(_foe.position.y - DemonicsPhysics.GROUND_POINT);
            return false;
        }, "The vines catch him", 40);
        int cast = Now - pressed;
        ReleaseFoe();
        string expected = doing.StartsWith("dashes") ? "Dash" : doing == "walks" ? "Walk" : doing == "crouches" ? "Crouch" : doing == "attacks" ? "Attack"
            : doing == "throws" ? "Grab" : doing == "jumps low" ? last : doing.StartsWith("is pulled") ? HookedState.Name : "Idle";
        Assert.AreEqual(expected, last, "What he was doing when they caught him");
        if (doing.StartsWith("dashes") || doing.StartsWith("is pulled")) Assert.Greater(speed, 1f, "He should have been moving");
        if (doing == "jumps low") Assert.Greater(lastHeight, 3f, "He should have been in the air");
        if (!doing.StartsWith("is pulled")) Assert.AreEqual(_vines.Move.cast + 1, cast, 1, "The cast, in fight frames from the button");

        float x = (float)_foe.position.x;
        for (int i = 0; i < 30 && floorAt == 0; i++)
        {
            yield return null;
            if (_foe.position.y <= DemonicsPhysics.GROUND_POINT) floorAt = Now;
        }
        Assert.Greater(floorAt, 0, "They should drag him down to the floor");
        int held = 1;
        while (_foe.state == Rooted)
        {
            // He tries everything he has.
            FoeHoldsNow(new Vector2Int(held % 20 < 10 ? 1 : -1, held % 6 < 3 ? 0 : held % 12 < 6 ? 1 : -1));
            NetworkInput.TWO_LIGHT_INPUT = held % 8 == 0;
            NetworkInput.TWO_HEAVY_INPUT = held % 8 == 2;
            NetworkInput.TWO_GRAB_INPUT = held % 8 == 4;
            NetworkInput.TWO_SHADOW_INPUT = held % 8 == 6;
            if (held % 9 == 0) NetworkInput.Press(false, NetworkInput.DASH_FORWARD_BYTE);
            Assert.AreEqual(x, (float)_foe.position.x, 0.01f, "He moves");
            Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, (float)_foe.position.y, 0.01f, "On the floor");
            Assert.AreEqual(0, FireballCount, "He did something");
            yield return null;
            Assert.Less(++held, 130, "He is never let go");
        }
        held = Now - floorAt;
        ReleaseFoe();
        FoeHoldsNow(Vector2Int.zero);
        Debug.Log($"[Vines] he {doing}: cast {cast} frames, was {last} at {speed:0.0} a frame, {lastHeight:0.0} high, held {held} frames = {held / 60f:0.00} s");
        Assert.AreEqual(90, held, "1.5 seconds on the floor");
        Assert.AreEqual(healthThen, _foe.health, "The vines only hold him");
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
        yield return Frames(20);
        Assert.IsNull(Object.FindAnyObjectByType<VineView>(), "The vines are still drawn");
    }

    [UnityTest]
    public IEnumerator TheVines_DontHoldHim_IfHeBlocks([Values("standing", "crouching", "walking away", "in a jump", "already blocking")] string how, [Values(1, -1)] int facing)
    {
        yield return Get(90f, facing);
        bool jump = how == "in a jump";
        if (jump)
        {
            FoeHoldsNow(new Vector2Int(facing, 1));
            yield return Until(() => _foe.state == "PreJump", "He jumps", 12);
        }
        if (how != "standing") FoeHoldsNow(new Vector2Int(facing, how == "crouching" ? -1 : 0));
        if (how == "walking away") yield return Frames(10);
        yield return Press(_vines);
        FoeHoldsNow(new Vector2Int(facing, how == "crouching" ? -1 : 0));
        if (how == "already blocking")
        {
            yield return Frames(3);
            ExternalHits.Queue(_foe, SuperFireball.HitFor(_me.playerStats, AttackButton.Heavy), _foe.position);
        }
        yield return Until(() => _me.vines.phase != VinePhase.Growing, "They come out", 30);
        Assert.AreEqual(VinePhase.Blocked, _me.vines.phase);
        Assert.AreEqual(how == "crouching" ? "BlockLow" : jump ? "BlockAir" : "Block", _foe.state);
        int blocked = 0;
        while (_foe.state.StartsWith("Block"))
        {
            Assert.Less(++blocked, 60, "Stuck in the block");
            yield return null;
            Assert.AreNotEqual(Rooted, _foe.state, "No stun if he blocks");
        }
        Assert.AreEqual(_foe.playerStats.maxHealth, _foe.health, "No damage either");
        Assert.AreEqual(0, _foe.vineGuard);
        FoeHoldsNow(Vector2Int.zero);
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
    }

    /// <summary>High up in a jump, lying on the floor or getting up they miss him.</summary>
    [UnityTest]
    public IEnumerator TheVines_MissHim([Values("high in a jump", "knocked down")] string when)
    {
        yield return Get(90f);
        if (when == "knocked down")
        {
            ExternalHits.Queue(_foe, HitOf(Move.SuperFireball), _foe.position);
            yield return Until(() => _foe.state == "HardKnockdown", "Down", 120);
        }
        else
        {
            FoeHoldsNow(Vector2Int.up);
            yield return Until(() => _foe.state == "Jump", "He jumps", 20);
            FoeHoldsNow(Vector2Int.zero);
            yield return Frames(4);
        }
        yield return Press(_vines);
        yield return Until(() => _me.vines.phase != VinePhase.Growing, "They come out", 30);
        Assert.AreEqual(VinePhase.Missed, _me.vines.phase, $"{(float)(_foe.position.y - DemonicsPhysics.GROUND_POINT):0.0} high");
        int open = 0;
        while (_me.state == Vining) { open++; yield return null; }
        Assert.AreEqual(_vines.Move.missRecovery, open, 2, "He is open longer after a miss");
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
    }

    /// <summary>He can't block what I do while he is held, and the first hit tears the vines.</summary>
    [UnityTest]
    public IEnumerator WhileHeIsHeld_MyAttacksHit([Values("J", "K", "L", "throw", "uppercut", "harpoon", "truck")] string what, [Values(0, -1)] int down)
    {
        yield return Get(what is "harpoon" or "truck" ? 90f : Close);
        yield return Press(_vines);
        yield return Until(() => _foe.state == Rooted, "Held", 30);
        yield return HeTriesEverythingUntil(Rooted, () => _me.state == "Idle", down);
        Assert.AreEqual(Rooted, _foe.state);
        int health = _foe.health, free = _foe.stunFrames;
        switch (what)
        {
            case "J": Keys(Key.J); break;
            case "K": Keys(Key.K); break;
            case "L": Keys(Key.L); break;
            case "throw": Keys(Key.I); break;
            case "uppercut": Assert.IsTrue(Cast()); break;
            case "harpoon": yield return Press(_harpoon); break;
            case "truck": yield return Press(_truck); break;
        }
        yield return HeTriesEverythingUntil(Rooted, () => _foe.state != Rooted, down);
        Keys();
        Assert.IsTrue(_foe.state is "Hurt" or "HurtAir" or "Airborne" or "Grabbed" or HookedState.Name, $"{what} should hit him, but he is in {_foe.state}");
        yield return Until(() => _foe.health < health, $"{what}: damage", 90);
        if (what == "truck") Assert.AreEqual(TruckDamage, health - _foe.health, "Exactly its share, also in a combo");
        Debug.Log($"[Vines] he had {free} frames left when I was free; {what} did {health - _foe.health}");
        ReleaseFoe();
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
    }

    // ---------------------------------------------------------------- the truck

    /// <summary>30 percent of his full health, no more and no less, whatever he does; standing he can block most of it.</summary>
    [UnityTest]
    public IEnumerator TheTruck_Takes30Percent(
        [Values("stands", "blocks", "blocks crouching", "attacks with armor", "jumps", "at the wall", "at the other wall")] string how)
    {
        float wall = (float)DemonicsPhysics.ARENA_HALF_WIDTH;
        yield return how == "at the wall" ? Get(100f, 1, wall) : how == "at the other wall" ? Get(100f, -1, -wall) : Get(100f);
        int pressed = Now;
        yield return Press(_truck);
        Assert.AreEqual(Calling, _me.state);
        yield return Until(() => _me.truck.phase == TruckPhase.Falling, "It falls", 40);
        int cast = Now - pressed;
        int away = _foe.position.x > _me.position.x ? 1 : -1;
        if (how == "blocks") FoeHoldsNow(new Vector2Int(away, 0));
        if (how == "blocks crouching") FoeHoldsNow(new Vector2Int(away, -1));
        if (how == "attacks with armor") { yield return Frames(6); NetworkInput.TWO_HEAVY_INPUT = true; }
        if (how == "jumps") { yield return Frames(8); FoeHoldsNow(Vector2Int.up); }
        int before = _foe.health, free = -1;
        for (int i = 0; i < 90 && _me.truck.phase == TruckPhase.Falling; i++)
        {
            if (free < 0 && _me.state == "Idle") free = Now - pressed;
            if (!_me.truck.hit) before = _foe.health; // some of his own attacks cost him health
            yield return null;
        }
        int landed = Now - pressed;
        ReleaseFoe();
        FoeHoldsNow(Vector2Int.zero);
        yield return Until(() => _foe.health < before, "The damage", 8);
        int lost = before - _foe.health;
        Debug.Log($"[Truck] he {how}: dropped after {cast} frames, landed after {landed}, I was free after {free}, he lost {before - _foe.health} and is in {_foe.state}");
        Assert.AreEqual(how == "blocks" ? TruckDamage / 4 : TruckDamage, lost, "The damage");
        if (how == "blocks") Assert.AreEqual("Block", _foe.state);
        else Assert.AreEqual("Airborne", _foe.state, "It throws him on his back");
        Assert.AreEqual(_truck.Move.cast + _truck.Move.fall, landed, 4, "How long he is warned");
        yield return Until(() => _me.truck == null || _me.truck.phase == TruckPhase.Gone, "It goes away", 120);
        AssertInBounds(_foe);
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
        Assert.IsNull(Object.FindAnyObjectByType<TruckView>(), "It is still drawn");
        Assert.IsNull(Object.FindAnyObjectByType<PixelBurst>(), "Its pieces are still there");
    }

    [Test]
    public void TheTruck_IsAtLeastOneAndAHalfTimesAsWideAsThePlayer_ButHeCanGetOutFromUnderIt()
    {
        float player = _user.Skin.BodyRectFacingRight().width, width = _truck.Move.width;
        Debug.Log($"[Truck] {width} wide, the player {player:0.0}: {width / player:0.00} times");
        Assert.GreaterOrEqual(width, 1.5f * player);
        Assert.Less(width, 60f, "It would cover too much of the stage");
    }

    /// <summary>It stays where it is once it falls: a dash gets him out, standing still doesn't, and it never hits me.</summary>
    [UnityTest]
    public IEnumerator TheTruck_CanBeDodgedWithADash([Values("in", "away")] string way, [Values(6, 12)] int reaction)
    {
        yield return Get(100f);
        yield return Press(_truck);
        yield return Until(() => _me.truck.phase == TruckPhase.Falling, "It falls", 40);
        yield return Frames(reaction);
        NetworkInput.Press(false, way == "away" ? NetworkInput.DASH_FORWARD_BYTE : NetworkInput.DASH_BACKWARD_BYTE);
        yield return Until(() => _me.truck.phase != TruckPhase.Falling, "It lands", 60);
        yield return Frames(4);
        Assert.IsFalse(_me.truck.hit, "He was out from under it");
        Assert.AreEqual(_foe.playerStats.maxHealth, _foe.health);
        yield return UntilBothStand();
        yield return Get(Close);
        int mine = _me.health;
        yield return Press(_truck);
        yield return Until(() => _me.truck.hit, "This one hits him", 80);
        yield return Frames(6);
        Assert.AreEqual(mine - TruckCost, _me.health, "I stood right next to it");
        Assert.AreNotEqual("Hurt", _me.state);
    }

    // ---------------------------------------------------------------- together

    /// <summary>Harpoon, vines out of the pull or right after it, truck: all of it hits, and then it is over.</summary>
    [UnityTest]
    public IEnumerator Harpoon_Vines_Truck_IsACombo_AndEndsThere([Values(true, false)] bool outOfThePull)
    {
        yield return Get(150f);
        int health = _foe.health, mine = _me.health;
        yield return Press(_harpoon);
        yield return Until(() => _foe.state == HookedState.Name, "Hooked");
        if (outOfThePull) yield return Until(() => !_me.hitstop, "The pull begins", 20);
        else yield return HeTriesEverythingUntil(HookedState.Name, () => _me.state == "Idle", 0);
        yield return Press(_vines);
        Assert.AreEqual(Vining, _me.state);
        yield return HeTriesEverythingUntil(HookedState.Name, () => _foe.state == Rooted, 0);
        yield return HeTriesEverythingUntil(Rooted, () => _me.state == "Idle", 0);
        yield return Press(_truck);
        Assert.AreEqual(Calling, _me.state);
        yield return HeTriesEverythingUntil(Rooted, () => _foe.state != Rooted, 0);
        Assert.AreEqual("Airborne", _foe.state, "The truck should hit him while the vines hold him");
        Assert.AreEqual(3, _foe.combo);
        ReleaseFoe();
        Assert.AreEqual(mine - HookCost - VineCost - TruckCost, _me.health, "What it cost me");
        Assert.AreEqual(health - (int)(450 / _foe.playerStats.Defense) - TruckDamage, _foe.health, 2, "What it did to him: the harpoon, nothing, the truck");
        // Nothing of it goes again.
        yield return Until(() => _me.state == "Idle", "Free");
        foreach (HealthPower power in new HealthPower[] { _harpoon, _vines, _truck })
        {
            _me.health = Full;
            _refused.Clear();
            yield return Press(power);
            yield return Frames(3);
            Assert.AreEqual("Idle", _me.state, $"{power.DisplayName} again at once");
            Assert.AreEqual(Full, _me.health, "It may cost nothing");
            CollectionAssert.AreEqual(new[] { power.NotReady }, _refused);
        }
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
    }

    /// <summary>However hard I try, the vines can't hold him again before he has been free for a while, with whatever in between.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator NoEndlessStun([Values("nothing", "hits", "harpoons")] string between)
    {
        yield return Get(60f);
        int stuns = 0, free = 0, held = 0, longest = 0;
        bool was = false;
        for (int i = 0; i < 1500; i++)
        {
            _me.health = _me.healthRecoverable = Full;
            _foe.health = _foe.healthRecoverable = _foe.playerStats.maxHealth;
            GameSimulation.Timer = GameSimulation._timerMax;
            if (i % 10 == 0) Keys(Key.M);
            else if (between == "harpoons" && i % 10 == 5) Keys(Forward, Key.M);
            else if (between == "hits" && i % 50 == 25) Keys(Key.K);
            else Keys();
            yield return null;
            bool now = _foe.state == Rooted;
            if (now && !was)
            {
                if (stuns++ > 0) Assert.GreaterOrEqual(free, _vines.Move.againAfter, "Held again too early");
                free = 0;
            }
            was = now;
            if (IsFree(_foe)) { free++; held = 0; }
            else held++;
            longest = Mathf.Max(longest, held);
        }
        Keys();
        Debug.Log($"[Vines] {between} in between: held {stuns} times in 25 seconds, never free for at most {longest} frames");
        Assert.GreaterOrEqual(stuns, 2, "It should work again later");
        Assert.Less(longest, 260, "He should always get out of it");
        Assert.Contains(VinePower.TooSoon, _refused);
    }

    // ---------------------------------------------------------------- what can go wrong

    /// <summary>I am hit while I cast: nothing comes, what it cost is gone. Once the truck falls it comes down anyway.</summary>
    [UnityTest]
    public IEnumerator AHitDuringTheCast([Values("vines", "truck", "truck, falling")] string which)
    {
        yield return Get(120f);
        HealthPower power = which == "vines" ? _vines : _truck;
        yield return Press(power);
        if (which == "truck, falling") yield return Until(() => _me.truck.phase == TruckPhase.Falling && _me.truck.frame > 3, "It falls", 40);
        else yield return Frames(5);
        int health = _me.health;
        ExternalHits.Queue(_me, SuperFireball.HitFor(_foe.playerStats, AttackButton.Medium), _me.position);
        yield return Until(() => _me.state == "Hurt", "It hits me", 6);
        Assert.Less(_me.health, health);
        int his = _foe.health;
        for (int i = 0; i < 80; i++)
        {
            Assert.AreNotEqual(Rooted, _foe.state, "The vines came anyway");
            yield return null;
        }
        Assert.AreEqual(which == "truck, falling" ? his - TruckDamage : his, _foe.health);
        yield return UntilBothStand();
        yield return HeCanDoEverythingAgain();
        yield return MeCanDoEverythingAgain();
        Assert.IsNull(Object.FindAnyObjectByType<VineView>());
        Assert.IsNull(Object.FindAnyObjectByType<TruckView>());
    }

    /// <summary>The round ends in the middle of it, in every way there is. In the next one nothing of it is left.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator TheRoundEndsInTheMiddleOfIt(
        [Values("I am knocked out", "he is knocked out", "the time is up")] string how, [Values("vines cast", "held", "truck cast", "truck falls", "truck stands")] string when)
    {
        yield return Get(120f);
        yield return Press(when.StartsWith("truck") ? _truck : _vines);
        yield return Until(() => when == "held" ? _foe.state == Rooted && _foe.stunFrames < 60 : when == "truck falls" ? _me.truck.phase == TruckPhase.Falling && _me.truck.frame > 5
            : when == "truck stands" ? _me.truck.phase == TruckPhase.Landed && GameSimulation.Hitstop <= 0 : _me.cast.frame > 4, when, 90);
        if (how == "the time is up")
        {
            GameSimulation.Timer = 1;
            yield return Until(() => GameSimulation.Timer == 0, "The time is up", 70);
        }
        else
        {
            PlayerNetwork hit = how.StartsWith("I") ? _me : _foe;
            hit.health = hit.healthRecoverable = 1;
            // Lying on his back after the truck nothing hits him: then he is knocked out as soon as he stands.
            yield return Until(() => HarpoonState.CanBeCaught(hit), "He can be hit", 200);
            ExternalHits.Queue(hit, SuperFireball.HitFor(hit.otherPlayer.playerStats, AttackButton.Medium), hit.position);
            yield return Until(() => hit.health <= 0, "Knocked out", 20);
        }
        yield return Until(() => !GameSimulation.Run, "The round is over", 30);
        yield return Until(() => _foe.state != Rooted && !CastState.IsMAttack(_me.state), "It is over with the round", 500);
        yield return Until(() => GameSimulation.Run && _me.state == "Idle" && _foe.state == "Idle", "The next round begins", 1700);
        Assert.AreEqual(Full, _me.health);
        Assert.AreEqual(_foe.playerStats.maxHealth, _foe.health);
        Assert.IsTrue(_me.truck == null && _me.vines == null && _foe.rootedBy == null && _foe.vineGuard == 0 && _foe.combo == 0 && _me.combo == 0, "Something is left of it");
        Assert.IsNull(Object.FindAnyObjectByType<VineView>());
        Assert.IsNull(Object.FindAnyObjectByType<TruckView>());
        yield return Frames(5);
        yield return HeCanDoEverythingAgain();
        yield return MeCanDoEverythingAgain();
        yield return Get(100f);
        yield return Press(_vines);
        yield return Until(() => _foe.state == Rooted, "The vines of the new round", 30);
    }

    /// <summary>The truck itself can knock him out; a block never lets it.</summary>
    [UnityTest]
    public IEnumerator TheTruck_KnocksHimOut_ButNotThroughABlock([Values(false, true)] bool blocks)
    {
        yield return Get(100f);
        _foe.health = _foe.healthRecoverable = 300;
        yield return Press(_truck);
        if (blocks) FoeHoldsNow(new Vector2Int(1, 0));
        yield return Until(() => _me.truck.hit, "It hits", 80);
        yield return Frames(4);
        FoeHoldsNow(Vector2Int.zero);
        if (blocks)
        {
            Assert.AreEqual(1, _foe.health);
            Assert.IsTrue(GameSimulation.Run);
            yield return UntilBothStand();
            yield break;
        }
        Assert.LessOrEqual(_foe.health, 0);
        yield return Until(() => _foe.state == "Death", "Down", 500);
        yield return Until(() => GameSimulation.Run && _me.state == "Idle" && _foe.state == "Idle", "The next round", 1700);
        yield return HeCanDoEverythingAgain();
    }

    // ---------------------------------------------------------------- the CPU

    [UnityTest, Timeout(600000)]
    public IEnumerator TheCpu_BlocksVinesAndDodgesTrucks_OnlyIfItShould([Values(0f, 1f)] float chance)
    {
        CastDefense defense = _foe.player.GetComponent<BotAbilities>().Casts;
        defense.BlockVines = defense.DodgeTruck = chance;
        int blocked = 0, dodged = 0;
        foreach (float at in new[] { 0f, 0f, 0f, 111f }) // the last time with his back to the wall
            foreach (HealthPower power in new HealthPower[] { _vines, _truck })
            {
                yield return Get(100f, 1, at == 0f ? (float?)null : at);
                yield return Press(power);
                int frames = 0;
                yield return BeforeEachFightFrame(() =>
                {
                    defense.Think(_foe);
                    return ++frames > 75;
                }, 90, "The attack is over");
                defense.Stop(false);
                if (power == _vines && _me.vines.phase == VinePhase.Blocked) blocked++;
                if (power == _truck && !_me.truck.hit && at == 0f) dodged++; // from the wall it has to run all the way through: that may fail
                yield return Until(() => _foe.state == "Idle", "He stands", 200);
            }
        Debug.Log($"[CPU] with a chance of {chance}: blocked {blocked} of 4 vines, dodged {dodged} of 3 trucks");
        Assert.AreEqual(chance > 0f ? 4 : 0, blocked);
        Assert.AreEqual(chance > 0f ? 3 : 0, dodged);
        yield return HeCanDoEverythingAgain();
    }

    [Test]
    public void TheFirstOpponent_OnlyDodgesSomeTrucks_TheSecondAnswersAll_AndBothExpectOneAfterTheOther()
    {
        BotLevel first = BotLevel.First, second = BotLevel.Second, alone = new BotLevel();
        Assert.AreEqual(0f, first.vineBlockChance + alone.vineBlockChance + alone.truckDodgeChance + alone.expectPerUse);
        Assert.That(first.truckDodgeChance, Is.InRange(0.2f, second.truckDodgeChance));
        Assert.That(second.vineBlockChance, Is.InRange(0.01f, 0.3f), "One at the right moment should mostly land");
        Assert.That(second.truckDodgeChance, Is.InRange(0.2f, 0.6f));
        Assert.That(first.expectPerUse, Is.InRange(0.2f, 0.6f));
        Assert.That(second.expectPerUse, Is.InRange(0.2f, 0.6f));
    }

    // ---------------------------------------------------------------- whatever comes

    /// <summary>Both press whatever comes, with all three attacks, bursts, throws, jumps and knockouts: nobody is ever held longer than he can be.</summary>
    [UnityTest, Timeout(900000)]
    public IEnumerator WhateverHappens_NobodyStaysHeld([Values(1, 2, 3)] int seed)
    {
        yield return Get(80f);
        var random = new System.Random(seed);
        Key[] buttons = { Key.None, Key.J, Key.K, Key.L, Key.I, Key.O, Key.P, Key.M, Key.M, Key.M, Key.M, Key.M, Key.M, Key.M, Key.M, Key.M };
        int held = 0, casting = 0, rounds = 0, longest = 0;
        var used = new SortedDictionary<string, int>();
        var knockouts = new List<string>();
        for (int tick = 0; tick < 5000; tick++)
        {
            if (tick % 9 == 0)
            {
                Key button = buttons[random.Next(buttons.Length)], way = random.Next(3) == 0 ? Forward : random.Next(2) == 0 ? Back : Key.None;
                Keys(way, button == Key.M ? Key.None : random.Next(6) == 0 ? Key.W : random.Next(5) == 0 ? Key.S : Key.None, button);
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
                if (button == 6) NetworkInput.Press(false, random.Next(2) == 0 ? NetworkInput.DASH_FORWARD_BYTE : NetworkInput.DASH_BACKWARD_BYTE);
            }
            if (tick % 400 == 0) _me.shadowGauge = _foe.shadowGauge = GameSimulation.maxShadowGauge;
            if (GameSimulation.Run)
            {
                GameSimulation.Timer = GameSimulation._timerMax;
                _foe.hookGuard = Mathf.Min(_foe.hookGuard, 20); // more of them than there could be
                _foe.vineGuard = Mathf.Min(_foe.vineGuard, 20);
                bool hisTurn = tick >= 1500 && rounds == 0, myTurn = tick >= 3200 && rounds == 1;
                _foe.health = _foe.healthRecoverable = hisTurn ? 1 : _foe.playerStats.maxHealth;
                _me.health = _me.healthRecoverable = myTurn ? 1 : Full;
                // Whatever is going on then, sooner or later something hits him.
                PlayerNetwork loser = hisTurn ? _foe : myTurn ? _me : null;
                if (loser != null && random.Next(60) == 0) ExternalHits.Queue(loser, SuperFireball.HitFor(loser.otherPlayer.playerStats, AttackButton.Medium), loser.position);
            }
            bool ran = GameSimulation.Run;
            string before = _me.state, his = _foe.state;
            yield return null;
            if (ran && !GameSimulation.Run)
            {
                rounds++;
                knockouts.Add($"{tick} ({_me.state} {_me.health}, {_foe.state} {_foe.health})");
            }
            if (!ran && GameSimulation.Run) knockouts.Add($"new round {tick}");
            foreach ((string now, string old) in new[] { (_me.state, before), (_foe.state, his) })
                if (now != old && (CastState.IsMAttack(now) || now is Rooted or "Hooked")) used[now] = (used.TryGetValue(now, out int n) ? n : 0) + 1;
            held = _foe.state is Rooted or "Hooked" ? held + 1 : 0;
            casting = CastState.IsMAttack(_me.state) ? casting + 1 : 0;
            longest = Mathf.Max(longest, held);
            string where = $"Seed {seed}, frame {tick} ({_me.state}, {_foe.state})";
            Assert.Less(held, 200, $"{where}: he is held too long");
            Assert.Less(casting, 160, $"{where}: I am stuck in the cast");
            AssertInBounds(_foe);
            AssertInBounds(_me);
        }
        Keys();
        ReleaseFoe();
        FoeHoldsNow(Vector2Int.zero);
        Debug.Log($"[M] any buttons, seed {seed}: {string.Join(", ", used)}; held at most {longest} frames, {rounds} knockouts: {string.Join("; ", knockouts)}; at the end {_me.state} {_me.health}, {_foe.state} {_foe.health}, running {GameSimulation.Run}");
        Assert.AreEqual(2, rounds, "Both should have been knocked out once");
        foreach (string state in new[] { Vining, Calling, HarpoonState.Name, Rooted }) Assert.IsTrue(used.ContainsKey(state), $"Never saw {state}");
        yield return Until(() => GameSimulation.Run && _me.state == "Idle" && _foe.state == "Idle", "Both stand again", 1700);
        yield return HeCanDoEverythingAgain();
        yield return MeCanDoEverythingAgain();
    }

    // ---------------------------------------------------------------- pictures

    /// <summary>What is on screen at every step (saved if CYBERNET_SHOT_DIR is set), and that no fighter's drawing jumps.</summary>
    [UnityTest]
    public IEnumerator TheDrawing([Values("vines", "vines in the air", "truck", "truck missed")] string what, [Values(1, -1)] int facing)
    {
        yield return Get(100f, facing);
        yield return Frames(60); // the camera comes to rest
        var drawn = new[] { new DrawnFighter(_me, GameplayManager.Instance.PlayerOne), new DrawnFighter(_foe, GameplayManager.Instance.PlayerTwo) };
        foreach (DrawnFighter d in drawn) d.Look();
        bool truck = what.StartsWith("truck");
        string name = $"m_{what.Replace(' ', '_')}_{(facing > 0 ? "right" : "left")}";
        float step = 0f, turn = 0f;
        string stepAt = "", turnAt = "";
        int shot = 0, since = 0;
        string last = "";
        if (what.EndsWith("air"))
        {
            FoeHoldsNow(Vector2Int.up);
            yield return Frames(4);
            FoeHoldsNow(Vector2Int.zero);
        }
        if (truck) Keys(Back, Key.M);
        else Keys(Key.M);
        for (int i = 0; i < 230; i++)
        {
            yield return null;
            Keys();
            // M alone waits a moment for a direction: in the first frames there are no vines yet.
            string phase = truck ? _me.truck != null ? _me.truck.phase.ToString() : "" : _me.vines == null ? ""
                : _me.vines.phase == VinePhase.Holding && _foe.state != Rooted ? "Over" : _me.vines.phase.ToString();
            since = phase == last ? since + 1 : 0;
            last = phase;
            if (what == "truck missed" && phase == "Falling" && since == 8) NetworkInput.Press(false, NetworkInput.DASH_FORWARD_BYTE);
            if (phase == "Growing" && since == 6 || phase == "Warning" && since == 14 || phase == "Falling" && since == 20 || phase is "Holding" or "Landed" && since is 4 or 26 or 70
                || phase == "Leaving" && since == 12 || phase == "Over" && since == 6) Shot($"{name}_{phase}_{since}", ref shot);
            if (phase == "Growing" && since == 6) Assert.IsTrue(Object.FindAnyObjectByType<VineView>().Ring.enabled, "The warning under him");
            if (phase == "Holding" && since == 26) Assert.IsTrue(Object.FindAnyObjectByType<VineView>().Front.enabled, "The vines around him");
            if (phase == "Warning" && since == 14) Assert.IsTrue(Object.FindAnyObjectByType<TruckView>().Warning.enabled, "The warning under him");
            if (phase is "Falling" or "Landed" && since == 5) Assert.IsTrue(Object.FindAnyObjectByType<TruckView>().Body.enabled, "The truck");
            if (phase is "Falling" or "Landed" && since >= 1) TheTruckIsOnItsNose();
            foreach (DrawnFighter d in drawn)
            {
                d.Look();
                string at = $"frame {i}, {(d.Fighter == _me ? "me" : "him")} in {d.Fighter.state} {d.Fighter.animationFrames}";
                if (d.Step > step) (step, stepAt) = (d.Step, at);
                if (d.Turn > turn) (turn, turnAt) = (d.Turn, at);
            }
        }
        Assert.IsTrue(truck ? _me.truck != null : _me.vines != null, "It never began");
        Debug.Log($"[M] drawing {what}: largest step {step:0.0} ({stepAt}), largest turn {turn:0.0} ({turnAt})");
        Assert.Less(step, SmoothDrawingTests.Strike + 2f, stepAt);
        Assert.Less(turn, 1.5f * FightTiming.PoseTurn, turnAt);
    }

    /// <summary>The nose of the drawing points straight down, ends on the floor, and it is as wide as it hits.</summary>
    private void TheTruckIsOnItsNose()
    {
        SpriteRenderer body = Object.FindAnyObjectByType<TruckView>().Body;
        Vector3 nose = body.transform.TransformDirection(body.flipX ? Vector3.left : Vector3.right);
        Assert.Less(Vector3.Angle(nose, Vector3.down), 1f, "It should look down");
        Assert.AreEqual((float)_me.truck.x, body.bounds.center.x, 0.1f, "Over the spot");
        // While it falls the drawing is one step behind what the test reads here.
        if (_me.truck.phase == TruckPhase.Landed) Assert.AreEqual((float)DemonicsPhysics.GROUND_POINT, body.bounds.min.y, 0.1f, "It stands on its nose");
        if (_me.truck.phase == TruckPhase.Falling) Assert.AreEqual(_truck.Move.width, body.bounds.size.x, 0.1f, "As wide as it hits");
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Ready, and nothing left of what was before: no cooldowns, and he can be caught again.</summary>
    private IEnumerator Get(float distance, int facing = 1, float? foeX = null)
    {
        GameSimulation.Timer = GameSimulation._timerMax;
        yield return Until(() => _user.CooldownLeft(_harpoon, Time.time) <= 0f && _user.CooldownLeft(_vines, Time.time) <= 0f && _user.CooldownLeft(_truck, Time.time) <= 0f
            && (_me.truck == null || _me.truck.phase == TruckPhase.Gone), "The cooldowns", 500);
        yield return Place(distance, facing, foeX);
        _foe.hookGuard = _me.hookGuard = _foe.vineGuard = _me.vineGuard = 0;
        _me.shadowGauge = _foe.shadowGauge = GameSimulation.maxShadowGauge;
        _me.arcanaGauge = 0;
        _refused.Clear();
        yield return Frames(4);
    }

    private IEnumerator Press(HealthPower power)
    {
        if (power == _vines) Keys(Key.M);
        else Keys(power == _truck ? Back : Forward, Key.M);
        yield return null;
        Keys();
        // M alone waits a moment whether a direction still comes.
        for (int i = 0; i < 5 && power == _vines && _me.state != Vining && _refused.Count == 0; i++) yield return null;
    }
}
