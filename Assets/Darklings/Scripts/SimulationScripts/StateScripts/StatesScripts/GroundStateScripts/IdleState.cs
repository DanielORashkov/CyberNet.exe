using UnityEngine;

public class IdleState : GroundParentState
{
    protected override bool CanDash => true;

    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.animation = "Idle";
            player.enter = true;
            player.animationFrames = 0;
            player.velocity = DemonVector2.Zero;
            return;
        }
        player.animationFrames++;
        player.velocity = DemonVector2.Zero;
        CheckFlip(player);
        base.UpdateLogic(player);
        if (Left(player))
            return;
        if (player.direction.y < 0)
            EnterState(player, "Crouch");
        else if (!ToPreJumpState(player) && player.direction.x != 0)
            EnterState(player, "Walk");
    }
}