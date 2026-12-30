using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Lives in the CyberNet level (FightSpace). Loads the Darklings singleplayer battle on top of it and
/// dresses it up with the level: CyberNet background instead of the Darklings stage, CyberNet characters
/// instead of the Darklings sprites, and the CyberNet bars (FightHud). The level's own four bars are not drawn any more, but
/// still say how full health and burst are.
/// </summary>
public class CyberNetBattleLoader : MonoBehaviour
{
    [Header("Battle")]
    [SerializeField] private string _battleScene = "BattleTest";
    [Tooltip("Darklings fighter whose moves/hitboxes Player 1 uses.")]
    [SerializeField] private CharacterTypeEnum _playerOneMoves = CharacterTypeEnum.Tasko;
    [Tooltip("Darklings fighter whose moves/hitboxes the CPU uses.")]
    [SerializeField] private CharacterTypeEnum _playerTwoMoves = CharacterTypeEnum.Cinemon;

    [Header("Level (this scene)")]
    [SerializeField] private Transform _levelRoot = default;
    [SerializeField] private GameObject _levelCamera = default;
    [SerializeField] private GameObject _levelEventSystem = default;
    [Tooltip("Level units -> battle units. The level was built for an orthographic size of 5, Darklings uses 70.")]
    [SerializeField] private float _levelScale = 14f;
    [Tooltip("Where the level's origin ends up in the battle (Darklings camera looks at y = -5).")]
    [SerializeField] private Vector2 _levelOffset = new Vector2(0f, -5f);
    [Tooltip("Fighters stop this far (battle units) inside the edge of the map.")]
    [SerializeField] private float _wallMargin = 12f;
    [Tooltip("The metal platform of the level the fighters stand on. Its top surface becomes the floor of the fight. Empty = the Darklings floor (y = -72).")]
    [SerializeField] private SpriteRenderer _floor = default;
    [Tooltip("Where the floor's top surface is in its picture: share of the picture's height, from its top edge.")]
    [SerializeField, Range(0f, 1f)] private float _floorSurface = 9f / 109f;
    [Tooltip("Repeat the background sideways so the camera never sees its edge.")]
    [SerializeField] private bool _loopBackground = true;
    [Tooltip("How far (battle units, each side) the repeated background reaches.")]
    [SerializeField] private float _loopCoverage = 500f;

    [Header("Darklings visuals")]
    [Tooltip("Hide Darklings' character-specific attack visuals: projectiles, assists and these effect groups. Generic hit sparks/particles stay.")]
    [SerializeField] private bool _hideDarklingsAttackVisuals = true;
    [SerializeField] private string[] _hiddenEffectGroups = { "Ghost", "GhostArcana", "VanishAppear", "VanishDisappear" };

    [Header("Characters")]
    [SerializeField] private Transform _levelCharactersRoot = default;
    [Tooltip("Player 1's frames (idle, run, jump, attacks, hurt...). Empty = the single drawing of Player One Look.")]
    [SerializeField] private FighterSheet _playerOneSheet = default;
    [Tooltip("Player 2's frames. Empty = the single drawing of Player Two Look.")]
    [SerializeField] private FighterSheet _playerTwoSheet = default;
    [SerializeField] private SpriteRenderer _playerOneLook = default;
    [SerializeField] private SpriteRenderer _playerTwoLook = default;
    [Tooltip("Only for a single drawing: a sheet says itself which way it looks.")]
    [SerializeField] private bool _playerOneSpriteFacesRight = true;
    [SerializeField] private bool _playerTwoSpriteFacesRight = false;
    [Tooltip("Player 1's height in battle units (Darklings fighters are roughly this tall). With two sheets Player 2 is drawn " +
             "with pixels of the same size, so the two keep the sizes they have in their art.")]
    [SerializeField] private float _fighterHeight = 28f;

    [Header("Villain")]
    [Tooltip("The villain's inventory: his items / augments, which are his powers.")]
    [SerializeField] private PowerInventory _villainInventory = default;
    [Tooltip("The villain is the player (Player 1). Untick to give the powers to Player 2.")]
    [SerializeField] private bool _villainIsPlayerOne = true;
    [Tooltip("The CPU opponent gets the same powers (the villain's inventory) under the same rules, and breaks some of the player's throws (BotAbilities).")]
    [SerializeField] private bool _botUsesPowers = true;
    [Tooltip("How good the CPU opponent is, one for every fight in the order they are played. More fights than this: the last one goes on.")]
    [SerializeField] private BotLevel[] _botLevels = { BotLevel.First, BotLevel.Second };

    [Tooltip("Shrink / grow each fighter's hurtboxes so his standing box covers exactly the drawn character. His attack hitboxes get the same scale.")]
    [SerializeField] private bool _fitHurtboxesToCharacters = true;

    [Header("Debug")]
    [Tooltip("Key-binds that show / hide the fighters' hurtboxes (bright green, red while an attack overlaps them).")]
    [SerializeField] private string[] _toggleHurtboxesBindings = { "<Keyboard>/5", "<Keyboard>/numpad5" };

    [Header("HUD (this scene's canvas)")]
    [SerializeField] private Image _playerOneHealthFill = default;
    [SerializeField] private Image _playerTwoHealthFill = default;
    [Tooltip("Psychic Burst gauge bars (the yellow bars). Left empty, they are found by name in this scene (see below); the left one is player 1's.")]
    [SerializeField] private Image _playerOneBurstFill = default;
    [SerializeField] private Image _playerTwoBurstFill = default;
    [Tooltip("Names of the burst bar objects to look for when the fills above are not set.")]
    [SerializeField] private string[] _burstBarNames = { "HPbarP1(2)", "HPbarP1(3)" };
    [Tooltip("While the burst is ready, the bar flashes between its own colour and this one.")]
    [SerializeField] private Color _burstReadyFlashColor = Color.white;
    [Tooltip("Flashes per second while the burst is ready.")]
    [SerializeField, Min(0.1f)] private float _burstReadyFlashRate = 3f;
    [Tooltip("Hide the Darklings player HUD (health, arcana, names). The round timer stays.")]
    [SerializeField] private bool _hideDarklingsPlayerHud = true;
    [Tooltip("Keep the Darklings purple Arcana bar (and its stock counter) visible: it is the super meter.")]
    [SerializeField] private bool _showSuperMeter = true;

    /// <summary>The level is in place and the fighters wear their CyberNet characters: the fight can be shown.</summary>
    public bool Ready { get; private set; }

    /// <summary>The bars, the clock and the messages (null until the fight is ready).</summary>
    public FightHud Hud { get; private set; }

    private Player _playerOne;
    private Player _playerTwo;
    private float _backgroundTop = float.MaxValue;
    private bool _levelPlaced;
    private InputAction _toggleHurtboxes;

    private void Awake()
    {
        // Configure the battle before its scene wakes up; quitting restarts this level.
        BattleBootstrap.Configure(_playerOneMoves, _playerTwoMoves, StageTypeEnum.Arena, false, "");
        // The floor too: the fighters spawn on it.
        if (_floor != null) DemonicsPhysics.GROUND_POINT = (DemonFloat)FloorInBattle();

        // The battle brings its own cameras and EventSystem.
        if (_levelCamera != null) _levelCamera.SetActive(false);
        if (_levelEventSystem != null) _levelEventSystem.SetActive(false);

        _toggleHurtboxes = new InputAction("ToggleHurtboxes", InputActionType.Button);
        foreach (string binding in _toggleHurtboxesBindings)
            if (!string.IsNullOrEmpty(binding)) _toggleHurtboxes.AddBinding(binding);
        _toggleHurtboxes.Enable();

        SetupHealthFill(_playerOneHealthFill, Image.OriginHorizontal.Right);
        SetupHealthFill(_playerTwoHealthFill, Image.OriginHorizontal.Left);
        _healthBaseColors[0] = _playerOneHealthFill != null ? _playerOneHealthFill.color : Color.white;
        _healthBaseColors[1] = _playerTwoHealthFill != null ? _playerTwoHealthFill.color : Color.white;
        FindBurstFills();
        _burstBaseColors[0] = _playerOneBurstFill != null ? _playerOneBurstFill.color : Color.white;
        _burstBaseColors[1] = _playerTwoBurstFill != null ? _playerTwoBurstFill.color : Color.white;
        SetupHealthFill(_playerOneBurstFill, Image.OriginHorizontal.Right);
        SetupHealthFill(_playerTwoBurstFill, Image.OriginHorizontal.Left);

        if (!SceneManager.GetSceneByName(_battleScene).isLoaded)
        {
            if (!Application.CanStreamedLevelBeLoaded(_battleScene))
                Debug.LogError($"[CyberNet] The fight scene '{_battleScene}' is not in the build, so only the HUD shows. " +
                               "Tick it in File > Build Profiles > Scene List (FightSpace first).");
            SceneManager.LoadScene(_battleScene, LoadSceneMode.Additive);
        }
        StartCoroutine(SetupWhenBattleReady());
    }

    private IEnumerator SetupWhenBattleReady()
    {
        while (GameplayManager.Instance == null || GameplayManager.Instance.PlayerOne == null || GameplayManager.Instance.PlayerTwo == null)
            yield return null;

        GameplayManager gm = GameplayManager.Instance;
        _playerOne = gm.PlayerOne;
        _playerTwo = gm.PlayerTwo;

        PlaceLevelInBattle(gm.gameObject.scene);
        FighterSkin skinOne = DressFighter(_playerOne, _playerOneLook, _playerOneSpriteFacesRight, _playerOneSheet, _fighterHeight);
        FighterSkin skinTwo = DressFighter(_playerTwo, _playerTwoLook, _playerTwoSpriteFacesRight, _playerTwoSheet, PlayerTwoHeight());
        if (_fitHurtboxesToCharacters)
        {
            FitHurtboxes(_playerOne, skinOne);
            FitHurtboxes(_playerTwo, skinTwo);
        }
        GivePowers(_villainIsPlayerOne ? _playerOne : _playerTwo, _villainIsPlayerOne ? skinOne : skinTwo);
        Player bot = _villainIsPlayerOne ? _playerTwo : _playerOne;
        GiveBotPowers(bot, _villainIsPlayerOne ? skinTwo : skinOne);
        SetBotLevel(bot);
        ShowHud(gm, skinOne, skinTwo);
        FrameBigLaunches(skinOne);
        if (_levelCharactersRoot != null) _levelCharactersRoot.gameObject.SetActive(false);
        if (_hideDarklingsPlayerHud) HideDarklingsPlayerHud(gm.gameObject.scene);
        if (_hideDarklingsAttackVisuals) HideDarklingsAttackVisuals();
        Ready = true;
    }

    private void OnDestroy()
    {
        // Back to the Darklings default for scenes that don't set their own map width.
        DemonicsPhysics.ARENA_HALF_WIDTH = (DemonFloat)169;
        DemonicsPhysics.GROUND_POINT = (DemonFloat)DarklingsFloor;
        TrainingSettings.ShowHurtboxes = false;
        GameSimulation.FighterBoxFits = new GameSimulation.FighterBoxFit[2];
        _toggleHurtboxes?.Dispose();
    }

    /// <summary>The Darklings floor, for scenes without a level.</summary>
    public const float DarklingsFloor = -72f;

    /// <summary>
    /// Where the top surface of the floor will be once the level is placed in the battle (battle units). The level is only
    /// moved later (PlaceLevelInBattle), but every point of it goes the same way: times the level scale, plus the offset.
    /// </summary>
    public float FloorInBattle()
    {
        if (_floor == null) return DarklingsFloor;
        bool placed = _levelPlaced || _levelRoot == null; // a level that is not placed stays where it is
        Bounds drawn = _floor.bounds;
        float surface = drawn.max.y - _floorSurface * drawn.size.y;
        return placed ? surface : surface * _levelScale + _levelOffset.y;
    }

    private void PlaceLevelInBattle(Scene battleScene)
    {
        // Turn off the Darklings stage art; the arena bounds are fixed in code, not in the stage.
        foreach (GameObject root in battleScene.GetRootGameObjects())
            if (root.name == "Stages_group")
                root.SetActive(false);

        if (_levelRoot == null) return;
        _levelRoot.position = (Vector3)(Vector2)_levelRoot.position * _levelScale + (Vector3)_levelOffset;
        _levelRoot.localScale *= _levelScale;
        _levelPlaced = true;

        // Walls: the map is as wide as the widest piece of the level (before it gets repeated).
        SpriteRenderer[] pieces = _levelRoot.GetComponentsInChildren<SpriteRenderer>();
        if (pieces.Length > 0)
        {
            Bounds map = pieces[0].bounds;
            foreach (SpriteRenderer piece in pieces) map.Encapsulate(piece.bounds);
            _backgroundTop = map.max.y;
            float halfWidth = Mathf.Max(60f, Mathf.Min(map.max.x - _wallMargin, -(map.min.x + _wallMargin)));
            DemonicsPhysics.ARENA_HALF_WIDTH = (DemonFloat)halfWidth;
            DemonicsPhysics.WALL_LEFT_POINT = -DemonicsPhysics.ARENA_HALF_WIDTH;
            DemonicsPhysics.WALL_RIGHT_POINT = DemonicsPhysics.ARENA_HALF_WIDTH;
        }

        if (_loopBackground)
            foreach (SpriteRenderer piece in pieces)
                RepeatSideways(piece);
    }

    /// <summary>Copies a background piece to the left and right, edge to edge.</summary>
    private void RepeatSideways(SpriteRenderer piece)
    {
        float width = piece.bounds.size.x;
        if (width <= 0.01f) return;
        int copies = Mathf.CeilToInt((_loopCoverage + Mathf.Abs(piece.bounds.center.x)) / width);
        for (int i = 1; i <= copies; i++)
        {
            foreach (int side in new[] { -1, 1 })
            {
                GameObject copy = Instantiate(piece.gameObject, piece.transform.parent);
                copy.name = $"{piece.name}_loop{(side < 0 ? "L" : "R")}{i}";
                foreach (Transform child in copy.transform) Destroy(child.gameObject); // children get their own copies
                copy.transform.position = piece.transform.position + Vector3.right * (side * width * i);
            }
        }
    }

    private void HideDarklingsAttackVisuals()
    {
        var groups = new System.Collections.Generic.HashSet<string>(_hiddenEffectGroups);
        if (ObjectPoolingManager.Instance != null)
            foreach (GameObject visual in ObjectPoolingManager.Instance.GetAttackVisuals(groups))
                SetLayerRecursively(visual, FighterSkin.HiddenLayer);
        foreach (Player player in new[] { _playerOne, _playerTwo })
            if (player != null && player.Assist != null)
                SetLayerRecursively(player.Assist.gameObject, FighterSkin.HiddenLayer);
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        if (go == null) return;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = layer;
    }

    private void GivePowers(Player villain, FighterSkin skin)
    {
        if (villain == null || _villainInventory == null) return;
        PowerUser user = villain.gameObject.AddComponent<PowerUser>();
        user.Init(villain, _villainInventory, skin);
        user.OnPowerUsed += (item, _) =>
        {
            if (item is HealthPower) Blink(0, HealthPower.Red, 0.3f, 1); // that is what it cost
        };
        user.OnPowerRefused += (item, why) =>
        {
            if (Hud != null) Hud.Refuse(villain.IsPlayerOne ? 0 : 1, item as HealthPower, why);
            if (user.SimPlayer != null) user.SimPlayer.sound = "Block";
            if (why == HealthPower.NotEnoughHealth) Blink(0, HealthPower.RefusedRed, 0.6f, 3);
        };
    }

    private readonly (Color color, float from, float until, int times)[] _blinks = new (Color, float, float, int)[2];
    private readonly Color[] _healthBaseColors = new Color[2];

    /// <summary>The health bar is lit up in another colour right now.</summary>
    public bool HealthLit(int index, out Color color)
    {
        (Color with, float from, float until, int times) = _blinks[index];
        color = with;
        return Time.time < until && Mathf.Repeat(Mathf.InverseLerp(from, until, Time.time) * times, 1f) < 0.6f; // at once, and off at the end
    }

    /// <summary>The health bar lights up in another colour this many times.</summary>
    private void Blink(int index, Color color, float seconds, int times) => _blinks[index] = (color, Time.time, Time.time + seconds, times);

    /// <summary>The CPU opponent: a PowerUser that reads no keys, driven by BotAbilities from the CPU's own thinking.</summary>
    private void GiveBotPowers(Player bot, FighterSkin skin)
    {
        if (!_botUsesPowers || bot == null || _villainInventory == null || !bot.TryGetComponent(out CpuController cpu)) return;
        PowerUser user = bot.gameObject.AddComponent<PowerUser>();
        user.Init(bot, _villainInventory, skin, readsKeys: false);
        bot.gameObject.AddComponent<BotAbilities>().Init(user, cpu);
    }

    /// <summary>The CPU is as good as this fight of the level wants it. A fight loaded on its own leaves it as it is.</summary>
    private void SetBotLevel(Player bot)
    {
        int fight = PlatformerLevel.FightNumber;
        if (fight < 1 || _botLevels == null || _botLevels.Length == 0 || bot == null || !bot.TryGetComponent(out CpuController cpu)) return;
        _botLevels[Mathf.Min(fight, _botLevels.Length) - 1].Apply(cpu, bot.GetComponent<BotAbilities>());
    }

    private void ShowHud(GameplayManager gm, FighterSkin skinOne, FighterSkin skinTwo)
    {
        PowerUser user = (_villainIsPlayerOne ? _playerOne : _playerTwo).GetComponent<PowerUser>();
        Hud = gameObject.AddComponent<FightHud>();
        Hud.Begin(this, gm, user, FaceOf(_playerOneSheet, _playerOneLook), FaceOf(_playerTwoSheet, _playerTwoLook),
            _playerOneSheet != null ? _playerOneSheet.facesRight : _playerOneSpriteFacesRight,
            _playerTwoSheet != null ? _playerTwoSheet.facesRight : _playerTwoSpriteFacesRight);
        MenuLook.Apply(gm);
    }

    private static Sprite FaceOf(FighterSheet sheet, SpriteRenderer look) => sheet != null && sheet.Standing != null ? sheet.Standing : look != null ? look.sprite : null;

    /// <summary>The super uppercut launches almost to the top of the screen: the camera has to keep both fighters in.</summary>
    private void FrameBigLaunches(FighterSkin skin)
    {
        if (CameraShake.Instance == null || skin == null) return;
        CameraShake.Instance.gameObject.AddComponent<LaunchCamera>().Init(skin.TotalHeight, _backgroundTop, Hud);
        // The last one to move the camera, and only on a touch screen.
        CameraShake.Instance.gameObject.AddComponent<TouchFightCamera>().Init(FloorInBattle(), skin.TotalHeight, _levelRoot);
    }

    /// <summary>
    /// Maps the fighter's Darklings standing (Idle) hurtbox onto the drawn character's visible pixels.
    /// Every other frame's hurtbox (crouch, attacks...) and his attack hitboxes get the same scale and shift.
    /// </summary>
    private static void FitHurtboxes(Player player, FighterSkin skin)
    {
        if (player == null || skin == null || player.playerStats == null || player.playerStats._animation == null) return;
        AnimationSO animation = player.playerStats._animation;
        int idle = animation.GetGroupId("Idle");
        if (idle < 0) return;
        var boxes = animation.GetCel(idle, 0).hurtboxes;
        if (boxes == null || boxes.Count == 0) return;
        AnimationBox box = boxes[0];
        if (box.size.x <= 0f || box.size.y <= 0f) return;

        Rect body = skin.BodyRectFacingRight();
        float sx = body.width / box.size.x;
        float sy = body.height / box.size.y;
        // After scaling, move the box so its centre lands on the body's centre (relative to the feet).
        float shiftX = body.center.x - box.offset.x * sx;
        float shiftY = body.center.y - box.offset.y * sy;
        int index = player.IsPlayerOne ? 0 : 1;
        GameSimulation.FighterBoxFits[index] = new GameSimulation.FighterBoxFit
        {
            scale = new DemonVector2((DemonFloat)sx, (DemonFloat)sy),
            shift = new DemonVector2((DemonFloat)shiftX, (DemonFloat)shiftY),
            active = true,
        };
        Debug.Log($"[CyberNet] {player.name} hurtbox fit: idle box {box.size} -> body {body.size} (scale {sx:0.00} x {sy:0.00})");
    }

    /// <summary>
    /// Both drawn from sheets of pixel art: Player 2 with pixels as big as Player 1's, so the one drawn taller is taller.
    /// Otherwise as tall as Player 1.
    /// </summary>
    public float PlayerTwoHeight()
    {
        Sprite one = _playerOneSheet != null ? _playerOneSheet.Standing : null;
        Sprite two = _playerTwoSheet != null ? _playerTwoSheet.Standing : null;
        if (one == null || two == null) return _fighterHeight;
        return _fighterHeight * FighterSkin.PixelHeight(two) / Mathf.Max(1f, FighterSkin.PixelHeight(one));
    }

    private FighterSkin DressFighter(Player player, SpriteRenderer look, bool facesRight, FighterSheet sheet, float height)
    {
        if (player == null || look == null && sheet == null) return null;
        return FighterSkin.Create(player, look != null ? look.sprite : null, look != null ? look.sharedMaterial : null, facesRight, height, sheet);
    }

    private static void SetupHealthFill(Image fill, Image.OriginHorizontal origin)
    {
        if (fill == null) return;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)origin; // bars empty toward the outer screen edge
        fill.fillAmount = 1f;
    }

    private void HideDarklingsPlayerHud(Scene battleScene)
    {
        foreach (PlayerUI ui in FindObjectsByType<PlayerUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (ui.gameObject.scene != battleScene) continue;
            // Only stop drawing it: Darklings code keeps updating these values.
            // The purple Arcana bar stays: it is the super meter (the O super fireball costs half a stock, the O super uppercut a whole one).
            foreach (Graphic g in ui.GetComponentsInChildren<Graphic>(true))
                g.enabled = _showSuperMeter && ui.IsSuperMeterGraphic(g);
        }
    }

    private void Update()
    {
        if (_toggleHurtboxes != null && _toggleHurtboxes.WasPressedThisFrame())
            ToggleHurtboxes();
        UpdateHealth(0, _playerOne, _playerOneHealthFill);
        UpdateHealth(1, _playerTwo, _playerTwoHealthFill);
        UpdateBurst(0, _playerOneBurstFill);
        UpdateBurst(1, _playerTwoBurstFill);
    }

    public Image PlayerOneHealthFill => _playerOneHealthFill;
    public Image PlayerTwoHealthFill => _playerTwoHealthFill;
    public Image PlayerOneBurstFill => _playerOneBurstFill;
    public Image PlayerTwoBurstFill => _playerTwoBurstFill;

    /// <summary>The burst gauge as a share of a full gauge (1 = the Psychic Burst is ready).</summary>
    public static float BurstFraction(int index)
    {
        var sim = GameSimulation._players;
        if (sim == null || index >= sim.Length || sim[index] == null) return 0f;
        return Mathf.Clamp01(sim[index].shadowGauge / (float)GameSimulation.maxShadowGauge);
    }

    private readonly Color[] _burstBaseColors = { Color.white, Color.white };

    /// <summary>The bar's own colour (as set in the scene), shown while the burst is charging.</summary>
    public Color BurstBaseColor(int index) => _burstBaseColors[index];

    private void UpdateBurst(int index, Image fill)
    {
        if (fill == null || GameSimulation._players == null) return;
        float fraction = BurstFraction(index);
        fill.fillAmount = fraction;
        if (fraction >= 1f)
        {
            // Burst ready: flash between the bar's colour and the flash colour.
            float t = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * _burstReadyFlashRate * 2f * Mathf.PI);
            fill.color = Color.Lerp(_burstBaseColors[index], _burstReadyFlashColor, t);
        }
        else
            fill.color = _burstBaseColors[index];
    }

    /// <summary>
    /// Finds the burst bars by name when they are not set in the Inspector. A bar made like the HP bars
    /// (a frame with the coloured bar inside) uses the inner image as its fill. The left bar is player 1's.
    /// </summary>
    private void FindBurstFills()
    {
        if (_playerOneBurstFill != null && _playerTwoBurstFill != null) return;
        var found = new System.Collections.Generic.List<Image>();
        foreach (string barName in _burstBarNames)
        {
            string wanted = NormalizeName(barName);
            foreach (Image image in FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (image.gameObject.scene != gameObject.scene || NormalizeName(image.name) != wanted) continue;
                Image fill = image;
                foreach (Image child in image.GetComponentsInChildren<Image>(true))
                    if (child != image) { fill = child; break; }
                if (!found.Contains(fill)) found.Add(fill);
                break;
            }
        }
        found.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        if (_playerOneBurstFill == null && found.Count > 0) _playerOneBurstFill = found[0];
        if (_playerTwoBurstFill == null && found.Count > 1) _playerTwoBurstFill = found[found.Count - 1];
        if (found.Count < 2)
            Debug.LogWarning($"[CyberNet] Found {found.Count} of 2 Psychic Burst bars ({string.Join(", ", _burstBarNames)}).");
    }

    private static string NormalizeName(string name) => name.Replace(" ", "").Replace("_", "").ToLowerInvariant();

    /// <summary>Show / hide the fighters' hurtboxes (key 5).</summary>
    public static void ToggleHurtboxes() => TrainingSettings.ShowHurtboxes = !TrainingSettings.ShowHurtboxes;

    private void UpdateHealth(int index, Player player, Image fill)
    {
        if (player == null || fill == null || player.playerStats == null) return;
        var sim = GameSimulation._players;
        if (sim == null || index >= sim.Length || sim[index] == null) return;
        float max = Mathf.Max(1, player.playerStats.maxHealth);
        fill.fillAmount = Mathf.Clamp01(sim[index].health / max);
        fill.color = HealthLit(index, out Color lit) ? lit : _healthBaseColors[index];
    }
}
