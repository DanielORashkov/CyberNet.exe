using UnityEngine;

public class CpuController : BaseController
{
    private Transform _otherPlayer;
    private int _movementInputX;
    private float _distance;
    private float _arcanaTimer;
    private float _attackTimer;
    private float _movementTimer;
    private bool _crouch;
    private bool _jump;
    /// <summary>Nothing is pressed.</summary>
    private bool _reset = true;
    [Header("Psychic Burst")]
    [Tooltip("Chance to burst out of a combo when the burst gauge is full.")]
    [SerializeField, Range(0f, 1f)] private float _burstChance = 0.5f;
    [Tooltip("The CPU bursts after taking this many hits of a combo (picked at random per combo).")]
    [SerializeField] private Vector2Int _burstAfterHits = new Vector2Int(3, 5);
    private bool _burstDecided;
    private int _burstAtHit = -1;
    private bool _burstPulse;

    public float BurstChance { get => _burstChance; set => _burstChance = Mathf.Clamp01(value); }

    /// <summary>
    /// CyberNet: what the CPU does besides walking and its normals, from the level (BotAbilities: breaking a throw, the powers).
    /// Asked first in every fight frame the CPU thinks. True = it used that frame, so the CPU neither walks nor attacks in it.
    /// </summary>
    public System.Func<bool> Abilities { get; set; }

    public void SetOtherPlayer(Transform otherPlayer)
    {
        _otherPlayer = otherPlayer;
    }

    // CyberNet: the CPU thinks once per fight frame, so it is just as quick on every computer.
    private const float FrameSeconds = 1f / FightTiming.FramesPerSecond;

    private void OnEnable() => SharedGame.GameManager.BeforeFrame += Think;

    private void OnDisable()
    {
        SharedGame.GameManager.BeforeFrame -= Think;
        LetGo();
    }

    private void Think()
    {
        if (SceneSettings.ReplayMode || GameplayManager.Instance == null || _otherPlayer == null)
            return;
        if (GameplayManager.Instance.HasGameStarted)
        {
            if (!TrainingSettings.CpuOff || !SceneSettings.IsTrainingMode)
            {
                LetGoOfButtons();
                _reset = false;
                if (Abilities != null && Abilities())
                    return;
                Movement();
                bool attacked = true;
                if (_distance <= 80)
                    Attack();
                if (!attacked)
                    Specials();
                TryPsychicBurst();

            }
            else
                LetGo();
        }
        else
            LetGo();
    }

    /// <summary>CyberNet: lets go of everything, so that he does not walk on by himself once the CPU stops steering him.</summary>
    private void LetGo()
    {
        if (_reset || _player == null)
            return;
        _reset = true;
        InputDirection = Vector2Int.zero;
        LetGoOfButtons();
        NetworkInput.HoldDirection(_player.IsPlayerOne, Vector2Int.zero); // until it thinks again
    }

    /// <summary>CyberNet: only its own ones. (It also let go of the other fighter's.)</summary>
    private void LetGoOfButtons()
    {
        if (_player.IsPlayerOne)
        {
            NetworkInput.ONE_LIGHT_INPUT = false;
            NetworkInput.ONE_MEDIUM_INPUT = false;
            NetworkInput.ONE_HEAVY_INPUT = false;
            NetworkInput.ONE_ARCANA_INPUT = false;
            NetworkInput.ONE_GRAB_INPUT = false;
            NetworkInput.ONE_SHADOW_INPUT = false;
            NetworkInput.ONE_NEUTRAL_INPUT = false;
        }
        else
        {
            NetworkInput.TWO_LIGHT_INPUT = false;
            NetworkInput.TWO_MEDIUM_INPUT = false;
            NetworkInput.TWO_HEAVY_INPUT = false;
            NetworkInput.TWO_ARCANA_INPUT = false;
            NetworkInput.TWO_GRAB_INPUT = false;
            NetworkInput.TWO_SHADOW_INPUT = false;
            NetworkInput.TWO_NEUTRAL_INPUT = false;
        }
    }

    private void Movement()
    {
        _distance = Mathf.Abs(_otherPlayer.transform.position.x - transform.position.x);
        _movementTimer -= FrameSeconds;
        _jump = false;
        if (_movementTimer < 0)
        {
            int movementRandom;
            if (_distance <= 80)
            {
                movementRandom = Random.Range(0, 6);
            }
            else
            {
                movementRandom = Random.Range(0, 9);
            }
            int jumpRandom = Random.Range(0, 12);
            int crouchRandom = Random.Range(0, 12);
            int standingRandom = Random.Range(0, 4);
            int dashRandom = Random.Range(0, 8);
            if (_player.IsPlayerOne)
            {
                NetworkInput.ONE_UP_INPUT = false;
            }
            else
            {
                NetworkInput.TWO_UP_INPUT = false;
            }
            switch (movementRandom)
            {
                case 0:
                    if (_player.IsPlayerOne)
                    {
                        NetworkInput.ONE_RIGHT_INPUT = false;
                        NetworkInput.ONE_LEFT_INPUT = false;
                    }
                    else
                    {
                        NetworkInput.TWO_RIGHT_INPUT = false;
                        NetworkInput.TWO_LEFT_INPUT = false;
                    }
                    _movementInputX = 0;
                    break;
                case > 0 and <= 4:
                    _movementInputX = (int)(transform.localScale.x * -1);
                    if (_movementInputX == 1.0f)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_RIGHT_INPUT = false;
                            NetworkInput.ONE_LEFT_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_RIGHT_INPUT = false;
                            NetworkInput.TWO_LEFT_INPUT = true;
                        }
                    }
                    else if (_movementInputX == -1.0f)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_LEFT_INPUT = false;
                            NetworkInput.ONE_RIGHT_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_LEFT_INPUT = false;
                            NetworkInput.TWO_RIGHT_INPUT = true;
                        }
                    }
                    break;
                case > 5:
                    _movementInputX = (int)(transform.localScale.x * 1);
                    if (_movementInputX == 1.0f)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_RIGHT_INPUT = false;
                            NetworkInput.ONE_LEFT_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_RIGHT_INPUT = false;
                            NetworkInput.TWO_LEFT_INPUT = true;
                        }
                    }
                    else if (_movementInputX == -1.0f)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_LEFT_INPUT = false;
                            NetworkInput.ONE_RIGHT_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_LEFT_INPUT = false;
                            NetworkInput.TWO_RIGHT_INPUT = true;
                        }
                    }
                    break;
            }
            if (jumpRandom == 2)
            {
                _jump = true;
                _movementInputX = (int)(transform.localScale.x * 1.0f);
                if (_player.IsPlayerOne)
                {
                    NetworkInput.ONE_UP_INPUT = true;
                }
                else
                {
                    NetworkInput.TWO_UP_INPUT = true;
                }
            }
            if (crouchRandom == 2)
            {
                _crouch = true;
                if (_player.IsPlayerOne)
                {
                    NetworkInput.ONE_DOWN_INPUT = true;
                }
                else
                {
                    NetworkInput.TWO_DOWN_INPUT = true;
                }
            }
            if (standingRandom == 2)
            {
                if (_player.IsPlayerOne)
                {
                    NetworkInput.ONE_DOWN_INPUT = false;
                }
                else
                {
                    NetworkInput.TWO_DOWN_INPUT = false;
                }
            }
            InputDirection = new Vector2Int(_movementInputX, 0);
            _movementTimer = Random.Range(0.2f, 0.35f);
        }
    }

    private void Attack()
    {
        if (IsControllerEnabled)
        {
            _attackTimer -= FrameSeconds;
            if (_attackTimer < 0)
            {
                int lowRandom = Random.Range(0, 2);
                int attackRandom = Random.Range(0, 7);
                if (attackRandom <= 2)
                {
                    if (lowRandom == 0)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_DOWN_INPUT = false;
                            NetworkInput.ONE_LIGHT_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_DOWN_INPUT = false;
                            NetworkInput.TWO_LIGHT_INPUT = true;
                        }
                    }
                    else if (lowRandom == 1)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_DOWN_INPUT = true;
                            NetworkInput.ONE_LIGHT_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_DOWN_INPUT = true;
                            NetworkInput.TWO_LIGHT_INPUT = true;
                        }
                    }
                }
                else if (attackRandom <= 4 && attackRandom > 2)
                {
                    if (lowRandom == 0)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_DOWN_INPUT = false;
                            NetworkInput.ONE_MEDIUM_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_DOWN_INPUT = false;
                            NetworkInput.TWO_MEDIUM_INPUT = true;
                        }
                    }
                    else if (lowRandom == 1)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_DOWN_INPUT = false;
                            NetworkInput.ONE_MEDIUM_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_DOWN_INPUT = true;
                            NetworkInput.TWO_MEDIUM_INPUT = true;
                        }
                    }
                }
                else if (attackRandom <= 6 && attackRandom > 4)
                {
                    if (lowRandom == 0)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_DOWN_INPUT = false;
                            NetworkInput.ONE_HEAVY_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_DOWN_INPUT = false;
                            NetworkInput.TWO_HEAVY_INPUT = true;
                        }
                    }
                    else if (lowRandom == 1)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_DOWN_INPUT = true;
                            NetworkInput.ONE_HEAVY_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_DOWN_INPUT = true;
                            NetworkInput.TWO_HEAVY_INPUT = true;
                        }
                    }
                }
                else
                {
                    if (_player.IsPlayerOne)
                    {
                        NetworkInput.ONE_GRAB_INPUT = true;
                    }
                    else
                    {
                        NetworkInput.TWO_GRAB_INPUT = true;
                    }
                }
                _attackTimer = Random.Range(0.15f, 0.3f);
            }
        }
    }

    /// <summary>
    /// Like a Guilty Gear player, the CPU sometimes bursts out of a combo: once per combo it decides
    /// whether to burst and after how many hits, then bursts when it is in hitstun with a full gauge.
    /// </summary>
    private void TryPsychicBurst()
    {
        if (!IsControllerEnabled || GameSimulation._players == null)
            return;
        PlayerNetwork me = null;
        foreach (PlayerNetwork sim in GameSimulation._players)
            if (sim != null && sim.player == _player) me = sim;
        if (me == null)
            return;
        if (me.combo == 0)
        {
            _burstDecided = false;
            return;
        }
        if (!_burstDecided)
        {
            _burstDecided = true;
            _burstAtHit = Random.value < _burstChance ? Random.Range(_burstAfterHits.x, _burstAfterHits.y + 1) : -1;
        }
        bool inHitstun = me.state == "Hurt" || me.state == "HurtAir";
        if (_burstAtHit > 0 && me.combo >= _burstAtHit && inHitstun && me.shadowGauge >= GameSimulation.maxShadowGauge)
        {
            // Tap the button (press, release, press...) until the burst comes out and empties the gauge.
            _burstPulse = !_burstPulse;
            if (!_burstPulse)
                return;
            if (_player.IsPlayerOne)
                NetworkInput.ONE_SHADOW_INPUT = true;
            else
                NetworkInput.TWO_SHADOW_INPUT = true;
        }
    }

    private void Specials()
    {
        if (IsControllerEnabled)
        {
            _arcanaTimer -= FrameSeconds;
            if (_arcanaTimer < 0)
            {
                int arcanaRandom = Random.Range(0, 2);
                int lowRandom = Random.Range(0, 2);
                if (arcanaRandom == 0)
                {
                    if (_player.IsPlayerOne)
                    {
                        NetworkInput.ONE_SHADOW_INPUT = true;
                    }
                    else
                    {
                        NetworkInput.TWO_SHADOW_INPUT = true;
                    }
                }
                else if (arcanaRandom == 1)
                {
                    if (lowRandom == 0)
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_DOWN_INPUT = false;
                            NetworkInput.ONE_ARCANA_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_DOWN_INPUT = false;
                            NetworkInput.TWO_ARCANA_INPUT = true;
                        }
                    }
                    else
                    {
                        if (_player.IsPlayerOne)
                        {
                            NetworkInput.ONE_DOWN_INPUT = true;
                            NetworkInput.ONE_ARCANA_INPUT = true;
                        }
                        else
                        {
                            NetworkInput.TWO_DOWN_INPUT = true;
                            NetworkInput.TWO_ARCANA_INPUT = true;
                        }

                    }
                    _attackTimer = Random.Range(0.15f, 0.35f);
                    _arcanaTimer = Random.Range(0.4f, 0.85f);
                }
            }
        }
    }

    public override bool Crouch()
    {
        return _crouch;
    }

    public override bool StandUp()
    {
        return !_crouch;
    }

    public override bool Jump()
    {
        return _jump;
    }

    public override void ActivateInput()
    {
        if (!TrainingSettings.CpuOff)
        {
            base.ActivateInput();
        }
    }

    public override void DeactivateInput()
    {
        if (!TrainingSettings.CpuOff)
        {
            base.DeactivateInput();
        }
    }
}