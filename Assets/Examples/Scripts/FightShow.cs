using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CyberNetExamples
{
    /// <summary>
    /// Example 4: the same fight, only shown differently. Nothing here changes who wins.
    /// - the health a hit has taken stays in the bar as a light stripe for a moment, then it runs out;
    /// - whoever is hit lights up for a few frames, with the damage beside him;
    /// - under the game's own hit counter stands what the combo has taken, with a word for a good one;
    /// - the game says PUNISH for every hit into an attack. Here a hit into its start is a COUNTER (the framework has that word,
    ///   the game never uses it), and PUNISH is left for the one who hits after a miss;
    /// - a knockout is shown in slow motion, and the picture beats red when the player is nearly beaten;
    /// - the names of the animations over the heads are gone, what they shout stays.
    /// G switches it all off and on again.
    /// </summary>
    [DefaultExecutionOrder(1000)] // after FighterSkin has drawn both
    public class FightShow : ExampleFeature
    {
        private const float TrailWaits = 0.45f, TrailPerSecond = 0.55f, FlashFrames = 6f, SlowSeconds = 0.9f, SlowSpeed = 0.22f, LowHealth = 0.25f;

        private class Side
        {
            public PlayerNetwork fighter;
            public Image bar;
            public BarStripe trail;
            public bool one;
            public float shown = 1f, waits;
            public SpriteRenderer body, flash;
            public TextMeshPro label;
            public float flashLeft;
            /// <summary>The combo he does, and the line under the game's counter on his side of the picture. It comes and goes with it.</summary>
            public TextMeshProUGUI line;
            public int count, damage;
            public float pop;
        }

        private Side[] _sides;
        private Image _edge;
        private float _slowUntil = -1f;
        private bool _slow, _knockedOut;

        /// <summary>For the tests: the numbers it shows.</summary>
        public int ShownHits(bool playerOne) => _sides[playerOne ? 0 : 1].count;
        public int ShownDamage(bool playerOne) => _sides[playerOne ? 0 : 1].damage;
        public bool InSlowMotion => _slow;
        /// <summary>The line under the game's counter for the combos of this one.</summary>
        public TextMeshProUGUI ShownLine(bool playerOne) => _sides[playerOne ? 0 : 1].line;
        public string LastWord { get; private set; } = "";

        protected override void Begin()
        {
            CyberNetBattleLoader loader = Fight.Loader;
            _sides = new[] { MakeSide(Me, true, loader.PlayerOneHealthFill, Fight.User), MakeSide(Foe, false, loader.PlayerTwoHealthFill, Fight.FoeUser) };
            _edge = Ui.Picture(Ui.Root, Vignette(), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _edge.rectTransform.anchorMin = Vector2.zero;
            _edge.rectTransform.anchorMax = Vector2.one;
            _edge.rectTransform.sizeDelta = Vector2.zero;
            _edge.transform.SetAsFirstSibling();
            _edge.color = Color.clear;
            if (Fight.Kind == ExampleKind.Show) Ui.ShowKeys("G  EFFECTS ON / OFF     BACKSPACE  MENU");
        }

        private Side MakeSide(PlayerNetwork fighter, bool one, Image bar, PowerUser user)
        {
            // Example 2's stripe stays in front of it.
            var side = new Side { fighter = fighter, one = one, bar = bar, trail = new BarStripe(Fight, one, "What the hit took", new Color(1f, 0.93f, 0.75f), lowest: true) };
            side.body = user.Skin.Renderer;
            side.label = user.Skin.GetComponentInChildren<TextMeshPro>(true);
            var flash = new GameObject("Flash") { layer = side.body.gameObject.layer };
            flash.transform.SetParent(side.body.transform, false);
            side.flash = flash.AddComponent<SpriteRenderer>();
            if (Fight.Flash != null) side.flash.sharedMaterial = Fight.Flash;
            side.flash.enabled = false;

            // PlayerUI is on one canvas of his half of the HUD, the counter on the one beside it.
            Transform hud = fighter.player.PlayerUI.transform;
            foreach (TextMeshProUGUI label in (hud.parent != null ? hud.parent : hud).GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (!string.Equals(label.text.Trim(), "hits!", System.StringComparison.OrdinalIgnoreCase)) continue;
                side.line = Ui.Text(label.transform.parent, "", 36f, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(520f, 96f), TextAlignmentOptions.Top);
                side.line.name = LineName;
                side.line.rectTransform.pivot = new Vector2(0.5f, 1f);
                side.line.rectTransform.anchoredPosition = new Vector2(0f, -20f); // under the stripe that counts the combo down
                break;
            }
            return side;
        }

        protected override void Switched()
        {
            foreach (Side side in _sides)
            {
                side.trail.Show(side.shown, On);
                side.flash.enabled = false;
                Write(side);
            }
            if (!On) _edge.color = Color.clear;
            if (!On && _slow) EndSlowMotion();
        }

        public override void RoundStarted()
        {
            _knockedOut = false;
            foreach (Side side in _sides)
            {
                side.shown = 1f;
                side.count = side.damage = 0;
                Write(side);
            }
        }

        public override void Touched(Contact touch)
        {
            Side victim = _sides[touch.on == Me ? 0 : 1], attacker = _sides[touch.on == Me ? 1 : 0];
            if (touch.blocked)
            {
                if (On && touch.damage <= 0) Flare.Spawn(UserOf(touch.on), Spot(touch.on), new Color(0.55f, 0.75f, 1f, 0.8f), 16f, 10f);
                return;
            }
            attacker.count = touch.hits;
            attacker.damage = touch.hits <= 1 ? touch.damage : attacker.damage + touch.damage;
            attacker.pop = 1f;
            Write(attacker);
            if (!On) return;
            victim.flashLeft = FlashFrames;
            if (touch.damage > 0) DamageNumber.Spawn(UserOf(touch.on), Spot(touch.on), touch.damage, touch.on == Me);
            // The bigger the hit, the bigger the spark: a jab is a jab.
            Flare.Spawn(UserOf(touch.on), Spot(touch.on), touch.damage >= 1200 ? ExampleUi.Yellow : Color.white, Mathf.Lerp(14f, 52f, touch.damage / 2500f), 9f + touch.damage / 250f);
            if (touch.hits != 1) return;
            LastWord = WhyItWorked(touch);
            if (LastWord == Counter) touch.on.player.PlayerUI.DisplayNotification(NotificationTypeEnum.Counter); // instead of PUNISH
        }

        private const string LineName = "What the combo took";
        private const string Counter = "COUNTER", Punish = "PUNISH";

        /// <summary>A hit into the start of an attack, or into what is left of one that missed.</summary>
        private static string WhyItWorked(Contact touch)
        {
            if (touch.wasState is not "Attack") return CastState.IsMAttack(touch.wasState) ? Counter : "";
            bool known = UppercutPower.Timing.TryRead(touch.on.playerStats._animation, touch.wasAnimation, out UppercutPower.Timing timing);
            return known && touch.wasFrame >= timing.startup + timing.active ? Punish : Counter;
        }

        private void Write(Side side)
        {
            string praise = side.count >= 8 ? "BRUTAL" : side.count >= 6 ? "GREAT" : side.count >= 4 ? "NICE" : "";
            string took = !On || side.count < 2 ? "" : $"<color=#FFDB40>{side.damage}</color> DAMAGE\n<color=#FF3D99>{praise}</color>";
            if (side.line != null) side.line.text = took;
            Ui.Touch.Count(side.one, took.Length > 0 ? $"{side.count} HITS\n<size=70%>{took}</size>" : ""); // the game has no counter on a phone
        }

        private PowerUser UserOf(PlayerNetwork fighter) => fighter == Me ? Fight.User : Fight.FoeUser;

        private static Vector3 Spot(PlayerNetwork fighter) => new Vector3((float)fighter.position.x + 3f * fighter.flip, (float)fighter.position.y + 17f, 0f);

        public override void AfterFrame()
        {
            if (_knockedOut || Me.health > 0 && Foe.health > 0) return;
            _knockedOut = true;
            if (!On || Time.timeScale <= 0f) return;
            _slow = true;
            _slowUntil = Time.unscaledTime + SlowSeconds;
            Time.timeScale = SlowSpeed;
            PlayerNetwork loser = Me.health <= 0 ? Me : Foe;
            Flare.Spawn(UserOf(loser), Spot(loser), Color.white, 75f, 20f);
        }

        private void EndSlowMotion()
        {
            _slow = false;
            // Paused in the middle of it: leave that alone.
            if (Mathf.Approximately(Time.timeScale, SlowSpeed)) Time.timeScale = GameplayManager.Instance != null ? GameplayManager.Instance.GameSpeed : 1f;
        }

        public override void ComboOver(PlayerNetwork victim, int hits, int damage) => Ui.Touch.Count(victim != Me, "");

        private void OnDestroy()
        {
            if (_sides != null)
                foreach (Side side in _sides) side.trail.Remove();
            if (_slow) EndSlowMotion();
        }

        private void LateUpdate()
        {
            if (_sides == null || Me == null) return;
            if (_slow && Time.unscaledTime >= _slowUntil) EndSlowMotion();
            float frames = Time.deltaTime * 60f;
            foreach (Side side in _sides)
            {
                Trail(side);
                HideStateName(side);
                Flash(side, frames);
                side.pop = Mathf.MoveTowards(side.pop, 0f, Time.unscaledDeltaTime * 7f);
                if (side.line != null) side.line.transform.localScale = Vector3.one * (1f + 0.2f * side.pop);
            }
            if (!On) return;
            float health = Me.health / (float)Me.playerStats.maxHealth;
            float beat = health > 0f && health < LowHealth ? 0.22f + 0.16f * Mathf.Sin(Time.time * 7f) : 0f;
            _edge.color = new Color(0.9f, 0f, 0.08f, Mathf.MoveTowards(_edge.color.a, beat, Time.unscaledDeltaTime * 2f));
        }

        private void Trail(Side side)
        {
            float now = side.bar.fillAmount;
            if (now >= side.shown)
            {
                side.shown = now;
                side.waits = TrailWaits;
            }
            else if (side.fighter.combo > 0) side.waits = TrailWaits; // the whole combo in one piece
            else if (side.waits > 0f) side.waits -= Time.deltaTime;
            else side.shown = Mathf.MoveTowards(side.shown, now, TrailPerSecond * Time.deltaTime);
            side.trail.Show(side.shown, On);
        }

        /// <summary>"Idle", "WalkForward", "Hurt" are for the one who builds the game. PARRY, HARPOON or ! are for the one who plays it.</summary>
        private void HideStateName(Side side)
        {
            if (On && side.label != null && side.label.text == side.fighter.player.PlayerAnimator.CurrentAnimationName) side.label.enabled = false;
        }

        private void Flash(Side side, float frames)
        {
            side.flashLeft -= frames;
            bool lit = side.flashLeft > 0f && side.body.enabled && Fight.Flash != null;
            side.flash.enabled = lit;
            if (!lit) return;
            side.flash.sprite = side.body.sprite;
            side.flash.flipX = side.body.flipX;
            side.flash.sortingLayerID = side.body.sortingLayerID;
            side.flash.sortingOrder = side.body.sortingOrder + 1;
            side.flash.color = new Color(1f, 1f, 1f, 0.85f * Mathf.Clamp01(side.flashLeft / FlashFrames));
        }

        /// <summary>Clear in the middle, solid at the edges.</summary>
        private static Sprite Vignette()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, edge))));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>What a hit took, jumping out of him.</summary>
    public class DamageNumber : MonoBehaviour
    {
        private TextMeshPro _text;
        private Vector2 _speed;
        private float _age, _size;

        public static void Spawn(PowerUser owner, Vector3 at, int damage, bool mine)
        {
            DamageNumber number = EffectArt.New<DamageNumber>("Damage", owner);
            number.transform.position = at + new Vector3(Random.Range(-5f, 5f), 10f, 0f);
            number._size = Mathf.Lerp(0.8f, 1.7f, damage / 2500f);
            TextMeshPro text = number._text = number.gameObject.AddComponent<TextMeshPro>();
            if (TouchLook.Get().font != null) text.font = TouchLook.Get().font;
            text.text = damage.ToString();
            text.fontSize = 48f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = mine ? ExampleUi.Red : damage >= 1200 ? ExampleUi.Yellow : Color.white;
            text.rectTransform.sizeDelta = new Vector2(60f, 10f);
            SpriteRenderer body = owner.Skin != null ? owner.Skin.Renderer : null;
            if (body != null)
            {
                text.renderer.sortingLayerID = body.sortingLayerID;
                text.renderer.sortingOrder = body.sortingOrder + 20;
            }
            number._speed = new Vector2(Random.Range(-10f, 10f), 46f);
            number.Update();
        }

        private void Update()
        {
            float step = Time.deltaTime;
            _age += step;
            if (_age > 0.8f)
            {
                Destroy(gameObject);
                return;
            }
            _speed.y -= 90f * step;
            transform.position += (Vector3)(_speed * step);
            transform.localScale = Vector3.one * (_size * (1f + 0.5f * Mathf.Clamp01(1f - _age / 0.12f)));
            _text.alpha = Mathf.Clamp01((0.8f - _age) * 4f);
        }
    }
}
