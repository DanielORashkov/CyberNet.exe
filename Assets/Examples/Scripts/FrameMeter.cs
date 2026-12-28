using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CyberNetExamples
{
    /// <summary>
    /// Both fighters, one box for every fight frame: starting up, able to hit, recovering, or stuck in a hit or a block. Where one
    /// bar ends before the other, that one may act first; the number says how much earlier ("+3" = he is free 3 frames before
    /// the opponent). Street Fighter 6 made this popular: it shows at a glance why something worked or didn't.
    /// </summary>
    public class FrameMeter : ExampleFeature
    {
        public enum Phase { Free, Startup, Active, Recovery, Stuck, Moving }

        private const int Boxes = 80, Pixels = 7;
        /// <summary>Fight frames both are free before the meter stops and waits for something new.</summary>
        private const int StopAfter = 12;

        private static readonly Color32[] Colors =
        {
            new Color32(38, 38, 52, 255), new Color32(60, 205, 115, 255), new Color32(255, 62, 82, 255), new Color32(62, 130, 255, 255),
            new Color32(255, 214, 64, 255), new Color32(125, 125, 150, 255),
        };

        private Texture2D _picture;
        private Color32[] _pixels;
        private TextMeshProUGUI _text;
        private int _at, _calm = StopAfter + 1;
        private int _startup, _since = -1, _meFree = -1, _foeFree = -1;
        private bool _down, _stopped = true, _dirty = true;

        /// <summary>Fight frames until the last attack could hit (its first dangerous frame), 0 = none yet.</summary>
        public int LastStartup { get; private set; }
        /// <summary>How many fight frames sooner than the opponent he was free after the last hit or block; null = not known yet.</summary>
        public int? Advantage { get; private set; }

        protected override void Begin()
        {
            RectTransform panel = Ui.Panel(new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(720f, 104f));
            _picture = new Texture2D(Boxes * Pixels, 5, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            _pixels = new Color32[Boxes * Pixels * 5];
            var image = new GameObject("Meter", typeof(RectTransform)).AddComponent<RawImage>();
            image.transform.SetParent(panel, false);
            image.texture = _picture;
            image.raycastTarget = false;
            ExampleUi.Place(image.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(700f, 50f));
            _text = Ui.Plain(panel, "", 20f, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(700f, 34f), TextAlignmentOptions.Center);
            Clear();
            Write();
        }

        private void OnDestroy()
        {
            if (_picture != null) Destroy(_picture);
        }

        private void Clear()
        {
            _at = 0;
            for (int i = 0; i < Boxes; i++)
            {
                Paint(i, 0, Phase.Free);
                Paint(i, 1, Phase.Free);
            }
        }

        /// <summary>The player's row on top; a dark line between two boxes and between the rows.</summary>
        private void Paint(int box, int row, Phase phase)
        {
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < Pixels; x++)
                    _pixels[(row == 0 ? 3 + y : y) * Boxes * Pixels + box * Pixels + x] = x == Pixels - 1 ? new Color32(8, 6, 16, 255) : Colors[(int)phase];
        }

        /// <summary>What this fight frame was for him.</summary>
        public static Phase PhaseOf(PlayerNetwork fighter)
        {
            switch (fighter.state)
            {
                case "Idle": case "Walk": case "Crouch": case "Run":
                    return Phase.Free;
                case "Attack": case "Grab": case "Throw":
                    if (!UppercutPower.Timing.TryRead(fighter.playerStats._animation, fighter.animation, out UppercutPower.Timing timing)) return Phase.Moving;
                    int frame = fighter.animationFrames;
                    return frame < timing.startup ? Phase.Startup : frame < timing.startup + timing.active ? Phase.Active : Phase.Recovery;
                case HarpoonState.Name:
                    return fighter.harpoon == null || fighter.harpoon.phase == HarpoonPhase.WindUp ? Phase.Startup
                        : fighter.harpoon.phase == HarpoonPhase.Returning ? Phase.Recovery : Phase.Active;
                case VinesState.Name: case TruckState.Name:
                    return fighter.cast == null || !fighter.cast.released ? Phase.Startup : Phase.Recovery;
                case "Jump": case "JumpForward": case "PreJump": case "Fall": case "Dash": case "DashAir": case "Taunt":
                    return Phase.Moving;
                case "PsychicBurst":
                    return fighter.animationFrames <= PsychicBurstState.InvulnerableFrames ? Phase.Active : Phase.Recovery;
                default:
                    return Phase.Stuck;
            }
        }

        public override void Touched(Contact touch)
        {
            if (touch.on != Foe) return;
            _since = Fight.Now;
            _meFree = _foeFree = -1;
            _down = false;
            Advantage = null;
        }

        public override void AfterFrame()
        {
            Phase mine = PhaseOf(Me), his = PhaseOf(Foe);
            CountStartup(mine);
            CountAdvantage(mine, his);
            if (GameSimulation.Hitstop > 0) return; // both stand still: that is no time for either
            bool calm = mine == Phase.Free && his == Phase.Free;
            _calm = calm ? _calm + 1 : 0;
            if (_calm > StopAfter) return;
            if (!calm && _stopped) Clear();
            _stopped = _calm == StopAfter;
            if (_at >= Boxes) Clear();
            Paint(_at, 0, mine);
            Paint(_at, 1, his);
            _at++;
            _dirty = true;
        }

        private void CountStartup(Phase mine)
        {
            if (mine == Phase.Startup && GameSimulation.Hitstop <= 0) _startup++;
            else if (mine == Phase.Active && _startup > 0)
            {
                LastStartup = _startup + 1; // the first frame that can hit counts too, as in every frame table
                _startup = 0;
                Write();
            }
            else if (mine != Phase.Startup) _startup = 0;
        }

        private void CountAdvantage(Phase mine, Phase his)
        {
            if (_since < 0) return;
            if (Foe.state is "HardKnockdown" or "SoftKnockdown" or "Airborne") _down = true;
            if (_meFree < 0 && mine is (Phase.Free or Phase.Moving)) _meFree = Fight.Now;
            if (_foeFree < 0 && his is (Phase.Free or Phase.Moving)) _foeFree = Fight.Now;
            if (_meFree < 0 || _foeFree < 0) return;
            Advantage = _foeFree - _meFree;
            _since = -1;
            Write();
        }

        private void Write()
        {
            string advantage = Advantage == null ? "-" : $"<color={(Advantage > 0 ? "#59FF80" : Advantage < 0 ? "#FF4D40" : "#FFFFFF")}>{(Advantage > 0 ? "+" : "")}{Advantage}</color>{(_down ? " (knocked down)" : "")}";
            _text.text = $"First hits in frame <color=#FFDB40>{(LastStartup > 0 ? LastStartup.ToString() : "-")}</color>     After it you are free: {advantage}" +
                "     <size=80%><color=#3CCD73>starts</color>  <color=#FF3E52>hits</color>  <color=#3E82FF>recovers</color>  <color=#FFD640>stuck</color></size>";
        }

        private void LateUpdate()
        {
            if (!_dirty || _picture == null) return;
            _dirty = false;
            _picture.SetPixels32(_pixels);
            _picture.Apply(false);
        }
    }

    /// <summary>All his moves with their keys and what they cost, straight from the game's own assets (V shows and hides it).</summary>
    public class MoveList : ExampleFeature
    {
        private RectTransform _panel, _phone;
        private bool _open = true;

        protected override void Begin()
        {
            _panel = Ui.Panel(new Vector2(1f, 1f), new Vector2(-40f, -186f), new Vector2(430f, 338f));
            Ui.Text(_panel, "MOVES  <size=70%><color=#FFFFFF88>V</color></size>", 21f, new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(400f, 26f), TextAlignmentOptions.TopLeft);
            Ui.Plain(_panel, Buttons(), 19f, new Vector2(0f, 1f), new Vector2(16f, -42f), new Vector2(150f, 290f), TextAlignmentOptions.TopLeft).color = ExampleUi.Yellow;
            Ui.Plain(_panel, What(), 19f, new Vector2(0f, 1f), new Vector2(166f, -42f), new Vector2(256f, 290f), TextAlignmentOptions.TopLeft);
        }

        /// <summary>On a phone it lies over the picture, so it is only there when he asks for it.</summary>
        private void ShowOnPhone(bool open)
        {
            if (_phone != null) Destroy(_phone.gameObject);
            _phone = null;
            if (!open || Ui.Touch.Canvas == null) return;
            TouchLayout layout = TouchControls.Instance.Layout;
            float width = Mathf.Min(layout.Safe.width, 330f), height = 12f * 13.2f + 12f;
            TouchShape box = TouchShape.Create(Ui.Touch.Canvas.transform, "Moves", TouchShape.Kind.Box, new Color(0.03f, 0.02f, 0.08f, 0.94f), Color.white, 1f);
            _phone = box.rectTransform;
            float top = Mathf.Min(Ui.Touch.Bottom - 2f, layout.ControlsTop + 6f + height);
            TouchView.Put(_phone, new Rect(layout.Safe.center.x - width / 2f, top - height, width, height));
            TextMeshProUGUI keys = ExampleTouch.Letters(_phone, 11f, TextAlignmentOptions.TopLeft), what = ExampleTouch.Letters(_phone, 11f, TextAlignmentOptions.TopLeft);
            keys.color = ExampleUi.Yellow;
            keys.text = "LIGHT, MEDIUM, HEAVY\nto him + MEDIUM\nGRAB\ndown, away + L / M / H\ndown, to him + HEAVY\nthe same + SUPER\nto him + AI\nAI\naway + AI\nBURST\nto him twice\naway, held";
            what.text = What().Replace("with S", "with down");
            TouchView.Put(keys.rectTransform, new Rect(8f, 6f, 150f, height - 12f));
            TouchView.Put(what.rectTransform, new Rect(150f, 6f, width - 154f, height - 12f));
        }

        private static string Buttons() => "J  K  L\nto him + K\nI\nS A + J K L\nS D + L\nthe same + O\nto him + M\nM\naway + M\nP\nto him twice\naway, held";

        private string What()
        {
            string harpoon = "", vines = "", truck = "";
            const string heavy = "  <color=#FF7A66>-3.5%</color>"; // the game takes 350 from him for every heavy one (AttackState)
            foreach (PowerItem item in Fight.User.Inventory.Items)
            {
                if (item is not HealthPower power) continue;
                string cost = $"  <color=#FF7A66>-{Mathf.RoundToInt(100f * power.CostFor(Me) / Me.playerStats.maxHealth)}% health</color>";
                if (item is HarpoonPower) harpoon = cost;
                if (item is VinePower) vines = cost;
                if (item is TruckPower) truck = cost;
            }
            return $"light, medium, heavy{heavy}\nfrom above: beats low\nthrow: beats every guard\nfireball: near, middle, far\nuppercut: against jumps\nsuper: costs the purple bar\nharpoon{harpoon}\nvines{vines}\ntruck{truck}\nburst: out of a combo\ndash\nguard (with S: low)";
        }

        private void Update()
        {
            if (Fight != null && Fight.Ready && Keys.Pressed(UnityEngine.InputSystem.Key.V))
            {
                if (ExampleTouch.InUse) ShowOnPhone(_phone == null);
                else _open = !_open;
            }
            if (_phone != null && !ExampleTouch.InUse) ShowOnPhone(false);
            _panel.gameObject.SetActive(_open && (Me == null || Me.combo < 2)); // the opponent's hit counter is in the same place
        }
    }
}
