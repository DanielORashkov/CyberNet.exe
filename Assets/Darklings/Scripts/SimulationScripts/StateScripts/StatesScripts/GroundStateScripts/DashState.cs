using UnityEngine;

public class DashState : State
{
    private const int Duration = 15;
    private static readonly float[] BackSpeed = { 0f, 1.5f, 2.5f, 2.8f, 3.85f, 5.0f, 7.5f, 5.5f, 3.3f, 2.8f, 2.5f, 2.5f, 2.5f, 0f, 0f };

    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.enter = true;
            player.sound = "Dash";
            player.animation = "Dash";
            player.animationFrames = 0;
            if (player.dashDirection > 0)
            {
                DemonVector2 effectPosition = new DemonVector2(player.position.x - 1, DemonicsPhysics.GROUND_POINT);
                player.SetParticle("Dash", effectPosition, new Vector2(-90, 90));
            }
            else
            {
                DemonVector2 effectPosition = new DemonVector2(player.position.x + 1, DemonicsPhysics.GROUND_POINT);
                player.SetParticle("Dash", effectPosition, new Vector2(-90, -90));
            }
            player.dashFrames = Duration;
            Dash(player); // off right away, not one frame later
            return;
        }
        // CyberNet: an attack or a throw pressed during the dash comes out as soon as it is over.
        player.inputBuffer.KeepFresh(InputBufferNetwork.Attacks | InputBufferNetwork.Throws, EarlyPress(player));
        bool over = player.dashFrames <= 0;
        if (!over)
            Dash(player);
        ToHurtState(player);
        if (over && !Left(player))
            End(player);
    }

    private void Dash(PlayerNetwork player)
    {
        player.animationFrames = 0;
        if (player.dashDirection * player.flip == 1)
            player.velocity = new DemonVector2((DemonFloat)(player.dashFrames > 2 ? 3.9f : 2.6f) * player.dashDirection, 0);
        else
        {
            player.velocity = new DemonVector2((DemonFloat)BackSpeed[player.dashFrames - 1] * player.dashDirection, 0);
            // A low hop: up on two frames and down again on two.
            if (player.dashFrames == 11 || player.dashFrames == 9)
                player.position += new DemonVector2(0, 1);
            else if (player.dashFrames == 5 || player.dashFrames == 2)
                player.position -= new DemonVector2(0, 1);
        }
        if (player.dashFrames % 5 == 0)
        {
            if (player.flip > 0)
            {
                DemonVector2 effectPosition = new(player.position.x - 1, player.position.y);
                player.SetEffect("Ghost", effectPosition, false);
            }
            else
            {
                DemonVector2 effectPosition = new(player.position.x + 1, player.position.y);
                player.SetEffect("Ghost", effectPosition, true);
            }
        }
        player.dashFrames--;
    }

    private void End(PlayerNetwork player)
    {
        player.velocity = DemonVector2.Zero;
        bool run = player.direction.x * player.flip > 0 && player.dashDirection == player.flip;
        player.dashDirection = 0;
        if (run)
        {
            player.sound = "Run";
            EnterState(player, "Run");
        }
        else
            EnterState(player, "Idle");
    }

    private void ToHurtState(PlayerNetwork player)
    {
        bool forwardDash = player.dashDirection * player.flip == 1;
        if (IsColliding(player, forwardDash)) // a throw misses a back dash
        {
            player.position = new DemonVector2(player.position.x, DemonicsPhysics.GROUND_POINT);
            player.dashDirection = 0;
            player.dashFrames = 0;
            if (player.attackHurtNetwork.moveName == PsychicBurstState.MoveName)
            {
                EnterState(player, "Knockback");
                return;
            }
            if (player.attackHurtNetwork.attackType == AttackTypeEnum.Throw)
            {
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
            if (IsBlocking(player))
            {
                if (player.direction.y < 0)
                    EnterState(player, "BlockLow");
                else
                    EnterState(player, "Block");
            }
            else if (player.attackHurtNetwork.hardKnockdown)
                EnterState(player, "Airborne");
            else if (player.attackHurtNetwork.knockbackArc == 0 || player.attackHurtNetwork.softKnockdown)
                EnterState(player, "Hurt");
            else
                EnterState(player, "HurtAir");
        }
    }
}
