using System;
using UnityEngine;
using static TrainingSettings;

[Serializable]
public class State
{
    public virtual void UpdateLogic(PlayerNetwork player) { }
    public virtual void Exit(PlayerNetwork player) { }
    public virtual bool ToHurtState(PlayerNetwork player, AttackSO attack) { return false; }
    public virtual bool ToBlockState(PlayerNetwork player, AttackSO attack) { return false; }
    public string StateName { get; set; }
    public void CheckFlip(PlayerNetwork player)
    {
        if (player.otherPlayer.position.x > player.position.x)
        {
            player.flip = 1;
        }
        else if (player.otherPlayer.position.x < player.position.x)
        {
            player.flip = -1;
        }
    }
    public void SetTopPriority(PlayerNetwork player)
    {
        player.spriteOrder = 1;
        player.otherPlayer.spriteOrder = 0;
    }
    public bool IsBlocking(PlayerNetwork player, bool ignoreGuardBreak = false)
    {
        if (ignoreGuardBreak && player.attackHurtNetwork.guardBreak)
            player.player.PlayerUI.DisplayNotification(NotificationTypeEnum.Lock);
        if (player.attackHurtNetwork.guardBreak && !ignoreGuardBreak)
            return false;
        if (AIBlocking(player, player.attackHurtNetwork.attackType))
            return true;
        if (player.attackHurtNetwork.attackType == AttackTypeEnum.Low && player.direction.y >= 0)
            return false;
        if (player.attackHurtNetwork.attackType == AttackTypeEnum.Overhead && player.direction.y < 0)
            return false;
        if (player.flip == 1 && player.direction.x < 0 || player.flip == -1 && player.direction.x > 0)
            return true;
        return false;
    }
    /// <summary>CyberNet: he went into another state during this fight frame, so this one is over.</summary>
    protected bool Left(PlayerNetwork player) => player.CurrentState != this;

    /// <summary>
    /// CyberNet: how old a press may be and still start a move: for the player a moment too early counts as well,
    /// for the CPU only the frame itself and the next one, as before.
    /// </summary>
    protected static int EarlyPress(PlayerNetwork player) => player.isAi ? 1 : FightTiming.EarlyPress;

    /// <summary>
    /// Starts the attack of this press (from inputBuffer.Find). It is a crouching one if down is held now or was held
    /// together with the button. CyberNet: forward or back + a button is the fighter's command normal for it if he has
    /// one, but only out of neutral: in the middle of a chain the button stays the standing attack.
    /// </summary>
    protected void Attack(PlayerNetwork player, int press, bool air = false)
    {
        InputItemNetwork input = player.inputBuffer.triggers[press];
        bool crouch = player.direction.y < 0 || input.crouch && !player.isAi;
        Vector2 direction = new Vector2(player.direction.x * player.flip, crouch ? -1 : 0);
        AttackSO attack = player.state == "Attack" ? null : PlayerComboSystem.GetCommandNormal(player.playerStats, input.inputEnum, direction, air);
        if (attack == null)
            attack = PlayerComboSystem.GetComboAttack(player.playerStats, input.inputEnum, direction, air);
        if (attack == null)
            return;
        player.inputBuffer.Use(press);
        player.pushbackDuration = 0;
        player.attackInput = input.inputEnum;
        player.isAir = air;
        player.isCrouch = crouch && !air;
        player.attackNetwork = SetAttack(player.attackInput, attack);
        EnterState(player, "Attack");
    }

    /// <summary>CyberNet: a hop up into the air over a few frames, so that he does not jump from one spot to the next.</summary>
    protected static void Rise(PlayerNetwork player)
    {
        if (player.rise <= (DemonFloat)0)
            return;
        DemonFloat step = player.rise / 2;
        if (step < (DemonFloat)1)
            step = player.rise < (DemonFloat)1 ? player.rise : (DemonFloat)1;
        player.position = new DemonVector2(player.position.x, player.position.y + step);
        player.rise -= step;
    }

    /// <summary>
    /// CyberNet: the share of the way he has been pushed after this share of the time (0 to 1): a hard shove at first that
    /// slows down until he stands, instead of one speed that starts and stops dead. The distance and the time stay the same.
    /// </summary>
    protected static DemonFloat Shoved(DemonFloat time)
    {
        DemonFloat rest = (DemonFloat)1 - time;
        return (DemonFloat)1 - rest * rest;
    }
    /// <summary>
    /// CyberNet: how high he is on the way he is pushed, after this share of the time, at this x: the line from the start to the
    /// end, and the arc of the hit on top. A push may also go nowhere (both hit each other in the corner, and the attack that
    /// pushes him back has no force): then the height comes from the time. Dividing by that distance stopped the whole fight.
    /// </summary>
    protected static DemonFloat PushHeight(PlayerNetwork player, DemonFloat ratio, DemonFloat nextX, int arcHeight)
    {
        DemonFloat distance = player.pushbackEnd.x - player.pushbackStart.x;
        DemonFloat below = (-0.25f) * distance * distance;
        if (distance == (DemonFloat)0 || below == (DemonFloat)0)
            return DemonFloat.Lerp(player.pushbackStart.y, player.pushbackEnd.y, ratio) + (DemonFloat)(4 * arcHeight) * ratio * ((DemonFloat)1 - ratio);
        DemonFloat baseY = DemonFloat.Lerp(player.pushbackStart.y, player.pushbackEnd.y, (nextX - player.pushbackStart.x) / distance);
        return baseY + arcHeight * (nextX - player.pushbackStart.x) * (nextX - player.pushbackEnd.x) / below;
    }
    public static AttackNetwork SetAttack(InputEnum input, AttackSO attack)
    {
        AttackNetwork attackNetwork = new AttackNetwork()
        {
            damage = attack.damage,
            travelDistance = new DemonVector2((DemonFloat)attack.travelDistance.x, (DemonFloat)attack.travelDistance.y),
            name = attack.name,
            moveName = attack.moveName,
            attackSound = attack.attackSound,
            hurtEffect = attack.hurtEffect,
            moveMaterial = attack.moveMaterial,
            knockbackForce = (DemonFloat)attack.knockbackForce.x,
            knockbackDuration = attack.knockbackDuration,
            hitstop = attack.hitstop,
            impactSound = attack.impactSound,
            hitStun = attack.hitStun,
            blockStun = attack.blockStun,
            knockbackArc = attack.knockbackArc,
            jumpCancelable = attack.jumpCancelable,
            softKnockdown = attack.causesSoftKnockdown,
            hardKnockdown = attack.causesKnockdown,
            projectilePosition = new DemonVector2((DemonFloat)attack.hitEffectPosition.x, (DemonFloat)attack.hitEffectPosition.y),
            comboTimerStarter = input == InputEnum.Heavy ? ComboTimerStarterEnum.Red : ComboTimerStarterEnum.Yellow,
            attackType = attack.attackTypeEnum,
            superArmor = attack.superArmor,
            noCancel = attack.noCancel,
            singleHit = attack.singleHit,
            knockdownFrames = attack.knockdownFrames,
            getUpFrames = attack.getUpFrames,
            bigLaunch = attack.bigLaunch,
            leapHeight = attack.leapHeight,
            leapFrames = attack.leapFrames,
            invulnerableFrames = attack.invulnerableFrames,
        };
        if (attack.cameraShaker != null)
        {
            attackNetwork.cameraShakerNetwork = new CameraShakerNetwork() { intensity = attack.cameraShaker.intensity, timer = attack.cameraShaker.timer };
        }
        return attackNetwork;
    }
    public void ResetPlayer(PlayerNetwork player)
    {
        player.inputBuffer.AddTrigger(new InputItemNetwork()
        {
            inputEnum = InputEnum.Neutral,
            frame = GameSimulation.FramesStatic,
            time = GameSimulation.FramesStatic,
            sequence = true,
            pressed = true
        });
        player.dashDirection = 0;
        player.harpoon = player.hook = null;
        player.vines = player.rootedBy = null;
        player.truck = null;
        player.cast = null;
        player.hookGuard = player.vineGuard = 0;
        player.healthRecoverable = 10000;
        player.health = 10000;
        player.shadowGauge = GameSimulation.maxShadowGauge;
        player.player.PlayerUI.CheckDemonLimit(player.health);
        player.enter = false;
        CheckTrainingGauges(player);
    }
    public void ResetPlayerTraining(PlayerNetwork player)
    {
        ResetPlayer(player);
        ResetCombo(player);
        GameSimulation.Hitstop = 0;
        player.shadow.isOnScreen = false;
        player.shadow.projectile.active = false;
        for (int i = 0; i < player.projectiles.Length; i++)
        {
            player.projectiles[i].active = false;
        }
        EnterState(player, "Idle");
    }
    protected int CalculateDamage(PlayerNetwork player, int damage, float defense)
    {
        DemonFloat calculatedDamage = (DemonFloat)damage / (DemonFloat)defense;
        if (player.combo > 1)
        {
            DemonFloat damageScale = (DemonFloat)1;
            for (int i = 0; i < player.combo; i++)
            {
                damageScale *= (DemonFloat)0.96;
            }
            calculatedDamage *= damageScale;
        }
        int calculatedIntDamage = player.attackHurtNetwork.exactDamage ? damage : (int)calculatedDamage;
        SetResultAttack(player, calculatedIntDamage, player.attackHurtNetwork);
        return calculatedIntDamage;
    }
    protected int CalculateRecoverableDamage(PlayerNetwork player, int damage, float defense)
    {
        if (player.attackHurtNetwork.exactDamage)
            return Mathf.Max(0, damage - 120);
        DemonFloat calculatedDamage = ((DemonFloat)damage / (DemonFloat)defense) - 120;
        if (player.combo > 1)
        {
            DemonFloat damageScale = (DemonFloat)1;
            for (int i = 0; i < player.combo; i++)
            {
                damageScale *= (DemonFloat)0.97;
            }
            calculatedDamage *= damageScale;
        }
        int calculatedIntDamage = (int)calculatedDamage;
        return calculatedIntDamage;
    }

    protected void UpdateFramedata(PlayerNetwork player)
    {
        if (SceneSettings.IsTrainingMode)
            player.framedataEnum = player.player.PlayerAnimator.GetFramedata(player.animation, player.animationFrames);
    }

    private void SetResultAttack(PlayerNetwork player, int calculatedDamage, AttackNetwork attack)
    {
        player.otherPlayer.resultAttack.startUpFrames = attack.startup;
        player.otherPlayer.resultAttack.activeFrames = attack.active;
        player.otherPlayer.resultAttack.recoveryFrames = attack.recovery;
        player.otherPlayer.resultAttack.attackTypeEnum = attack.attackType;
        player.otherPlayer.resultAttack.damage = calculatedDamage;
        player.otherPlayer.resultAttack.comboDamage += calculatedDamage;
    }

    protected void ThrowEnd(PlayerNetwork player)
    {
        CameraShake.Instance.ZoomDefault(0.05f);
        player.combo++;
        TakeDamage(player);
        player.healthRecoverable -= CalculateRecoverableDamage(player, player.attackHurtNetwork.damage, player.playerStats.Defense);
        player.player.PlayerUI.Damaged();
        player.player.PlayerUI.UpdateHealthDamaged(player.healthRecoverable);
        player.player.OtherPlayerUI.IncreaseCombo(player.combo);
        if (player.position.x >= DemonicsPhysics.WALL_RIGHT_POINT)
            player.position = new DemonVector2(DemonicsPhysics.WALL_RIGHT_POINT, player.position.y);
        else if (player.position.x <= DemonicsPhysics.WALL_LEFT_POINT)
            player.position = new DemonVector2(DemonicsPhysics.WALL_LEFT_POINT, player.position.y);
        player.SetParticle(player.attackHurtNetwork.hurtEffect, new DemonVector2(player.position.x, player.position.y));
        GameSimulation.Hitstop = 10;
        HitstopFully(player);
        HitstopFully(player.otherPlayer);
    }
    public void CheckTrainingComboEnd(PlayerNetwork player, bool skipCombo = false)
    {
        if (SceneSettings.IsTrainingMode)
        {
            if (GameplayManager.Instance.InfiniteHealth)
            {
                player.health = 10000;
                player.healthRecoverable = 10000;
            }
            player.player.PlayerUI.CheckDemonLimit(player.health);
            CheckTrainingGauges(player.otherPlayer, skipCombo);
        }
    }
    public void CheckTrainingGauges(PlayerNetwork player, bool skipCombo = false)
    {
        if (SceneSettings.IsTrainingMode && player.otherPlayer.combo == 0 || skipCombo)
        {
            if (GameplayManager.Instance.InfiniteArcana)
            {
                player.arcanaGauge = player.playerStats.Arcana;
            }
            if (GameplayManager.Instance.InfiniteAssist)
            {
                player.shadowGauge = GameSimulation.maxShadowGauge;
            }
        }
    }

    public void EnterState(PlayerNetwork player, string name, bool skipEnter = false)
    {
        if (!player.gotHit || name.Contains("Hurt") || name.Contains("Airborne") || name.Contains("Grabbed") || name.Contains("Block") || name.Contains("Knockback"))
        {
            player.player.PlayerAnimator.NormalMaterial();
            player.framedataEnum = Demonics.FramedataTypesEnum.None;
            player.enter = skipEnter;
            player.state = name;
            player.statesEntered++;
            StateSimulation.SetState(player);
            player.CurrentState.UpdateLogic(player);
        }
    }

    protected void HitstopFully(PlayerNetwork player)
    {
        player.hitstop = true;
        player.shadow.projectile.hitstop = true;
        for (int i = 0; i < player.projectiles.Length; i++)
        {
            player.projectiles[i].hitstop = true;
        }
    }
    public bool AIHurt(PlayerNetwork player)
    {
        if (SceneSettings.IsTrainingMode && player.isAi)
        {
            if (TrainingSettings.OnHit)
            {
                if ((DemonFloat)player.position.y > DemonicsPhysics.GROUND_POINT)
                {
                    player.isAir = true;
                }
                AttackSO attack = PlayerComboSystem.GetComboAttack(player.playerStats, InputEnum.Light, Vector2.zero, player.isAir);
                player.attackNetwork = SetAttack(InputEnum.Light, attack);
                EnterState(player, "Attack");
                return true;
            }
        }
        return false;
    }
    public bool AIBlocking(PlayerNetwork player, AttackTypeEnum attackType)
    {
        if (SceneSettings.IsTrainingMode && player.isAi)
        {
            bool canBlock = false;
            if (TrainingSettings.Block == BlockType.BlockAlways)
                canBlock = true;
            if (TrainingSettings.Block == BlockType.BlockCount && TrainingSettings.BlockCountCurrent > 0)
            {
                TrainingSettings.BlockCountCurrent--;
                canBlock = true;
            }
            if (canBlock)
            {
                if (attackType == AttackTypeEnum.Low)
                    player.direction.y = -1;
                else
                    player.direction.y = 0;
                return true;
            }
        }
        TrainingSettings.BlockCountCurrent = TrainingSettings.BlockCount;
        return false;
    }
    protected void ResetCombo(PlayerNetwork player)
    {
        player.otherPlayer.shadow.usedInCombo = false;
        player.otherPlayer.resultAttack.comboDamage = 0;
        player.player.PlayerUI.SetComboTimerActive(false);
        player.player.StopShakeCoroutine();
        player.player.OtherPlayerUI.ResetCombo();
        player.combo = 0;
        player.comboLocked = false;
        CheckTrainingComboEnd(player);
    }
    /// <param name="throwable">CyberNet: false = a throw goes past him (in the air, or in a back dash).</param>
    protected bool IsColliding(PlayerNetwork player, bool throwable = true)
    {
        if (player.invincible && player.health <= 0)
            return false;
        // Hits from outside the Darklings simulation (CyberNet powers such as the fireball).
        if (ExternalHits.TryTake(player, out AttackNetwork externalAttack, out DemonVector2 externalPosition))
        {
            player.attackHurtNetwork = externalAttack;
            GameSimulation.Hitstop = player.attackHurtNetwork.hitstop;
            player.hitstop = true;
            player.hurtPosition = externalPosition;
            player.gotHit = true;
            return true;
        }
        if (player.otherPlayer.shadow.projectile.active)
        {
            if (DemonicsCollider.Colliding(player.otherPlayer.shadow.projectile.hitbox, player.hurtbox) && !player.otherPlayer.shadow.projectile.hitbox.enter)
            {
                player.attackHurtNetwork = player.otherPlayer.shadow.projectile.attackNetwork;
                GameSimulation.Hitstop = player.attackHurtNetwork.hitstop;
                player.hitstop = true;
                player.otherPlayer.shadow.projectile.hitstop = true;
                player.otherPlayer.shadow.projectile.hitbox.enter = true;
                player.otherPlayer.shadow.projectile.hitstop = true;
                player.hurtPosition = new DemonVector2(player.otherPlayer.shadow.projectile.hitbox.position.x + ((player.otherPlayer.shadow.projectile.hitbox.size.x / 2) * -player.flip), player.otherPlayer.shadow.projectile.hitbox.position.y);
                if (player.otherPlayer.shadow.projectile.destroyOnHit)
                {
                    player.otherPlayer.shadow.projectile.hitbox.enter = false;
                    player.otherPlayer.shadow.projectile.hitstop = false;
                    player.otherPlayer.shadow.projectile.animationFrames = 0;
                    player.otherPlayer.shadow.projectile.active = false;
                    player.otherPlayer.shadow.projectile.hitbox.active = false;
                }
                player.gotHit = true;
                return true;
            }
        }
        for (int i = 0; i < player.otherPlayer.projectiles.Length; i++)
        {
            if (player.otherPlayer.projectiles[i].active)
            {
                if (DemonicsCollider.Colliding(player.otherPlayer.projectiles[i].hitbox, player.hurtbox) && !player.otherPlayer.projectiles[i].hitbox.enter)
                {
                    player.attackHurtNetwork = player.otherPlayer.projectiles[i].attackNetwork;
                    GameSimulation.Hitstop = player.attackHurtNetwork.hitstop;
                    player.hitstop = true;
                    player.otherPlayer.projectiles[i].hitbox.enter = true;
                    player.otherPlayer.projectiles[i].hitstop = true;
                    player.hurtPosition = new DemonVector2(player.position.x, player.position.y + (player.pushbox.size.y / 2));
                    if (player.otherPlayer.projectiles[i].destroyOnHit)
                    {
                        player.otherPlayer.projectiles[i].hitbox.enter = false;
                        player.otherPlayer.projectiles[i].hitstop = false;
                        player.otherPlayer.projectiles[i].animationFrames = 0;
                        player.otherPlayer.projectiles[i].active = false;
                        player.otherPlayer.projectiles[i].hitbox.active = false;
                    }
                    player.gotHit = true;
                    return true;
                }
            }
        }
        if (DemonicsCollider.Colliding(player.otherPlayer.hitbox, player.hurtbox) && !player.otherPlayer.hitbox.enter)
        {
            if (player.otherPlayer.attackNetwork.attackType == AttackTypeEnum.Throw && (!throwable || player.stunFrames == 0 && (DemonFloat)player.position.y > DemonicsPhysics.GROUND_POINT))
                return false;
            player.attackHurtNetwork = player.otherPlayer.attackNetwork;
            GameSimulation.Hitstop = player.attackHurtNetwork.hitstop;
            player.hitstop = true;
            player.otherPlayer.hitbox.enter = true;
            player.otherPlayer.hitstop = true;
            if (player.otherPlayer.isAir)
            {
                player.hurtPosition = new DemonVector2(player.otherPlayer.hitbox.position.x + ((player.otherPlayer.hitbox.size.x / 2) * -player.flip) - (0.3f * -player.flip), player.otherPlayer.hitbox.position.y - (0.1f * -player.flip));
            }
            else
            {
                player.hurtPosition = new DemonVector2(player.otherPlayer.hitbox.position.x + ((player.otherPlayer.hitbox.size.x / 2) * -player.flip) - (0.3f * -player.flip), player.otherPlayer.hitbox.position.y);
            }
            player.gotHit = true;
            return true;
        }
        return false;
    }

    /// <summary>
    /// CyberNet: whatever hits him now takes him out of his state at once: he can't block, and no armor helps. For the attacks
    /// on M, for hanging on the hook and for being held by the vines. True = something did.
    /// </summary>
    protected bool ToHurtUnblocked(PlayerNetwork player)
    {
        if (!IsColliding(player))
            return false;
        AttackNetwork hit = player.attackHurtNetwork;
        if (hit.attackType == AttackTypeEnum.Throw)
        {
            EnterState(player, "Grabbed");
            return true;
        }
        if (DemonicsPhysics.IsInCorner(player))
        {
            player.otherPlayer.knockback = 0;
            player.otherPlayer.pushbackStart = player.otherPlayer.position;
            player.otherPlayer.pushbackEnd = new DemonVector2(player.otherPlayer.position.x + (hit.knockbackForce * -player.otherPlayer.flip), DemonicsPhysics.GROUND_POINT);
            player.otherPlayer.pushbackDuration = hit.knockbackDuration;
        }
        player.player.StopShakeCoroutine();
        player.player.PlayerUI.UpdateHealthDamaged(player.healthRecoverable);
        if (hit.hardKnockdown || hit.moveName == PsychicBurstState.MoveName)
            EnterState(player, "Airborne");
        else if (player.position.y <= DemonicsPhysics.GROUND_POINT && (hit.knockbackArc == 0 || hit.softKnockdown))
            EnterState(player, "Hurt");
        else
            EnterState(player, "HurtAir");
        return true;
    }

    /// <summary>CyberNet: whatever he was doing is over. For being caught by the harpoon or the vines.</summary>
    protected void StopEverything(PlayerNetwork player)
    {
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
    }

    /// <summary>CyberNet: counts and shows being caught like any other hit, only that it never knocks him out.</summary>
    protected void Caught(PlayerNetwork player, AttackNetwork hit)
    {
        player.attackHurtNetwork = hit;
        player.otherPlayer.ArcanaGain(ArcanaGainTypes.AttackOnHit);
        player.ArcanaGain(ArcanaGainTypes.DefendOnHit);
        if (player.combo == 0)
        {
            player.comboTimerStarter = hit.comboTimerStarter;
            player.comboTimer = ComboTimerStarterTypes.GetComboTimerStarterValue(player.comboTimerStarter);
        }
        player.combo++;
        int health = player.health;
        TakeDamage(player);
        player.health = Mathf.Max(1, player.health);
        player.healthRecoverable = Mathf.Max(player.health, player.healthRecoverable - Mathf.Max(0, health - player.health - 120));
        player.player.PlayerUI.Damaged();
        player.player.OtherPlayerUI.IncreaseCombo(player.combo);
        player.player.StopShakeCoroutine();
        player.player.StartShakeContact();
        player.sound = hit.impactSound;
        player.soundGroup = "Hurt";
        player.SetParticle(hit.hurtEffect, player.hurtPosition);
        CameraShake.Instance.Shake(hit.cameraShakerNetwork);
    }

    /// <summary>CyberNet: off the hook or out of the vines without a hit: he can do everything again at once.</summary>
    protected void Free(PlayerNetwork player)
    {
        ResetCombo(player);
        player.player.PlayerUI.UpdateHealthDamaged(player.healthRecoverable);
        player.stunFrames = 0;
        EnterState(player, player.position.y > DemonicsPhysics.GROUND_POINT ? "Fall" : "Idle");
    }

    protected void SuperArmorHurt(PlayerNetwork player)
    {
        player.attackNetwork.superArmor -= 1;
        player.sound = "SuperArmor";
        if (player.attackHurtNetwork.cameraShakerNetwork.timer > 0)
        {
            CameraShake.Instance.Shake(player.attackHurtNetwork.cameraShakerNetwork);
        }
        TakeDamage(player);
        player.healthRecoverable -= CalculateRecoverableDamage(player, player.attackHurtNetwork.damage, player.playerStats.Defense);
        player.otherPlayer.canChainAttack = true;
        player.canChainAttack = false;
        if (GameSimulation.Hitstop <= 0)
        {
            GameSimulation.Hitstop = player.attackHurtNetwork.hitstop;
        }
        player.SetParticle(player.attackHurtNetwork.hurtEffect, player.hurtPosition);
        player.player.PlayerAnimator.SpriteSuperArmorEffect();
        player.player.PlayerUI.Damaged();
        player.player.PlayerUI.UpdateHealthDamaged(player.healthRecoverable);
    }

    /// <summary>Burst gauge gained per point of damage taken (Guilty Gear fills it when you get hit).</summary>
    public const int BurstGainPerDamageDivisor = 4;

    /// <summary>Takes the incoming attack's damage and fills the burst gauge for it.</summary>
    protected void TakeDamage(PlayerNetwork player)
    {
        int damage = CalculateDamage(player, player.attackHurtNetwork.damage, player.playerStats.Defense);
        player.health -= damage;
        if (damage > 0)
            player.shadowGauge = Mathf.Min(GameSimulation.maxShadowGauge, player.shadowGauge + damage / BurstGainPerDamageDivisor);
    }

    /// <summary>Psychic Burst on the burst button (P) with a full gauge: from hitstun, blockstun or neutral.</summary>
    protected bool ToPsychicBurstState(PlayerNetwork player)
    {
        // Knocked out: a burst pressed just before that hit would get him up again, and the round would never end.
        if (player.health <= 0)
            return false;
        int press = player.inputBuffer.Find(InputBufferNetwork.Bursts, EarlyPress(player));
        if (press >= 0)
        {
            if (player.shadowGauge >= GameSimulation.maxShadowGauge)
            {
                player.inputBuffer.Use(press);
                ResetCombo(player);
                player.player.PlayerUI.UpdateHealthDamaged(player.healthRecoverable);
                player.velocity = DemonVector2.Zero;
                player.shadowGauge = 0;
                EnterState(player, PsychicBurstState.MoveName);
                return true;
            }
        }
        return false;
    }
};