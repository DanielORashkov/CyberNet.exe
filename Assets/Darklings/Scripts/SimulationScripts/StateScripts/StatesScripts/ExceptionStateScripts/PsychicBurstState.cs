using SharedGame;
using UnityEngine;

/// <summary>
/// CyberNet Psychic Burst (in the style of Guilty Gear): costs the whole burst gauge and can be used
/// while being hit or blocking (to break a combo or pressure) and in neutral, on the ground or in the air.
/// The burst is invulnerable while the blast is out; an opponent it hits is launched and knocked down.
/// If it whiffs or is blocked, the user floats down helpless and can be punished.
/// </summary>
public class PsychicBurstState : State
{
    public const string MoveName = "PsychicBurst";
    /// <summary>Frames from the start of the burst during which nothing can hit the user.</summary>
    public const int InvulnerableFrames = 30;
    public const int DurationFrames = 60;
    /// <summary>He hops off the ground (or higher up) with the blast.</summary>
    private const int HopHeight = 15;

    public override void UpdateLogic(PlayerNetwork player)
    {
        if (!player.enter)
        {
            player.attackNetwork = new AttackNetwork()
            {
                // "Shadowbreak" is the name of the blast's animation and projectile assets.
                name = "Shadowbreak",
                moveName = MoveName,
                impactSound = "",
                attackSound = "",
                hurtEffect = "",
                damage = 0,
                hitstop = 8,
                hitStun = 30,
                blockStun = 15,
                hardKnockdown = true,
                knockbackForce = (DemonFloat)70,
                knockbackArc = 52,
                knockbackDuration = 40,
                cameraShakerNetwork = new CameraShakerNetwork() { intensity = 35, timer = 0.15f }
            };
            SetTopPriority(player);
            CheckFlip(player);
            player.enter = true;
            player.animation = "Shadowbreak";
            player.animationFrames = 0;
            player.sound = "Shadowbreak";
            player.canChainAttack = false;
            player.usedPsychicBurst = true;
            DemonFloat blastHeight = player.position.y + HopHeight + player.pushbox.size.y;
            player.rise = (DemonFloat)HopHeight;
            Rise(player);
            if (player.player.IsPlayerOne)
                GameplayManager.Instance.SetCameraTargets(0.8f, 0.2f);
            else
                GameplayManager.Instance.SetCameraTargets(0.2f, 0.8f);
            player.InitializeProjectile("Shadowbreak", player.attackNetwork, (DemonFloat)0, 0, false);
            player.SetProjectile("Shadowbreak", new DemonVector2(player.position.x, blastHeight), false);
            CameraShake.Instance.Shake(player.attackNetwork.cameraShakerNetwork);
            return;
        }
        Rise(player);
        player.velocity = DemonVector2.Zero;
        player.animation = "Shadowbreak";
        player.animationFrames++;
        if (player.animationFrames <= InvulnerableFrames)
            ExternalHits.Discard(player); // invulnerable: hits pass through
        else
            ToHurtState(player);
        if (!Left(player))
            ToFallState(player);
    }
    private void ToFallState(PlayerNetwork player)
    {
        if (player.animationFrames >= DurationFrames)
        {
            GameplayManager.Instance.SetCameraTargets(0.5f, 0.5f);
            CheckTrainingGauges(player);
            EnterState(player, "Fall");
        }
    }
    private void ToHurtState(PlayerNetwork player)
    {
        if (IsColliding(player))
        {
            player.usedPsychicBurst = false;
            if (player.attackHurtNetwork.moveName == MoveName)
            {
                GameplayManager.Instance.SetCameraTargets(0.5f, 0.5f);
                EnterState(player, "Knockback");
                return;
            }
            if (player.attackHurtNetwork.attackType == AttackTypeEnum.Throw)
                return;
            if (player.attackHurtNetwork.hardKnockdown || player.attackHurtNetwork.softKnockdown && player.position.y > DemonicsPhysics.GROUND_POINT)
            {
                GameplayManager.Instance.SetCameraTargets(0.5f, 0.5f);
                EnterState(player, "Airborne");
            }
            else
            {
                GameplayManager.Instance.SetCameraTargets(0.5f, 0.5f);
                EnterState(player, "HurtAir");
            }
        }
    }
}
