using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// The platformer part of the FightSpace level: its parts are played in order, with the fight in between.
///
/// The parts are the tilemaps under the Grid named Part1, Part2, Part3... Only one of them is shown at a time,
/// in front of a background that never moves, and each part is as wide as that background: neither the
/// background nor the camera moves. The player (player-plat) starts at the left of Part1 and runs and jumps
/// with the fight's keys (A / D, W). Walking off the right edge of the background takes him to the left of the
/// next part (its left edge is a wall). Falling into a pit puts him back at the start of the part he is in.
///
/// An enemy stands in the part he is a child of (one that is not inside a part stands in the last part). Touching
/// one freezes the player, the screen goes black, the platformer is hidden and the fight (the Battle object) comes up
/// out of the black once the fighters are dressed. A part with enemies can only be left through its fight: its right
/// edge is a wall. Winning the match reloads FightSpace, through black again, at the start of the next part; the player
/// stands still until the picture is back. Losing it (or winning the fight of the last part) shows the fight's
/// match-over menu as before: Rematch fights again, Quit starts the platformer over.
///
/// Every tile of a part is solid ground.
/// With Player Frames (the fight's Biker sheet) he stands, runs and jumps with those frames; bodies are measured
/// from the visible pixels of the drawings, not from the empty space around them.
/// </summary>
[DefaultExecutionOrder(-6000)] // before anything in the Battle object could wake up
public class PlatformerLevel : MonoBehaviour
{
    [Header("Level")]
    [Tooltip("Holds the parts. Empty = the object named Grid.")]
    [SerializeField] private Grid _grid = default;
    [Tooltip("The parts in the order they are played. Empty = every tilemap under the Grid named Part<number>, by number.")]
    [SerializeField] private List<Tilemap> _parts = new List<Tilemap>();
    [Tooltip("The background behind every part: its edges are the edges of each part. Hidden when the fight starts. Empty = the object named background.")]
    [SerializeField] private GameObject _background = default;
    [Tooltip("The camera the parts are seen through; what it sees is the size of a part when there is no background. Empty = the main camera.")]
    [SerializeField] private Camera _camera = default;

    [Header("Characters")]
    [Tooltip("The character the player runs with. Empty = the object named player-plat.")]
    [SerializeField] private Transform _player = default;
    [Tooltip("Touching any of these starts the fight. Each stands in the part (tilemap) he is a child of; one that is not inside a part stands in the last part. The object named enemy-plat is added.")]
    [SerializeField] private List<Transform> _enemies = new List<Transform>();
    [Tooltip("The player's frames: idle, run and jump are used here (the same sheet as Player 1 in the fight). Empty = his single drawing.")]
    [SerializeField] private FighterSheet _playerFrames = default;
    [Tooltip("The player's sprite is drawn looking right. A sheet says this itself.")]
    [SerializeField] private bool _playerSpriteFacesRight = true;
    [Tooltip("Width of the player's body as a share of his sprite (the drawing has empty space around him).")]
    [SerializeField, Range(0.1f, 1f)] private float _bodyWidth = 0.45f;
    [Tooltip("Height of the player's body as a share of his sprite, from his feet up.")]
    [SerializeField, Range(0.1f, 1f)] private float _bodyHeight = 0.9f;
    [Tooltip("Width of the enemy's body as a share of his sprite.")]
    [SerializeField, Range(0.1f, 1f)] private float _enemyBodyWidth = 0.6f;

    [Header("Fight")]
    [Tooltip("Switched on when the player reaches the enemy: it loads the fight (CyberNetBattleLoader).")]
    [SerializeField] private GameObject _battle = default;
    [Tooltip("The fight's HUD, switched on with it.")]
    [SerializeField] private GameObject _battleUi = default;
    [Tooltip("Hidden when the fight starts, with the Grid, the background, the player and the enemies.")]
    [SerializeField] private List<GameObject> _alsoHideInBattle = new List<GameObject>();

    [Header("Transitions (real seconds)")]
    [Tooltip("How long the screen takes to go black: from the platformer into the fight, and from a won fight to the next part.")]
    [SerializeField, Min(0f)] private float _fadeOutTime = 0.4f;
    [Tooltip("How long the picture takes to come back out of the black. The player stands still meanwhile.")]
    [SerializeField, Min(0f)] private float _fadeInTime = 0.5f;
    [Tooltip("The screen stays black at most this long waiting for the fight to be ready (if it never is, it is shown anyway).")]
    [SerializeField, Min(1f)] private float _fightLoadTimeout = 10f;

    [Header("Movement (level units)")]
    [SerializeField] private float _runSpeed = 6f;
    [Tooltip("How high a jump goes, measured at the feet.")]
    [SerializeField] private float _jumpHeight = 3f;
    [SerializeField] private float _gravity = 35f;
    [SerializeField] private float _maxFallSpeed = 20f;
    [Tooltip("Letting go of jump early makes the jump this much slower upward (a short hop).")]
    [SerializeField, Range(0f, 1f)] private float _jumpCut = 0.5f;
    [Tooltip("A jump still works this long after running off a ledge.")]
    [SerializeField] private float _coyoteTime = 0.1f;
    [Tooltip("A jump pressed this long before landing happens on landing.")]
    [SerializeField] private float _jumpBuffer = 0.12f;
    [Tooltip("How far from the left edge of a part the player starts it.")]
    [SerializeField] private float _startMargin = 0.4f;

    [Header("Controls (the fight's keys)")]
    [SerializeField] private string[] _leftBindings = { "<Keyboard>/a", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left" };
    [SerializeField] private string[] _rightBindings = { "<Keyboard>/d", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right" };
    [SerializeField] private string[] _jumpBindings = { "<Keyboard>/w", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up" };

    /// <summary>Load FightSpace straight into the fight, without the platformer (the fight's tests use it).</summary>
    public static bool SkipToBattle;

    /// <summary>The fight was reached in this FightSpace; its Restart reloads the scene and should restart the fight.</summary>
    private static bool _battleWasReached;

    /// <summary>The part whose enemy started the fight (kept when the fight's Restart reloads the scene). -1 = none.</summary>
    private static int _fightPart = -1;

    /// <summary>
    /// Which of the level's fights is on, or was the last one: 1 = the first part with an enemy, 2 = the next... 0 = none, or
    /// the fight was loaded on its own. It is how good the CPU is (CyberNetBattleLoader).
    /// </summary>
    public static int FightNumber { get; private set; }

    /// <summary>The fight was won: the next FightSpace starts the platformer at this part. -1 = at Part1.</summary>
    private static int _resumePart = -1;

    private InputAction _left, _right, _jump;
    private SpriteRenderer _playerRenderer;
    private Vector2 _bodySize;
    private Vector2 _bodyOffset; // from the player's position to the middle of his body
    private Vector2 _velocity;
    private bool _grounded;
    private float _lastGroundedTime = float.NegativeInfinity;
    private float _lastJumpPressTime = float.NegativeInfinity;
    private bool _jumpRising; // in a jump, still allowed to cut it short
    private int _part = -1;
    private Vector2 _partStart;
    private Rect _field;
    private bool _inBattle;
    private bool _enteringFight; // the screen is going black before the fight: he is frozen
    private bool _fadingIn;      // the picture is coming back after a won fight: he stands still
    private bool _leavingFight;  // the fight was won: the screen is going black before the next part
    private Func<bool, bool> _matchOverHandler;
    private FighterSheet.Clip _clip;
    private float _clipTime;

    public int CurrentPart => _part;
    public int PartCount => _parts.Count;
    public Tilemap CurrentTilemap => _part >= 0 && _part < _parts.Count ? _parts[_part] : null;
    public Transform Player => _player;
    public IReadOnlyList<Transform> Enemies => _enemies;
    public bool InBattle => _inBattle;
    /// <summary>A switch between the platformer and the fight is on: the player's keys do nothing.</summary>
    public bool Locked => _enteringFight || _fadingIn;
    public bool Grounded => _grounded;
    public Vector2 Velocity => _velocity;
    /// <summary>Where the player starts the part he is in.</summary>
    public Vector2 PartStart => _partStart;
    /// <summary>The area of every part (the background), in world units.</summary>
    public Rect Playfield => _field;
    public GameObject Background => _background;
    /// <summary>The camera the parts are seen through.</summary>
    public Camera View => _camera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => PlayFromTheStart();

    /// <summary>The next FightSpace starts at the beginning of the platformer, even if the fight was reached or won before.</summary>
    public static void PlayFromTheStart()
    {
        SkipToBattle = false;
        _battleWasReached = false;
        _fightPart = -1;
        FightNumber = 0;
        _resumePart = -1;
        GameplayManager.MatchOverOverride = null;
    }

    private void Awake()
    {
        FindMissingReferences();
        if (_battle != null) _battle.SetActive(false);
        if (_battleUi != null) _battleUi.SetActive(false);

        if (SkipToBattle) FightNumber = 0;
        // A won fight reloads this scene to go on at the next part.
        int resume = _resumePart;
        _resumePart = -1;
        // Restart in the fight's pause menu reloads this scene and keeps the fight's settings: back into the fight.
        // Quitting the match clears them (SceneSettingsDecide): the platformer starts over.
        bool restartFight = _battleWasReached && SceneSettings.SceneSettingsDecide;
        if (resume < 0 && (SkipToBattle || restartFight))
        {
            ScreenFade.Clear();
            StartBattle();
            return;
        }
        _battleWasReached = false;
        if (resume < 0) _fightPart = -1;

        _left = MakeAction("PlatformerLeft", _leftBindings);
        _right = MakeAction("PlatformerRight", _rightBindings);
        _jump = MakeAction("PlatformerJump", _jumpBindings);

        MeasurePlayer();
        _field = MeasurePlayfield();
        if (_parts.Count == 0)
            Debug.LogError("[CyberNet] The platformer has no parts: name the tilemaps under the Grid Part1, Part2...");
        EnterPart(Mathf.Max(0, resume));

        if (resume >= 0 && ScreenFade.Alpha > 0f)
        {
            // Coming from the won fight: he stands at the start of the part while the picture comes back.
            _fadingIn = true;
            ScreenFade.FromBlack(_fadeInTime, () => { if (this != null) _fadingIn = false; });
        }
        else
            ScreenFade.Clear(); // a fade left over from a FightSpace that was left some other way
    }

    private void OnDestroy()
    {
        _left?.Dispose();
        _right?.Dispose();
        _jump?.Dispose();
        if (_matchOverHandler != null && GameplayManager.MatchOverOverride == _matchOverHandler)
            GameplayManager.MatchOverOverride = null;
    }

    private static InputAction MakeAction(string name, string[] bindings)
    {
        var action = new InputAction(name, InputActionType.Button);
        foreach (string binding in bindings)
            if (!string.IsNullOrEmpty(binding)) action.AddBinding(binding);
        action.Enable();
        return action;
    }

    // ---------------------------------------------------------------- setup

    private void FindMissingReferences()
    {
        if (_grid == null)
        {
            GameObject grid = GameObject.Find("Grid");
            if (grid != null) _grid = grid.GetComponent<Grid>();
        }
        _parts.RemoveAll(p => p == null);
        if (_parts.Count == 0 && _grid != null)
        {
            var numbered = new List<(int number, Tilemap map)>();
            foreach (Tilemap map in _grid.GetComponentsInChildren<Tilemap>(true))
            {
                Match m = Regex.Match(map.name, @"^Part\s*(\d+)$", RegexOptions.IgnoreCase);
                if (m.Success) numbered.Add((int.Parse(m.Groups[1].Value), map));
            }
            numbered.Sort((a, b) => a.number.CompareTo(b.number));
            foreach (var part in numbered) _parts.Add(part.map);
        }
        if (_background == null) _background = FindRoot("background");
        if (_player == null)
        {
            GameObject player = FindRoot("player-plat");
            if (player != null) _player = player.transform;
        }
        GameObject namedEnemy = FindRoot("enemy-plat");
        if (namedEnemy != null && !_enemies.Contains(namedEnemy.transform)) _enemies.Add(namedEnemy.transform);
        _enemies.RemoveAll(e => e == null);
        if (_battle == null) _battle = FindRoot("Battle");
        if (_battleUi == null)
            foreach (RectTransform ui in FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (ui.name == "BattleUI" && ui.gameObject.scene == gameObject.scene) { _battleUi = ui.gameObject; break; }
        if (_camera == null) _camera = Camera.main;
    }

    /// <summary>A top-level object of this scene by name, switched on or off.</summary>
    private GameObject FindRoot(string objectName)
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            if (root.name == objectName) return root;
        return null;
    }

    /// <summary>The player's body: a box from his feet (the bottom of his sprite) up, narrower than the drawing.</summary>
    private void MeasurePlayer()
    {
        if (_player == null)
        {
            Debug.LogError("[CyberNet] The platformer has no player (player-plat).");
            return;
        }
        _playerRenderer = _player.GetComponentInChildren<SpriteRenderer>();
        if (_playerFrames != null && _playerFrames.Standing != null && _playerRenderer != null)
        {
            _playerRenderer.sprite = _playerFrames.Standing; // measured standing, like the fighters
            _playerSpriteFacesRight = _playerFrames.facesRight;
        }
        Bounds drawn = _playerRenderer != null && _playerRenderer.sprite != null
            ? VisibleBounds(_playerRenderer)
            : new Bounds(_player.position, new Vector3(1f, 1.6f, 0f));
        _bodySize = new Vector2(drawn.size.x * _bodyWidth, drawn.size.y * _bodyHeight);
        float feet = drawn.min.y - _player.position.y;
        _bodyOffset = new Vector2(drawn.center.x - _player.position.x, feet + _bodySize.y * 0.5f);
    }

    // ---------------------------------------------------------------- parts

    /// <summary>Shows one part (and hides the others) and puts the player at its start.</summary>
    public void EnterPart(int index)
    {
        if (_parts.Count == 0) return;
        _part = Mathf.Clamp(index, 0, _parts.Count - 1);
        for (int i = 0; i < _parts.Count; i++)
            _parts[i].gameObject.SetActive(i == _part);
        foreach (Transform enemy in _enemies)
            enemy.gameObject.SetActive(PartOf(enemy) == _part);

        _partStart = StartOfPart();
        PutPlayer(_partStart);
    }

    /// <summary>The part an enemy stands in: the one he is a child of, or else the last part.</summary>
    public int PartOf(Transform enemy)
    {
        for (int i = 0; i < _parts.Count; i++)
            if (enemy.IsChildOf(_parts[i].transform)) return i;
        return _parts.Count - 1;
    }

    /// <summary>The enemies standing in a part (0 = Part1).</summary>
    public List<Transform> EnemiesIn(int part) => _enemies.FindAll(enemy => PartOf(enemy) == part);

    /// <summary>At the left edge of the part, standing on the highest ground there.</summary>
    private Vector2 StartOfPart()
    {
        Rect view = _field;
        float x = view.xMin + _startMargin + _bodySize.x * 0.5f - _bodyOffset.x;
        float feet = view.yMin; // no ground at the start: he falls (and starts over)
        Tilemap map = CurrentTilemap;
        if (map != null)
        {
            float left = x + _bodyOffset.x - _bodySize.x * 0.5f, right = left + _bodySize.x;
            int fromColumn = Column(map, left), toColumn = Column(map, right - 0.001f);
            for (int row = Row(map, view.yMax); row >= Row(map, view.yMin); row--)
            {
                bool solid = false;
                for (int column = fromColumn; column <= toColumn && !solid; column++)
                    solid = map.HasTile(new Vector3Int(column, row, 0));
                if (solid) { feet = CellMin(map, 0, row + 1).y; break; }
            }
        }
        return new Vector2(x, feet + 0.001f - (_bodyOffset.y - _bodySize.y * 0.5f));
    }

    private void PutPlayer(Vector2 position)
    {
        if (_player == null) return;
        _player.position = new Vector3(position.x, position.y, _player.position.z);
        _velocity = Vector2.zero;
        _jumpRising = false;
        _grounded = false;
    }

    /// <summary>The background, or else what the camera sees.</summary>
    private Rect MeasurePlayfield()
    {
        if (_background != null)
        {
            bool any = false;
            Bounds all = default;
            foreach (SpriteRenderer piece in _background.GetComponentsInChildren<SpriteRenderer>())
            {
                if (piece.sprite == null) continue;
                if (!any) all = piece.bounds; else all.Encapsulate(piece.bounds);
                any = true;
            }
            if (any) return new Rect(all.min.x, all.min.y, all.size.x, all.size.y);
        }
        return CameraView();
    }

    /// <summary>What a phone has to show of it: the edges, the lowest ground of all parts, and the top of a jump from the highest.</summary>
    public TouchLayout.LevelSize MeasureForTouch()
    {
        float lowest = float.MaxValue, highest = float.MinValue;
        foreach (Tilemap map in _parts)
            for (int column = Column(map, _field.xMin); column <= Column(map, _field.xMax - 0.001f); column++)
                for (int row = Row(map, _field.yMax); row >= Row(map, _field.yMin); row--)
                {
                    if (!map.HasTile(new Vector3Int(column, row, 0)) || map.HasTile(new Vector3Int(column, row + 1, 0))) continue;
                    float ground = CellMin(map, column, row + 1).y;
                    lowest = Mathf.Min(lowest, ground);
                    highest = Mathf.Max(highest, ground);
                }
        if (lowest > highest) return TouchLayout.LevelSize.Usual;
        float tall = _bodySize.y / Mathf.Max(0.1f, _bodyHeight); // all of him, not only the body that bumps into tiles
        return new TouchLayout.LevelSize { field = _field, lowestGround = lowest, highestHead = highest + _jumpHeight + tall };
    }

    /// <summary>What the camera sees, in world units.</summary>
    private Rect CameraView()
    {
        if (_camera == null || !_camera.orthographic)
            return new Rect(-8.89f, -5f, 17.78f, 10f);
        float halfHeight = _camera.orthographicSize;
        float halfWidth = halfHeight * _camera.aspect;
        Vector3 c = _camera.transform.position;
        return new Rect(c.x - halfWidth, c.y - halfHeight, halfWidth * 2f, halfHeight * 2f);
    }

    // ---------------------------------------------------------------- play

    private void Update()
    {
        if (_inBattle || _enteringFight || _player == null || CurrentTilemap == null) return;

        bool locked = _fadingIn; // the picture is still coming back: he stands where he is
        float now = Time.time;
        if (!locked && _jump.WasPressedThisFrame()) _lastJumpPressTime = now;
        float run = locked ? 0f : (_right.IsPressed() ? 1f : 0f) - (_left.IsPressed() ? 1f : 0f);

        _velocity.x = run * _runSpeed;
        if (_grounded) _lastGroundedTime = now;
        bool canJump = now - _lastGroundedTime <= _coyoteTime;
        if (canJump && now - _lastJumpPressTime <= _jumpBuffer && _velocity.y <= 0.01f)
        {
            _velocity.y = Mathf.Sqrt(2f * _gravity * _jumpHeight);
            _jumpRising = true;
            _grounded = false;
            _lastGroundedTime = float.NegativeInfinity;
            _lastJumpPressTime = float.NegativeInfinity;
        }
        if (_jumpRising && (locked || !_jump.IsPressed()) && _velocity.y > 0f)
        {
            _velocity.y *= _jumpCut;
            _jumpRising = false;
        }
        _velocity.y = Mathf.Max(_velocity.y - _gravity * Time.deltaTime, -_maxFallSpeed);

        Move(_velocity * Time.deltaTime);

        if (run != 0f && _playerRenderer != null)
            _playerRenderer.flipX = (run > 0f) != _playerSpriteFacesRight;
        Animate(run);

        Rect view = _field;
        Vector2 body = BodyCenter();
        if (body.x > view.xMax)
        {
            // The way on is through the fight: the right edge of a part with enemies (and of the last part) is a wall.
            if (_part < _parts.Count - 1 && EnemiesIn(_part).Count == 0) EnterPart(_part + 1);
            else PutPlayer(new Vector2(view.xMax - _bodySize.x * 0.5f - _bodyOffset.x, _player.position.y));
            return;
        }
        if (body.y + _bodySize.y * 0.5f < view.yMin)
        {
            PutPlayer(_partStart); // fell into a pit
            return;
        }
        if (!locked && TouchesEnemy()) EnterFight();
    }

    private Vector2 BodyCenter() => (Vector2)_player.position + _bodyOffset;

    /// <summary>Standing, running or in the air: the frame of the player's sheet for it.</summary>
    private void Animate(float run)
    {
        if (_playerFrames == null || _playerRenderer == null) return;
        FighterSheet.Clip clip = !_grounded ? _playerFrames.jump : run != 0f ? _playerFrames.run : _playerFrames.idle;
        if (clip == null || clip.IsEmpty) clip = _playerFrames.idle;
        if (clip == null || clip.IsEmpty) return;
        if (clip != _clip) { _clip = clip; _clipTime = 0f; }
        else _clipTime += Time.deltaTime;

        int count = clip.frames.Length, index;
        if (clip == _playerFrames.jump)
        {
            // Going up at full speed: the first frame; coming down as fast: the last.
            float launch = Mathf.Sqrt(2f * _gravity * _jumpHeight);
            index = Mathf.FloorToInt(Mathf.InverseLerp(launch, -launch, _velocity.y) * count);
        }
        else
        {
            index = Mathf.FloorToInt(_clipTime * clip.framesPerSecond);
            index = clip.loop ? index % count : index;
        }
        _playerRenderer.sprite = clip.frames[Mathf.Clamp(index, 0, count - 1)];
    }

    /// <summary>
    /// The box around what is drawn of him: the outline of his drawing, without the empty space around it (a frame of
    /// a sheet is much bigger than the character in it).
    /// </summary>
    private static Bounds VisibleBounds(SpriteRenderer look)
    {
        Vector2[] outline = look.sprite.vertices;
        if (outline.Length == 0) return look.bounds;
        Transform t = look.transform;
        Vector3 World(Vector2 v) => t.TransformPoint(look.flipX ? -v.x : v.x, look.flipY ? -v.y : v.y, 0f);
        Bounds b = new Bounds(World(outline[0]), Vector3.zero);
        foreach (Vector2 v in outline) b.Encapsulate(World(v));
        return b;
    }

    /// <summary>Moves the body through the current part: first sideways, then up / down, stopping at tiles.</summary>
    private void Move(Vector2 delta)
    {
        Tilemap map = CurrentTilemap;
        Vector2 cell = CellSize(map);
        float step = Mathf.Max(0.05f, Mathf.Min(cell.x, cell.y) * 0.4f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) / step));
        Vector2 part = delta / steps;
        bool landed = false;
        for (int i = 0; i < steps; i++)
        {
            if (part.x != 0f) MoveSideways(map, part.x);
            if (part.y != 0f && MoveVertically(map, part.y)) { landed = part.y < 0f; part.y = 0f; }
        }
        // Standing still on the ground still counts as standing on it.
        _grounded = landed || (_velocity.y <= 0f && Overlaps(map, BodyCenter() + Vector2.down * 0.02f));

        // The left edge of the part is a wall.
        Rect view = _field;
        float leftEdge = BodyCenter().x - _bodySize.x * 0.5f;
        if (leftEdge < view.xMin)
            _player.position += Vector3.right * (view.xMin - leftEdge);
    }

    private void MoveSideways(Tilemap map, float dx)
    {
        Vector2 center = BodyCenter() + Vector2.right * dx;
        if (Overlaps(map, center))
        {
            // Stop flush against the tile.
            Vector2 half = _bodySize * 0.5f;
            int column = Column(map, dx > 0f ? center.x + half.x - 0.0001f : center.x - half.x);
            float edge = dx > 0f ? CellMin(map, column, 0).x - half.x - 0.001f
                                 : CellMin(map, column + 1, 0).x + half.x + 0.001f;
            float moved = edge - (BodyCenter().x);
            if (Mathf.Sign(moved) != Mathf.Sign(dx)) moved = 0f;
            _player.position += Vector3.right * moved;
            _velocity.x = 0f;
            return;
        }
        _player.position += Vector3.right * dx;
    }

    /// <returns>Hit a tile (floor or ceiling).</returns>
    private bool MoveVertically(Tilemap map, float dy)
    {
        Vector2 center = BodyCenter() + Vector2.up * dy;
        if (!Overlaps(map, center))
        {
            _player.position += Vector3.up * dy;
            return false;
        }
        Vector2 half = _bodySize * 0.5f;
        int row = Row(map, dy > 0f ? center.y + half.y - 0.0001f : center.y - half.y);
        float edge = dy > 0f ? CellMin(map, 0, row).y - half.y - 0.001f
                             : CellMin(map, 0, row + 1).y + half.y + 0.001f;
        float moved = edge - BodyCenter().y;
        if (Mathf.Sign(moved) != Mathf.Sign(dy)) moved = 0f;
        _player.position += Vector3.up * moved;
        _velocity.y = 0f;
        _jumpRising = false;
        return true;
    }

    /// <summary>The body, centred here, overlaps a tile.</summary>
    private bool Overlaps(Tilemap map, Vector2 center)
    {
        Vector2 half = _bodySize * 0.5f;
        int x0 = Column(map, center.x - half.x), x1 = Column(map, center.x + half.x - 0.0001f);
        int y0 = Row(map, center.y - half.y), y1 = Row(map, center.y + half.y - 0.0001f);
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                if (map.HasTile(new Vector3Int(x, y, 0))) return true;
        return false;
    }

    private static Vector2 CellSize(Tilemap map)
    {
        Vector3 size = map.layoutGrid != null ? map.layoutGrid.cellSize : Vector3.one;
        Vector3 scale = map.transform.lossyScale;
        return new Vector2(Mathf.Abs(size.x * scale.x), Mathf.Abs(size.y * scale.y));
    }

    private static int Column(Tilemap map, float worldX) =>
        Mathf.FloorToInt((worldX - map.CellToWorld(Vector3Int.zero).x) / CellSize(map).x);

    private static int Row(Tilemap map, float worldY) =>
        Mathf.FloorToInt((worldY - map.CellToWorld(Vector3Int.zero).y) / CellSize(map).y);

    /// <summary>The bottom-left corner of a cell, in world units.</summary>
    private static Vector2 CellMin(Tilemap map, int column, int row) => map.CellToWorld(new Vector3Int(column, row, 0));

    // ---------------------------------------------------------------- fight

    private bool TouchesEnemy()
    {
        Rect body = new Rect(BodyCenter() - _bodySize * 0.5f, _bodySize);
        foreach (Transform enemy in _enemies)
        {
            if (!enemy.gameObject.activeInHierarchy) continue;
            if (body.Overlaps(EnemyBody(enemy))) return true;
        }
        return false;
    }

    private Rect EnemyBody(Transform enemy)
    {
        SpriteRenderer look = enemy.GetComponentInChildren<SpriteRenderer>();
        Bounds drawn = look != null && look.sprite != null ? VisibleBounds(look) : new Bounds(enemy.position, new Vector3(1f, 1.6f, 0f));
        float width = drawn.size.x * _enemyBodyWidth;
        return new Rect(drawn.center.x - width * 0.5f, drawn.min.y, width, drawn.size.y);
    }

    /// <summary>He touched an enemy: he freezes, the screen goes black, then the fight starts.</summary>
    private void EnterFight()
    {
        if (_enteringFight || _inBattle) return;
        _enteringFight = true;
        _fightPart = _part;
        FightNumber = 0;
        for (int part = 0; part <= _part; part++)
            if (EnemiesIn(part).Count > 0) FightNumber++;
        _velocity = Vector2.zero;
        _left?.Disable();
        _right?.Disable();
        _jump?.Disable();
        ScreenFade.ToBlack(_fadeOutTime, () => { if (this != null) StartBattle(); });
    }

    /// <summary>Hides the platformer and starts the fight. Behind a black screen, the fight is shown once it is ready.</summary>
    public void StartBattle()
    {
        if (_inBattle) return;
        _inBattle = true;
        _enteringFight = false;
        _battleWasReached = true;
        _left?.Disable();
        _right?.Disable();
        _jump?.Disable();

        if (_grid != null) _grid.gameObject.SetActive(false);
        foreach (Tilemap part in _parts) if (part != null) part.gameObject.SetActive(false);
        if (_background != null) _background.SetActive(false);
        if (_player != null) _player.gameObject.SetActive(false);
        foreach (Transform enemy in _enemies) if (enemy != null) enemy.gameObject.SetActive(false);
        foreach (GameObject other in _alsoHideInBattle) if (other != null) other.SetActive(false);

        if (_battleUi != null) _battleUi.SetActive(true);
        if (_battle != null) _battle.SetActive(true);
        else Debug.LogError("[CyberNet] The platformer has no Battle object to start.");

        _matchOverHandler = OnMatchOver;
        GameplayManager.MatchOverOverride = _matchOverHandler;
        StartCoroutine(ShowFightWhenReady());
    }

    /// <summary>
    /// The screen stays black while the fight loads (no frame without a camera, no undressed Darklings fighters), and
    /// the fight comes up out of it once the fighters wear their CyberNet characters.
    /// </summary>
    private IEnumerator ShowFightWhenReady()
    {
        if (ScreenFade.Alpha <= 0f) yield break;
        CyberNetBattleLoader loader = _battle != null ? _battle.GetComponentInChildren<CyberNetBattleLoader>(true) : null;
        float giveUp = Time.realtimeSinceStartup + _fightLoadTimeout;
        while (loader != null && !loader.Ready && Time.realtimeSinceStartup < giveUp)
            yield return null;
        ScreenFade.FromBlack(_fadeInTime);
    }

    /// <summary>
    /// The fight's match is over. Won, with a part after the one whose enemy started it: the screen goes black and
    /// FightSpace is loaded again at the start of that part (true: the fight shows no match-over menu). Otherwise
    /// (lost, drawn, no part after it, or the fight loaded on its own with SkipToBattle): false, and the fight's
    /// match-over menu shows as before.
    /// </summary>
    private bool OnMatchOver(bool playerOneWon)
    {
        if (this == null) return false;
        if (_leavingFight) return true;
        int next = _fightPart + 1;
        if (!playerOneWon || SkipToBattle || _fightPart < 0 || next >= _parts.Count) return false;

        _leavingFight = true;
        _resumePart = next;
        Scene level = gameObject.scene;
        ScreenFade.ToBlack(_fadeOutTime, () =>
        {
            if (!level.isLoaded) return; // this FightSpace was already left some other way
            Time.timeScale = 1f;        // the fight runs at its own speed
            SceneManager.LoadScene(level.name);
        });
        return true;
    }
}
