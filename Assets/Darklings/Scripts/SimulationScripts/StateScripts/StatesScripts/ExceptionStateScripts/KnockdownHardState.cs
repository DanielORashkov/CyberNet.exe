using Demonics;
using UnityEngine;

public class KnockdownHardState : State
{
    public override void UpdateLogic(PlayerNetwork player)
    {
        CheckFlip(player);
        bool isShort = player.attackHurtNetwork.IsShortKnockdown;
        if (!player.enter)
        {
            player.player.PlayerUI.DisplayNotification(NotificationTypeEnum.Knockdown);
            player.enter = true;
            player.animation = "Knockdown";
            player.animationFrames = 0;
            player.sound = "Landed";
            player.SetParticle("KnockdownHard", new DemonVector2(player.position.x, player.position.y - 5));
            // Bounces off the floor, except after a short knockdown.
            player.velocity = isShort ? DemonVector2.Zero : new DemonVector2((DemonFloat)0, (DemonFloat)2.1f);
            player.framedataEnum = FramedataTypesEnum.Knockdown;
            CameraShake.Instance.Shake(new CameraShakerNetwork() { intensity = 18, timer = 0.12f });
            if (player.attackHurtNetwork.IsBigLaunch)
            {
                // From that high up he hits the floor harder.
                player.sound = "WallSplat";
                player.SetParticle("Fall", player.position);
                CameraShake.Instance.Shake(new CameraShakerNetwork() { intensity = 34, timer = 0.22f });
            }
            return;
        }
        if (player.position.y > DemonicsPhysics.GROUND_POINT)
            player.velocity = new DemonVector2(player.velocity.x, player.velocity.y - DemonicsPhysics.GRAVITY);
        else
            player.velocity = new DemonVector2(player.velocity.x, 0);
        player.animationFrames++;
        player.framedataEnum = FramedataTypesEnum.Knockdown;
        player.hurtbox.active = false;
        player.animation = "Knockdown";
        // Can't be hit while down, so a fireball that touches him now must not hit him later, once he is up.
        if (isShort)
            ExternalHits.Discard(player);
        ToIdleState(player);
    }
    private void ToIdleState(PlayerNetwork player)
    {
        if (player.animationFrames >= (player.attackHurtNetwork.IsShortKnockdown ? player.attackHurtNetwork.knockdownFrames : 60))
            EnterState(player, "WakeUp");
    }
}