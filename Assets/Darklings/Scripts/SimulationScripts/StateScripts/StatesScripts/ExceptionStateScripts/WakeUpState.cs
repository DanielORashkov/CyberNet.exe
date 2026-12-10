public class WakeUpState : State
{
    public override void UpdateLogic(PlayerNetwork player)
    {
        CheckFlip(player);
        if (!player.enter)
        {
            player.animation = "WakeUp";
            player.enter = true;
            player.animationFrames = 0;
            return;
        }
        player.hurtbox.active = false;
        player.animationFrames++;
        if (player.attackHurtNetwork.IsShortKnockdown)
            ExternalHits.Discard(player); // as in KnockdownHardState
        ToIdleState(player);
    }
    /// <summary>Frames it takes to get up: the WakeUp animation, unless a short knockdown sets its own.</summary>
    public static int GetUpFrames(PlayerNetwork player)
    {
        AttackNetwork hit = player.attackHurtNetwork;
        return hit.IsShortKnockdown && hit.getUpFrames > 0 ? hit.getUpFrames : DemonicsAnimator.GetMaxAnimationFrames(player.playerStats._animation, "WakeUp");
    }
    private void ToIdleState(PlayerNetwork player)
    {
        if (player.animationFrames >= GetUpFrames(player))
        {
            player.hurtbox.active = true;
            if (AIHurt(player))
                return;
            EnterState(player, "Idle");
        }
    }
}