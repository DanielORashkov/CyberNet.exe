using UnityEngine;

namespace CyberNetExamples
{
    /// <summary>
    /// The second rule of example 2, next to the parry (Parry.cs): win it back. The health he pays for an attack on M is not gone
    /// yet. It stays in his bar in orange for a moment, and every hit he lands in that time gives some of it back. So M asks for an
    /// attack right after it, instead of being only a price.
    /// </summary>
    public class RiskAndReward : ExampleFeature
    {
        /// <summary>Share of the damage of his hits that comes back to him, as long as there is something to win back.</summary>
        public const float BackPerDamage = 0.35f;
        /// <summary>Fight frames it stays there in full, and what then fades away in every frame.</summary>
        public const int StaysFor = 150, FadesBy = 12;
        /// <summary>The orange stripe in his bar.</summary>
        public const string BarName = "Can be won back";

        private static readonly Color Orange = new Color(1f, 0.55f, 0.1f);

        /// <summary>Health he can still win back.</summary>
        public float Owed { get; private set; }
        /// <summary>In this match so far.</summary>
        public int WonBack { get; private set; }

        private BarStripe _bar;
        private TMPro.TextMeshProUGUI _score;
        private Parry _parry;
        private int _owedFor, _healthSeen, _parriesShown;

        protected override void Begin()
        {
            _bar = new BarStripe(Fight, true, BarName, Orange, lowest: false);
            RectTransform panel = Ui.Panel(new Vector2(0f, 1f), new Vector2(76f, -186f), new Vector2(470f, 46f)); // above the game's hit counter
            _score = Ui.Plain(panel, "", 21f, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(446f, 30f), TMPro.TextAlignmentOptions.Left);
            Fight.User.OnPowerUsed += Paid;
            _healthSeen = Me.health;
            _parry = Fight.Part<Parry>();
            Write();
        }

        private void OnDestroy()
        {
            _bar?.Remove();
            if (Fight != null && Fight.User != null) Fight.User.OnPowerUsed -= Paid;
        }

        protected override void Switched()
        {
            Owed = 0f;
            Write();
        }

        public override void RoundStarted()
        {
            Owed = 0f;
            _healthSeen = Me.health;
        }

        /// <summary>He has just paid for an attack on M: that is what his health is lower by since the last fight frame.</summary>
        private void Paid(PowerItem item, AttackButton button)
        {
            if (!On || item is not HealthPower) return;
            Owed += Mathf.Max(0, _healthSeen - Me.health);
            _healthSeen = Me.health;
            _owedFor = StaysFor;
        }

        public override void Touched(Contact touch)
        {
            if (!On) return;
            if (touch.on == Me) Owed = Mathf.Max(0f, Owed - touch.damage);
            else if (touch.on == Foe && !touch.blocked && Owed >= 1f && Me.health > 0)
            {
                int back = Mathf.RoundToInt(Mathf.Min(Owed, touch.damage * BackPerDamage));
                back = Heal(back);
                Owed = Mathf.Max(0f, Owed - back);
                WonBack += back;
                _owedFor = Mathf.Max(_owedFor, 45); // a combo under way keeps it
                Write();
            }
        }

        private int Heal(int amount)
        {
            int max = Me.playerStats.maxHealth;
            amount = Mathf.Clamp(amount, 0, max - Me.health);
            Me.health += amount;
            Me.healthRecoverable = Mathf.Clamp(Me.healthRecoverable + amount, Me.health, max);
            return amount;
        }

        public override void AfterFrame()
        {
            Fade();
            _healthSeen = Me.health;
        }

        private void Fade()
        {
            if (!On) Owed = 0f;
            else if (GameSimulation.Run && GameSimulation.Hitstop <= 0)
            {
                if (_owedFor > 0) _owedFor--;
                else Owed = Mathf.Max(0f, Owed - FadesBy);
            }
        }

        private void Write()
        {
            _parriesShown = _parry.Count;
            _score.text = On ? $"Parries: <color=#73FFFF>{_parriesShown}</color>     Won back from M: <color=#FF9A33>{WonBack}</color>" : "Off: as in the game now";
            Ui.Touch.Note("score", _score.text.Replace("from M:", "from AI:"));
        }

        private void LateUpdate()
        {
            if (Fight == null || Me == null || _bar == null) return;
            if (_parry.Count != _parriesShown) Write();
            _bar.Show(Mathf.Clamp01((Me.health + Owed) / Mathf.Max(1f, Me.playerStats.maxHealth)), Owed >= 1f);
        }
    }

    /// <summary>A ring of light that opens and fades, where something special happened.</summary>
    public class Flare : MonoBehaviour
    {
        private SpriteRenderer _ring, _star;
        private Color _color;
        private float _age, _size, _frames;

        public static void Spawn(PowerUser owner, Vector3 at, Color color, float size, float frames)
        {
            Flare flare = EffectArt.New<Flare>("Flare", owner);
            flare.transform.position = at;
            flare._ring = EffectArt.Part(flare, "Ring", EffectArt.Hoop(), owner.Skin, 8);
            flare._star = EffectArt.Part(flare, "Star", EffectArt.Star(), owner.Skin, 9);
            flare._ring.enabled = flare._star.enabled = true;
            (flare._color, flare._size, flare._frames) = (color, size, frames);
            flare.Draw();
        }

        private void Update()
        {
            _age += Time.unscaledDeltaTime * 60f; // it opens in the freeze of the hit
            if (_age >= _frames) Destroy(gameObject);
            else Draw();
        }

        private void Draw()
        {
            float time = _age / _frames, open = 1f - (1f - time) * (1f - time);
            _ring.transform.localScale = Vector3.one * Mathf.Lerp(_size * 0.25f, _size, open);
            _star.transform.localScale = Vector3.one * Mathf.Lerp(_size * 0.6f, 0f, time);
            Color color = _color;
            color.a = 1f - time * time;
            _ring.color = color;
            _star.color = Color.Lerp(Color.white, color, time);
        }
    }
}
