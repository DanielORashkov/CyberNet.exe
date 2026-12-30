using System;
using UnityEngine;

/// <summary>
/// CyberNet: everything about how the truck plays (TruckState calls it, TruckDrop lets it fall). It is set in the Inspector, on
/// Assets/Powers/Truck. Fight frames: 60 a second. Battle units: a fighter is 28 tall and 18 wide, the stage about 224 wide.
/// </summary>
[Serializable]
public class TruckMove
{
    [Header("Calling it")]
    [Tooltip("Fight frames from the button until the truck drops. So long the warning on the floor follows the opponent; then it stays where it is.")]
    [Min(1)] public int cast = 20;
    [Tooltip("Fight frames it falls. In this time he can dash out from under it.")]
    [Min(2)] public int fall = 28;
    [Tooltip("Fight frames after it drops until the caster can act.")]
    [Min(1)] public int recovery = 16;
    [Tooltip("Battle units above the floor it starts from: above the top of the picture.")]
    [Min(1f)] public float height = 130f;

    [Header("How big it is")]
    [Tooltip("How wide it hits, in battle units. The player is 18 wide.")]
    [Min(1f)] public float width = 44f;
    [Tooltip("How far up from its nose it hits, in battle units.")]
    [Min(1f)] public float tall = 30f;

    [Header("When it hits him")]
    [Tooltip("Share of the opponent's full health it takes, whatever his defense and the combo.")]
    [Range(0f, 1f)] public float damage = 0.25f;
    [Tooltip("Share of that damage that still comes through a block. A block never lets it knock him out. It comes from above: crouching doesn't block it.")]
    [Range(0f, 1f)] public float throughBlock = 0.25f;
    [Tooltip("Fight frames both stand still at the impact.")]
    [Min(0)] public int hitstop = 16;
    [Tooltip("Camera shake when it hits the floor: x = how strong, y = seconds.")]
    public Vector2 shake = new Vector2(48f, 0.4f);
    [Tooltip("Fight frames he lies on his back, and how long he takes to get up.")]
    public Vector2Int knockdown = new Vector2Int(36, 20);
    [Tooltip("Fight frames he stays in his block.")]
    [Min(1)] public int blockStun = 24;

    [Header("Afterwards")]
    [Tooltip("Fight frames the wreck stands there, and how long it takes to fall apart. Nobody can bump into it.")]
    public Vector2Int stays = new Vector2Int(20, 26);
}

/// <summary>What a truck is doing. Warning = only its shadow is there, and follows him.</summary>
public enum TruckPhase { Warning, Falling, Landed, Leaving, Gone }

/// <summary>
/// CyberNet: one truck, from the warning to the last piece. Once it falls it needs nobody any more: it comes down even if the
/// caster is hit, hits the opponent once at most, and goes away by itself. After the end of a round it hurts nobody.
/// </summary>
public class TruckDrop
{
    public TruckMove move;
    public TruckPhase phase;
    /// <summary>Fight frames in this phase.</summary>
    public int frame;
    public DemonFloat x;
    /// <summary>How far its nose is above the floor.</summary>
    public DemonFloat height;
    /// <summary>It has hit him (or his block).</summary>
    public bool hit;

    /// <summary>One fight frame of the truck this fighter has called.</summary>
    public static void Step(PlayerNetwork owner)
    {
        TruckDrop truck = owner.truck;
        if (truck == null || truck.phase == TruckPhase.Gone)
            return;
        PlayerNetwork foe = owner.otherPlayer;
        TruckMove move = truck.move;
        switch (truck.phase)
        {
            case TruckPhase.Warning:
                truck.x = Above(foe, move);
                truck.height = (DemonFloat)move.height;
                if (owner.state != TruckState.Name)
                    truck.phase = TruckPhase.Gone; // hit before it dropped
                break;
            case TruckPhase.Falling:
                truck.frame++;
                float time = Mathf.Min(1f, truck.frame / (float)move.fall);
                truck.height = (DemonFloat)(move.height * (1f - time * time)); // faster and faster
                if (!truck.hit && GameSimulation.Run && HarpoonState.CanBeCaught(foe) && truck.Touches(foe))
                {
                    truck.Hit(foe);
                    if (foe.position.y <= DemonicsPhysics.GROUND_POINT)
                        truck.height = (DemonFloat)0; // on him and on the floor in the same moment
                }
                if (truck.height <= (DemonFloat)0)
                    truck.Land(owner);
                break;
            case TruckPhase.Landed:
            case TruckPhase.Leaving:
                if (GameSimulation.Hitstop > 0)
                    break; // it stands still in the impact freeze too
                truck.frame++;
                bool landed = truck.phase == TruckPhase.Landed;
                if (truck.frame < (landed ? move.stays.x : move.stays.y))
                    break;
                truck.phase = landed ? TruckPhase.Leaving : TruckPhase.Gone;
                truck.frame = 0;
                break;
        }
    }

    /// <summary>Over him, but not behind a wall: it still reaches someone who stands with his back to it.</summary>
    private static DemonFloat Above(PlayerNetwork foe, TruckMove move)
    {
        float edge = Mathf.Max(0f, (float)DemonicsPhysics.ARENA_HALF_WIDTH + 9f - move.width / 2f);
        return (DemonFloat)Mathf.Clamp((float)foe.position.x, -edge, edge);
    }

    private bool Touches(PlayerNetwork foe) => DemonicsCollider.Colliding(new ColliderNetwork()
    {
        position = new DemonVector2(x, DemonicsPhysics.GROUND_POINT + height + (DemonFloat)(move.tall / 2f)),
        size = new DemonVector2((DemonFloat)move.width, (DemonFloat)move.tall),
        active = true
    }, foe.hurtbox);

    private void Hit(PlayerNetwork foe)
    {
        hit = true;
        int damage = Mathf.RoundToInt(foe.playerStats.maxHealth * move.damage);
        ExternalHits.Queue(foe, new AttackNetwork()
        {
            name = "Truck", moveName = "Truck", moveMaterial = "", attackSound = "", impactSound = "WallSplat", hurtEffect = "",
            attackType = AttackTypeEnum.Overhead, damage = damage, exactDamage = true, chipDamage = Mathf.RoundToInt(damage * move.throughBlock), breaksArmor = true,
            hitstop = move.hitstop, hitStun = 30, blockStun = move.blockStun, hardKnockdown = true, singleHit = true,
            knockbackArc = 7, knockbackForce = (DemonFloat)14, knockbackDuration = 15, knockdownFrames = move.knockdown.x, getUpFrames = move.knockdown.y,
            comboTimerStarter = ComboTimerStarterEnum.Red,
            cameraShakerNetwork = new CameraShakerNetwork() { intensity = move.shake.x, timer = move.shake.y },
        }, new DemonVector2(foe.position.x, foe.hurtbox.position.y));
    }

    private void Land(PlayerNetwork owner)
    {
        phase = TruckPhase.Landed;
        frame = 0;
        height = (DemonFloat)0;
        owner.sound = "Slam";
        CameraShake.Instance.Shake(new CameraShakerNetwork() { intensity = move.shake.x, timer = move.shake.y });
    }
}
