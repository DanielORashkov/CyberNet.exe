// Only for trial builds in the working copy: lets the test driver look into the game. Never in the project.
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public class Probe : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void ProbeAnswer(string json);
#else
    private static void ProbeAnswer(string json) { }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (Application.absoluteURL.Contains("fight")) PlatformerLevel.SkipToBattle = true;
        var probe = new GameObject("Probe");
        DontDestroyOnLoad(probe);
        probe.AddComponent<Probe>();
    }

    private float _worst, _sum;
    private int _count;
    private bool _freezeCpu;

    // Stops the game in an exact fight frame of the harpoon, for a sharp picture.
    private string _stopAt = "";
    private int _stopFrame;
    private bool _stopped;
    private string _sameAs = "";
    private int _same;
    /// <summary>How many fight frames in a row this has been so.</summary>
    private int Same(string what) { _same = _sameAs == what ? _same + 1 : 0; _sameAs = what; return _same; }

    // Everything that changes for either fighter, with the fight frame, and what the opponent is made to do.
    private readonly StringBuilder _trace = new StringBuilder();
    private string _line = "";
    private int _frame, _rooted, _rootedAir;
    private string _foeDoes = "";
    private int _foeAt, _since;
    private void Trace()
    {
        PlayerNetwork me = GameSimulation._players[0], foe = GameSimulation._players[1];
        _frame++;
        if (foe.state == "Rooted") { if (foe.position.y > DemonicsPhysics.GROUND_POINT) _rootedAir++; else _rooted++; }
        string line = $"{me.state} {foe.state} h{me.health} h{foe.health} {(me.vines != null ? "vines " + me.vines.phase : "")} {(me.truck != null ? "truck " + me.truck.phase + (me.truck.hit ? " hit" : "") : "")} c{foe.combo}";
        if (line == _line) return;
        _line = line;
        _trace.Append($"{_frame}: {line} @{N((float)me.position.x)}/{N((float)foe.position.x)},{N((float)(foe.position.y - DemonicsPhysics.GROUND_POINT))};");
    }
    private void BeforeFrame()
    {
        if (_foeDoes == "" || GameSimulation._players == null || GameSimulation._players[1] == null) return;
        PlayerNetwork me = GameSimulation._players[0], foe = GameSimulation._players[1];
        int away = foe.position.x > me.position.x ? 1 : -1;
        bool casts = me.cast != null && (me.state == "Vines" || me.state == "Truck") || me.truck != null && me.truck.phase == TruckPhase.Falling;
        _since = casts ? _since + 1 : 0;
        switch (_foeDoes)
        {
            case "block": NetworkInput.HoldDirection(false, new Vector2Int(away, 0)); break;
            case "low": NetworkInput.HoldDirection(false, new Vector2Int(away, -1)); break;
            case "dashin": case "dashaway":
                if (_since == _foeAt) NetworkInput.Press(false, (away > 0) == (_foeDoes == "dashaway") ? NetworkInput.DASH_FORWARD_BYTE : NetworkInput.DASH_BACKWARD_BYTE);
                break;
            case "jump": NetworkInput.HoldDirection(false, _since >= _foeAt && _since < _foeAt + 6 ? Vector2Int.up : Vector2Int.zero); break;
            case "mash": // everything he has, block and burst too
                NetworkInput.HoldDirection(false, new Vector2Int(_frame % 20 < 12 ? away : -away, _frame % 7 < 2 ? -1 : 0));
                NetworkInput.TWO_LIGHT_INPUT = _frame % 10 == 0;
                NetworkInput.TWO_HEAVY_INPUT = _frame % 10 == 3;
                NetworkInput.TWO_GRAB_INPUT = _frame % 10 == 5;
                NetworkInput.TWO_SHADOW_INPUT = _frame % 10 == 7;
                if (_frame % 11 == 0) NetworkInput.Press(false, NetworkInput.DASH_FORWARD_BYTE);
                break;
        }
    }
    private void AfterFrame()
    {
        if (GameSimulation._players != null && GameSimulation._players[1] != null) Trace();
        if (_stopAt == "" || _stopped || GameSimulation._players == null) return;
        PlayerNetwork me = GameSimulation._players[0], foe = GameSimulation._players[1];
        bool there = _stopAt == "impact" ? foe.state == "Hooked" && foe.hitstop && GameSimulation.Hitstop <= _stopFrame
            : _stopAt == "hold" ? foe.state == "Hooked" && me.state != "Harpoon" && foe.stunFrames <= _stopFrame
            : _stopAt.StartsWith("vine:") ? me.vines != null && me.vines.phase.ToString() == _stopAt.Substring(5) && Same(_stopAt) >= _stopFrame
            : _stopAt.StartsWith("truck:") ? me.truck != null && me.truck.phase.ToString() == _stopAt.Substring(6) && Same(_stopAt) >= _stopFrame
            : _stopAt.StartsWith("over:") ? me.state == "Idle" && foe.state == _stopAt.Substring(5) && Same(_stopAt) >= _stopFrame
            : _stopAt == "foe" ? foe.state == "Hurt" && foe.combo >= 2
            : me.state == "Harpoon" && me.harpoon.phase.ToString() == _stopAt && !me.hitstop && me.harpoon.frame >= _stopFrame;
        if (!there) return;
        _stopped = true;
        Time.timeScale = 0f;
    }

    private void Update()
    {
        float ms = Time.unscaledDeltaTime * 1000f;
        _worst = Mathf.Max(_worst, ms);
        _sum += ms;
        _count++;
        if (!_freezeCpu) return;
        foreach (CpuController cpu in FindObjectsByType<CpuController>(FindObjectsSortMode.None)) cpu.enabled = false;
    }

    private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "'").Replace("\n", " ") + "\"";

    public void Do(string command)
    {
        string[] words = command.Split(' ');
        PlayerNetwork[] p = GameSimulation._players;
        switch (words[0])
        {
            case "cpu": _freezeCpu = words[1] == "off"; break;
            case "place":
                p[0].position = new DemonVector2((DemonFloat)float.Parse(words[1], CultureInfo.InvariantCulture), DemonicsPhysics.GROUND_POINT);
                p[1].position = new DemonVector2((DemonFloat)float.Parse(words[2], CultureInfo.InvariantCulture), DemonicsPhysics.GROUND_POINT);
                break;
            case "meter": p[0].arcanaGauge = int.Parse(words[1]); break;
            case "burst": p[0].shadowGauge = words[1] == "full" ? GameSimulation.maxShadowGauge : int.Parse(words[1]); break;
            case "health": p[int.Parse(words[1])].health = p[int.Parse(words[1])].healthRecoverable = int.Parse(words[2]); break;
            case "clock": GameSimulation.Timer = GameSimulation._timerMax; break;
            case "timeout": GameplayManager.Instance.RoundOver(true); break;
            case "guard": p[int.Parse(words[1])].hookGuard = p[int.Parse(words[1])].vineGuard = 0; break;
            case "foe": // block | low | dashin n | dashaway n | jump n | mash | free
                NetworkInput.HoldDirection(false, Vector2Int.zero);
                NetworkInput.TWO_LIGHT_INPUT = NetworkInput.TWO_HEAVY_INPUT = NetworkInput.TWO_GRAB_INPUT = NetworkInput.TWO_SHADOW_INPUT = false;
                _foeDoes = words[1] == "free" ? "" : words[1]; _foeAt = words.Length > 2 ? int.Parse(words[2]) : 0; _since = 0; break;
            case "trace": _trace.Clear(); _line = ""; _frame = _rooted = _rootedAir = 0; break;
            case "stopat": // phase, frame: the picture stands still there (until "go")
                _stopAt = words[1] == "never" ? "" : words[1]; _stopFrame = int.Parse(words[2]); break;
            case "go": _stopped = false; _sameAs = ""; Time.timeScale = 1f; break;
            case "fps": _worst = _sum = 0f; _count = 0; break;
        }
    }

    // ---- how the menus get their input
    private static readonly System.Collections.Generic.List<string> _events = new System.Collections.Generic.List<string>();
    private void OnEnable() { UnityEngine.InputSystem.InputSystem.onEvent += Watch; SharedGame.GameManager.AfterFrame += AfterFrame; SharedGame.GameManager.BeforeFrame += BeforeFrame; }
    private void OnDisable() { UnityEngine.InputSystem.InputSystem.onEvent -= Watch; SharedGame.GameManager.AfterFrame -= AfterFrame; SharedGame.GameManager.BeforeFrame -= BeforeFrame; }
    private void Watch(UnityEngine.InputSystem.LowLevel.InputEventPtr e, UnityEngine.InputSystem.InputDevice device)
    {
        if (!(device is UnityEngine.InputSystem.Touchscreen screen)) return;
        string more = "";
        if (e.IsA<UnityEngine.InputSystem.LowLevel.StateEvent>())
        {
            var t = screen.primaryTouch;
            UnityEngine.InputSystem.InputControlExtensions.ReadValueFromEvent(t.touchId, e, out int id);
            UnityEngine.InputSystem.InputControlExtensions.ReadValueFromEvent(t.phase, e, out UnityEngine.InputSystem.TouchPhase phase);
            UnityEngine.InputSystem.InputControlExtensions.ReadValueFromEvent(t.position, e, out Vector2 at);
            bool d = UnityEngine.InputSystem.InputControlExtensions.ReadValueFromEvent(t.displayIndex, e, out int display);
            more = $"id{id} {phase} {at.x:0},{at.y:0} display{(d ? display.ToString() : "?")}";
        }
        _events.Add($"{e.type} {e.sizeInBytes}b dev{device.deviceId} {more}");
        if (_events.Count > 14) _events.RemoveAt(0);
    }
    private static string Devices(IEnumerable<UnityEngine.InputSystem.InputDevice> devices) { string r = ""; foreach (var d in devices) r += d.name + "#" + d.deviceId + " "; return r; }
    // ---- inside the menus' input, frame by frame
    private static readonly List<string> _log = new List<string>();
    private UnityEngine.InputSystem.UI.InputSystemUIInputModule _module;
    private string _lastLine = "";
    private bool _logging;
    private const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
    private static object Get(object o, string name) { if (o == null) return null; var f = o.GetType().GetField(name, Any); if (f != null) return f.GetValue(o); var p = o.GetType().GetProperty(name, Any); return p != null ? p.GetValue(o) : "no " + name; }
    private static void Log(string line) { _log.Add(Time.frameCount + " " + line); if (_log.Count > 90) _log.RemoveAt(0); }
    private class Ears : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler, UnityEngine.EventSystems.IPointerClickHandler
    {
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) => Log("DOWN " + name);
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) => Log("UP " + name);
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => Log("CLICK " + name);
    }
    public void StartLog(string x)
    {
        _logging = true;
        _log.Clear();
        foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (b.GetComponent<Ears>() == null) b.gameObject.AddComponent<Ears>();
        var es = UnityEngine.EventSystems.EventSystem.current;
        _module = es != null ? es.currentInputModule as UnityEngine.InputSystem.UI.InputSystemUIInputModule : null;
        if (_module == null) return;
        void Hear(UnityEngine.InputSystem.InputAction.CallbackContext c) { try { Log($"{c.action.name} {c.phase} {c.control?.path}"); } catch (System.Exception e) { Log("hear " + e.Message); } }
        foreach (var r in new[] { _module.point, _module.leftClick }) { r.action.performed += Hear; r.action.canceled += Hear; r.action.started += Hear; }
        Log($"start module enabled {_module.isActiveAndEnabled} systems {FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length} modules {FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length} cursor {Cursor.lockState} behavior {_module.pointerBehavior} timescale {Time.timeScale}");
    }
    public void ReadLog(string x) => ProbeAnswer(string.Join("\n", _log));
    private void LateUpdate()
    {
        if (!_logging || _module == null) return;
        string line;
        try
        {
            object states = Get(_module, "m_PointerStates");
            int length = (int)Get(states, "length");
            line = $"n{length} current {Get(_module, "m_CurrentPointerId")}@{Get(_module, "m_CurrentPointerIndex")} ";
            for (int i = 0; i < length; i++)
            {
                object state = i == 0 ? Get(states, "firstValue") : ((System.Array)Get(states, "additionalValues")).GetValue(i - 1);
                var data = Get(state, "eventData") as UnityEngine.InputSystem.UI.ExtendedPointerEventData;
                object left = Get(state, "leftButton");
                line += $"[{Get(state, "pointerType")} id {data?.pointerId} touch {data?.touchId} at {data?.position} over {data?.pointerCurrentRaycast.gameObject?.name} pressed {Get(left, "m_IsPressed")} {Get(left, "m_FramePressState")} ignore {Get(left, "m_IgnoreNextClick")} eligible {data?.eligibleForClick} press {data?.pointerPress?.name} click {data?.pointerClick?.name}]";
            }
        }
        catch (System.Exception e) { line = "error " + e.GetType().Name + " " + e.Message; }
        if (line != _lastLine) Log(line);
        _lastLine = line;
    }

    public void AskInput(string point)
    {
        var s = new StringBuilder();
        s.Append("devices: ").Append(Devices(UnityEngine.InputSystem.InputSystem.devices)).Append("\n");
        foreach (var p in FindObjectsByType<UnityEngine.InputSystem.PlayerInput>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            s.Append($"player {p.name} on {p.isActiveAndEnabled} scheme {(p.isActiveAndEnabled ? p.currentControlScheme : "")} map {p.currentActionMap?.name} devices {(p.isActiveAndEnabled ? Devices(p.devices) : "")} asset {p.actions?.GetInstanceID()}\n");
        var es = UnityEngine.EventSystems.EventSystem.current;
        s.Append($"events {es?.name} focused {es?.isFocused} module {es?.currentInputModule?.GetType().Name}\n");
        if (es != null && es.currentInputModule is UnityEngine.InputSystem.UI.InputSystemUIInputModule m)
            foreach (var r in new[] { m.point, m.leftClick })
                if (r != null && r.action != null)
                    s.Append($"{r.action.name} on {r.action.enabled} type {r.action.type} asset {r.action.actionMap.asset.GetInstanceID()} mask {r.action.bindingMask} {r.action.actionMap.asset.bindingMask} controls {r.action.controls.Count} active {r.action.activeControl?.path} phase {r.action.phase}\n");
        foreach (var d in UnityEngine.InputSystem.InputSystem.devices)
            if (d is UnityEngine.InputSystem.Touchscreen ts)
                for (int i = 0; i < 3; i++) s.Append($"{ts.name} touch{i} id {ts.touches[i].touchId.ReadValue()} {ts.touches[i].phase.ReadValue()} press {ts.touches[i].press.isPressed} at {ts.touches[i].position.ReadValue()} display {ts.touches[i].displayIndex.ReadValue()}\n");
        s.Append("last: ").Append(string.Join(" | ", _events)).Append("\n");
        if (es != null && point.Contains(","))
        {
            var parts = point.Split(',');
            var data = new UnityEngine.EventSystems.PointerEventData(es) { position = new Vector2(float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture)) };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(data, hits);
            foreach (var h in hits) s.Append("hit " + h.gameObject.name + " in " + h.gameObject.GetComponentInParent<Canvas>().rootCanvas.name + " ");
        }
        ProbeAnswer(s.ToString());
    }

    public void Ask(string what)
    {
        var s = new StringBuilder("{");
        TouchControls c = TouchControls.Instance;
        s.Append($"\"frame\":{Time.frameCount},\"time\":{N(Time.realtimeSinceStartup)},\"fightFrame\":{DemonicsWorld.Frame},\"timeScale\":{N(Time.timeScale)},");
        s.Append($"\"frames\":{_count},\"average\":{N(_count > 0 ? _sum / _count : 0f)},\"worst\":{N(_worst)},");
        s.Append($"\"screen\":[{Screen.width},{Screen.height}],\"touch\":{(TouchControls.InUse ? "true" : "false")},\"scene\":{Q(c != null ? c.Scene.ToString() : "")},\"fingers\":{(c != null ? c.FingerCount : 0)},");
        var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if (pipeline != null) s.Append($"\"pipeline\":{Q(pipeline.name)},\"renderScale\":{N(pipeline.renderScale)},\"msaa\":{pipeline.msaaSampleCount},");
        s.Append($"\"device\":{Q(SystemInfo.graphicsDeviceName)},\"memory\":{Mathf.RoundToInt(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576f)},");
        if (c != null && c.Layout != null)
        {
            TouchLayout l = c.Layout;
            s.Append($"\"points\":{N(c.Page.pixelsPerPoint)},\"page\":[{N(l.Width)},{N(l.Height)}],\"safe\":{R(l.Safe, l.Height)},\"floor\":{N(l.Height - l.FloorLine)},\"barsBottom\":{N(l.Height - l.BarsBottom)},");
            s.Append("\"buttons\":{");
            bool first = true;
            foreach (KeyValuePair<TouchButton, Rect> b in l.Buttons)
            {
                s.Append($"{(first ? "" : ",")}\"{b.Key}\":{R(b.Value, l.Height)}");
                first = false;
            }
            s.Append("},\"pressed\":[");
            first = true;
            foreach (TouchButton b in System.Enum.GetValues(typeof(TouchButton)))
                if (c.IsPressed(b)) { s.Append($"{(first ? "" : ",")}\"{b}\""); first = false; }
            s.Append("],");
            if (l.HasStick) s.Append($"\"stick\":[{N(l.StickHome.x)},{N(l.Height - l.StickHome.y)},{N(l.StickRadius)}],\"stickSize\":{N(l.StickSize)},");
            s.Append($"\"direction\":{c.Stick.Direction},");
        }
        string keys = "";
        if (TouchKeys.Device != null)
            foreach (var key in TouchKeys.Device.allKeys)
                if (key != null && key.isPressed) keys += key.keyCode + " ";
        s.Append($"\"keys\":{Q(keys.Trim())},");
        PlatformerLevel level = c != null ? c.Level : null;
        if (level != null && !level.InBattle && level.Player != null)
        {
            Vector3 v = level.Player.position, screen = level.View != null ? level.View.WorldToScreenPoint(v) : Vector3.zero;
            float points = c.Page.pixelsPerPoint;
            if (what == "ground" && level.CurrentTilemap != null)
            {
                // The top of every column of tiles that can be stood on, highest first.
                UnityEngine.Tilemaps.Tilemap map = level.CurrentTilemap;
                Rect field = level.Playfield;
                s.Append("\"ground\":[");
                Vector3Int from = map.WorldToCell(new Vector3(field.xMin + 0.01f, field.yMin + 0.01f, 0f)), to = map.WorldToCell(new Vector3(field.xMax - 0.01f, field.yMax - 0.01f, 0f));
                for (int column = from.x; column <= to.x; column++)
                {
                    string tops = "";
                    for (int row = to.y; row >= from.y; row--)
                        if (map.HasTile(new Vector3Int(column, row, 0)) && !map.HasTile(new Vector3Int(column, row + 1, 0)))
                            tops += "," + N(map.CellToWorld(new Vector3Int(column, row + 1, 0)).y);
                    s.Append($"{(column > from.x ? "," : "")}[{N(map.CellToWorld(new Vector3Int(column, 0, 0)).x)}{tops}]");
                }
                s.Append("],\"enemies\":[");
                bool any = false;
                foreach (Transform enemy in level.EnemiesIn(level.CurrentPart)) { s.Append($"{(any ? "," : "")}{N(enemy.position.x)}"); any = true; }
                s.Append("],");
            }
            s.Append($"\"platformer\":{{\"x\":{N(v.x)},\"y\":{N(v.y)},\"part\":{level.CurrentPart},\"grounded\":{(level.Grounded ? "true" : "false")},\"locked\":{(level.Locked ? "true" : "false")},\"at\":[{N(screen.x / points)},{N((Screen.height - screen.y) / points)}]}},");
        }
        GameplayManager g = GameplayManager.Instance;
        if (g != null && GameSimulation._players != null && GameSimulation._players.Length > 1 && GameSimulation._players[0] != null && GameSimulation._players[1] != null)
        {
            s.Append($"\"fight\":{{\"stopped\":{(_stopped ? "true" : "false")},\"number\":{PlatformerLevel.FightNumber},\"jumps\":{N(BotJump())},\"label\":{Q(Label())},\"rooted\":{_rooted},\"rootedAir\":{_rootedAir},\"trace\":{Q(what == "trace" ? _trace.ToString() : "")},\"left\":{FindObjectsByType<VineView>(FindObjectsSortMode.None).Length + FindObjectsByType<TruckView>(FindObjectsSortMode.None).Length + FindObjectsByType<PixelBurst>(FindObjectsSortMode.None).Length},\"score\":{Q(g.WinsText != null ? g.WinsText.text : "")},\"started\":{(g.HasGameStarted ? "true" : "false")},\"run\":{(GameSimulation.Run ? "true" : "false")},\"dialogue\":{(g.IsDialogueRunning ? "true" : "false")},\"music\":{Q(g.CurrentMusic != null && g.CurrentMusic.source != null ? g.CurrentMusic.name + " " + (g.CurrentMusic.source.isPlaying ? "plays" : "silent") + " " + N(g.CurrentMusic.source.time) : "none")},\"me\":{F(0)},\"foe\":{F(1)}}},");
        }
        s.Append("\"ui\":{");
        bool one = true;
        foreach (Selectable b in Selectable.allSelectablesArray)
        {
            if (!b.isActiveAndEnabled || !b.IsInteractable()) continue;
            var rect = (RectTransform)b.transform;
            Canvas canvas = b.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            float points = c != null ? c.Page.pixelsPerPoint : 1f;
            Rect r = Rect.MinMaxRect(corners[0].x / points, corners[0].y / points, corners[2].x / points, corners[2].y / points);
            s.Append($"{(one ? "" : ",")}{Q(b.name + (b is Slider ? "_" + b.transform.parent.parent.name + b.transform.parent.GetSiblingIndex() + "_" + b.GetInstanceID() : ""))}:{R(r, Screen.height / points)}");
            one = false;
        }
        s.Append("}}");
        ProbeAnswer(s.ToString());
    }

    private static string R(Rect r, float height) => $"[{N(r.xMin)},{N(height - r.yMax)},{N(r.width)},{N(r.height)}]";

    private static float BotJump() { foreach (BotAbilities b in FindObjectsByType<BotAbilities>(FindObjectsSortMode.None)) return b.Harpoons.Chance; return -1f; }
    private static string Label() { PowerUser u = PowerUser.Of(true); return u != null && u.Skin != null ? u.Skin.LabelText : ""; }
    private static string F(int i)
    {
        PlayerNetwork p = GameSimulation._players[i];
        return $"{{\"state\":{Q(p.state)},\"move\":{Q(p.animation)},\"x\":{N((float)p.position.x)},\"y\":{N((float)p.position.y)},\"health\":{p.health},\"meter\":{p.arcanaGauge},\"burst\":{p.shadowGauge},\"combo\":{p.combo},\"guard\":{p.hookGuard},\"vineGuard\":{p.vineGuard},\"stun\":{p.stunFrames},\"entered\":{p.statesEntered},\"phase\":{Q(p.state == "Harpoon" ? p.harpoon.phase.ToString() : "")},\"ai\":{(p.isAi ? "true" : "false")}}}";
    }
}
