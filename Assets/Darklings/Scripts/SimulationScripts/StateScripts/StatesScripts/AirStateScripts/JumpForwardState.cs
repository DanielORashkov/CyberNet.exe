using UnityEngine;

public class JumpForwardState : AirParentState
{
    public static readonly DemonFloat RunJumpSpeed = (DemonFloat)2.1f;

    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.animation = "JumpForward";
            player.enter = true;
            player.sound = "Jump";
            if (!player.hasJumped)
                player.SetParticle(player.jumpDirection == 1 ? "JumpLeft" : "JumpRight", new DemonVector2(player.position.x, DemonicsPhysics.GROUND_POINT));
            else
                player.SetParticle("Fall", new DemonVector2(player.position.x, player.position.y + 18));
            player.hasJumped = true;
            player.animationFrames = 0;
            if (player.runJump)
                player.velocity = new DemonVector2(RunJumpSpeed * (DemonFloat)player.jumpDirection, player.playerStats.JumpForce);
            else
                player.velocity = new DemonVector2((DemonFloat)1.6f * (DemonFloat)player.jumpDirection, player.playerStats.JumpForce);
            player.inputBuffer.UseJump();
            ToAttackAtTakeOff(player);
            return;
        }
        player.runJump = false;
        player.animationFrames++;
        player.velocity = new DemonVector2(player.velocity.x, player.velocity.y - (float)DemonicsPhysics.GRAVITY);
        base.UpdateLogic(player);
        if (!Left(player))
            ToFallState(player);
    }
    private void ToFallState(PlayerNetwork player)
    {
        if (player.velocity.y <= (DemonFloat)0)
            EnterState(player, "Fall");
    }
}