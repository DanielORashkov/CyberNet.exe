using UnityEngine;

public class GroundParentState : State
{
    /// <summary>CyberNet: a double tap only starts a dash from standing or walking.</summary>
    protected virtual bool CanDash => false;

    /// <summary>
    /// CyberNet: asked about every hit that reaches a fighter on his feet, before it becomes a hit or a block; true = he parried
    /// it, and whoever answers has done the rest. Nobody answers in the game itself: only Assets/Examples (Parry) uses it.
    /// </summary>
    public static System.Func<PlayerNetwork, bool> Parries;

    public override void UpdateLogic(PlayerNetwork player)
    {
        base.UpdateLogic(player);
        player.canDoubleJump = true;
        player.hasJumped = false;
        player.canJump = true;
        player.juggleBounce = false;
        // CyberNet: Arcana, Blue / Red Frenzy and the Assist are removed; P is the Psychic Burst.
        if (ToPsychicBurstState(player))
            return;
        if (ToPressedMove(player))
            return;
        ToHurtState(player);
    }

    /// <summary>CyberNet: the newest attack, throw or dash that was pressed now or a moment too early.</summary>
    private bool ToPressedMove(PlayerNetwork player)
    {
        int buttons = InputBufferNetwork.Attacks | InputBufferNetwork.Throws;
        if (CanDash)
            buttons |= InputBufferNetwork.Dashes;
        int press = player.inputBuffer.Find(buttons, EarlyPress(player));
        if (press < 0)
            return false;
        switch (player.inputBuffer.triggers[press].inputEnum)
        {
            case InputEnum.Throw:
                player.inputBuffer.Use(press);
                player.attackNetwork = SetAttack(player.attackInput, PlayerComboSystem.GetThrow(player.playerStats));
                EnterState(player, "Grab");
                break;
            case InputEnum.ForwardDash:
            case InputEnum.BackDash:
                player.dashDirection = player.inputBuffer.triggers[press].inputEnum == InputEnum.ForwardDash ? 1 : -1;
                player.inputBuffer.Use(press);
                EnterState(player, "Dash");
                break;
            default:
                Attack(player, press);
                break;
        }
        return Left(player);
    }

    /// <summary>CyberNet: up is held, or was tapped a moment too early.</summary>
    protected bool ToPreJumpState(PlayerNetwork player)
    {
        int x = 0;
        if (player.direction.y <= 0 && (player.isAi || !player.inputBuffer.FindJump(FightTiming.EarlyJump, out x)))
            return false;
        player.jumpDirection = player.direction.x != 0 ? player.direction.x : x;
        player.runJump = false;
        EnterState(player, "PreJump");
        return true;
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
            if (Parries != null && Parries(player))
                return;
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
            else
            {
                if (player.attackHurtNetwork.hardKnockdown || player.attackHurtNetwork.moveName == PsychicBurstState.MoveName)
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
}