using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The platformer's picture on a phone: the lowest ground lies right above the controls and all of the level is seen. On a
/// screen too narrow for that (a phone held upright) the picture follows the player. Above the level the sky goes on, below
/// it the ground gets lost in the dark, and what is beyond its sides is black.
/// Without the touch screen the camera is where it was.
/// </summary>
[DefaultExecutionOrder(100)] // after the player has moved
public class TouchLevelCamera : MonoBehaviour
{
    private const int CoverOrder = 30000;
    /// <summary>The sky and the covers reach this far, and the lowest part of the level gets dark (level units).</summary>
    private const float Far = 100f, Dark = 1.4f;
    private TouchControls _controls;
    private PlatformerLevel _level;
    private Camera _camera;
    private Vector3 _place;
    private float _size;
    private Color _behind;
    private Transform _covers;
    private readonly List<GameObject> _edges = new List<GameObject>();

    private void Awake() => _controls = GetComponent<TouchControls>();

    private void LateUpdate()
    {
        PlatformerLevel level = TouchControls.InUse && _controls.Scene == TouchScene.Platformer ? _controls.Level : null;
        if (level != _level) Restore();
        if (level == null || level.View == null) return;
        if (_level == null) Begin(level);

        TouchLayout layout = _controls.Layout;
        TouchLayout.LevelSize size = _controls.LevelSize;
        float height = layout.Height / layout.LevelScale;
        float x = layout.LevelMiddle(size, level.Player != null ? level.Player.position.x : size.field.center.x);
        _camera.orthographicSize = height * 0.5f;
        _camera.transform.position = new Vector3(x, size.lowestGround - layout.FloorLine / layout.LevelScale + height * 0.5f, _place.z);
    }

    private void Begin(PlatformerLevel level)
    {
        _level = level;
        _camera = level.View;
        _place = _camera.transform.position;
        _size = _camera.orthographicSize;
        _behind = _camera.backgroundColor;
        _camera.backgroundColor = Color.black;

        // The tiles go on past the edges of the level, where nobody can go.
        Rect field = _controls.LevelSize.field;
        _covers = new GameObject("TouchCovers").transform;
        _covers.SetParent(level.transform, false);
        Cover(Rect.MinMaxRect(field.xMin - Far, field.yMin - Far, field.xMin, field.yMax + Far));
        Cover(Rect.MinMaxRect(field.xMax, field.yMin - Far, field.xMax + Far, field.yMax + Far));
        if (level.Background == null) return;
        foreach (SpriteRenderer piece in level.Background.GetComponentsInChildren<SpriteRenderer>())
        {
            if (piece.sprite == null || piece.bounds.max.y < field.yMax - 0.05f) continue;
            bool first = _edges.Count == 0;
            AddEdge(TouchEdge.Up(piece, Far));
            if (first) AddEdge(TouchEdge.Shade(piece, new Rect(field.xMin, field.yMin, field.width, Dark)));
        }
    }

    /// <summary>It goes in front of the tiles, but behind the covers.</summary>
    private void AddEdge(GameObject edge)
    {
        SpriteRenderer look = edge.GetComponent<SpriteRenderer>();
        look.sortingLayerID = 0;
        look.sortingOrder = CoverOrder - 1;
        _edges.Add(edge);
    }

    private void Cover(Rect area)
    {
        Texture2D white = Texture2D.whiteTexture;
        SpriteRenderer cover = new GameObject("Cover").AddComponent<SpriteRenderer>();
        cover.transform.SetParent(_covers, false);
        cover.sprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0.5f), white.width, 0, SpriteMeshType.FullRect);
        cover.color = Color.black;
        cover.sortingOrder = CoverOrder;
        cover.transform.position = area.center;
        cover.transform.localScale = new Vector3(area.width, area.height, 1f);
    }

    private void Restore()
    {
        if (_camera != null)
        {
            _camera.transform.position = _place;
            _camera.orthographicSize = _size;
            _camera.backgroundColor = _behind;
        }
        if (_covers != null) Destroy(_covers.gameObject);
        foreach (GameObject edge in _edges)
            if (edge != null) Destroy(edge);
        _edges.Clear();
        _level = null;
        _camera = null;
        _covers = null;
    }
}
