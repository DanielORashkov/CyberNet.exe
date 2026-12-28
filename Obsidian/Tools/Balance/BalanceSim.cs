// Only for trial builds in the working copy: plays whole fights by itself, to measure the balance. Never in the project.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

/// <summary>What one run of fights is: which opponent, how good the player is, and how he uses the AI button.</summary>
[Serializable] public class SimRun { public int level = 1; public string skill = "average"; public string ai = "never"; public int fights = 1; }

[Serializable]
public class SimConfig
{
    public string name = "";
    public List<SimRun> runs = new List<SimRun>();
    /// <summary>Json laid over the assets and the levels: only what is in it changes.</summary>
    public string harpoon = "", vines = "", truck = "", first = "", second = "";
    public int dump, trace;
    /// <summary>Component types to switch off (drawing only), separated by commas.</summary>
    public string off = "";
    public float patience = 0.75f;
}

[Serializable]
public class SimRound
{
    public bool won, draw, timeout;
    public float seconds;
    public int myHealth, foeHealth, lowest, comboMe, comboFoe, comboDamageMe, comboDamageFoe, comboFramesMe, comboFramesFoe;
    /// <summary>He was down to 3000 or less while the opponent still had 2000 more.</summary>
    public bool behind;
}

[Serializable]
public class SimFight
{
    public string config, skill, ai;
    public int level, seed;
    public bool won, stuck;
    public float seconds;
    public int dealt, taken, aiSpent, armorSpent;
    public int harpoons, harpoonHits, vines, vineHits, vineBlocks, trucks, truckHits, truckBlocks, refused;
    public int aiDealt; // by the attacks themselves
    public int afterAi; // in combos that they opened, with their own damage
    public int normals, uppercuts, fireballs, throws, hitsTaken, blocks, foeBlocks;
    public string from = "", by = "";
    public List<SimRound> rounds = new List<SimRound>();
}

public class BalanceSim : MonoBehaviour
{
    private static string _configPath, _outPath;
    private static int _seed = 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "-sim") _configPath = args[i + 1];
            if (args[i] == "-out") _outPath = args[i + 1];
            if (args[i] == "-seed") _seed = int.Parse(args[i + 1]);
        }
        if (_configPath == null) return;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Application.runInBackground = true;
        for (int i = InputSystem.devices.Count - 1; i >= 0; i--) InputSystem.RemoveDevice(InputSystem.devices[i]);
        PlatformerLevel.SkipToBattle = true;
        var sim = new GameObject("BalanceSim");
        DontDestroyOnLoad(sim);
        sim.AddComponent<BalanceSim>();
    }

    private SimConfig _config;
    private Keyboard _keyboard;
    private int _run, _fight;
    private SimFight _now;
    private SimPlayer _brain;
    private PowerUser _user;
    private PlayerNetwork _me, _foe;
    private Phase _phase = Phase.Load;
    private int _frames, _livesMe, _livesFoe, _roundFrames, _healthMe, _healthFoe, _stuckFrames;
    private bool _inRound, _over, _overWon, _applied;
    private SimRound _round;
    private readonly HashSet<ScriptableObject> _changed = new HashSet<ScriptableObject>();
    private string _before = "";
    private readonly Dictionary<string, int> _by = new Dictionary<string, int>();
    private readonly Dictionary<string, int> _from = new Dictionary<string, int>();
    private float _startedAt, _loadStart, _loading;
    private long _allFrames;
    private bool _aiCombo;
    private int _comboDamageMe, _comboDamageFoe, _comboFramesMe, _comboFramesFoe;

    private enum Phase { Load, WaitForFight, Fight }

    private void Awake()
    {
        _config = JsonUtility.FromJson<SimConfig>(File.ReadAllText(_configPath));
        SimPlayer.Patience = _config.patience;
        _keyboard = InputSystem.AddDevice<Keyboard>("SimKeyboard");
        _keyboard.MakeCurrent();
        AudioListener.volume = 0f;
        _startedAt = Time.realtimeSinceStartup;
        SharedGame.GameManager.AfterFrame += AfterFightFrame;
    }

    private void Update()
    {
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        Time.captureDeltaTime = 1f / 60f;
        _allFrames++;
        switch (_phase)
        {
            case Phase.Load:
                _loadStart = Time.realtimeSinceStartup;
                if (_run >= _config.runs.Count) { Quit(); return; }
                Hold(0, false);
                GameplayManager.MatchOverOverride = null;
                PlatformerLevel.PlayFromTheStart();
                PlatformerLevel.SkipToBattle = true;
                SceneManager.LoadScene("FightSpace");
                _user = null;
                _applied = false;
                _frames = 0;
                _phase = Phase.WaitForFight;
                break;
            case Phase.WaitForFight: WaitForFight(); break;
            case Phase.Fight: Fight(); break;
        }
    }

    private void WaitForFight()
    {
        _frames++;
        if (_frames < 3) return;
        if (_user == null) _user = PowerUser.Of(playerOne: true);
        if (_user == null || GameplayManager.Instance == null) { if (_frames > 20000) Fail("the fight never loaded"); return; }
        if (!_applied) Apply();
        if (GameplayManager.Instance.IsDialogueRunning) GameplayManager.Instance.SkipIntro();
        if (_user.CanAct() && GameSimulation.Run) { Begin(); return; }
        if (GameplayManager.Instance.HasGameStarted && !GameSimulation._introPlayed && GameSimulation.IntroFrame > 1) GameSimulation.IntroFrame = 1;
        if (_frames > 20000) Fail("the fight never started");
    }

    /// <summary>The values to try, and the opponent of this run.</summary>
    private void Apply()
    {
        CpuController cpu = FindAnyObjectByType<CpuController>();
        BotAbilities abilities = FindAnyObjectByType<BotAbilities>();
        CpuController[] all = FindObjectsByType<CpuController>(FindObjectsSortMode.None);
        foreach (CpuController c in all) if (c.TryGetComponent(out BotAbilities a)) { cpu = c; abilities = a; }
        if (cpu == null || abilities == null) return;
        _applied = true;
        // Nobody looks: no menus, bars or cameras to draw. Nothing in the fight reads them.
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) canvas.enabled = false;
        foreach (Camera camera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) camera.enabled = false;
        foreach (AudioSource sound in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { sound.Stop(); sound.mute = true; }
        if (_config.off != "")
        {
            var off = new HashSet<string>(_config.off.Split(','));
            foreach (Component c in FindObjectsByType<Component>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!off.Contains(c.GetType().Name)) continue;
                if (c is Behaviour b) b.enabled = false;
                else if (c is Renderer r) r.enabled = false;
            }
        }
        if (_config.dump > 0 && _run == 0 && _fight == 0)
        {
            var count = new SortedDictionary<string, int>();
            foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (b.isActiveAndEnabled) count[b.GetType().Name] = (count.TryGetValue(b.GetType().Name, out int n) ? n : 0) + 1;
            var line = new StringBuilder();
            foreach (var pair in count) line.Append(pair.Key).Append(' ').Append(pair.Value).Append(", ");
            Debug.Log("[Types] " + line);
        }
        foreach (PowerItem item in _user.Inventory.Items)
        {
            string json = item is HarpoonPower ? _config.harpoon : item is VinePower ? _config.vines : item is TruckPower ? _config.truck : "";
            if (string.IsNullOrEmpty(json) || !_changed.Add(item)) continue;
            JsonUtility.FromJsonOverwrite(json, item);
            Debug.Log($"[Sim] {item.name}: {JsonUtility.ToJson(item)}");
        }
        SimRun run = _config.runs[_run];
        BotLevel level = run.level == 1 ? BotLevel.First : BotLevel.Second;
        string change = run.level == 1 ? _config.first : _config.second;
        if (!string.IsNullOrEmpty(change)) JsonUtility.FromJsonOverwrite(change, level);
        level.Apply(cpu, abilities);
        if (_fight == 0) Debug.Log($"[Sim] level {run.level}: {JsonUtility.ToJson(level)}");
        if (_config.dump > 0 && _run == 0 && _fight == 0) Dump();
    }

    private void Begin()
    {
        SimRun run = _config.runs[_run];
        _me = GameSimulation._players[0];
        _foe = GameSimulation._players[1];
        if (_me.isAi) { Fail("player 1 is not on the keyboard"); return; }
        int seed = _seed * 100000 + _run * 1000 + _fight;
        UnityEngine.Random.InitState(seed);
        _now = new SimFight { config = _config.name, skill = run.skill, ai = run.ai, level = run.level, seed = seed };
        _brain = new SimPlayer(_user, _me, _foe, SimSkill.Named(run.skill), run.ai, seed);
        _user.OnPowerUsed += Used;
        _user.OnPowerRefused += (item, why) => _now.refused++;
        GameplayManager.MatchOverOverride = won => { _over = true; _overWon = won; return true; };
        _over = _inRound = false;
        _livesMe = GameplayManager.Instance.PlayerOne.Lives;
        _livesFoe = GameplayManager.Instance.PlayerTwo.Lives;
        _from.Clear(); _by.Clear();
        _stuckFrames = 0;
        _phase = Phase.Fight;
        _loading += Time.realtimeSinceStartup - _loadStart;
        StartRound();
    }

    private void StartRound()
    {
        _round = new SimRound();
        _inRound = true;
        _roundFrames = 0;
        _healthMe = _round.lowest = _me.health;
        _healthFoe = _foe.health;
        _aiCombo = false;
        _comboDamageMe = _comboDamageFoe = _comboFramesMe = _comboFramesFoe = 0;
        _seenHarpoon = _me.harpoon; _seenVines = _me.vines; _seenTruck = _me.truck;
        _brain.NewRound();
    }

    private void Used(PowerItem item, AttackButton button)
    {
        if (!_inRound) return;
        if (item is HealthPower)
        {
            _now.aiSpent += Mathf.Max(0, _healthMe - _me.health);
            _healthMe = _me.health;
            if (item is HarpoonPower) _now.harpoons++;
            if (item is VinePower) _now.vines++;
            if (item is TruckPower) _now.trucks++;
        }
        else if (item is UppercutPower) _now.uppercuts++;
        else _now.fireballs++;
    }

    private HarpoonThrow _seenHarpoon;
    private VineTrap _seenVines;
    private TruckDrop _seenTruck;
    private string _lastMe = "", _lastFoe = "";
    private int _lastMeEntered, _lastFoeEntered;

    /// <summary>After every fight frame: who lost how much, and why.</summary>
    private void AfterFightFrame()
    {
        if (_phase != Phase.Fight || !_inRound) return;
        _roundFrames++;
        if (_config.trace > 0 && (_me.statesEntered != _lastMeEntered || _foe.statesEntered != _lastFoeEntered))
            Debug.Log($"[T] {_roundFrames} {_me.state}{(_me.state == "Attack" ? _me.attackNetwork.name : "")} {_me.health} | {_foe.state}{(_foe.state == "Attack" ? _foe.attackNetwork.name : "")} {_foe.health} @{Mathf.Abs((float)(_me.position.x - _foe.position.x)):0} c{_foe.combo}/{_me.combo}");
        if (_me.statesEntered != _lastMeEntered)
        {
            if (_me.state is "Block" or "BlockLow" or "BlockAir") _now.blocks++;
            if (_me.state is "Hurt" or "HurtAir" or "Airborne" or "Grabbed") _now.hitsTaken++;
            if (_me.state == "Attack") _now.normals++;
            if (_me.state == "Throw") _now.throws++;
            _lastMeEntered = _me.statesEntered;
        }
        if (_foe.statesEntered != _lastFoeEntered)
        {
            if (_foe.state is "Block" or "BlockLow" or "BlockAir") _now.foeBlocks++;
            _lastFoeEntered = _foe.statesEntered;
        }
        if (_me.harpoon != _seenHarpoon && _me.harpoon != null && _me.harpoon.phase == HarpoonPhase.Pulling) { _seenHarpoon = _me.harpoon; _now.harpoonHits++; _aiCombo = true; }
        if (_me.vines != _seenVines && _me.vines != null && _me.vines.phase != VinePhase.Growing)
        {
            _seenVines = _me.vines;
            if (_me.vines.phase == VinePhase.Holding) { _now.vineHits++; _aiCombo = true; }
            if (_me.vines.phase == VinePhase.Blocked) _now.vineBlocks++;
        }

        int lostFoe = _healthFoe - _foe.health, lostMe = _healthMe - _me.health;
        if (lostFoe > 0)
        {
            bool own = _foe.state == "Attack" && _foe.attackNetwork.guardBreak && lostFoe == 350;
            string by = own ? "his own armor" : _foe.attackHurtNetwork.name;
            if (_foe.state is "Block" or "BlockLow" or "BlockAir") by += " blocked";
            if (!own)
            {
                _now.dealt += lostFoe;
                _comboDamageMe += lostFoe;
                if (_foe.attackHurtNetwork.name == "Truck") { if (by.EndsWith("blocked")) _now.truckBlocks++; else { _now.truckHits++; _aiCombo = true; } _now.aiDealt += lostFoe; }
                else if (_foe.state == HookedState.Name) _now.aiDealt += lostFoe;
                if (_aiCombo) _now.afterAi += lostFoe;
            }
            _from[by] = (_from.TryGetValue(by, out int was) ? was : 0) + lostFoe;
        }
        if (lostMe > 0)
        {
            if (_me.state == "Attack" && _me.attackNetwork.guardBreak && lostMe == 350) _now.armorSpent += lostMe;
            else
            {
                _now.taken += lostMe; _comboDamageFoe += lostMe;
                string by = _me.attackHurtNetwork.name + " while " + _before;
                _by[by] = (_by.TryGetValue(by, out int was) ? was : 0) + lostMe;
            }
        }
        _before = _me.state == "Attack" ? "attacking" : _me.state is "Hurt" or "HurtAir" or "Airborne" ? (_before is "attacking" or "walking" or "M" or "jumping" or "dashing" ? _before : "hurt") : _me.state is "Walk" or "Idle" or "Crouch" ? "walking" : _me.state is "Dash" ? "dashing" : CastState.IsMAttack(_me.state) ? "M" : _me.state is "Jump" or "JumpForward" or "Fall" or "PreJump" ? "jumping" : _me.state;
        _healthMe = _me.health;
        _healthFoe = _foe.health;
        _round.lowest = Mathf.Min(_round.lowest, _me.health);
        if (_me.health > 0 && _me.health <= 3000 && _foe.health >= _me.health + 2000) _round.behind = true;

        bool foeHeld = _foe.combo > 0 || _foe.state is "Hooked" or "Rooted" or "Hurt" or "HurtAir" or "Airborne" or "Grabbed";
        bool meHeld = _me.combo > 0 || _me.state is "Hurt" or "HurtAir" or "Airborne" or "Grabbed";
        _comboFramesMe = foeHeld ? _comboFramesMe + 1 : 0;
        _comboFramesFoe = meHeld ? _comboFramesFoe + 1 : 0;
        if (!foeHeld) { _comboDamageMe = 0; if (_foe.state is not ("HardKnockdown" or "SoftKnockdown" or "WakeUp")) _aiCombo = false; }
        if (!meHeld) _comboDamageFoe = 0;
        _round.comboMe = Mathf.Max(_round.comboMe, _foe.combo);
        _round.comboFoe = Mathf.Max(_round.comboFoe, _me.combo);
        _round.comboDamageMe = Mathf.Max(_round.comboDamageMe, _comboDamageMe);
        _round.comboDamageFoe = Mathf.Max(_round.comboDamageFoe, _comboDamageFoe);
        _round.comboFramesMe = Mathf.Max(_round.comboFramesMe, _comboFramesMe);
        _round.comboFramesFoe = Mathf.Max(_round.comboFramesFoe, _comboFramesFoe);

        if (!GameSimulation.Run || !GameplayManager.Instance.HasGameStarted)
        {
            _inRound = false;
            _round.seconds = _roundFrames / 60f;
            _round.myHealth = _me.health;
            _round.foeHealth = _foe.health;
            _round.timeout = _me.health > 0 && _foe.health > 0;
            _now.seconds += _round.seconds;
        }
    }

    private void Fight()
    {
        _stuckFrames++;
        if (_inRound)
        {
            _stuckFrames = 0;
            _brain.Look();
            Hold(_brain.Think(), _me.flip > 0);
            if (_roundFrames > 60 * 130) { _now.stuck = true; End(); }
            return;
        }
        Hold(0, true);
        SkipWaiting();
        Player one = GameplayManager.Instance.PlayerOne, two = GameplayManager.Instance.PlayerTwo;
        if (_round != null && (one.Lives != _livesMe || two.Lives != _livesFoe))
        {
            _round.won = two.Lives < _livesFoe && one.Lives == _livesMe;
            _round.draw = two.Lives < _livesFoe && one.Lives < _livesMe;
            _livesMe = one.Lives;
            _livesFoe = two.Lives;
            _now.rounds.Add(_round);
            _round = null;
        }
        if (_over) { _now.won = _overWon; End(); return; }
        if (_round == null && GameSimulation.Run && GameplayManager.Instance.HasGameStarted && _user.CanAct() && _me.health > 0) StartRound();
        if (_stuckFrames > 6000) { _now.stuck = true; End(); }
    }

    private static readonly System.Reflection.FieldInfo[] Waits = Array.ConvertAll(new[] { "_roundOverSecondFrame", "_roundOverThirdFrame", "_roundOverFourthFrame" },
        n => typeof(GameplayManager).GetField(n, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic));
    /// <summary>"KO", "WINNER"... stay on the screen for six seconds: here only for a moment.</summary>
    private static void SkipWaiting()
    {
        foreach (var wait in Waits)
            if (wait != null && (int)wait.GetValue(GameplayManager.Instance) > 5) wait.SetValue(GameplayManager.Instance, 5);
    }

    private void End()
    {
        var from = new StringBuilder();
        foreach (var pair in _from) from.Append(pair.Key).Append('=').Append(pair.Value).Append(';');
        _now.from = from.ToString();
        from.Clear();
        foreach (var pair in _by) from.Append(pair.Key).Append('=').Append(pair.Value).Append(';');
        _now.by = from.ToString();
        File.AppendAllText(_outPath, JsonUtility.ToJson(_now) + "\n");
        _phase = Phase.Load;
        if (++_fight >= _config.runs[_run].fights) { _fight = 0; _run++; }
    }

    private void Fail(string why)
    {
        Debug.LogError($"[Sim] {why}: {_me?.state}");
        File.AppendAllText(_outPath, "{\"error\":\"" + why + "\"}\n");
        Application.Quit(2);
        _phase = Phase.Load;
        _run = int.MaxValue / 2;
    }

    private void Quit()
    {
        float seconds = Time.realtimeSinceStartup - _startedAt;
        Debug.Log($"[Sim] done: {_allFrames} frames in {seconds:0.0} s = {_allFrames / seconds:0} a second, {_loading:0.0} s of it loading");
        SharedGame.GameManager.AfterFrame -= AfterFightFrame;
        Application.Quit(0);
        enabled = false;
    }

    private int _held = -1;
    private void Hold(int keys, bool facingRight)
    {
        int direct = keys & ~(SimPlayer.F | SimPlayer.B);
        if ((keys & SimPlayer.F) != 0) direct |= facingRight ? 1 << 20 : 1 << 21;
        if ((keys & SimPlayer.B) != 0) direct |= facingRight ? 1 << 21 : 1 << 20;
        if (direct == _held) return;
        _held = direct;
        var state = new KeyboardState();
        void Press(int bit, Key key) { if ((direct & bit) != 0) state.Press(key); }
        Press(1 << 20, Key.D); Press(1 << 21, Key.A);
        Press(SimPlayer.U, Key.W); Press(SimPlayer.D, Key.S);
        Press(SimPlayer.J, Key.J); Press(SimPlayer.K, Key.K); Press(SimPlayer.H, Key.L);
        Press(SimPlayer.I, Key.I); Press(SimPlayer.O, Key.O); Press(SimPlayer.P, Key.P); Press(SimPlayer.M, Key.M);
        InputSystem.QueueStateEvent(_keyboard, state);
    }

    /// <summary>The frame data of every attack, once.</summary>
    private void Dump()
    {
        for (int p = 0; p < 2; p++)
        {
            PlayerNetwork who = GameSimulation._players[p];
            foreach (AnimationCelsGroup group in who.playerStats._animation.animationCelsGroup)
            {
                int start = -1, active = 0, total = 0;
                float reach = 0f, low = 999f, high = -999f;
                foreach (AnimationCel cel in group.animationCel)
                {
                    if (cel.hitboxes != null && cel.hitboxes.Count > 0)
                    {
                        if (start < 0) start = total;
                        active += cel.frames;
                        foreach (AnimationBox box in cel.hitboxes)
                        {
                            reach = Mathf.Max(reach, box.offset.x + box.size.x / 2f);
                            low = Mathf.Min(low, box.offset.y - box.size.y / 2f);
                            high = Mathf.Max(high, box.offset.y + box.size.y / 2f);
                        }
                    }
                    total += cel.frames;
                }
                if (start >= 0) Debug.Log($"[Move] P{p + 1} {group.celName}: starts {start}, active {active}, total {total}, reach {reach:0.0}, from {low:0.0} to {high:0.0}");
            }
        }
    }
}
