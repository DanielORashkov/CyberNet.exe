using UnityEngine;

public class ThrowState : State
{
    /// <summary>How much higher than on a straight line he is carried over the head.</summary>
    private const int SwingHeight = 10;
    /// <summary>As long as the other one can still break the throw (GrabbedState), the thrower stays where he is.</summary>
    private const int BreakWindow = GrabbedState.BreakWindow;

    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            SetTopPriority(player);
            if (player.direction.x < 0 && player.flip == 1 || player.direction.x > 0 && player.flip == -1)
                player.flip *= -1;
            player.enter = true;
            player.animationFrames = 0;
            player.animation = "Throw";
            player.attackFrames = DemonicsAnimator.GetMaxAnimationFrames(player.playerStats._animation, player.animation);
            return;
        }
        player.otherPlayer.pushbox.active = false;
        player.animationFrames++;
        player.attackFrames--;
        MakeRoom(player);
        Carry(player);
        // if (player.player.PlayerAnimator.GetThrowArcanaEnd(player.animation, player.animationFrames) && player.otherPlayer.state == "Grabbed")
        // {
        // }
        ToIdleState(player);
    }
    /// <summary>
    /// CyberNet: swings the thrown fighter over his head from one grab point to the next and slams him down, instead of
    /// putting him there from one frame to the next. He reaches the last one exactly when the slam hits. After a throw
    /// backwards, for which the thrower turns around, the swing starts behind him, where the other one is.
    /// </summary>
    private static void Carry(PlayerNetwork player)
    {
        PlayerNetwork thrown = player.otherPlayer;
        DemonFloat done = player.player.PlayerAnimator.GetGrabPath(player.animation, player.animationFrames, out int cel, out DemonVector2 from, out DemonVector2 to);
        if (cel == 0) // pulls him close first
        {
            if ((thrown.position.x - player.position.x) * player.flip < 0)
                to = new DemonVector2(-to.x, to.y);
            DemonVector2 close = InStage(player, to);
            thrown.position = new DemonVector2(DemonFloat.Lerp(thrown.position.x, close.x, (DemonFloat)0.4f), DemonFloat.Lerp(thrown.position.y, close.y, (DemonFloat)0.4f));
            thrown.pushbackStart = thrown.position;
            return;
        }
        DemonVector2 start = cel == 1 ? thrown.pushbackStart : InStage(player, from), end = InStage(player, to);
        if (end.y >= start.y) // the swing up starts and ends gently, the slam does not slow down
            done = done * done * ((DemonFloat)3 - done * 2);
        DemonFloat height = DemonFloat.Lerp(start.y, end.y, done);
        if (end.y != start.y)
            height += (DemonFloat)(4 * SwingHeight) * done * ((DemonFloat)1 - done);
        thrown.position = new DemonVector2(DemonFloat.Lerp(start.x, end.x, done), height);
    }
    /// <summary>
    /// CyberNet: when he throws towards a wall that is too close, he steps back from it meanwhile, so that the other one
    /// fits in between. (He used to jump there in the frame of the slam.)
    /// </summary>
    private static void MakeRoom(PlayerNetwork player)
    {
        if (player.animationFrames <= BreakWindow || player.attackFrames < 0)
            return;
        DemonFloat wall = player.flip > 0 ? DemonicsPhysics.WALL_RIGHT_POINT : DemonicsPhysics.WALL_LEFT_POINT;
        DemonFloat missing = player.pushbox.size.x - DemonFloat.Abs(wall - player.position.x);
        if (missing > 0)
            player.position = new DemonVector2(player.position.x - missing / (player.attackFrames + 1) * player.flip, player.position.y);
    }
    /// <summary>The place of a grab point in front of the thrower, but never behind a wall.</summary>
    private static DemonVector2 InStage(PlayerNetwork player, DemonVector2 grabPoint)
    {
        return new DemonVector2(DemonicsPhysics.InStage(player.position.x + grabPoint.x * player.flip), player.position.y + grabPoint.y);
    }
    /// <summary>CyberNet: where the one he is throwing right now is going to hit the floor. The camera waits there (Player).</summary>
    public static Vector2 Landing(PlayerNetwork thrower)
    {
        thrower.player.PlayerAnimator.GetGrabPath(thrower.animation, int.MaxValue, out _, out _, out DemonVector2 last);
        DemonVector2 at = InStage(thrower, last);
        return new Vector2((float)at.x, (float)at.y);
    }
    private void ToIdleState(PlayerNetwork player)
    {
        if (player.attackFrames <= 0)
        {
            if (player.attackFrames <= -1 && !player.hitstop)
            {
                ResetCombo(player.otherPlayer);

                player.otherPlayer.pushbox.active = true;
                if (player.otherPlayer.health <= 0) // CyberNet: not the thrower's own health, or a throw could not end the round
                    EnterState(player.otherPlayer, "Death");
                else
                    EnterState(player.otherPlayer, "HardKnockdown");
                EnterState(player, "Idle");
                return;
            }
            if (!player.hitstop)
            {
                player.otherPlayer.player.StartShakeContact();
                ThrowEnd(player.otherPlayer);
                CameraShake.Instance.Shake(player.attackNetwork.cameraShakerNetwork);
                player.sound = "Impact1";
            }
        }
    }
}