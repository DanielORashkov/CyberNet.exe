using UnityEngine;

/// <summary>
/// CyberNet: standing there and calling something, for the attacks on M that don't come out of his own hands (VinesState,
/// TruckState). He winds up, it is released, and he recovers. Anything can hit him the whole time; before the release that
/// stops it, and what it cost is gone.
/// </summary>
public abstract class CastState : State
{
    /// <summary>How long his cast takes, and how far it is. The drawing follows it.</summary>
    public class Cast
    {
        public int windUp, recovery;
        /// <summary>Fight frames since the button, or since the release.</summary>
        public int frame;
        public bool released;
    }

    /// <summary>Whether a fighter is in one of the attacks on M.</summary>
    public static bool IsMAttack(string state) => state is HarpoonState.Name or VinesState.Name or TruckState.Name;

    public override void UpdateLogic(PlayerNetwork player)
    {
        Cast cast = player.cast;
        if (!player.enter)
        {
            CheckFlip(player);
            SetTopPriority(player);
            player.enter = true;
            player.animation = "Taunt"; // standing boxes and nothing that hits; what is drawn is up to FighterAnimation
            player.animationFrames = 0;
            player.velocity = DemonVector2.Zero;
            player.pushbackDuration = 0;
            player.canChainAttack = false;
            player.isAir = false;
            player.isCrouch = false;
            player.sound = "ParryStart";
            cast.frame = 0;
            cast.released = false;
            return;
        }
        player.velocity = DemonVector2.Zero;
        if (ToHurtUnblocked(player))
        {
            player.player.PlayerUI.DisplayNotification(NotificationTypeEnum.Punish);
            return;
        }
        if (player.hitstop)
            return;
        player.animationFrames++;
        cast.frame++;
        if (!cast.released && cast.frame >= cast.windUp && GameSimulation.Run)
        {
            cast.released = true;
            cast.frame = 0;
            player.soundGroup = "H";
            Release(player, cast);
        }
        else if (cast.frame >= (cast.released ? cast.recovery : cast.windUp)) // or the round is over: nothing comes any more
            EnterState(player, player.direction.y < 0 ? "Crouch" : "Idle");
    }

    /// <summary>The moment it happens. It may still change how long he recovers.</summary>
    protected abstract void Release(PlayerNetwork player, Cast cast);
}

/// <summary>
/// CyberNet: the vine trap (VinePower starts it, VineMove has its numbers). It grows under the opponent wherever he goes, and
/// shoots up at the end of the cast: it holds him (RootedState), whatever he was doing, also out of the air or off the harpoon.
/// If he blocks, standing or crouching, there is no stun. It misses him if he is high up in a jump or nothing can hit him.
/// </summary>
public class VinesState : CastState
{
    public const string Name = "Vines";

    /// <summary>States a fighter can block in, if he holds back.</summary>
    private static readonly string[] Free = { "Idle", "Walk", "Crouch", "Jump", "JumpForward", "Fall" };

    public override void UpdateLogic(PlayerNetwork player)
    {
        base.UpdateLogic(player);
        if (player.state == Name && player.vines.phase == VinePhase.Growing)
            player.vines.x = player.otherPlayer.position.x;
    }

    protected override void Release(PlayerNetwork player, Cast cast)
    {
        VineTrap vines = player.vines;
        VineMove move = vines.move;
        PlayerNetwork other = player.otherPlayer;
        vines.x = other.position.x;
        player.sound = "Shadow";
        if (!HarpoonState.CanBeCaught(other) || other.vineGuard > 0 || other.position.y - DemonicsPhysics.GROUND_POINT > (DemonFloat)move.reach)
        {
            vines.phase = VinePhase.Missed;
            cast.recovery = move.missRecovery;
            return;
        }
        other.hurtPosition = new DemonVector2(other.position.x, other.position.y + 8);
        if (Blocks(other))
        {
            vines.phase = VinePhase.Blocked;
            cast.recovery = move.missRecovery;
            other.attackHurtNetwork = new AttackNetwork()
            {
                name = "Vines", moveName = "Vines", moveMaterial = "", attackSound = "", impactSound = "", hurtEffect = "",
                attackType = AttackTypeEnum.Mid, hitstop = move.hitstop, blockStun = move.blockStun,
                cameraShakerNetwork = new CameraShakerNetwork() { intensity = move.shake.x, timer = move.shake.y },
            };
            EnterState(other, other.position.y > DemonicsPhysics.GROUND_POINT ? "BlockAir" : other.direction.y < 0 ? "BlockLow" : "Block");
        }
        else
        {
            vines.phase = VinePhase.Holding;
            cast.recovery = move.recovery;
            other.rootedBy = vines;
            EnterState(other, RootedState.Name);
        }
        GameSimulation.Hitstop = move.hitstop;
        if (move.hitstop > 0)
        {
            HitstopFully(player);
            HitstopFully(other);
        }
    }

    private static bool Blocks(PlayerNetwork other) => other.state is "Block" or "BlockLow" or "BlockAir"
        || other.direction.x * other.flip < 0 && System.Array.IndexOf(Free, other.state) >= 0;
}

/// <summary>
/// CyberNet: calling the truck (TruckPower starts it, TruckMove has its numbers). While he calls it a warning follows the
/// opponent over the floor. Then it stays, the truck drops onto that place (TruckDrop), and he can already move again before it lands.
/// </summary>
public class TruckState : CastState
{
    public const string Name = "Truck";

    protected override void Release(PlayerNetwork player, Cast cast)
    {
        player.truck.phase = TruckPhase.Falling;
        player.truck.frame = 0;
        player.sound = "Dash";
    }
}
