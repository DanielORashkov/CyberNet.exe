using UnityEngine;

/// <summary>
/// First power: a plain red fireball shot straight ahead.
/// Quarter circle back + J / K / L: the button decides how far it flies before it disappears.
/// Quarter circle back + K and L together (O): the super fireball. Heavy range and damage, it knocks the
/// opponent down, and it costs super meter; without enough meter O is just the heavy attack.
/// </summary>
[CreateAssetMenu(fileName = "Fireball", menuName = "CyberNet/Powers/Fireball")]
public class FireballPower : PowerItem
{
    [Tooltip("Battle units per second.")]
    [SerializeField] private float _speed = 160f;
    [Tooltip("How far it flies before disappearing: Light (J), Medium (K), Heavy (L).")]
    [SerializeField] private float[] _range = { 70f, 120f, 180f };
    [SerializeField] private float _radius = 5f;
    [SerializeField] private Color _color = Color.red;
    [Tooltip("Spawn point in front of the villain: x = forward, y = height above the feet.")]
    [SerializeField] private Vector2 _spawnOffset = new Vector2(14f, 16f);
    [Tooltip("How many of this fireball can be on screen at once.")]
    [SerializeField] private int _maxActive = 1;
    [Tooltip("Damage = the villain's standing normal of the same strength (J = light, K = medium, L = heavy) times this.")]
    [Range(0f, 1f)][SerializeField] private float _damageFactor = 0.85f;

    [Header("Medium + Heavy (O): knockdown fireball")]
    [Tooltip("How high the opponent pops up before landing on their back, in battle units (a fighter is 28 tall).")]
    [SerializeField] private int _knockdownArc = 10;
    [Tooltip("How far the opponent is pushed back (Darklings knockback force).")]
    [SerializeField] private float _knockdownForce = 22f;
    [Tooltip("Frames the pop lasts (Darklings knockback duration).")]
    [SerializeField] private int _knockdownDuration = 17;
    [Tooltip("Frames the opponent lies on their back (60 = 1 second). 0 = the long Darklings knockdown with a floor and wall bounce.")]
    [Min(0)][SerializeField] private int _knockdownFrames = 24;
    [Tooltip("Frames the opponent takes to get up again. 0 = as long as the WakeUp animation.")]
    [Min(0)][SerializeField] private int _getUpFrames = 20;
    [Tooltip("Super meter the O fireball costs. One stock = 1000; a fighter holds up to 3 stocks.")]
    [Min(0)][SerializeField] private int _superCost = PlayerStatsSO.ARCANA_MULTIPLIER / 2;

    public float Speed => _speed;
    public float Radius => _radius;
    /// <summary>Medium + Heavy uses the heavy range.</summary>
    public float RangeFor(AttackButton button) => _range[Mathf.Clamp((int)button, 0, _range.Length - 1)];
    /// <summary>Medium + Heavy together makes the fireball knock down.</summary>
    public static bool KnocksDown(AttackButton button) => button == AttackButton.MediumHeavy;
    public float DamageFactor => _damageFactor;
    /// <summary>Super meter one super (O) fireball costs.</summary>
    public int SuperCost => _superCost;
    /// <summary>What this button's fireball costs in super meter (only the super fireball costs any).</summary>
    public int MeterCostFor(AttackButton button) => KnocksDown(button) ? _superCost : 0;

    /// <summary>The villain's standing normal for this button (its hit data is reused for the fireball). Medium + Heavy = heavy.</summary>
    public static AttackSO NormalFor(PlayerStatsSO stats, AttackButton button)
    {
        if (stats == null) return null;
        switch (button)
        {
            case AttackButton.Light: return stats.m5L;
            case AttackButton.Medium: return stats.m5M;
            default: return stats.m5H;
        }
    }

    /// <summary>Slightly less than the normal attack of the same strength (never 0 if the normal does damage).</summary>
    public int DamageFor(PlayerStatsSO stats, AttackButton button)
    {
        AttackSO normal = NormalFor(stats, button);
        if (normal == null || normal.damage <= 0) return 0;
        return Mathf.Clamp(Mathf.FloorToInt(normal.damage * _damageFactor), 1, normal.damage);
    }

    /// <summary>The hit the fireball lands: the matching normal's hit data with the reduced damage.</summary>
    public AttackNetwork HitFor(PlayerStatsSO stats, AttackButton button)
    {
        AttackSO normal = NormalFor(stats, button);
        if (normal == null) return default;
        InputEnum input = button == AttackButton.Light ? InputEnum.Light : button == AttackButton.Medium ? InputEnum.Medium : InputEnum.Heavy;
        AttackNetwork hit = State.SetAttack(input, normal);
        hit.damage = DamageFor(stats, button);
        hit.name = name;
        if (KnocksDown(button))
        {
            // Same as the uppercut's short knockdown: a small pop up and back, then flat on their back.
            hit.hardKnockdown = true;
            hit.softKnockdown = false;
            hit.singleHit = true; // the wall bounce must not deal the damage again
            hit.knockbackArc = _knockdownArc;
            hit.knockbackForce = (DemonFloat)_knockdownForce;
            hit.knockbackDuration = _knockdownDuration;
            hit.knockdownFrames = _knockdownFrames;
            hit.getUpFrames = _getUpFrames;
        }
        return hit;
    }

    public override bool TryActivate(PowerUser user, AttackButton button)
    {
        if (Fireball.CountActive(user, this) >= _maxActive) return false;
        int cost = MeterCostFor(button);
        PlayerNetwork me = user.SimPlayer;
        if (cost > 0 && (me == null || me.arcanaGauge < cost)) return false; // not enough super meter
        if (cost > 0) me.arcanaGauge -= cost;
        Vector3 start = user.HandPosition(_spawnOffset.x, _spawnOffset.y);
        Fireball.Spawn(user, this, start, user.FacingRight ? 1 : -1, RangeFor(button), _color,
            HitFor(user.Player.playerStats, button));
        return true;
    }
}
