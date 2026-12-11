public class FallState : AirParentState
{
    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.enter = true;
            player.animation = "Fall";
            player.animationFrames = 0;
            return;
        }
        player.velocity = new DemonVector2(player.velocity.x, player.velocity.y - DemonicsPhysics.GRAVITY);
        if (player.position.y <= DemonicsPhysics.GROUND_POINT)
        {
            // CyberNet: he has landed. What was pressed now starts from the ground, instead of an air attack that is cut off.
            ToHurtState(player);
            if (!Left(player))
                ToIdleState(player);
            return;
        }
        if (!player.usedPsychicBurst)
            base.UpdateLogic(player);
        else
            ToHurtState(player);
    }
    private void ToIdleState(PlayerNetwork player)
    {
        player.usedPsychicBurst = false;
        player.sound = "Landed";
        player.SetParticle("Fall", new DemonVector2(player.position.x, DemonicsPhysics.GROUND_POINT));
        EnterState(player, "Idle");
    }
}