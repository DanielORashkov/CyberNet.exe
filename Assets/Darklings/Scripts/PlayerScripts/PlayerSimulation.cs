using UnityEngine;

public class PlayerSimulation : MonoBehaviour
{
    [SerializeField] private Player _player = default;
    [SerializeField] private InputBuffer _inputBuffer = default;
    [SerializeField] private PlayerAnimator _playerAnimator = default;
    [SerializeField] private Audio _audio = default;
    [SerializeField] private CollisionVisualizer _hurtBoxVisualizer = default;
    [SerializeField] private CollisionVisualizer _hitBoxVisualizer = default;
    [SerializeField] private CollisionVisualizer _pushBoxVisualizer = default;


    /// <summary>CyberNet: after every fight frame, so that no sound and no button gets lost when several run at once.</summary>
    public void AfterFrame(PlayerNetwork playerGs)
    {
        if (!string.IsNullOrEmpty(playerGs.soundGroup))
        {
            _audio.SoundGroup(playerGs.soundGroup).PlayInRandomChance();
            playerGs.soundGroup = "";
        }
        if (!string.IsNullOrEmpty(playerGs.sound))
        {
            _audio.Sound(playerGs.sound).Play();
            playerGs.sound = "";
        }
        if (!string.IsNullOrEmpty(playerGs.soundStop))
        {
            _audio.Sound(playerGs.soundStop).Stop();
            playerGs.soundStop = "";
        }
        _inputBuffer.UpdateBuffer(playerGs.inputList, playerGs.inputBuffer);
    }

    public void Simulate(PlayerNetwork playerGs, PlayerConnectionInfo info)
    {
        if (info.state == PlayerConnectState.Disconnected && playerGs.health > 0)
            _player.PlayerUI.Disconnected();

        _player.Simulate(playerGs, info);
        _player.PlayerUI.SetArcana(playerGs.arcanaGauge);
        _player.PlayerUI.SetComboTimerLock(playerGs.otherPlayer.comboLocked);
        _player.Assist.Simulate(playerGs);
        _playerAnimator.SetAnimation(playerGs.animation, playerGs.animationFrames);
        _playerAnimator.SetInvinsible(playerGs.invisible);
        _playerAnimator.SetSpriteOrder(playerGs.spriteOrder);
        _pushBoxVisualizer.ShowBox(playerGs.pushbox);
        if (TrainingSettings.ShowHurtboxes)
        {
            _hurtBoxVisualizer.ShowHurtbox(playerGs.hurtbox, IsUnderAttack(playerGs));
            _hitBoxVisualizer.ShowAttackBox(playerGs.hitbox);
        }
        else
        {
            _hitBoxVisualizer.HideHurtbox();
            _hitBoxVisualizer.ShowBox(playerGs.hitbox);
            _hurtBoxVisualizer.HideHurtbox();
            _hurtBoxVisualizer.ShowBox(playerGs.hurtbox);
        }
    }

    public CollisionVisualizer HurtboxVisualizer => _hurtBoxVisualizer;
    public CollisionVisualizer HitboxVisualizer => _hitBoxVisualizer;

    /// <summary>
    /// True while any attack of the other fighter overlaps this fighter's hurtbox: his attack hitbox, his
    /// projectiles, his shadow's projectile, or a hit from outside the simulation (CyberNet powers).
    /// Uses the same overlap test as the hit detection (DemonicsCollider.Colliding).
    /// </summary>
    public static bool IsUnderAttack(PlayerNetwork player)
    {
        if (player == null || !player.hurtbox.active)
            return false;
        if (ExternalHits.HasPending(player) || ExternalHits.WasHitRecently(player))
            return true;
        PlayerNetwork other = player.otherPlayer;
        if (other == null)
            return false;
        if (DemonicsCollider.Colliding(other.hitbox, player.hurtbox))
            return true;
        if (other.projectiles != null)
            for (int i = 0; i < other.projectiles.Length; i++)
                if (other.projectiles[i].active && DemonicsCollider.Colliding(other.projectiles[i].hitbox, player.hurtbox))
                    return true;
        if (other.shadow.projectile.active && DemonicsCollider.Colliding(other.shadow.projectile.hitbox, player.hurtbox))
            return true;
        return false;
    }
}
