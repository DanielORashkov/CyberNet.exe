using Demonics;
using UnityEngine;

public class HurtAirborneState : HurtParentState
{
    private const int KnockoutHitstop = 16;

    public override void UpdateLogic(PlayerNetwork player)
    {
        player.animation = "HurtAir";
        if (!player.enter)
        {
            OnEnter(player);
            return;
        }
        if (player.enter)
            if (player.animationFrames < 4)
            {
                player.animationFrames++;
            }
        base.UpdateLogic(player);
        ToHurtState(player);
        if (Left(player))
            return;
        ToKnockdownState(player);
        if (!Left(player))
            ToWallSplatState(player);
    }

    protected override void OnEnter(PlayerNetwork player)
    {
        base.OnEnter(player);
        if (player.attackHurtNetwork.IsShortKnockdown)
            FitShortKnockdown(player);
        // A knockout's slow motion makes the impact freeze four times as long: no longer than with the other attacks.
        if (player.health <= 0 && player.attackHurtNetwork.IsBigLaunch && GameSimulation.Hitstop > KnockoutHitstop)
            GameSimulation.Hitstop = KnockoutHitstop;
    }

    /// <summary>
    /// CyberNet: the pop's duration is for an opponent on the ground. One hit in the air has further to fall, so
    /// stretch it to keep the same upward kick and the same gravity instead of slamming him down in that time.
    /// A big launch always goes up to the same height above the floor, so he never leaves the screen.
    /// </summary>
    private void FitShortKnockdown(PlayerNetwork player)
    {
        int arc = Mathf.Max(1, player.attackHurtNetwork.knockbackArc);
        int duration = Mathf.Max(2, player.attackHurtNetwork.knockbackDuration);
        DemonFloat height = player.position.y - DemonicsPhysics.GROUND_POINT;
        if (height > (DemonFloat)0)
        {
            DemonFloat rise = (DemonFloat)arc, time = (DemonFloat)duration;
            if (player.attackHurtNetwork.bigLaunch)
            {
                rise = (DemonFloat)arc - height;
                DemonFloat least = (DemonFloat)arc / (DemonFloat)4; // still a kick when he is up there already
                if (rise < least) rise = least;
                time = time * DemonFloat.Sqrt(rise / (DemonFloat)arc); // the same gravity
            }
            DemonFloat stretch = ((DemonFloat)1 + DemonFloat.Sqrt((DemonFloat)1 + height / rise)) / (DemonFloat)2;
            duration = (int)(time * stretch + (DemonFloat)0.5f);
            arc = (int)(rise * stretch * stretch + (DemonFloat)0.5f);
        }
        player.attackHurtNetwork.knockbackArc = arc;
        player.attackHurtNetwork.knockbackDuration = duration;
    }

    private void ToHurtState(PlayerNetwork player)
    {
        if (IsColliding(player))
        {
            player.wasWallSplatted = false;
            CheckFlip(player);
            player.player.StopShakeCoroutine();
            player.player.PlayerUI.UpdateHealthDamaged(player.healthRecoverable);
            if (player.attackHurtNetwork.attackType == AttackTypeEnum.Throw)
            {
                EnterState(player, "Grabbed");
                return;
            }
            if (player.attackHurtNetwork.hardKnockdown || player.attackHurtNetwork.softKnockdown)
            {
                EnterState(player, "Airborne");
            }
            else
            {
                player.comboLocked = false;
                EnterState(player, "HurtAir");
            }
        }
    }
    private void ToWallSplatState(PlayerNetwork player)
    {
        // CyberNet: a short knockdown just drops down the wall.
        if (player.attackHurtNetwork.IsShortKnockdown)
            return;
        if (player.attackHurtNetwork.hardKnockdown && !player.wasWallSplatted)
        {
            if (player.health <= 0)
            {
                return;
            }
            if (player.position.x <= DemonicsPhysics.WALL_LEFT_POINT && player.flip == 1
            || player.position.x >= DemonicsPhysics.WALL_RIGHT_POINT && player.flip == -1)
            {
                player.pushbox.active = true;
                player.player.StopShakeCoroutine();
                EnterState(player, "WallSplat");
            }
        }
    }
    private void ToKnockdownState(PlayerNetwork player)
    {
        if ((DemonFloat)player.position.y <= DemonicsPhysics.GROUND_POINT && (DemonFloat)player.velocity.y <= (DemonFloat)0 && player.knockback > 1)
        {
            if (SceneSettings.IsTrainingMode && player.isAi)
                TrainingSettings.BlockCountCurrent = TrainingSettings.BlockCount;
            player.pushbox.active = true;
            player.comboLocked = false;
            ResetCombo(player);
            player.player.PlayerUI.UpdateHealthDamaged(player.healthRecoverable);
            player.wasWallSplatted = false;
            if (player.health <= 0)
            {
                EnterState(player, "Death");
                return;
            }
            if (player.attackHurtNetwork.softKnockdown)
            {
                EnterState(player, "SoftKnockdown");
            }
            else
            {
                EnterState(player, "HardKnockdown");
            }
        }
    }
    protected override void Knockback(PlayerNetwork player)
    {
        DemonFloat ratio = (DemonFloat)player.knockback / (DemonFloat)player.attackHurtNetwork.knockbackDuration;
        if (player.attackHurtNetwork.IsShortKnockdown)
        {
            // The same arc as below, but without dividing by the distance: it may also be 0 (straight up).
            DemonFloat pop = (DemonFloat)(4 * player.attackHurtNetwork.knockbackArc) * ratio * ((DemonFloat)1 - ratio);
            DemonFloat x = DemonFloat.Lerp(player.pushbackStart.x, player.pushbackEnd.x, ratio);
            if (x > DemonicsPhysics.WALL_RIGHT_POINT) x = DemonicsPhysics.WALL_RIGHT_POINT;
            if (x < DemonicsPhysics.WALL_LEFT_POINT) x = DemonicsPhysics.WALL_LEFT_POINT;
            player.position = new DemonVector2(x, DemonFloat.Lerp(player.pushbackStart.y, player.pushbackEnd.y, ratio) + pop);
            player.knockback++;
            return;
        }
        DemonFloat distance = player.pushbackEnd.x - player.pushbackStart.x;
        DemonFloat nextX = DemonFloat.Lerp(player.pushbackStart.x, player.pushbackEnd.x, ratio);
        DemonFloat baseY = DemonFloat.Lerp(player.pushbackStart.y, player.pushbackEnd.y, (nextX - player.pushbackStart.x) / distance);
        DemonFloat arc = player.attackHurtNetwork.knockbackArc * (nextX - player.pushbackStart.x) * (nextX - player.pushbackEnd.x) / ((-0.25f) * distance * distance);
        DemonVector2 nextPosition = DemonVector2.Zero;
        if (player.attackHurtNetwork.softKnockdown)
        {
            nextPosition = new DemonVector2(nextX, baseY + arc);
        }
        else
        {
            nextPosition = new DemonVector2(nextX, baseY + arc);
        }
        player.position = nextPosition;
        if (player.position.x >= DemonicsPhysics.WALL_RIGHT_POINT)
        {
            player.position = new DemonVector2(DemonicsPhysics.WALL_RIGHT_POINT, player.position.y);
        }
        else if (player.position.x <= DemonicsPhysics.WALL_LEFT_POINT)
        {
            player.position = new DemonVector2(DemonicsPhysics.WALL_LEFT_POINT, player.position.y);
        }
        player.knockback++;
    }
}