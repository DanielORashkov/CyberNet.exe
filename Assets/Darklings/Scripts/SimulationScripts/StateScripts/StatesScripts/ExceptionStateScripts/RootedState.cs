using UnityEngine;

/// <summary>
/// CyberNet: held by the other one's vines (VinesState). Whatever he was doing is over; out of the air they drag him down to the
/// floor, and there they hold him. All that time he can't move, attack, block or burst, and anything can hit him.
///
/// Like the harpoon's hook this waits for nobody: it has its own clock (stunFrames), which also runs in the impact freeze, so
/// the stun is as long as it says. It ends when that clock runs out, with the first hit he takes (a normal hit from then on),
/// and when the round is over.
/// </summary>
public class RootedState : State
{
    public const string Name = "Rooted";

    public override void UpdateLogic(PlayerNetwork player)
    {
        VineMove move = player.rootedBy.move;
        if (!player.enter)
        {
            bool air = player.position.y > DemonicsPhysics.GROUND_POINT;
            StopEverything(player);
            player.enter = true;
            player.animation = air ? "HurtAir" : "Hurt";
            player.animationFrames = 0;
            player.stunFrames = move.stun + 1 + (air ? move.hitstop + move.dragDown : 0); // + 1: the frame he is caught in already counts down
            player.vineGuard = move.againAfter;
            player.pushbackStart = player.position;
            Caught(player, new AttackNetwork()
            {
                name = "Vines", moveName = "Vines", moveMaterial = "", attackSound = "", impactSound = "Impact6", hurtEffect = "",
                hitstop = move.hitstop, hitStun = move.stun, comboTimerStarter = ComboTimerStarterEnum.Yellow,
                cameraShakerNetwork = new CameraShakerNetwork() { intensity = move.shake.x, timer = move.shake.y },
            });
            return;
        }
        player.velocity = DemonVector2.Zero;
        player.stunFrames--;
        if (player.stunFrames <= 0 || !GameSimulation.Run)
        {
            Free(player);
            return;
        }
        if (!player.hitstop)
        {
            player.animationFrames++;
            if (player.position.y > DemonicsPhysics.GROUND_POINT)
            {
                DemonFloat done = (DemonFloat)Mathf.Clamp01(player.animationFrames / (float)move.dragDown);
                player.position = new DemonVector2(player.position.x, DemonFloat.Lerp(player.pushbackStart.y, DemonicsPhysics.GROUND_POINT, done * done));
                if (done >= (DemonFloat)1)
                {
                    player.position = new DemonVector2(player.position.x, DemonicsPhysics.GROUND_POINT);
                    player.animation = "Hurt";
                    player.sound = "Slam";
                }
            }
        }
        ToHurtUnblocked(player);
    }
}
