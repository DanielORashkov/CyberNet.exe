using UnityEngine;

public class RunState : GroundParentState
{
    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.enter = true;
            player.animation = "Run";
            player.animationFrames = 0;
            player.velocity = new DemonVector2(player.direction.x * player.playerStats.SpeedRun, 0);
            return;
        }
        player.position = new DemonVector2(player.position.x, DemonicsPhysics.GROUND_POINT);
        player.animation = "Run";
        player.animationFrames++;
        player.velocity = new DemonVector2(player.direction.x * player.playerStats.SpeedRun, 0);
        if (DemonicsWorld.Frame % 5 == 0)
        {
            if (player.flip > 0)
            {
                DemonVector2 effectPosition = new DemonVector2(player.position.x - 1, player.position.y);
                player.SetEffect("Ghost", effectPosition, false);
            }
            else
            {
                DemonVector2 effectPosition = new DemonVector2(player.position.x + 1, player.position.y);
                player.SetEffect("Ghost", effectPosition, true);
            }
        }
        base.UpdateLogic(player);
        if (Left(player))
            return;
        // CyberNet: pulling down stops the run, like a walk, and turning around does not run backwards.
        if (player.direction.y < 0)
            EnterState(player, "Crouch");
        else if (ToPreJumpState(player))
            player.runJump = player.jumpDirection != 0;
        else if (player.direction.x * player.flip <= 0)
            EnterState(player, "Idle");
    }

    public override void Exit(PlayerNetwork player)
    {
        base.Exit(player);
        player.soundStop = "Run";
    }
}