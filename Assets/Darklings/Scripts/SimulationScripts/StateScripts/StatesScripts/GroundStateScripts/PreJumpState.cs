using UnityEngine;

public class PreJumpState : GroundParentState
{
    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.enter = true;
            player.animation = "Crouch";
            player.animationFrames = 0;
            player.velocity = DemonVector2.Zero;
            return;
        }
        player.position = new DemonVector2(player.position.x, DemonicsPhysics.GROUND_POINT);
        player.animationFrames++;
        // CyberNet: a jump out of a run keeps going instead of stopping dead for the take-off.
        player.velocity = player.runJump ? new DemonVector2(JumpForwardState.RunJumpSpeed * player.jumpDirection, 0) : DemonVector2.Zero;
        CheckFlip(player);
        ToHurtState(player);
        if (!Left(player))
            ToJumpState(player);
    }

    private void ToJumpState(PlayerNetwork player)
    {
        if (player.animationFrames > 3)
        {
            if (player.jumpDirection == 0)
                EnterState(player, "Jump");
            else
                EnterState(player, "JumpForward");
        }
    }
    private void ToHurtState(PlayerNetwork player)
    {
        if (IsColliding(player))
        {
            if (player.attackHurtNetwork.attackType == AttackTypeEnum.Throw)
            {
                EnterState(player, "Grabbed");
                return;
            }
            if (player.attackHurtNetwork.moveName == PsychicBurstState.MoveName)
            {
                EnterState(player, "Knockback");
                return;
            }
            if (player.attackHurtNetwork.hardKnockdown || player.attackHurtNetwork.softKnockdown && player.position.y > DemonicsPhysics.GROUND_POINT)
                EnterState(player, "Airborne");
            else
                EnterState(player, "HurtAir");
        }
    }
}