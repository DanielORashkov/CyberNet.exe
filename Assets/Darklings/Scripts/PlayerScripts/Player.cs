using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityGGPO;
public class Player : MonoBehaviour, IHitstop
{
    [SerializeField] private PlayerAnimator _playerAnimator = default;
    [SerializeField] private Assist _assist = default;
    [SerializeField] private Transform _hurtbox = default;
    [SerializeField] protected Transform _effectsParent = default;
    [SerializeField] private Transform _cameraPoint = default;
    [SerializeField] private Transform _keepFlip = default;
    [SerializeField] private TextMeshProUGUI _overheadText = default;
    protected PlayerUI _playerUI;
    private PlayerMovement _playerMovement;
    [HideInInspector] public PlayerStatsSO playerStats;
    protected PlayerComboSystem _playerComboSystem;
    private BrainController _controller;
    private Coroutine _shakeContactCoroutine;
    [HideInInspector] public UnityEvent hitstopEvent;
    [HideInInspector] public UnityEvent hitConnectsEvent;
    [HideInInspector] public UnityEvent parryConnectsEvent;
    public PlayerSimulation PlayerSimulation { get; private set; }
    public PlayerAnimator PlayerAnimator { get { return _playerAnimator; } private set { } }
    public Player OtherPlayer { get; private set; }
    public PlayerMovement OtherPlayerMovement { get; private set; }
    public PlayerUI OtherPlayerUI { get; private set; }
    public PlayerStatsSO PlayerStats { get { return playerStats; } set { } }
    public PlayerUI PlayerUI { get { return _playerUI; } private set { } }
    public AttackSO CurrentAttack { get; set; }
    public ResultAttack ResultAttack { get; set; }
    public Transform CameraPoint { get { return _cameraPoint; } private set { } }
    public int Health { get; set; }
    public int HealthRecoverable { get; set; }
    /// <summary>CyberNet: the rounds he can lose; with the last one the match is over.</summary>
    public const int FullLives = 2;
    public int Lives { get; set; } = FullLives;
    public bool IsPlayerOne { get; set; }
    public DemonFloat AssistGauge { get; set; } = (DemonFloat)1;
    public DemonFloat ArcanaGauge { get; set; }
    public Assist Assist { get { return _assist; } private set { } }
    private Audio _audio;
    private float _cameraHeight;
    private Vector2 _cameraAt, _cameraSpeed, _drawnAt;
    private bool _cameraPlaced;

    void Awake()
    {
        _cameraHeight = _cameraPoint.localPosition.y;
        _playerMovement = GetComponent<PlayerMovement>();
        _playerComboSystem = GetComponent<PlayerComboSystem>();
        PlayerSimulation = GetComponent<PlayerSimulation>();
        _audio = GetComponent<Audio>();
        ResultAttack = new ResultAttack();
    }

    public void SetController()
    {
        _controller = GetComponent<BrainController>();
    }

    public void SetAssist(AssistStatsSO assistStats)
    {
        _assist.SetAssist(assistStats);
        _playerUI.SetAssistName(assistStats.name[0].ToString());
    }

    void Start()
    {
        InitializeStats();
    }
    public void SetPlayerUI(PlayerUI playerUI)
    {
        _playerUI = playerUI;
    }

    public void SetOtherPlayer(Player otherPlayer)
    {
        OtherPlayer = otherPlayer;
        OtherPlayerMovement = otherPlayer.GetComponent<PlayerMovement>();
        OtherPlayerUI = otherPlayer.PlayerUI;
    }

    public void ResetPlayer(Vector2 resetPosition)
    {
        RecallAssist();
        _playerMovement.StopKnockback();
        int index = IsPlayerOne ? 0 : 1;
        GameSimulation._players[index].position = new DemonVector2((DemonFloat)resetPosition.x, (DemonFloat)resetPosition.y);
        _playerMovement.Physics.SetPositionWithRender(new DemonVector2((DemonFloat)GameSimulation._players[index].position.x, (DemonFloat)GameSimulation._players[index].position.y));
        transform.rotation = Quaternion.identity;
        _effectsParent.gameObject.SetActive(true);
        SetHurtbox(true);
        AssistGauge = (DemonFloat)1;
        transform.SetParent(null);
        if (!GameplayManager.Instance.InfiniteArcana)
            ArcanaGauge = (DemonFloat)0;
        StopAllCoroutines();
        StopComboTimer();
        _playerMovement.StopAllCoroutines();
        PlayerAnimator.OnCurrentAnimationFinished.RemoveAllListeners();
        _playerUI.ResetHealthDamaged();
        InitializeStats();
        _playerUI.ShowPlayerIcon();
        hitstopEvent.RemoveAllListeners();
    }

    public void ResetLives()
    {
        Lives = FullLives;
        _playerUI.ResetLives();
    }

    public void MaxHealthStats()
    {
        _playerUI.ResetHealthDamaged();
        Health = playerStats.maxHealth;
        HealthRecoverable = playerStats.maxHealth;
        _playerUI.MaxHealth(Health);
        _playerUI.CheckDemonLimit(Health);
    }

    private void InitializeStats()
    {
        _playerUI.InitializeUI(playerStats, _controller, _overheadText);
        Health = playerStats.maxHealth;
        HealthRecoverable = playerStats.maxHealth;
        _playerUI.SetHealth(Health);
        for (int i = 0; i < playerStats.characterSounds.Count; i++)
            _audio.AddSoundGroup(playerStats.characterSounds[i]);
    }

    public void StartShakeContact()
    {
        _shakeContactCoroutine = StartCoroutine(ShakeContactCoroutine());
    }

    public void StopShakeCoroutine()
    {
        if (_shakeContactCoroutine != null)
        {
            _playerAnimator.transform.localPosition = Vector2.zero;
            StopCoroutine(_shakeContactCoroutine);
            _shakeContactCoroutine = null;
        }
    }

    IEnumerator ShakeContactCoroutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(0.075f);
            PlayerAnimator.transform.localPosition = new Vector2(PlayerAnimator.transform.localPosition.x - 0.03f, PlayerAnimator.transform.localPosition.y);
            yield return new WaitForSeconds(0.075f);
            PlayerAnimator.transform.localPosition = Vector2.zero;
        }
    }

    private void Flip(int xDirection)
    {
        transform.localScale = new Vector3(xDirection, transform.localScale.y, 1);
        _keepFlip.localScale = transform.localScale;
    }

    public bool CheckRecoverableHealth()
    {
        float remainingRecoverableHealth = HealthRecoverable - Health;
        if (remainingRecoverableHealth > 0)
        {
            return true;
        }
        return false;
    }
    public void StopComboTimer()
    {
        // _comboTimerWaitFrames = 0;
        // _playerUI.SetComboTimerActive(false);
        // _playerUI.ResetCombo();
        // _comboTimerPaused = false;
    }

    public void RecallAssist()
    {
        _assist.Recall();
    }

    public bool TakeDamage(AttackSO attack)
    {
        return true;
    }

    public void EnterHitstop()
    {
        _playerMovement.EnterHitstop();
        PlayerAnimator.Pause();
    }

    public void ExitHitstop()
    {
        StopShakeCoroutine();
        _playerMovement.ExitHitstop();
        PlayerAnimator.Resume();
        PlayerAnimator.SpriteNormalEffect();
        hitstopEvent?.Invoke();
        hitstopEvent.RemoveAllListeners();
    }

    public bool IsInHitstop()
    {
        return _playerMovement.IsInHitstop;
    }

    public void LoseLife()
    {
        Lives--;
        OtherPlayerUI.SetLives();
    }

    public void SetHurtbox(bool state)
    {
        for (int i = 0; i < _hurtbox.childCount; i++)
        {
            _hurtbox.GetChild(i).gameObject.SetActive(state);
        }
    }

    public void Pause(bool isPlayerOne)
    {
        if (GameplayManager.Instance.IsTrainingMode)
            _playerUI.OpenTrainingPause(isPlayerOne);
        else
            _playerUI.OpenPauseHold(isPlayerOne);
    }

    public void UnPause()
    {
        if (!GameplayManager.Instance.IsTrainingMode)
            _playerUI.ClosePauseHold();
    }

    public bool IsAnimationFinished(string name, int frames)
    {
        return PlayerAnimator.IsAnimationFinished(name, frames);
    }
    public bool IsAnimationLoop(string name)
    {
        return PlayerAnimator.IsAnimationLoop(name);
    }
    public string ConnectionStatus { get; private set; }
    public int ConnectionProgress { get; private set; }
    public void Simulate(PlayerNetwork playerGs, PlayerConnectionInfo info)
    {
        _playerMovement.SetPosition(playerGs.DrawnPosition);
        _playerUI.SetHealth(playerGs.health);
        _playerUI.SetRecoverableHealth(playerGs.healthRecoverable);
        _playerUI.SetAssist(playerGs.shadowGauge);
        Flip(playerGs.flip);
        MoveCameraPoint(playerGs);
        NetworkDebug(info);
    }

    /// <summary>
    /// CyberNet: the camera looks at the middle between this point of both fighters. The point glides after him, or every
    /// hit, dash and landing would jerk the whole picture. While he is thrown it waits where he is going to land.
    /// </summary>
    private void MoveCameraPoint(PlayerNetwork playerGs)
    {
        Vector2 drawn = playerGs.DrawnPosition;
        bool thrown = playerGs.state == "Grabbed" && playerGs.otherPlayer.state == "Throw";
        Vector2 wanted = thrown ? ThrowState.Landing(playerGs.otherPlayer) : drawn;
        float glide = thrown ? 2f * FightTiming.CameraGlide : FightTiming.CameraGlide; // he takes a while to get there
        // No fighter is this fast: he was put somewhere else, for a new round.
        float far = 40f * Mathf.Max(1f, FightClock.Main.Frames);
        if (!_cameraPlaced || (drawn - _drawnAt).sqrMagnitude > far * far)
        {
            _cameraAt = wanted;
            _cameraSpeed = Vector2.zero;
            _cameraPlaced = true;
        }
        else if (FightClock.Main.Frames > 0f)
            _cameraAt = Vector2.SmoothDamp(_cameraAt, wanted, ref _cameraSpeed, glide / FightTiming.FramesPerSecond, Mathf.Infinity, FightClock.Main.Seconds);
        _drawnAt = drawn;
        _cameraPoint.position = new Vector3(_cameraAt.x, _cameraAt.y + _cameraHeight, 0f);
    }

    private void NetworkDebug(PlayerConnectionInfo info)
    {
#if UNITY_EDITOR
        switch (info.state)
        {
            case PlayerConnectState.Connecting:
                ConnectionStatus = (info.type == GGPOPlayerType.GGPO_PLAYERTYPE_LOCAL) ? "<color=green>P" : "<color=blue>C";
                break;
            case PlayerConnectState.Synchronizing:
                ConnectionProgress = info.connect_progress;
                ConnectionStatus = (info.type == GGPOPlayerType.GGPO_PLAYERTYPE_LOCAL) ? "<color=green>P" : "<color=purple>S";
                break;
            case PlayerConnectState.Disconnected:
                ConnectionStatus = "<color=red>D";
                break;
            case PlayerConnectState.Disconnecting:
                ConnectionStatus = "<color=yellow>W";
                ConnectionProgress = (Utils.TimeGetTime() - info.disconnect_start) * 100 / info.disconnect_timeout;
                break;
        }
#endif
    }
}
