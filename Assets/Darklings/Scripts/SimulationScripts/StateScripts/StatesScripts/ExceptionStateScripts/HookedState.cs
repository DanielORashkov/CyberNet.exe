using UnityEngine;

/// <summary>
/// CyberNet: caught by the other one's harpoon (HarpoonState). He is pulled close to him, down to the floor if he was in the
/// air, and then the hook holds him a little longer. All that time he can't move, block or burst, and anything can hit him.
///
/// He always gets free by himself: this state has its own clock (stunFrames) and waits for nobody. It ends with the first
/// hit he takes (a normal hit from then on), when that clock runs out, when the thrower lets go before he is there (hit or
/// knocked out), and when the round is over.
/// </summary>
public class HookedState : State
{
    public const string Name = "Hooked";

    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            OnEnter(player);
            return;
        }
        player.velocity = DemonVector2.Zero;
        if (!player.hitstop)
        {
            player.animationFrames++;
            player.stunFrames--;
            HarpoonThrow hook = player.hook;
            int frame = hook.pullFrames + hook.move.hold - player.stunFrames;
            bool pulled = frame >= hook.pullFrames;
            bool letGo = !pulled && (player.otherPlayer.state != HarpoonState.Name || player.otherPlayer.harpoon != hook);
            if (letGo || player.stunFrames <= 0 || !GameSimulation.Run)
            {
                Free(player);
                return;
            }
            if (frame <= hook.pullFrames)
                Pull(player, hook, (DemonFloat)frame / (DemonFloat)hook.pullFrames);
            else if (player.animation != "Hurt")
            {
                player.animation = "Hurt"; // on his feet again
                player.animationFrames = 0;
            }
        }
        ToHurtUnblocked(player);
    }

    private void OnEnter(PlayerNetwork player)
    {
        HarpoonThrow hook = player.hook;
        HarpoonMove move = hook.move;
        // Whatever he was doing is over.
        if (player.usedPsychicBurst)
            GameplayManager.Instance.SetCameraTargets(0.5f, 0.5f);
        player.usedPsychicBurst = false;
        player.isAir = false;
        player.isCrouch = false;
        player.canChainAttack = false;
        player.juggleBounce = false;
        player.runJump = false;
        player.hasJumped = false;
        player.dashFrames = 0;
        player.dashDirection = 0;
        player.pushbackDuration = 0;
        player.knockback = 0;
        player.rise = (DemonFloat)0;
        player.velocity = DemonVector2.Zero;
        CheckFlip(player);

        player.enter = true;
        player.animation = "HurtAir";
        player.animationFrames = 0;
        player.stunFrames = hook.pullFrames + move.hold;
        player.hookGuard = move.hookAgainAfter;
        player.pushbackStart = player.position;

        // A hit like any other, only a small one.
        player.attackHurtNetwork = new AttackNetwork()
        {
            name = "Harpoon", moveName = "Harpoon", moveMaterial = "", attackSound = "", impactSound = "Impact4", hurtEffect = "HurtHeavy",
            damage = move.damage, hitstop = move.hitstop, hitStun = move.hold, comboTimerStarter = ComboTimerStarterEnum.Yellow,
            cameraShakerNetwork = new CameraShakerNetwork() { intensity = move.shake.x, timer = move.shake.y },
        };
        player.otherPlayer.ArcanaGain(ArcanaGainTypes.AttackOnHit);
        player.ArcanaGain(ArcanaGainTypes.DefendOnHit);
        if (player.combo == 0)
        {
            player.comboTimerStarter = player.attackHurtNetwork.comboTimerStarter;
            player.comboTimer = ComboTimerStarterTypes.GetComboTimerStarterValue(player.comboTimerStarter);
        }
        player.combo++;
        int health = player.health;
        TakeDamage(player);
        player.health = Mathf.Max(1, player.health); // it never knocks him out
        player.healthRecoverable = Mathf.Max(player.health, player.healthRecoverable - Mathf.Max(0, health - player.health - 120));
        player.player.PlayerUI.Damaged();
        player.player.OtherPlayerUI.IncreaseCombo(player.combo);
        player.player.StopShakeCoroutine();
        player.player.StartShakeContact();
        player.sound = player.attackHurtNetwork.impactSound;
        player.soundGroup = "Hurt";
        player.SetParticle(player.attackHurtNetwork.hurtEffect, player.hurtPosition);
        CameraShake.Instance.Shake(player.attackHurtNetwork.cameraShakerNetwork);
    }

    /// <summary>Along the line to the thrower: it takes up the slack, yanks, and sets him down gently in front of him.</summary>
    private static void Pull(PlayerNetwork player, HarpoonThrow hook, DemonFloat time)
    {
        DemonFloat done = time * time * ((DemonFloat)3 - time * 2);
        DemonFloat from = (player.pushbackStart.x - player.otherPlayer.position.x) * hook.direction;
        DemonFloat to = (DemonFloat)Mathf.Min((float)from, hook.move.pullTo);
        DemonFloat x = DemonicsPhysics.InStage(player.otherPlayer.position.x + DemonFloat.Lerp(from, to, done) * hook.direction);
        player.position = new DemonVector2(x, DemonFloat.Lerp(player.pushbackStart.y, DemonicsPhysics.GROUND_POINT, done));
    }

    /// <summary>Off the hook without a hit: he can do everything again at once.</summary>
    private void Free(PlayerNetwork player)
    {
        ResetCombo(player);
        player.player.PlayerUI.UpdateHealthDamaged(player.healthRecoverable);
        player.stunFrames = 0;
        EnterState(player, player.position.y > DemonicsPhysics.GROUND_POINT ? "Fall" : "Idle");
    }
}
