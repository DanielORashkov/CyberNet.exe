using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A plain fireball: a red circle flying in a straight line. It disappears after its range or when it
/// touches the opponent, hitting him through the Darklings hurt/block states (see ExternalHits), or his harpoon.
/// </summary>
public class Fireball : MonoBehaviour
{
    private static readonly List<Fireball> Active = new List<Fireball>();
    private static Sprite _circle;

    private PowerUser _owner;
    private FireballPower _power;
    private int _direction;
    private float _range, _speed, _radius;
    private float _travelled;
    private AttackNetwork _hit;
    private CollisionVisualizer _hitboxView;

    public float Travelled => _travelled;
    public float Range => _range;
    /// <summary>Battle units per second.</summary>
    public float Speed => _speed;
    public float Radius => _radius;
    public int Damage => _hit.damage;
    /// <summary>The hit it lands (damage, stun, knockdown).</summary>
    public AttackNetwork Hit => _hit;
    /// <summary>Draws this fireball's hitbox in the hurtbox view (key 5); null until first shown.</summary>
    public CollisionVisualizer HitboxView => _hitboxView;

    public static int CountActive(PowerUser owner, FireballPower power)
    {
        int n = 0;
        foreach (Fireball f in Active) if (f != null && f._owner == owner && f._power == power) n++;
        return n;
    }

    public static Fireball Spawn(PowerUser owner, FireballPower power, Vector3 position, int direction, float range, Color color, AttackNetwork hit) =>
        Spawn(owner, power, position, direction, range, power.Speed, power.Radius, color, hit);

    public static Fireball Spawn(PowerUser owner, FireballPower power, Vector3 position, int direction, float range, float speed, float radius, Color color, AttackNetwork hit)
    {
        var go = new GameObject($"Fireball_{power.name}");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
        go.transform.position = position;
        go.transform.localScale = Vector3.one * (radius * 2f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Circle();
        sr.color = color;
        sr.sortingOrder = 100;
        // Same layer as the fighter art so the Darklings player camera draws it.
        SpriteRenderer skinRenderer = owner.Skin != null ? owner.Skin.Renderer : null;
        if (skinRenderer != null)
        {
            go.layer = skinRenderer.gameObject.layer;
            sr.sortingLayerID = skinRenderer.sortingLayerID;
            sr.sortingOrder = skinRenderer.sortingOrder + 5;
        }

        var fireball = go.AddComponent<Fireball>();
        fireball._owner = owner;
        fireball._power = power;
        fireball._direction = direction;
        fireball._range = range;
        fireball._speed = speed;
        fireball._radius = radius;
        fireball._hit = hit;
        Active.Add(fireball);
        return fireball;
    }

    /// <summary>The fireball that reaches this fighter next, of those flying at him: not yet past him. Null if there is none.</summary>
    public static Fireball NextAt(PlayerNetwork target)
    {
        Fireball next = null;
        foreach (Fireball f in Active)
            if (f != null && f._owner != null && SimPlayer(f._owner.Opponent) == target
                && f.GapTo(target) > -(float)target.hurtbox.size.x - f._radius * 2f
                && (next == null || f.GapTo(target) < next.GapTo(target))) next = f;
        return next;
    }

    /// <summary>Battle units it still has to fly until it touches this fighter's hurtbox. Below 0: it is level with him, or past him.</summary>
    public float GapTo(PlayerNetwork target) =>
        ((float)target.hurtbox.position.x - transform.position.x) * _direction - (float)target.hurtbox.size.x / 2f - _radius;

    private void Update()
    {
        float step = _speed * FightClock.Main.Seconds; // as fast as the rest of the fight
        step = Mathf.Min(step, _range - _travelled);
        transform.position += Vector3.right * (_direction * step);
        _travelled += step;

        UpdateHitboxView();
        if (CutByHarpoon())
            Destroy(gameObject);
        else if (TouchesOpponent())
        {
            HitOpponent();
            Destroy(gameObject);
        }
        else if (_travelled >= _range - 0.001f)
            Destroy(gameObject);
    }

    /// <summary>
    /// The opponent's harpoon flies on the same line, and steel wins: it cuts through a fireball that comes at him, and so
    /// does the tight chain while he pulls. While he still winds up it can hit him.
    /// </summary>
    private bool CutByHarpoon()
    {
        PlayerNetwork target = SimPlayer(_owner != null ? _owner.Opponent : null);
        HarpoonThrow harpoon = target?.harpoon;
        if (harpoon == null || target.state != HarpoonState.Name || harpoon.phase is not (HarpoonPhase.Flying or HarpoonPhase.Pulling)) return false;
        Vector3 p = transform.position;
        float ahead = (p.x - (float)target.position.x) * harpoon.direction, height = p.y - (float)target.position.y;
        if (ahead < 0f || ahead > (float)harpoon.reach + _radius || Mathf.Abs(height - harpoon.move.hand.y) > _radius + harpoon.move.thickness / 2f) return false;
        target.SetParticle("Parry", new DemonVector2((DemonFloat)p.x, (DemonFloat)p.y));
        target.sound = "Parry";
        return true;
    }

    private void HitOpponent()
    {
        Player opponent = _owner != null ? _owner.Opponent : null;
        PlayerNetwork target = SimPlayer(opponent);
        if (target == null || _hit.damage <= 0) return;
        Vector3 p = transform.position;
        ExternalHits.Queue(target, _hit, new DemonVector2((DemonFloat)p.x, (DemonFloat)p.y));
    }

    private static PlayerNetwork SimPlayer(Player player)
    {
        var sim = GameSimulation._players;
        if (player == null || sim == null) return null;
        int index = player.IsPlayerOne ? 0 : 1;
        return index < sim.Length ? sim[index] : null;
    }

    /// <summary>The fireball's own hitbox: a square around the circle, in simulation units.</summary>
    public ColliderNetwork Hitbox
    {
        get
        {
            Vector3 p = transform.position;
            float d = _radius * 2f;
            return new ColliderNetwork
            {
                position = new DemonVector2((DemonFloat)p.x, (DemonFloat)p.y),
                size = new DemonVector2((DemonFloat)d, (DemonFloat)d),
                active = true,
            };
        }
    }

    /// <summary>Overlaps the opponent's real Darklings hurtbox (the box shown with the hurtbox key), same test as Darklings hits.</summary>
    private bool TouchesOpponent()
    {
        PlayerNetwork target = SimPlayer(_owner != null ? _owner.Opponent : null);
        return target != null && DemonicsCollider.Colliding(Hitbox, target.hurtbox);
    }

    /// <summary>In the hurtbox view (key 5) the fireball's hitbox is drawn like every other attack's (yellow).</summary>
    private void UpdateHitboxView()
    {
        if (!TrainingSettings.ShowHurtboxes)
        {
            if (_hitboxView != null) _hitboxView.HideHurtbox();
            return;
        }
        if (_hitboxView == null)
        {
            CollisionVisualizer template = _owner != null && _owner.Player != null && _owner.Player.PlayerSimulation != null
                ? _owner.Player.PlayerSimulation.HitboxVisualizer : null;
            _hitboxView = CollisionVisualizer.Create($"{name}_hitbox", template, gameObject.scene);
        }
        _hitboxView.ShowAttackBox(Hitbox);
    }

    private void OnDestroy()
    {
        Active.Remove(this);
        if (_hitboxView != null) Destroy(_hitboxView.gameObject);
    }

    private static Sprite Circle()
    {
        if (_circle != null) return _circle;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float c = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(c - d + 0.5f)));
            }
        tex.Apply();
        // pixelsPerUnit = size, so the sprite is 1 unit wide and the scale sets the diameter.
        _circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return _circle;
    }
}
