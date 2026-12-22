using UnityEngine;

/// <summary>
/// First power: a plain red fireball shot straight ahead.
/// Quarter circle back + J / K / L: the button decides how far it flies before it disappears.
/// Quarter circle back + K and L together (O): the super fireball. Heavy range and damage, it knocks the
/// opponent down, and it costs super meter; without enough meter O is just the heavy attack.
/// Quarter circle back + J and K together (U): the boosted fireball. Faster, further, bigger and a little stronger, and it
/// keeps the opponent busy longer, for a quarter of a bar; without enough meter U is just the medium attack.
/// Right after a fireball a super (O) can still cancel it (PowerUser), even the super fireball while this one is on screen.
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

    [Header("Light + Medium (U): boosted fireball")]
    [Tooltip("Super meter the U fireball costs. One stock = 1000.")]
    [Min(0)][SerializeField] private int _boostCost = PlayerStatsSO.ARCANA_MULTIPLIER / 4;
    [Tooltip("How many times as fast as the others it flies.")]
    [Min(0.1f)][SerializeField] private float _boostSpeedFactor = 1.75f;
    [Tooltip("How far it flies before disappearing.")]
    [SerializeField] private float _boostRange = 240f;
    [SerializeField] private float _boostRadius = 7f;
    [SerializeField] private Color _boostColor = new Color(1f, 0.6f, 0.1f);
    [Tooltip("Damage = the heavy (L) fireball's times this.")]
    [Min(1f)][SerializeField] private float _boostDamageFactor = 1.2f;
    [Tooltip("Extra fight frames the opponent is stuck after it hits him or he blocks it, so the villain can act first.")]
    [Min(0)][SerializeField] private int _boostExtraStun = 6;

    [Header("Super cancel")]
    [Tooltip("For this many fight frames after a fireball (60 = 1 second) a super (O) can still cancel it: also the super fireball while this one is on screen, and whatever its cooldown.")]
    [Min(0)][SerializeField] private int _superCancelFrames = 15;

    public float Speed => _speed;
    public float Radius => _radius;
    /// <summary>Medium + Heavy uses the heavy range; Light + Medium flies further.</summary>
    public float RangeFor(AttackButton button) => IsBoostButton(button) ? _boostRange : _range[Mathf.Clamp((int)button, 0, _range.Length - 1)];
    /// <summary>Battle units per second: the boosted fireball is faster.</summary>
    public float SpeedFor(AttackButton button) => IsBoostButton(button) ? _speed * _boostSpeedFactor : _speed;
    public float RadiusFor(AttackButton button) => IsBoostButton(button) ? _boostRadius : _radius;
    /// <summary>How far in front of the thrower's feet this button's fireball can still touch something: spawn point, range and radius.</summary>
    public float ReachFor(AttackButton button) => _spawnOffset.x + RangeFor(button) + RadiusFor(button);
    public Color ColorFor(AttackButton button) => IsBoostButton(button) ? _boostColor : _color;
    /// <summary>Medium + Heavy together makes the fireball knock down.</summary>
    public static bool KnocksDown(AttackButton button) => button == AttackButton.MediumHeavy;
    public float DamageFactor => _damageFactor;
    /// <summary>Super meter one super (O) fireball costs.</summary>
    public int SuperCost => _superCost;
    /// <summary>Super meter one boosted (U) fireball costs.</summary>
    public int BoostCost => _boostCost;
    public int BoostExtraStun => _boostExtraStun;
    public int SuperCancelFrames => _superCancelFrames;
    /// <summary>What this button's fireball costs in super meter (only the super and the boosted fireball cost any).</summary>
    public override int MeterCostFor(AttackButton button) => KnocksDown(button) ? _superCost : IsBoostButton(button) ? _boostCost : 0;

    /// <summary>The villain's standing normal for this button (its hit data is reused for the fireball). Medium + Heavy and Light + Medium = heavy.</summary>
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

    /// <summary>Slightly less than the normal attack of the same strength (never 0 if the normal does damage). The boosted one a little more.</summary>
    public int DamageFor(PlayerStatsSO stats, AttackButton button)
    {
        AttackSO normal = NormalFor(stats, button);
        if (normal == null || normal.damage <= 0) return 0;
        int damage = Mathf.Clamp(Mathf.FloorToInt(normal.damage * _damageFactor), 1, normal.damage);
        return IsBoostButton(button) ? Mathf.FloorToInt(damage * _boostDamageFactor) : damage;
    }

    /// <summary>The hit the fireball lands: the matching normal's hit data with the reduced damage.</summary>
    public AttackNetwork HitFor(PlayerStatsSO stats, AttackButton button)
    {
        AttackSO normal = NormalFor(stats, button);
        if (normal == null) return default;
        AttackNetwork hit = State.SetAttack(InputOf(button), normal);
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
        if (IsBoostButton(button))
        {
            hit.hitStun += _boostExtraStun;
            hit.blockStun += _boostExtraStun;
        }
        return hit;
    }

    /// <summary>The fireball on screen doesn't count when a super cancels it.</summary>
    public override bool IsReady(PowerUser user, AttackButton button) =>
        (user.CancellingFrom == this || Fireball.CountActive(user, this) < _maxActive) && user.SuperMeter >= MeterCostFor(button);

    public override bool TryActivate(PowerUser user, AttackButton button)
    {
        if (!IsReady(user, button)) return false;
        int cost = MeterCostFor(button);
        if (cost > 0) user.SimPlayer.arcanaGauge -= cost;
        user.LeaveCancelledMove(); // a super fireball that cancels the uppercut: the rest of the uppercut is gone
        Vector3 start = user.HandPosition(_spawnOffset.x, _spawnOffset.y);
        Fireball.Spawn(user, this, start, user.FacingRight ? 1 : -1, RangeFor(button), SpeedFor(button), RadiusFor(button), ColorFor(button),
            HitFor(user.Player.playerStats, button));
        if (user.Skin != null && user.Skin.TryGetComponent(out FighterAnimation frames)) frames.Cast(button);
        return true;
    }

    /// <summary>Right after it is thrown.</summary>
    public override bool CanSuperCancel(int frames, bool inIt, bool connected) => frames <= _superCancelFrames;
}
