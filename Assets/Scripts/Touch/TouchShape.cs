using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One black shape with a thin white outline, the way the menus draw their buttons. Drawn as a mesh, so it is sharp on every
/// screen and needs no picture. It never catches a touch: TouchControls reads the fingers itself.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class TouchShape : MaskableGraphic
{
    public enum Kind { Box, Octagon, Arrow }

    [SerializeField] private Kind _kind;
    [SerializeField] private Color _line = Color.white;
    [SerializeField] private float _lineWidth = 1.5f;
    [SerializeField] private Color _levelColor = Color.clear;
    [SerializeField, Range(0f, 1f)] private float _level;
    [SerializeField] private float _turn;

    /// <summary>Slanted edges fade out over this many points, because the browser does not smooth them.</summary>
    private const float Soft = 0.6f;

    private readonly Vector2[] _points = new Vector2[8];
    private int _count;

    public static TouchShape Create(Transform parent, string name, Kind kind, Color fill, Color line, float lineWidth = 1.5f, float turn = 0f)
    {
        var shape = new GameObject(name, typeof(RectTransform)).AddComponent<TouchShape>();
        shape.transform.SetParent(parent, false);
        shape._kind = kind;
        shape.color = fill;
        shape._line = line;
        shape._lineWidth = lineWidth;
        shape._turn = turn;
        shape.raycastTarget = false;
        return shape;
    }

    /// <summary>The colour inside and the outline.</summary>
    public void Paint(Color fill, Color line)
    {
        if (color != fill) color = fill;
        if (_line == line) return;
        _line = line;
        SetVerticesDirty();
    }

    /// <summary>Fills a box from the bottom up to this share of its height, like a gauge.</summary>
    public void Fill(float share, Color with)
    {
        share = Mathf.Clamp01(share);
        if (Mathf.Abs(share - _level) < 0.002f && _levelColor == with) return;
        _level = share;
        _levelColor = with;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect box = rectTransform.rect;
        SetPoints(box);
        float soft = _kind == Kind.Box ? 0f : Soft;
        Color32 inside = color, line = _line;

        if (_line.a > 0f && _lineWidth > 0f)
        {
            FillInside(mesh, _lineWidth, inside);
            if (_level > 0f) FillLevel(mesh, box);
            Ring(mesh, soft, line, _lineWidth, line);
            if (soft > 0f)
            {
                Ring(mesh, 0f, Clear(line), soft, line);
                Ring(mesh, _lineWidth, line, _lineWidth + soft, Clear(line));
            }
        }
        else
        {
            FillInside(mesh, soft, inside);
            if (soft > 0f) Ring(mesh, 0f, Clear(inside), soft, inside);
        }
    }

    private void SetPoints(Rect box)
    {
        Vector2 middle = box.center, half = box.size * 0.5f;
        switch (_kind)
        {
            case Kind.Octagon:
                _count = 8;
                for (int i = 0; i < 8; i++)
                {
                    float angle = (22.5f + 45f * i) * Mathf.Deg2Rad;
                    _points[i] = middle + Vector2.Scale(half, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))) / Mathf.Cos(22.5f * Mathf.Deg2Rad);
                }
                break;
            case Kind.Arrow: // points up when it is not turned
                _count = 3;
                _points[0] = new Vector2(half.x, -half.y);
                _points[1] = new Vector2(0f, half.y);
                _points[2] = new Vector2(-half.x, -half.y);
                Quaternion turn = Quaternion.Euler(0f, 0f, _turn);
                for (int i = 0; i < 3; i++) _points[i] = middle + (Vector2)(turn * _points[i]);
                break;
            default:
                _count = 4;
                _points[0] = new Vector2(box.xMax, box.yMax);
                _points[1] = new Vector2(box.xMin, box.yMax);
                _points[2] = new Vector2(box.xMin, box.yMin);
                _points[3] = new Vector2(box.xMax, box.yMin);
                break;
        }
    }

    /// <summary>A corner of the outline, moved inwards by this much.</summary>
    private Vector2 Corner(int i, float inwards)
    {
        Vector2 at = _points[i], before = _points[(i + _count - 1) % _count], after = _points[(i + 1) % _count];
        if (inwards == 0f) return at;
        Vector2 one = Inwards(before, at), two = Inwards(at, after);
        return at + (one + two) * (inwards / Mathf.Max(0.2f, 1f + Vector2.Dot(one, two)));
    }

    /// <summary>The corners go round against the clock: inside is on the left of every edge.</summary>
    private static Vector2 Inwards(Vector2 from, Vector2 to)
    {
        Vector2 along = (to - from).normalized;
        return new Vector2(-along.y, along.x);
    }

    private void FillInside(VertexHelper mesh, float inwards, Color32 with)
    {
        if (with.a == 0) return;
        int first = mesh.currentVertCount;
        for (int i = 0; i < _count; i++) mesh.AddVert(Corner(i, inwards), with, Vector2.zero);
        for (int i = 2; i < _count; i++) mesh.AddTriangle(first, first + i - 1, first + i);
    }

    private void FillLevel(VertexHelper mesh, Rect box)
    {
        int first = mesh.currentVertCount;
        float left = box.xMin + _lineWidth, right = box.xMax - _lineWidth, low = box.yMin + _lineWidth;
        float high = low + (box.height - 2f * _lineWidth) * _level;
        Color32 with = _levelColor;
        mesh.AddVert(new Vector2(left, low), with, Vector2.zero);
        mesh.AddVert(new Vector2(left, high), with, Vector2.zero);
        mesh.AddVert(new Vector2(right, high), with, Vector2.zero);
        mesh.AddVert(new Vector2(right, low), with, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }

    private void Ring(VertexHelper mesh, float from, Color32 fromColor, float to, Color32 toColor)
    {
        int first = mesh.currentVertCount;
        for (int i = 0; i < _count; i++)
        {
            mesh.AddVert(Corner(i, from), fromColor, Vector2.zero);
            mesh.AddVert(Corner(i, to), toColor, Vector2.zero);
        }
        for (int i = 0; i < _count; i++)
        {
            int a = first + 2 * i, b = first + 2 * ((i + 1) % _count);
            mesh.AddTriangle(a, b, b + 1);
            mesh.AddTriangle(a, b + 1, a + 1);
        }
    }

    private static Color32 Clear(Color32 color) => new Color32(color.r, color.g, color.b, 0);
}
