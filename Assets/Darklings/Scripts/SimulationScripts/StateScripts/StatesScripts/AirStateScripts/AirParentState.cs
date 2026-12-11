using UnityEngine;

public class AirParentState : State
{
    public override void UpdateLogic(PlayerNetwork player)
    {
        // CyberNet: Arcana, Red Frenzy and the Assist are removed; M is the Psychic Burst.
        if (ToPsychicBurstState(player))
            return;
        ToHurtState(player);
        if (Left(player))
            return;
        ToPressedMove(player);
        if (Left(player))
            return;
        ToJumpForwardState(player);
        if (Left(player))
            return;
        ToJumpState(player);
    }

    /// <summary>CyberNet: the attack of a press from before the take-off comes out with the jump.</summary>
    protected void ToAttackAtTakeOff(PlayerNetwork player)
    {
        // A jump that cancels an attack takes along what was pressed during it.
        int frames = player.juggleBounce || player.isAi ? FightTiming.ChainPress : FightTiming.EarlyPress;
        int press = player.inputBuffer.Find(InputBufferNetwork.Attacks, frames);
        if (press >= 0)
            Attack(player, press, true);
    }

    /// <summary>CyberNet: the newest attack or dash that was pressed now or a moment too early.</summary>
    private void ToPressedMove(PlayerNetwork player)
    {
        int press = player.inputBuffer.Find(InputBufferNetwork.Attacks | InputBufferNetwork.Dashes, EarlyPress(player));
        if (press < 0)
            return;
        InputEnum button = player.inputBuffer.triggers[press].inputEnum;
        if (button != InputEnum.ForwardDash && button != InputEnum.BackDash)
            Attack(player, press, true);
        else if (player.canDoubleJump)
        {
            player.inputBuffer.Use(press);
            player.dashDirection = button == InputEnum.ForwardDash ? 1 : -1;
            EnterState(player, "DashAir");
        }
    }

    private void ToJumpState(PlayerNetwork player)
    {
        if (player.canDoubleJump && player.canChainAttack)
        {
            if (player.direction.y > 0 && !player.hasJumped)
            {
                player.hasJumped = true;
                player.canDoubleJump = false;
                EnterState(player, "Jump");
            }
            else if (player.direction.y <= 0 && player.hasJumped)
            {
                player.hasJumped = false;
            }
        }
    }
    private void ToJumpForwardState(PlayerNetwork player)
    {
        if (player.canDoubleJump && player.canChainAttack)
        {
            if (player.direction.y > 0 && player.direction.x != 0 && !player.hasJumped)
            {
                player.jumpDirection = (int)player.direction.x;
                player.hasJumped = true;
                player.canDoubleJump = false;
                EnterState(player, "JumpForward");
            }
            else if (player.direction.y <= 0 && player.hasJumped)
            {
                player.hasJumped = false;
            }
        }
    }
    protected void ToHurtState(PlayerNetwork player)
    {
        // CyberNet: a throw can't catch him in the air. (This looked at the last hit he took before, so after being
        // thrown once nothing could hit him in the air any more.)
        if (IsColliding(player, false))
        {
            if (IsBlocking(player))
                EnterState(player, "BlockAir");
            else
            {
                if (player.attackHurtNetwork.hardKnockdown || player.attackHurtNetwork.moveName == PsychicBurstState.MoveName || player.attackHurtNetwork.softKnockdown && player.position.y > DemonicsPhysics.GROUND_POINT)
                    EnterState(player, "Airborne");
                else
                    EnterState(player, "HurtAir");
            }
        }
    }
}