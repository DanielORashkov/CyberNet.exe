
using UnityEngine;

public class GrabState : State
{
    /// <summary>CyberNet: two throws that come out at most this many fight frames apart break each other (GrabbedState.Break).</summary>
    public const int ClashFrames = 2;

    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.soundGroup = "Throw";
            SetTopPriority(player);
            CheckFlip(player);
            player.enter = true;
            player.hitbox.enter = false;
            player.animationFrames = 0;
            player.animation = "Grab";
            player.sound = "Hit";
            player.attackFrames = DemonicsAnimator.GetMaxAnimationFrames(player.playerStats._animation, player.animation);
            UpdateFramedata(player);
            return;
        }

        UpdateFramedata(player);
        player.animationFrames++;
        player.attackFrames--;
        player.velocity = DemonVector2.Zero;
        ToHurtState(player);
        if (!Left(player))
            ToIdleState(player);
    }
    private void ToIdleState(PlayerNetwork player)
    {
        if (player.attackFrames <= 0)
        {
            EnterState(player, "Idle");
        }
    }
    /// <summary>
    /// CyberNet: his own throw is under way while the other one's catches him. Did the two come out (nearly) at once? The
    /// fighters take turns in every fight frame, so on a tie the one whose turn comes first used to win, always player 1.
    /// Both counts are fight frames from now until that throw comes out (negative: it is out already). The other one's turn
    /// in this frame may still be to come: then his throw is one animation frame further along than he is now.
    /// </summary>
    private static bool Clashes(PlayerNetwork player)
    {
        PlayerNetwork other = player.otherPlayer;
        if (other.state != "Grab")
            return false;
        bool otherWent = GameSimulation._players != null && GameSimulation._players.Length > 0 && GameSimulation._players[0] == other;
        int mine = FirstActiveFrame(player) - player.animationFrames;
        int his = FirstActiveFrame(other) - (other.animationFrames + (otherWent ? 0 : 1));
        return Mathf.Abs(mine - his) <= ClashFrames;
    }
    /// <summary>CyberNet: the animation frame the throw's hitbox comes out in, read from the fighter's Grab cels.</summary>
    private static int FirstActiveFrame(PlayerNetwork player)
    {
        AnimationSO animation = player.playerStats._animation;
        int frame = 0;
        foreach (AnimationCel cel in animation.GetGroup(animation.GetGroupId("Grab")).animationCel)
        {
            if (cel.hitboxes != null && cel.hitboxes.Count > 0)
                return frame;
            frame += cel.frames;
        }
        return frame;
    }
    private void ToHurtState(PlayerNetwork player)
    {
        if (IsColliding(player))
        {
            player.enter = false;
            if (player.attackHurtNetwork.attackType == AttackTypeEnum.Throw)
            {
                // CyberNet: two throws at the same moment break each other, like a broken throw.
                if (Clashes(player))
                    GrabbedState.Break(player);
                else
                    EnterState(player, "Grabbed");
                return;
            }
            if (DemonicsPhysics.IsInCorner(player))
            {
                player.otherPlayer.knockback = 0;
                player.otherPlayer.pushbackStart = player.otherPlayer.position;
                player.otherPlayer.pushbackEnd = new DemonVector2(player.otherPlayer.position.x + (player.attackHurtNetwork.knockbackForce * -player.otherPlayer.flip), DemonicsPhysics.GROUND_POINT);
                player.otherPlayer.pushbackDuration = player.attackHurtNetwork.knockbackDuration;
            }
            player.player.StopShakeCoroutine();
            player.player.PlayerUI.UpdateHealthDamaged(player.healthRecoverable);
            if (player.attackHurtNetwork.hardKnockdown)
                EnterState(player, "Airborne");
            else
            {
                if (player.attackHurtNetwork.knockbackArc == 0 || player.attackHurtNetwork.softKnockdown)
                    EnterState(player, "Hurt");
                else
                    EnterState(player, "HurtAir");
            }
        }
    }
}