using UnityEngine;

public class WalkState : GroundParentState
{
    protected override bool CanDash => true;

    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.enter = true;
            player.animationFrames = 0;
            Walk(player); // off right away, not one frame later
            return;
        }
        player.canDoubleJump = true;
        player.animationFrames++;
        Walk(player);
        bool footstep = player.player.PlayerAnimator.GetFootstep(player.animation, player.animationFrames, out int cel);
        if (cel != player.cel && footstep)
        {
            player.cel = cel;
            player.soundGroup = "Footsteps";
        }
        CheckFlip(player);
        base.UpdateLogic(player);
        if (Left(player))
            return;
        if (player.direction.y < 0)
            EnterState(player, "Crouch");
        else if (!ToPreJumpState(player) && player.direction.x == 0)
            EnterState(player, "Idle");
    }

    private void Walk(PlayerNetwork player)
    {
        bool forwardWalk = player.direction.x * player.flip == 1 ? true : false;
        DemonFloat walkSpeed = forwardWalk ? player.playerStats.SpeedWalk : player.playerStats.SpeedWalkBackwards;
        player.animation = forwardWalk ? "WalkForward" : "WalkBackward";
        player.velocity = new DemonVector2(player.direction.x * walkSpeed, 0);
    }
}