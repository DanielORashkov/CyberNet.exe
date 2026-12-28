// Only for trial builds in the working copy: the simulated player of BalanceSim. Never in the project.
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>How good a simulated player is. All times are fight frames (60 a second).</summary>
public class SimSkill
{
    /// <summary>From something happening on the screen to his finger doing something about it.</summary>
    public int reaction = 17;
    /// <summary>Share of the time close to the opponent that he waits in his guard, and of the attacks he sees that he blocks.</summary>
    public float guard = 0.45f;
    /// <summary>Chance that each next button of a combo comes at the right moment.</summary>
    public float chain = 0.75f;
    /// <summary>Chance that a quarter circle comes out.</summary>
    public float motion = 0.8f;
    /// <summary>Pause between two things he does.</summary>
    public Vector2Int pause = new Vector2Int(8, 26);
    /// <summary>Chance that he sees and takes a good moment (a punish, an anti-air, the right AI attack).</summary>
    public float sense = 0.55f;
    public float burst = 0.4f, throwBreak = 0.25f;
    /// <summary>Longest chain he tries.</summary>
    public int route = 1;
    /// <summary>Not empty: he has found one thing that works and does nothing else.</summary>
    public string only = "";

    public static SimSkill Named(string name)
    {
        if (name.StartsWith("only-"))
        {
            // "only-kicks" is quick and blocks well, "only-novice-kicks" is a beginner who has found out about K.
            string[] parts = name.Split('-');
            SimSkill good = Named(parts.Length > 2 ? parts[1] : "expert");
            good.only = parts[parts.Length - 1];
            return good;
        }
        switch (name)
        {
            case "novice": return new SimSkill { reaction = 24, guard = 0.2f, chain = 0.5f, motion = 0.45f, pause = new Vector2Int(16, 44), sense = 0.3f, burst = 0.15f, throwBreak = 0.1f, route = 0 };
            case "expert": return new SimSkill { reaction = 12, guard = 0.7f, chain = 0.94f, motion = 0.95f, pause = new Vector2Int(2, 12), sense = 0.85f, burst = 0.8f, throwBreak = 0.5f, route = 2 };
            case "master": return new SimSkill { reaction = 10, guard = 0.88f, chain = 0.98f, motion = 0.98f, pause = new Vector2Int(0, 6), sense = 0.95f, burst = 0.95f, throwBreak = 0.7f, route = 2 };
            // The same person as "average", with his thumbs on glass: slower, and fewer motions and double taps come out.
            case "phone": return new SimSkill { reaction = 20, guard = 0.4f, chain = 0.68f, motion = 0.62f, pause = new Vector2Int(10, 30), sense = 0.52f, burst = 0.35f, throwBreak = 0.2f, route = 1 };
            default: return new SimSkill();
        }
    }
}

/// <summary>
/// Plays like a person: he sees the opponent only some frames late, needs a moment between two things, drops combos and
/// motions, and presses keys (never anything in the game directly). What he does is a small script at a time: every
/// "yield return" is one fight frame with these keys down.
/// ai: never | smart (all three, each when it fits) | mash (M whenever he is free) | harpoon, vines, truck (only that one, as often as it fits)
/// </summary>
public class SimPlayer
{
    /// <summary>To try out how he plays best.</summary>
    public static float Patience = 0.75f;

    public const int F = 1, B = 2, U = 4, D = 8, J = 16, K = 32, H = 64, I = 128, O = 256, P = 512, M = 1024;

    private struct Sight { public string state; public int id; public float x, y, vy; public AttackTypeEnum type; public int health; public bool fireball; public float gap; }

    private readonly PowerUser _user;
    private readonly PlayerNetwork _me, _foe;
    private readonly SimSkill _skill;
    private readonly string _ai;
    private readonly System.Random _random;
    private readonly HarpoonPower _harpoon;
    private readonly VinePower _vines;
    private readonly TruckPower _truck;
    private readonly UppercutPower _uppercut;
    private readonly FireballPower _fireball;
    private readonly Sight[] _seen = new Sight[64];
    private int _now;
    private IEnumerator<int> _plan;
    private Sight _s;
    private int _decidedOn = -1, _decidedAir = -1, _punished = -1;
    private bool _willBlock;
    private int _foeGuards; // how often he has seen him block lately

    public SimPlayer(PowerUser user, PlayerNetwork me, PlayerNetwork foe, SimSkill skill, string ai, int seed)
    {
        _user = user; _me = me; _foe = foe; _skill = skill; _ai = ai;
        _random = new System.Random(seed);
        foreach (PowerItem item in user.Inventory.Items)
        {
            if (item is HarpoonPower h) _harpoon = h;
            if (item is VinePower v) _vines = v;
            if (item is TruckPower t) _truck = t;
            if (item is UppercutPower u) _uppercut = u;
            if (item is FireballPower f) _fireball = f;
        }
    }

    public void NewRound()
    {
        _plan = null;
        Sight now = Snapshot();
        for (int i = 0; i < _seen.Length; i++) _seen[i] = now;
        _s = now;
    }

    private Sight Snapshot()
    {
        Fireball ball = Fireball.NextAt(_me);
        return new Sight
        {
            state = _foe.state, id = _foe.statesEntered, x = (float)_foe.position.x, y = (float)(_foe.position.y - DemonicsPhysics.GROUND_POINT),
            vy = (float)_foe.velocity.y, type = _foe.attackNetwork.attackType, health = _foe.health, fireball = ball != null, gap = ball != null ? ball.GapTo(_me) : 999f
        };
    }

    /// <summary>Once a frame: what is on the screen now, he knows about it later.</summary>
    public void Look()
    {
        _now++;
        _seen[_now % _seen.Length] = Snapshot();
        _s = _seen[(_now - _skill.reaction + _seen.Length * 1000) % _seen.Length];
        if (_s.state is "Block" or "BlockLow") _foeGuards = Mathf.Min(240, _foeGuards + 2);
        else if (_foeGuards > 0) _foeGuards--;
    }

    /// <summary>The keys he holds in this frame.</summary>
    public int Think()
    {
        for (int i = 0; i < 4; i++)
        {
            if (_plan == null) _plan = Next().GetEnumerator();
            if (_plan.MoveNext()) return _plan.Current;
            _plan = null;
        }
        return 0;
    }

    // ---------------------------------------------------------------- What he knows

    private bool Chance(float share) => _random.NextDouble() < share;
    private int Between(int low, int high) => _random.Next(low, high + 1);
    private int Between(Vector2Int range) => _random.Next(range.x, range.y + 1);
    private bool Free => _me.state is "Idle" or "Walk" or "Crouch" or "Run";
    private bool Mine => _me.state is "Attack" or "Throw" or "Grab" or "Dash" or "PreJump" or "Jump" or "JumpForward" or "Fall" or "DashAir" or "Harpoon" or "Vines" or "Truck";
    /// <summary>How far apart: he judges by where he sees the opponent, a moment ago.</summary>
    private float Apart => Mathf.Abs(_s.x - (float)_me.position.x);
    private float ReallyApart => Mathf.Abs((float)(_foe.position.x - _me.position.x));
    private static bool Held(string state) => state is "Hooked" or "Rooted";
    private static bool Down(string state) => state is "HardKnockdown" or "SoftKnockdown" or "WakeUp" or "Airborne" or "Knockback" or "WallSplat";
    private static bool Guarding(string state) => state is "Block" or "BlockLow";
    private bool FoeGuardsALot => _foeGuards > 40;
    private bool Ready(PowerItem item) => item != null && _user.CooldownLeft(item, Time.time) <= 0f;
    private bool Bar(int cost) => _me.arcanaGauge >= cost;

    // ---------------------------------------------------------------- The next thing he does

    private IEnumerable<int> Next()
    {
        if (!Free) return Mine ? Wait() : Suffer();
        IEnumerable<int> answer = Answer();
        if (answer != null) return answer;
        return Then(Act(), Stance(Between(_skill.pause)));
    }

    private IEnumerable<int> Then(params IEnumerable<int>[] parts)
    {
        foreach (IEnumerable<int> part in parts)
            foreach (int keys in part) yield return keys;
    }

    private IEnumerable<int> Wait()
    {
        for (int i = 0; i < 90 && Mine; i++) yield return 0;
        yield return 0;
    }

    /// <summary>He is being hit, blocks, or lies on the floor.</summary>
    private IEnumerable<int> Suffer()
    {
        bool guard = Chance(Mathf.Lerp(0.35f, 1f, _skill.guard)), burst = Chance(_skill.burst), breaks = Chance(_skill.throwBreak);
        int burstAt = Between(3, 5), breakIn = Between(2, 8);
        for (int i = 0; i < 400 && !Free && !Mine; i++)
        {
            int keys = guard ? B | (_s.y > 6f ? 0 : D) : 0;
            if (_me.state == "Grabbed") { yield return breaks && _me.animationFrames >= breakIn && i % 2 == 0 ? I : 0; continue; }
            if (burst && _me.combo >= burstAt && _me.shadowGauge >= GameSimulation.maxShadowGauge && _me.state is "Hurt" or "HurtAir" && i % 3 == 0 && burst && _me.combo >= burstAt) keys |= P;
            yield return keys;
        }
        // Out of his block it is his turn, if he takes it: he knows which attacks leave the other one open. Otherwise he goes on blocking.
        if (!guard || !Free) yield break;
        // (After the low kick it is still the other one's turn.)
        if (Open() && _foe.attackNetwork.name != "2M" && ReallyApart < 36f && Chance(_skill.sense)) foreach (int keys in Combo(Punish())) yield return keys;
        else if (Chance(1f - _skill.sense * 0.6f)) foreach (int keys in Guard(Between(6, 18))) yield return keys;
    }

    /// <summary>The attack has done what it can and he still stands there.</summary>
    private bool Open()
    {
        if (_foe.state != "Attack") return false;
        string name = _foe.attackNetwork.name ?? "";
        int over = name.EndsWith("5H") ? 33 : name.EndsWith("L") ? 12 : name.EndsWith("9H") || name.EndsWith("8H") ? 12 : name.EndsWith("6H") ? 13 : 17;
        return _foe.animationFrames >= over;
    }

    /// <summary>What he hits with when the other one is open: the quickest that reaches, and on from there.</summary>
    private int[] Punish() => _skill.route == 0 ? Route() : ReallyApart > 25f ? new[] { D | J, K } : new[] { J, D | J, K };

    private IEnumerable<int> Guard(int frames)
    {
        for (int i = 0; i < frames && Free; i++) yield return B | (_s.y > 6f ? 0 : D);
    }

    /// <summary>Something he has seen that needs an answer now, or null.</summary>
    private IEnumerable<int> Answer()
    {
        // He attacks: into the guard, until it is over.
        if (_s.state == "Attack" && _s.id != _decidedOn)
        {
            _decidedOn = _s.id;
            _willBlock = Apart < 75f && Chance(Mathf.Lerp(0.25f, 1f, _skill.guard));
            if (_willBlock) return Until(() => _s.state != "Attack" || _s.id != _decidedOn || Open() && _foe.statesEntered == _s.id && _skill.sense > 0.5f, 40);
        }
        // He missed right in front of him.
        if (_s.state == "Attack" && _s.id != _punished && _s.id == _foe.statesEntered && Open() && Apart < 46f)
        {
            _punished = _s.id;
            if (Chance(_skill.sense)) return Apart < 34f ? Combo(Punish()) : Press(K, 2);
        }
        // A fireball.
        if (_s.fireball && _s.gap < 70f && _s.gap > -10f && Chance(0.35f))
            return Chance(0.35f + _skill.guard * 0.8f) ? Until(() => !_s.fireball, 45) : null;
        // He jumps at him.
        if (_s.y > 8f && Apart < 45f && _s.id != _decidedAir && !Down(_s.state) && _s.state != "Hurt" && _s.state != "HurtAir")
        {
            _decidedAir = _s.id;
            if (Chance(_skill.sense)) return Ready(_uppercut) && Apart < 32f ? Uppercut(Bar(_uppercut.SuperCost)) : Press(D | H, 2);
            if (Chance(_skill.guard)) return Until(() => _s.y <= 1f, 30, low: false);
        }
        return null;
    }

    private IEnumerable<int> Until(Func<bool> over, int most, bool low = true)
    {
        for (int i = 0; i < most && Free && !over(); i++) yield return B | (low && _s.y <= 6f ? D : 0);
    }

    /// <summary>Between two actions: in his guard, walking, or just standing there.</summary>
    private IEnumerable<int> Stance(int frames)
    {
        int walk = Apart < 70f && Chance(_skill.guard) ? B | D : Chance(0.5f) ? F : Chance(0.3f) ? B : 0;
        for (int i = 0; i < frames && Free; i++)
        {
            yield return walk;
            IEnumerable<int> answer = Free ? Answer() : null;
            if (answer == null) continue;
            foreach (int keys in answer) yield return keys;
            yield break;
        }
    }

    // ---------------------------------------------------------------- His moves

    private IEnumerable<int> Press(int keys, int frames = 3)
    {
        for (int i = 0; i < frames; i++) yield return keys;
        yield return 0;
    }

    private IEnumerable<int> Walk(int keys, int frames)
    {
        for (int i = 0; i < frames && Free; i++) yield return keys;
    }

    private IEnumerable<int> Meaty(bool strike)
    {
        for (int i = 0; i < 70 && Free && Down(_s.state) && _s.state != "WakeUp"; i++) yield return ReallyApart > 27f ? F : D | B;
        if (!Free) yield break;
        for (int i = Mathf.Max(0, 13 - _skill.reaction); i > 0; i--) yield return D | B;
        if (strike) { foreach (int keys in Combo(Punish())) yield return keys; yield break; }
        for (int i = 0; i < 8; i++) yield return D | B;
        foreach (int keys in Press(I, 2)) yield return keys;
    }

    /// <summary>Just out of his reach, until he misses.</summary>
    private IEnumerable<int> Space(int frames)
    {
        for (int i = 0; i < frames && Free; i++)
        {
            IEnumerable<int> answer = Answer();
            if (answer != null) { foreach (int keys in answer) yield return keys; yield break; }
            float apart = Apart;
            yield return apart < 44f ? B : apart > 56f ? F : D | B;
        }
    }

    /// <summary>A double tap towards or away from him.</summary>
    private IEnumerable<int> Dash(int side)
    {
        bool works = Chance(Mathf.Lerp(0.6f, 1f, _skill.motion));
        yield return 0;
        yield return side; yield return side;
        if (works) { yield return 0; yield return 0; yield return side; yield return side; }
        for (int i = 0; i < 30 && _me.state == "Dash"; i++) yield return 0;
    }

    /// <summary>Chains the next button while the last one still touches him: at the right moment, or not at all.</summary>
    private IEnumerable<int> Combo(int[] route = null, bool confirmed = false)
    {
        route ??= Route();
        for (int i = 0; i < route.Length; i++)
        {
            if (i > 0 && !Chance(_skill.chain)) yield break;
            foreach (int keys in Press(route[i], 2)) yield return keys;
            if (i == route.Length - 1) break;
            bool touched = false;
            for (int wait = 0; wait < 26; wait++)
            {
                touched = _me.state == "Attack" && _me.canChainAttack;
                if (touched || _me.state != "Attack" && wait > 6) break;
                yield return 0;
            }
            if (!touched) yield break;
            // A good player sees that it is blocked and stops, or opens him up.
            if (i >= 1 && Guarding(_foe.state) && Chance(_skill.sense)) yield break;
            for (int late = Between(0, 3); late > 0; late--) yield return 0;
        }
    }

    private int[] Route()
    {
        double r = _random.NextDouble();
        switch (_skill.route)
        {
            case 0: return r < 0.3 ? new[] { J } : r < 0.55 ? new[] { J, K } : r < 0.75 ? new[] { K } : r < 0.9 ? new[] { H } : new[] { J, H };
            case 1: return r < 0.3 ? new[] { J, K } : r < 0.55 ? new[] { D | J, K } : r < 0.75 ? new[] { J, D | J, K } : r < 0.9 ? new[] { D | K } : new[] { H };
            default: return ReallyApart > 25f ? (r < 0.75 ? new[] { D | J, K } : new[] { K }) : r < 0.75 ? new[] { J, D | J, K } : new[] { D | J, K };
        }
    }

    private IEnumerable<int> Uppercut(bool super)
    {
        if (!Chance(_skill.motion)) { foreach (int keys in Press(D | H, 2)) yield return keys; yield break; }
        yield return D; yield return D;
        yield return D | F;
        yield return F; yield return F;
        yield return F | (super ? O : H); yield return F | (super ? O : H);
        yield return 0;
    }

    private IEnumerable<int> Throw_(int button)
    {
        if (!Chance(_skill.motion)) { foreach (int keys in Press(D | button, 2)) yield return keys; yield break; }
        yield return D; yield return D;
        yield return D | B; yield return D | B;
        yield return B; yield return B;
        yield return B | button; yield return B | button;
        yield return 0;
    }

    private IEnumerable<int> JumpIn()
    {
        foreach (int keys in Press(F | U, 4)) yield return keys;
        for (int i = 0; i < 40 && !Free; i++)
        {
            bool falling = (float)_me.velocity.y < 0f && _me.position.y > DemonicsPhysics.GROUND_POINT;
            if (falling && ReallyApart < 40f)
            {
                foreach (int keys in Press(Chance(0.5f) ? H : K, 2)) yield return keys;
                break;
            }
            yield return 0;
        }
        for (int i = 0; i < 30 && !Free; i++) yield return 0;
        if (Free && ReallyApart < 40f && Chance(_skill.chain)) foreach (int keys in Combo()) yield return keys;
    }

    // ---------------------------------------------------------------- What he does when it is up to him

    private IEnumerable<int> Act()
    {
        IEnumerable<int> ai = AiButton();
        if (ai != null) return ai;
        float apart = Apart;
        double r = _random.NextDouble();
        switch (_skill.only)
        {
            case "kicks": return apart > 58f ? Walk(F, 8) : Press(K, 2);
            case "lows": return apart > 34f ? Walk(F, 6) : Combo(new[] { D | J, K });
            case "fireballs":
                if (apart < 45f) return r < 0.4 && Ready(_uppercut) ? Uppercut(Bar(_uppercut.SuperCost)) : r < 0.8 ? Dash(B) : Guard(12);
                return Ready(_fireball) ? Throw_(Bar(500) ? O : apart > 130f ? H : K) : Walk(apart < 120f ? B : D | B, 10);
            case "jumps": return apart > 90f ? Walk(F, 10) : JumpIn();
            case "throws": return apart > 26f ? (r < 0.3 && apart > 60f ? Dash(F) : Walk(F, 6)) : Press(I, 2);
            case "defence": return apart > 40f ? Walk(F, 6) : Guard(30);
            case "uppercuts": return apart > 26f ? Walk(F, 6) : Ready(_uppercut) ? Uppercut(Bar(_uppercut.SuperCost)) : Guard(10);
        }
        if (Down(_s.state))
        {
            // He waits next to him for him to get up, or goes there.
            if (apart > 45f) return r < 0.25 && Ready(_fireball) && apart > 80f ? Throw_(H) : r < 0.7 ? Dash(F) : Walk(F, 14);
            // A good one hits him in the moment he stands, or throws him.
            if (Chance(_skill.sense)) return Meaty(r < 0.72);
            return r < 0.35 ? Guard(Between(8, 20)) : r < 0.55 ? Walk(B, 10) : r < 0.8 ? Then(Walk(0, Between(6, 16)), Combo()) : Then(Walk(0, 8), Press(I, 2));
        }
        if (apart > 90f)
        {
            if (r < 0.34 && Ready(_fireball)) return Throw_(Bar(1500) && Chance(_skill.sense) ? O : r < 0.2 ? H : K);
            return r < 0.6 ? Walk(F, Between(14, 34)) : r < 0.82 ? Dash(F) : r < 0.9 ? JumpIn() : Walk(0, Between(8, 20));
        }
        if (apart > 45f)
        {
            if (_skill.route > 0 && Chance(_skill.sense * 0.55f)) return Space(Between(10, 40));
            if (r < 0.14 && Ready(_fireball)) return Throw_(r < 0.07 ? K : J);
            if (r < 0.24) return apart < 58f || Chance(1f - _skill.sense) ? Press(K, 2) : Walk(F, 6);
            if (r < 0.31) return Press(F | K, 2);
            if (r < 0.55) return Then(Dash(F), Combo());
            if (r < 0.75) return Then(Walk(F, Between(8, 18)), Combo());
            if (r < 0.87) return JumpIn();
            return Guard(Between(8, 20));
        }
        // Close.
        if (FoeGuardsALot && Chance(_skill.sense))
        {
            if (r < 0.45) return apart > 26f ? Then(Walk(F, 6), Press(I, 2)) : Press(I, 2);
            if (r < 0.65) return Press(F | K, 2);
            if (r < 0.8 && _me.health > 2000) return Press(H, 2);
        }
        // Whoever is good lets him come, blocks and hits back.
        if (_skill.route > 0 && Chance(_skill.guard * Patience)) return Guard(Between(12, 30));
        if (_skill.route > 0 && apart < 28f && Ready(_uppercut) && Bar(_uppercut.SuperCost) && r < 0.12) return Uppercut(true);
        if (r < 0.62) return Combo();
        if (r < 0.7) return Press(I, 2);
        if (r < 0.76) return Press(F | K, 2);
        if (r < 0.82) return Press(D | K, 2);
        if (r < 0.9) return Walk(B, Between(6, 16));
        return Guard(Between(6, 18));
    }

    // ---------------------------------------------------------------- The AI button

    [Serializable] private class TruckLook { public TruckMove _move; }
    private int _truckDamage;
    private int TruckDamage
    {
        get
        {
            if (_truckDamage == 0) _truckDamage = Mathf.RoundToInt(_foe.playerStats.maxHealth * JsonUtility.FromJson<TruckLook>(JsonUtility.ToJson(_truck))._move.damage);
            return _truckDamage;
        }
    }

    private int Cost(HealthPower power) => power.CostFor(_me);

    /// <summary>
    /// He presses it only if he keeps enough health for it to be worth it. A weak player judges that badly.
    /// </summary>
    private bool Worth(HealthPower power, int gain)
    {
        if (!Ready(power) || !power.CanPay(_me)) return false;
        int cost = Cost(power), left = _me.health - cost;
        if (_foe.health <= gain && _s.health <= gain) return true; // it wins the round
        if (Chance((1f - _skill.sense) * 0.35f)) return true;
        return left >= 700 && cost <= Mathf.Max(gain * 1.35f, _me.health * 0.12f);
    }

    private IEnumerable<int> AiButton()
    {
        switch (_ai)
        {
            case "never": return null;
            case "mash":
                if (!Chance(0.85f)) return null;
                double r = _random.NextDouble();
                return Then(Harpooned(r < 0.4 ? F : r < 0.75 ? 0 : B), Mash());
            case "harpoon": return HarpoonFits(0.95f) ? Harpoon() : null;
            case "vines": return VinesFit(0.95f) ? Vines() : null;
            case "truck": return Ready(_truck) && _truck.CanPay(_me) && Chance(0.7f) && !Down(_s.state) && Apart > 40f ? Truck() : null;
        }
        // smart: the one that fits what he sees.
        float sense = _skill.sense;
        if (TruckFits(sense)) return Truck();
        if (HarpoonFits(sense) && Worth(_harpoon, 1300)) return Harpoon();
        if (VinesFit(sense) && Worth(_vines, 1500)) return Vines();
        return null;
    }

    private IEnumerable<int> Mash()
    {
        // Again and again, whatever it does.
        for (int i = 0; i < 3; i++)
        {
            double r = _random.NextDouble();
            foreach (int keys in Harpooned(r < 0.4 ? F : r < 0.75 ? 0 : B)) yield return keys;
            for (int wait = Between(4, 14); wait > 0; wait--) yield return 0;
        }
    }

    /// <summary>He goes through his block and reaches far, but needs time: not in front of somebody who attacks.</summary>
    private bool HarpoonFits(float sense)
    {
        if (!Ready(_harpoon) || _foe.hookGuard > 0 || !_harpoon.CanPay(_me)) return false;
        bool ground = _s.y <= 2f && _s.state is "Idle" or "Walk" or "Crouch" or "Run" or "Block" or "BlockLow";
        if (!ground) return false;
        float apart = Apart;
        if (Guarding(_s.state) && apart > 26f || FoeGuardsALot && apart > 40f) return Chance(sense);
        return apart > 60f && apart < 185f && Chance(sense * 0.4f);
    }

    /// <summary>Under somebody who is busy: he can't block them then.</summary>
    private bool VinesFit(float sense)
    {
        if (!Ready(_vines) || _foe.vineGuard > 0 || !_vines.CanPay(_me)) return false;
        float apart = Apart;
        bool busy = _s.state is "Attack" or "Dash" or "PreJump" or "Fall" or "Grab" or "JumpForward";
        if (busy && apart > 38f && _s.y < 20f) return Chance(sense * 0.8f);
        return _s.state is "Walk" or "Idle" && !FoeGuardsALot && apart > 55f && Chance(sense * 0.15f);
    }

    /// <summary>It is slow: only on somebody who can't get away, or who is nearly beaten.</summary>
    private bool TruckFits(float sense)
    {
        if (!Ready(_truck) || !_truck.CanPay(_me)) return false;
        int gain = TruckDamage;
        if (_s.state is "HardKnockdown" or "SoftKnockdown" && Apart > 20f) return Worth(_truck, gain) && Chance(sense * 0.45f);
        return _s.health <= gain && Apart > 60f && _s.y <= 2f && Worth(_truck, gain) && Chance(sense * 0.3f);
    }

    /// <summary>The button with a direction (0 = none).</summary>
    private IEnumerable<int> Harpooned(int side)
    {
        if (side == 0) { yield return 0; yield return 0; }
        else { yield return side; yield return side; }
        yield return side | M; yield return side | M; yield return side | M;
        yield return 0;
    }

    private IEnumerable<int> Harpoon()
    {
        foreach (int keys in Harpooned(F)) yield return keys;
        for (int i = 0; i < 100 && _me.state == HarpoonState.Name; i++) yield return 0;
        if (_foe.state == HookedState.Name) foreach (int keys in FollowUp(_foe.state)) yield return keys;
    }

    private IEnumerable<int> Vines()
    {
        foreach (int keys in Harpooned(0)) yield return keys;
        for (int i = 0; i < 60 && _me.state == VinesState.Name || i < 8 && Free; i++) yield return 0;
        if (_foe.state == RootedState.Name) foreach (int keys in FollowUp(_foe.state)) yield return keys;
    }

    private IEnumerable<int> Truck()
    {
        foreach (int keys in Harpooned(B)) yield return keys;
        for (int i = 0; i < 60 && _me.state == TruckState.Name; i++) yield return 0;
    }

    /// <summary>He is held: the truck if it is worth it, otherwise as many hits as he can.</summary>
    private IEnumerable<int> FollowUp(string held)
    {
        for (int i = Between(1, Mathf.Max(2, _skill.reaction / 3)); i > 0; i--) yield return 0;
        int full = TruckDamage;
        bool all = _ai == "smart";
        if (held == HookedState.Name && all && Ready(_vines) && _foe.vineGuard <= 0 && Ready(_truck)
            && _me.health - Cost(_vines) - Cost(_truck) > 1200 && Cost(_vines) + Cost(_truck) < full * 1.35f && Chance(_skill.sense * 0.6f))
        {
            foreach (int keys in Vines()) yield return keys;
            yield break;
        }
        if (held == RootedState.Name && all && Worth(_truck, full) && Chance(Mathf.Lerp(0.5f, 1f, _skill.sense)))
        {
            foreach (int keys in Truck()) yield return keys;
            yield break;
        }
        // Up to him first.
        if (ReallyApart > 60f) foreach (int keys in Dash(F)) yield return keys;
        for (int i = 0; i < 50 && Free && ReallyApart > (_skill.route == 0 ? 29f : 24f) && Held(_foe.state); i++) yield return F;
        if (!Held(_foe.state)) yield break;
        if (Bar(_uppercut.SuperCost) && Ready(_uppercut) && ReallyApart < 27f && Chance(_skill.sense)) { foreach (int keys in Uppercut(true)) yield return keys; yield break; }
        if (_skill.route == 0) { foreach (int keys in Combo()) yield return keys; yield break; }
        foreach (int keys in Combo(Punish())) yield return keys;
    }
}
