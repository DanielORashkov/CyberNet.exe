using UnityEngine;

/// <summary>What is really drawn of one fighter, compared from one picture to the next. Call Look once per drawn frame.</summary>
public class DrawnFighter
{
    public readonly PlayerNetwork Fighter;
    private readonly FighterSkin _skin;
    private readonly Vector2[] _outline;
    private Vector2[] _last;
    private float _lastAngle;
    private Vector2 _lastPlace;

    public DrawnFighter(PlayerNetwork fighter, Player player)
    {
        Fighter = fighter;
        foreach (FighterSkin skin in Object.FindObjectsByType<FighterSkin>(FindObjectsSortMode.None))
            if (skin.name.StartsWith(player.name)) _skin = skin;
        _outline = _skin.Renderer.sprite.vertices;
    }

    /// <summary>The furthest any point of him has moved since the picture before, not counting his own way through the stage (battle units: he is about 40 tall).</summary>
    public float Step { get; private set; }
    /// <summary>How far he himself has come through the stage since the picture before.</summary>
    public float Way { get; private set; }
    /// <summary>Degrees he has turned since the picture before.</summary>
    public float Turn { get; private set; }
    /// <summary>Degrees he leans now, positive = towards where he faces.</summary>
    public float Lean { get; private set; }
    /// <summary>How tall he is drawn, 1 = as he stands.</summary>
    public float Height { get; private set; }
    /// <summary>His lowest point above the place where he is in the simulation's drawing (0 = his feet are exactly there).</summary>
    public float Gap { get; private set; }
    /// <summary>1 = right, -1 = left, in between he is turning around.</summary>
    public float Facing { get; private set; }
    /// <summary>He has gone on turning around since the picture before.</summary>
    public bool TurningAround { get; private set; }
    /// <summary>Middle of the stage = 0.</summary>
    public float X => _skin.transform.position.x;
    public Vector2 Position => _skin.transform.position;

    public void Look()
    {
        SpriteRenderer drawn = _skin.Renderer;
        Transform t = drawn.transform;
        var now = new Vector2[_outline.Length];
        float step = 0f, lowest = float.MaxValue;
        for (int i = 0; i < _outline.Length; i++)
        {
            Vector3 at = t.TransformPoint(drawn.flipX ? -_outline[i].x : _outline[i].x, _outline[i].y, 0f);
            now[i] = (Vector2)(at - _skin.transform.position);
            lowest = Mathf.Min(lowest, now[i].y);
            if (_last != null) step = Mathf.Max(step, (now[i] - _last[i]).magnitude);
        }
        float angle = t.localEulerAngles.z;
        Step = step;
        Way = _last == null ? 0f : (Position - _lastPlace).magnitude;
        _lastPlace = Position;
        Turn = _last == null ? 0f : Mathf.Abs(Mathf.DeltaAngle(angle, _lastAngle));
        Gap = lowest;
        float facing = _skin.GetComponent<FighterPose>().Facing;
        TurningAround = _last != null && facing != Facing;
        Facing = facing;
        Lean = -Mathf.DeltaAngle(0f, angle) * Mathf.Sign(Facing);
        Height = _skin.GetComponent<FighterPose>().Drawn.Stretch.y;
        _last = now;
        _lastAngle = angle;
    }
}
