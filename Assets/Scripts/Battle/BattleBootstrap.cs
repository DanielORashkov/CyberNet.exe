using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Configures a singleplayer Darklings battle before any of the battle managers wake up.
/// Player 1 = keyboard (or first gamepad), Player 2 = CPU.
///
/// The game is played only from the FightSpace scene, which loads this battle scene on top of itself.
/// Started on its own (Play in BattleTest, or BattleTest first in a build), it hands over to FightSpace.
///
/// Later, the rest of CyberNet can call <see cref="Configure"/> before loading the battle scene
/// and set <see cref="SceneSettings.ExitSceneName"/> to return somewhere after the match.
/// </summary>
[DefaultExecutionOrder(-5000)] // before ReplayManager (-1100), GameManager (-500), GameplayManager (-1)
public class BattleBootstrap : MonoBehaviour
{
    [Header("Fighters")]
    [SerializeField] private CharacterTypeEnum _playerCharacter = CharacterTypeEnum.Tasko;
    [SerializeField] private CharacterTypeEnum _cpuCharacter = CharacterTypeEnum.Cinemon;
    [SerializeField] private AssistTypeEnum _playerAssist = AssistTypeEnum.A;
    [SerializeField] private AssistTypeEnum _cpuAssist = AssistTypeEnum.B;
    [Range(0, 10)][SerializeField] private int _playerSkin = 0;
    [Range(0, 10)][SerializeField] private int _cpuSkin = 1;

    [Header("Match")]
    [SerializeField] private StageTypeEnum _stage = StageTypeEnum.Arena;
    [SerializeField] private MusicTypeEnum _music = MusicTypeEnum.Random;
    [Tooltip("Training mode = infinite time, no rounds, training menu.")]
    [SerializeField] private bool _trainingMode = false;
    [Tooltip("Use the first connected gamepad for Player 1 instead of the keyboard (if one is connected).")]
    [SerializeField] private bool _preferGamepad = false;
    [Tooltip("Scene loaded on 'Quit match'. Empty = restart this battle.")]
    [SerializeField] private string _exitSceneName = "";

    [Header("Rendering")]
    [Tooltip("Darklings' own URP asset; swapped in for this scene only and restored afterwards.")]
    [SerializeField] private RenderPipelineAsset _battlePipeline = default;

    /// <summary>The only scene the game is played from; it loads the battle scene additively.</summary>
    public const string EntryScene = "FightSpace";

    /// <summary>Set by Configure() from other scenes; overrides the inspector values once.</summary>
    private static bool _configuredExternally;
    private RenderPipelineAsset _previousPipeline;

    /// <summary>Call from another scene right before loading the battle scene.</summary>
    public static void Configure(CharacterTypeEnum player, CharacterTypeEnum cpu, StageTypeEnum stage,
        bool trainingMode = false, string exitSceneName = "")
    {
        SceneSettings.PlayerOne = (int)player;
        SceneSettings.PlayerTwo = (int)cpu;
        SceneSettings.StageIndex = (int)stage;
        SceneSettings.IsTrainingMode = trainingMode;
        SceneSettings.ExitSceneName = exitSceneName;
        _configuredExternally = true;
    }

    private void Awake()
    {
        if (!_configuredExternally && !SceneManager.GetSceneByName(EntryScene).isLoaded)
        {
            // Not started from FightSpace: switch this scene off before its managers wake up, and go there.
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                root.SetActive(false);
            Debug.Log($"[CyberNet] The game is played from {EntryScene}: loading it.");
            SceneManager.LoadScene(EntryScene);
            return;
        }

        if (_battlePipeline != null)
        {
            _previousPipeline = QualitySettings.renderPipeline;
            _battlePipeline = PhoneQuality.For(_battlePipeline, gameObject);
            QualitySettings.renderPipeline = _battlePipeline;
        }

        if (!_configuredExternally)
        {
            SceneSettings.PlayerOne = (int)_playerCharacter;
            SceneSettings.PlayerTwo = (int)_cpuCharacter;
            SceneSettings.StageIndex = (int)_stage;
            SceneSettings.IsTrainingMode = _trainingMode;
            SceneSettings.ExitSceneName = _exitSceneName;
        }
        _configuredExternally = false;

        SceneSettings.AssistOne = (int)_playerAssist;
        SceneSettings.AssistTwo = (int)_cpuAssist;
        SceneSettings.ColorOne = _playerSkin;
        SceneSettings.ColorTwo = _cpuSkin;
        SceneSettings.MusicName = _music.ToString();
        SceneSettings.Bit1 = false;
        SceneSettings.RandomStage = false;

        // Offline only.
        SceneSettings.IsOnline = false;
        SceneSettings.ReplayMode = false;
        SceneSettings.SceneSettingsDecide = true; // GameplayManager uses these values and starts the local fight.

        // Player 1: human.
        Gamepad gamepad = _preferGamepad ? Gamepad.current : null;
        if (gamepad != null)
        {
            SceneSettings.ControllerOne = gamepad;
            SceneSettings.ControllerOneScheme = "Xbox"; // DemonInput has one gamepad scheme, named "Xbox".
        }
        else
        {
            SceneSettings.ControllerOne = TouchKeys.ForPlayerOne();
            SceneSettings.ControllerOneScheme = ControllerTypeEnum.Keyboard.ToString();
        }

        // Player 2: CPU (a null device makes GameplayManager hand the player to CpuController).
        SceneSettings.ControllerTwo = null;
        SceneSettings.ControllerTwoScheme = ControllerTypeEnum.Cpu.ToString();
    }

    private void OnDestroy()
    {
        if (_battlePipeline != null && QualitySettings.renderPipeline == _battlePipeline)
            QualitySettings.renderPipeline = _previousPipeline;
    }
}
