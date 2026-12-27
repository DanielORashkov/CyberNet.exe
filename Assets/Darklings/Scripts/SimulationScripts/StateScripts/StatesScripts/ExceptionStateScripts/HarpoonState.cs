using UnityEngine;

/// <summary>
/// CyberNet: throwing the harpoon (HarpoonPower starts it, HarpoonMove has its numbers). He winds up, the harpoon flies
/// straight ahead, and:
/// - it touches the opponent: it hooks him, blocking or not, standing, crouching or in the air (HookedState), and he holds
///   on until he has pulled him close. Super armor doesn't stop it, like it doesn't stop a throw;
/// - it finds nobody, or only someone nothing can hit now (knocked down, getting up, thrown, the start of a burst): it comes
///   back, and he is open all that time.
/// He can be hit the whole time. If he is, he lets go of the line, and the opponent is free (HookedState sees to that).
/// </summary>
public class HarpoonState : State
{
    public const string Name = "Harpoon";

    /// <summary>States in which the harpoon, the vines and the truck can catch a fighter. In all others nothing else can hit him either.</summary>
    private static readonly string[] Catchable =
    {
        "Idle", "Walk", "Crouch", "Run", "Dash", "DashAir", "PreJump", "Jump", "JumpForward", "Fall", "Block", "BlockLow", "BlockAir",
        "Attack", "Grab", "Hurt", "HurtAir", "PsychicBurst", Name, HookedState.Name, RootedState.Name, VinesState.Name, TruckState.Name,
    };

    public override void UpdateLogic(PlayerNetwork player)
    {
        HarpoonThrow harpoon = player.harpoon;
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
            harpoon.phase = HarpoonPhase.WindUp;
            harpoon.frame = 0;
            harpoon.direction = player.flip;
            harpoon.reach = (DemonFloat)0;
            return;
        }
        player.velocity = DemonVector2.Zero;
        ToHurtState(player);
        if (Left(player) || player.hitstop)
            return;
        player.animationFrames++;
        harpoon.frame++;
        switch (harpoon.phase)
        {
            case HarpoonPhase.WindUp:
                if (harpoon.frame < harpoon.move.windUp)
                    break;
                harpoon.phase = HarpoonPhase.Flying;
                harpoon.frame = 1;
                player.sound = "Dash";
                player.soundGroup = "H";
                Fly(player, harpoon);
                break;
            case HarpoonPhase.Flying:
                Fly(player, harpoon);
                break;
            case HarpoonPhase.Pulling:
                if (player.otherPlayer.state != HookedState.Name)
                    harpoon.frame = Mathf.Max(harpoon.frame, harpoon.pullFrames); // something else has hit him off the hook
                if (harpoon.frame >= harpoon.pullFrames + harpoon.move.recovery)
                    End(player);
                break;
            case HarpoonPhase.Returning:
                if (harpoon.frame >= harpoon.move.missRecovery)
                    End(player);
                break;
        }
    }

    private void Fly(PlayerNetwork player, HarpoonThrow harpoon)
    {
        HarpoonMove move = harpoon.move;
        bool first = harpoon.frame == 1;
        // The first time everything from his own body on counts, so nobody is too close for it.
        DemonFloat from = first ? (DemonFloat)0 : harpoon.reach;
        DemonFloat start = first ? (DemonFloat)move.hand.x : harpoon.reach;
        DemonFloat wall = DemonicsPhysics.ARENA_HALF_WIDTH + 8 - player.position.x * harpoon.direction;
        DemonFloat end = (DemonFloat)Mathf.Min(move.range, (float)wall);
        harpoon.reach = (DemonFloat)Mathf.Min((float)end, (float)start + move.speed / FightTiming.FramesPerSecond);
        PlayerNetwork other = player.otherPlayer;
        if (other.hookGuard <= 0 && CanBeCaught(other) && Touches(player, harpoon, from, other))
            Hook(player, harpoon, other);
        else if (harpoon.reach >= end)
            ComeBack(harpoon);
    }

    private static void ComeBack(HarpoonThrow harpoon)
    {
        harpoon.phase = HarpoonPhase.Returning;
        harpoon.frame = 0;
    }

    /// <summary>Is there anything of him between where its point was and where it is now? (It is faster than it is long.)</summary>
    private static bool Touches(PlayerNetwork player, HarpoonThrow harpoon, DemonFloat from, PlayerNetwork other)
    {
        DemonFloat length = harpoon.reach - from;
        return DemonicsCollider.Colliding(new ColliderNetwork()
        {
            position = new DemonVector2(player.position.x + (from + length / 2) * harpoon.direction, player.position.y + (DemonFloat)harpoon.move.hand.y),
            size = new DemonVector2(length, (DemonFloat)harpoon.move.thickness),
            active = true
        }, other.hurtbox);
    }

    public static bool CanBeCaught(PlayerNetwork other)
    {
        if (!GameSimulation.Run || other.health <= 0 || other.invincible)
            return false;
        if (other.state == "PsychicBurst" && other.animationFrames <= PsychicBurstState.InvulnerableFrames
            || other.state == "Attack" && other.animationFrames < other.attackNetwork.invulnerableFrames)
            return false;
        return System.Array.IndexOf(Catchable, other.state) >= 0;
    }

    private void Hook(PlayerNetwork player, HarpoonThrow harpoon, PlayerNetwork other)
    {
        HarpoonMove move = harpoon.move;
        harpoon.phase = HarpoonPhase.Pulling;
        harpoon.frame = 0;
        harpoon.pullFrames = move.PullFramesFor(Mathf.Abs((float)(other.position.x - player.position.x)));
        other.hook = harpoon;
        other.hurtPosition = new DemonVector2(other.hurtbox.position.x - other.hurtbox.size.x / 4 * harpoon.direction, player.position.y + (DemonFloat)move.hand.y);
        player.sound = "SuperArmor";
        EnterState(other, HookedState.Name);
        GameSimulation.Hitstop = move.hitstop;
        if (move.hitstop > 0)
        {
            HitstopFully(player);
            HitstopFully(other);
        }
    }

    private void End(PlayerNetwork player) => EnterState(player, player.direction.y < 0 ? "Crouch" : "Idle");

    private void ToHurtState(PlayerNetwork player)
    {
        if (!ToHurtUnblocked(player))
            return;
        player.player.PlayerUI.DisplayNotification(NotificationTypeEnum.Punish);
    }
}
