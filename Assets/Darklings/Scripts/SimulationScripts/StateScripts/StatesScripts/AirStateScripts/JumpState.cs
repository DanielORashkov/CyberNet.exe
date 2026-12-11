using UnityEngine;

public class JumpState : AirParentState
{
    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.animation = "Jump";
            player.enter = true;
            player.sound = "Jump";
            if (!player.hasJumped)
                player.SetParticle("Jump", new DemonVector2(player.position.x, DemonicsPhysics.GROUND_POINT));
            else
                player.SetParticle("Fall", new DemonVector2(player.position.x, player.position.y + 18));
            player.hasJumped = true;
            player.animationFrames = 0;
            player.velocity = new DemonVector2((DemonFloat)0, player.playerStats.JumpForce);
            player.inputBuffer.UseJump();
            ToAttackAtTakeOff(player);
            return;
        }
        player.animationFrames++;
        player.velocity = new DemonVector2(player.velocity.x, player.velocity.y - DemonicsPhysics.GRAVITY);
        base.UpdateLogic(player);
        if (!Left(player))
            ToFallState(player);
    }
    private void ToFallState(PlayerNetwork player)
    {
        if (player.velocity.y <= (DemonFloat)0)
        {
            EnterState(player, "Fall");
        }
    }
}