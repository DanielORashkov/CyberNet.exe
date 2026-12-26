using UnityEngine;

public class TauntState : State
{
    public override void UpdateLogic(PlayerNetwork player)
    {
        CheckFlip(player);
        if (!player.enter)
        {
            // CyberNet: the round can end while he is in a combo or on a hook, and he has won. Nothing of it stays for the next one.
            if (player.combo > 0)
                ResetCombo(player);
            if (player.otherPlayer.health <= 0)
                player.comboLocked = true;
            else
                player.comboLocked = false;
            player.enter = true;
            player.animationFrames = 0;
            player.animation = "Taunt";
        }
        // CyberNet: he comes down if the round ended while he was in the air.
        player.velocity = player.position.y > DemonicsPhysics.GROUND_POINT ? new DemonVector2((DemonFloat)0, player.velocity.y - DemonicsPhysics.GRAVITY) : DemonVector2.Zero;
        player.animationFrames++;
        if (GameSimulation.Timer <= 0)
            return;
        ToIdleState(player);
    }
    private void ToIdleState(PlayerNetwork player)
    {
        if (player.animationFrames >= 100 && !player.comboLocked)
        {
            GameSimulation.Run = true;
            EnterState(player, "Idle");
        }
    }
}