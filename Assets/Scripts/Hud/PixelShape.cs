using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A box with corners cut off in steps, like something drawn with big pixels: the panels, buttons and menus of the game. Cut
/// as far as they go, the corners make a diamond. Everything is made of upright rectangles, so it is sharp on every screen
/// and needs no picture. It catches a touch only if raycastTarget is switched on.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class PixelShape : MaskableGraphic
{
    [SerializeField] private float _pixel = 2f;
    [SerializeField] private int _lineWidth = 1;
    [SerializeField] private Color _line = Color.white;
    [SerializeField] private Color _levelColor = Color.clear;
    [SerializeField, Range(0f, 1f)] private float _level;
    /// <summary>How many pixels each corner is cut: top left, top right, bottom right, bottom left.</summary>
    [SerializeField] private Vector4 _cuts;

    /// <param name="pixel">How big one of its pixels is, in canvas units.</param>
    /// <param name="cuts">Pixels cut off the corners: top left, top right, bottom right, bottom left.</param>
    public static PixelShape Create(Transform parent, string name, Color fill, Color line, float pixel, Vector4 cuts, int lineWidth = 1)
    {
        var shape = new GameObject(name, typeof(RectTransform)).AddComponent<PixelShape>();
        shape.transform.SetParent(parent, false);
        shape.color = fill;
        shape._line = line;
        shape._pixel = pixel;
        shape._cuts = cuts;
        shape._lineWidth = lineWidth;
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

    public void SetCuts(Vector4 cuts)
    {
        if (_cuts == cuts) return;
        _cuts = cuts;
        SetVerticesDirty();
    }

    /// <summary>Fills it from the bottom up to this share of its height, like a gauge.</summary>
    public void Fill(float share, Color with)
    {
        share = Mathf.Clamp01(share);
        if (Mathf.Abs(share - _level) < 0.004f && _levelColor == with) return;
        _level = share;
        _levelColor = with;
        SetVerticesDirty();
    }

    /// <summary>One of its pixels in canvas units, so that it covers whole pixels of the screen.</summary>
    public static float Whole(float pixel, Canvas canvas)
    {
        float scale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
        return Mathf.Max(1f, Mathf.Round(pixel * scale)) / scale;
    }

    public static void Quad(VertexHelper mesh, float left, float bottom, float right, float top, Color32 with)
    {
        if (with.a == 0 || right <= left || top <= bottom) return;
        int first = mesh.currentVertCount;
        mesh.AddVert(new Vector3(left, bottom), with, Vector4.zero);
        mesh.AddVert(new Vector3(left, top), with, Vector4.zero);
        mesh.AddVert(new Vector3(right, top), with, Vector4.zero);
        mesh.AddVert(new Vector3(right, bottom), with, Vector4.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect box = rectTransform.rect;
        float pixel = Whole(_pixel, canvas);
        int most = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(box.width, box.height) / pixel * 0.5f));
        int topLeft = Cut(_cuts.x, most), topRight = Cut(_cuts.y, most), bottomRight = Cut(_cuts.z, most), bottomLeft = Cut(_cuts.w, most);
        int low = Mathf.Max(Mathf.Max(bottomLeft, bottomRight) + 1, _lineWidth), high = Mathf.Max(Mathf.Max(topLeft, topRight) + 1, _lineWidth);
        float levelTop = box.yMin + box.height * _level;

        float y = box.yMin;
        for (int row = 0; row < low && y < box.yMax; row++, y += pixel)
            Row(mesh, box, y, Mathf.Min(y + pixel, box.yMax), row, bottomLeft, bottomRight, pixel, levelTop);
        float upper = Mathf.Max(y, box.yMax - high * pixel);
        Row(mesh, box, y, upper, int.MaxValue, 0, 0, pixel, levelTop);
        for (int row = high - 1; row >= 0 && upper < box.yMax - 0.001f; row--, upper += pixel)
            Row(mesh, box, upper, Mathf.Min(upper + pixel, box.yMax), row, topLeft, topRight, pixel, levelTop);
    }

    private static int Cut(float cut, int most) => Mathf.Clamp(Mathf.RoundToInt(cut), 0, most);

    /// <param name="row">Counted from the edge it belongs to, the outermost is 0.</param>
    private void Row(VertexHelper mesh, Rect box, float from, float to, int row, int cutLeft, int cutRight, float pixel, float levelTop)
    {
        int insetLeft = Mathf.Max(0, cutLeft - row), insetRight = Mathf.Max(0, cutRight - row);
        float left = box.xMin + insetLeft * pixel, right = box.xMax - insetRight * pixel;
        bool lined = _line.a > 0f && _lineWidth > 0;
        if (lined && row < _lineWidth)
        {
            Quad(mesh, left, from, right, to, _line);
            return;
        }
        float insideLeft = left, insideRight = right;
        if (lined)
        {
            // On a step the line is one pixel longer, so it never falls apart.
            insideLeft += (_lineWidth + (row <= cutLeft ? 1 : 0)) * pixel;
            insideRight -= (_lineWidth + (row <= cutRight ? 1 : 0)) * pixel;
            if (insideLeft >= insideRight)
            {
                Quad(mesh, left, from, right, to, _line);
                return;
            }
            Quad(mesh, left, from, insideLeft, to, _line);
            Quad(mesh, insideRight, from, right, to, _line);
        }
        float middle = _level > 0f && _levelColor.a > 0f ? Mathf.Clamp(levelTop, from, to) : from;
        Quad(mesh, insideLeft, from, insideRight, middle, _levelColor);
        Quad(mesh, insideLeft, middle, insideRight, to, color);
    }
}
