using UnityEngine;

public class GrabbedState : State
{
    /// <summary>
    /// CyberNet: for this many fight frames after the grab, the throw button still breaks the throw. A press in the frame of the
    /// grab itself counts as well (it is still new in the next one). The thrower stays where he is meanwhile (ThrowState).
    /// </summary>
    public const int BreakWindow = 6;

    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            CameraShake.Instance.Zoom(20, 0.05f);
            if (player.otherPlayer.state == "Arcana")
                EnterState(player.otherPlayer, "ArcanaEnd");
            else
                EnterState(player.otherPlayer, "Throw");
            player.animation = "HurtAir";
            player.enter = true;
            player.animationFrames = 0;
            player.player.StopShakeCoroutine();
            return;
        }
        player.animationFrames++;
        player.velocity = DemonVector2.Zero;
        ThrowBreak(player);
    }

    private void ThrowBreak(PlayerNetwork player)
    {
        if (player.inputBuffer.CurrentTrigger().pressed && player.inputBuffer.CurrentTrigger().inputEnum == InputEnum.Throw)
        {
            if (player.otherPlayer.state != "Arcana" && player.animationFrames <= BreakWindow)
                Break(player);
        }
    }

    /// <summary>
    /// The throw is broken: both are pushed apart and land on their backs, and nobody takes any damage. CyberNet: also when
    /// the two throw at the same moment (GrabState), so it is shared.
    /// </summary>
    public static void Break(PlayerNetwork player)
    {
        CameraShake.Instance.ZoomDefault(0.1f);
        player.SetParticle("ThrowTech", new DemonVector2((player.position.x + player.otherPlayer.position.x) / 2, player.position.y + (player.pushbox.size.y / 2)));
        player.player.PlayerUI.DisplayNotification(NotificationTypeEnum.ThrowBreak);
        player.sound = "ParryStart";
        // player.SetEffect("Impact", new DemonicsVector2((player.position.x + player.otherPlayer.position.x) / 2, player.position.y + (player.pushbox.size.y / 2)));
        player.CurrentState.EnterState(player, "Knockback");
        player.otherPlayer.CurrentState.EnterState(player.otherPlayer, "Knockback");
    }
}