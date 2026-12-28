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

    // CyberNet: how good it is at the rest (BotLevel sets these for each fight). As they are here it plays as it always did.
    /// <summary>Seconds between two of its normal attacks (at random from x to y).</summary>
    public Vector2 AttackEvery { get; set; } = new Vector2(0.15f, 0.3f);
    /// <summary>Battle units between the fighters: it tries its normal attacks only this close. From far away they miss.</summary>
    public float AttackDistance { get; set; } = 80f;
    /// <summary>Share of the opponent's attacks it blocks, when it is free to. 0 = it never blocks on purpose.</summary>
    public float BlockChance { get => _blockChance; set => _blockChance = Mathf.Clamp01(value); }
    /// <summary>Fight frames it takes to see an attack coming before it blocks (at random from x to y).</summary>
    public Vector2Int BlockReaction { get; set; } = new Vector2Int(3, 8);
    private float _blockChance;
    /// <summary>Battle units: an attack from further away is no threat.</summary>
    private const float BlockDistance = 75f;
    /// <summary>The attack (PlayerNetwork.statesEntered) it has made up its mind about, and the fight frames until it blocks it; -1 = it does not.</summary>
    private int _sawAttack = -1, _blockIn = -1;
    private bool _blocking;
    /// <summary>Chance that it guards first when it can act again after a hit, instead of hitting back at once. 0 = never.</summary>
    public float GuardAfterHit { get => _guardAfterHit; set => _guardAfterHit = Mathf.Clamp01(value); }
    /// <summary>It learns: this much is added to that chance, and to BlockChance, for every time in a row it has seen the same attack.</summary>
    public float GuardPerRepeat { get => _guardPerRepeat; set => _guardPerRepeat = Mathf.Clamp01(value); }
    /// <summary>Fight frames it guards then (at random from x to y).</summary>
    public Vector2Int GuardFrames { get; set; } = new Vector2Int(16, 30);
    /// <summary>Share of those guards that are low. A low guard stops everything but an overhead, a high one everything but a low attack; a throw or the harpoon beats both.</summary>
    private const float LowGuards = 0.7f;
    private float _guardAfterHit, _guardPerRepeat;
    private string _lastAttack = "";
    private int _countedAttack = -1, _repeats, _guardFor;
    private bool _wasHit, _guardLow;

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
                if (Fighter()?.combo == 0)
                    _burstDecided = false; // the next combo is a new decision, also when a power takes this frame and he is hit right after it
                if (Abilities != null && Abilities())
                    return;
                Learn();
                if (Block() || Guard())
                {
                    TryPsychicBurst();
                    return;
                }
                Movement();
                bool attacked = true;
                if (_distance <= AttackDistance)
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
        _blocking = false;
        _wasHit = false;
        _guardFor = _repeats = 0;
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

    /// <summary>CyberNet: counts how often in a row the opponent has used the same normal attack.</summary>
    private void Learn()
    {
        PlayerNetwork foe = _guardPerRepeat > 0f ? Fighter()?.otherPlayer : null;
        if (foe == null || foe.state != "Attack" || _countedAttack == foe.statesEntered) return;
        _countedAttack = foe.statesEntered;
        _repeats = foe.attackNetwork.name == _lastAttack ? _repeats + 1 : 0;
        _lastAttack = foe.attackNetwork.name;
    }

    /// <summary>
    /// CyberNet: it sees an attack coming and holds back, low against a low one, until the attack is over. It decides once
    /// for every attack, and takes a moment to see it, so a quick one still gets through. While it is already blocking it
    /// goes on blocking: a throw is the way to open it up. True = it is blocking, so it neither walks nor attacks.
    /// </summary>
    private bool Block()
    {
        float chance = _blockChance + _guardPerRepeat * _repeats;
        PlayerNetwork me = chance > 0f || _blocking ? Fighter() : null, foe = me?.otherPlayer;
        bool guard = me != null && me.state is "Block" or "BlockLow";
        bool threat = foe != null && foe.state == "Attack" && Mathf.Abs((float)(foe.position.x - me.position.x)) <= BlockDistance;
        if (threat && (guard || me.state is "Idle" or "Walk" or "Crouch"))
        {
            if (_sawAttack != foe.statesEntered)
            {
                _sawAttack = foe.statesEntered;
                _blockIn = guard ? 0 : Random.value < chance ? Random.Range(BlockReaction.x, BlockReaction.y + 1) : -1;
            }
            if (_blockIn == 0)
            {
                if (!_blocking) NetworkInput.HoldDirection(_player.IsPlayerOne, Vector2Int.zero); // the new direction has to be a new press
                _blocking = true;
                bool low = foe.attackNetwork.attackType == AttackTypeEnum.Low;
                NetworkInput.HoldDirection(_player.IsPlayerOne, new Vector2Int(-me.flip, low ? -1 : 0));
                return true;
            }
            if (_blockIn > 0) _blockIn--;
        }
        if (!_blocking) return false;
        if (guard) return true; // still held in its block
        _blocking = false;
        NetworkInput.HoldDirection(_player.IsPlayerOne, Vector2Int.zero);
        _movementTimer = _attackTimer = 0f; // and now it is its turn
        return false;
    }

    /// <summary>
    /// CyberNet: out of a hit it does not always hit back at once, it may wait in its guard for a moment, and it does so more and
    /// more often against someone who only knows one attack. True = it holds its guard, so it neither walks nor attacks.
    /// </summary>
    private bool Guard()
    {
        PlayerNetwork me = _guardAfterHit > 0f || _guardPerRepeat > 0f ? Fighter() : null, foe = me?.otherPlayer;
        if (foe == null) return false;
        bool free = me.state is "Idle" or "Walk" or "Crouch";
        if (me.state is "Hurt" or "HurtAir" or "WakeUp") _wasHit = true;
        else if (_wasHit && free)
        {
            _wasHit = false;
            if (Random.value < _guardAfterHit + _guardPerRepeat * _repeats)
            {
                _guardFor = Random.Range(GuardFrames.x, GuardFrames.y + 1);
                _guardLow = Random.value < LowGuards;
                NetworkInput.HoldDirection(_player.IsPlayerOne, Vector2Int.zero); // the new direction has to be a new press
            }
        }
        if (_guardFor <= 0) return false;
        _guardFor--;
        if (_guardFor > 0 && free)
        {
            NetworkInput.HoldDirection(_player.IsPlayerOne, new Vector2Int(-me.flip, _guardLow ? -1 : 0));
            return true;
        }
        _guardFor = 0;
        NetworkInput.HoldDirection(_player.IsPlayerOne, Vector2Int.zero);
        _movementTimer = 0f;
        return false;
    }

    /// <summary>CyberNet: this fighter in the simulation, or null.</summary>
    private PlayerNetwork Fighter()
    {
        if (GameSimulation._players != null)
            foreach (PlayerNetwork fighter in GameSimulation._players)
                if (fighter != null && fighter.player == _player) return fighter;
        return null;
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
                _attackTimer = Random.Range(AttackEvery.x, AttackEvery.y);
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