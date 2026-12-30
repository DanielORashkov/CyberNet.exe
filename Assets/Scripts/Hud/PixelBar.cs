using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A bar that leans over, drawn in steps like pixel art: health, burst and super. It empties towards the edge of the screen.
/// What was just lost stays lit for a moment behind it (Trail).
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class PixelBar : MaskableGraphic
{
    [SerializeField] private float _pixel = 2f;
    [SerializeField] private bool _mirrored;
    [SerializeField] private int _parts = 1;
    [SerializeField] private Color _line = Color.white, _fill = Color.green, _trailColor = Color.white;
    private float _share = 1f, _trail = 1f;

    public float Share => _share;
    public float Trail => _trail;
    public Color FillColor => _fill;

    /// <param name="mirrored">Player 2's: it leans, and empties, the other way.</param>
    /// <param name="parts">With a notch between them.</param>
    public static PixelBar Create(Transform parent, string name, Color back, Color line, float pixel, bool mirrored, int parts = 1)
    {
        var bar = new GameObject(name, typeof(RectTransform)).AddComponent<PixelBar>();
        bar.transform.SetParent(parent, false);
        bar.color = back;
        bar._line = line;
        bar._pixel = pixel;
        bar._mirrored = mirrored;
        bar._parts = parts;
        bar.raycastTarget = false;
        return bar;
    }

    public void Show(float share, Color fill) => Show(share, share, fill, Color.clear);

    public void Show(float share, float trail, Color fill, Color trailColor)
    {
        share = Mathf.Clamp01(share);
        trail = Mathf.Clamp(trail, share, 1f);
        if (share == _share && trail == _trail && fill == _fill && trailColor == _trailColor) return;
        _share = share;
        _trail = trail;
        _fill = fill;
        _trailColor = trailColor;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect box = rectTransform.rect;
        float pixel = PixelShape.Whole(_pixel, canvas);
        int rows = Mathf.Max(4, Mathf.RoundToInt(box.height / pixel));
        float tall = box.height / rows, lean = (rows - 1) / 2 * pixel, wide = box.width - lean;
        // A thick bar has a dark seam between its outline and what fills it.
        int edge = rows >= 8 ? 2 : 1;
        float inside = wide - 2f * edge * pixel;
        if (inside <= 0f) return;
        float full = Steps(_share, inside, pixel), lit = Mathf.Max(full, Steps(_trail, inside, pixel));
        Color light = Color.Lerp(_fill, Color.white, 0.45f), dark = Color.Lerp(_fill, new Color(0.08f, 0.02f, 0.2f), 0.32f);
        int filled = rows - 2 * edge, bright = Mathf.Max(1, filled / 5), shade = filled / 3;

        for (int row = 0; row < rows; row++)
        {
            float from = box.yMin + row * tall, to = from + tall, shift = row / 2 * pixel;
            float left = _mirrored ? box.xMin + lean - shift : box.xMin + shift, right = left + wide;
            if (row == 0 || row == rows - 1)
            {
                PixelShape.Quad(mesh, left, from, right, to, _line);
                continue;
            }
            PixelShape.Quad(mesh, left, from, left + pixel, to, _line);
            PixelShape.Quad(mesh, right - pixel, from, right, to, _line);
            PixelShape.Quad(mesh, left + pixel, from, right - pixel, to, color);
            int inner = row - edge;
            if (inner < 0 || inner >= filled) continue;
            Color now = inner >= filled - bright ? light : inner < shade ? dark : _fill;
            float start = left + edge * pixel, end = right - edge * pixel;
            if (_mirrored)
            {
                PixelShape.Quad(mesh, start, from, start + full, to, now);
                PixelShape.Quad(mesh, start + full, from, start + lit, to, _trailColor);
            }
            else
            {
                PixelShape.Quad(mesh, end - full, from, end, to, now);
                PixelShape.Quad(mesh, end - lit, from, end - full, to, _trailColor);
            }
            for (int i = 1; i < _parts; i++)
            {
                float notch = start + Mathf.Round(inside * i / _parts / pixel) * pixel;
                PixelShape.Quad(mesh, notch, from, notch + pixel, to, new Color(color.r, color.g, color.b, 1f));
            }
        }
    }

    /// <summary>In whole pixels. Something is always seen of the last bit, and something missing of an almost full bar.</summary>
    private static float Steps(float share, float inside, float pixel)
    {
        if (share <= 0f) return 0f;
        if (share >= 1f) return inside;
        return Mathf.Clamp(Mathf.Round(share * inside / pixel) * pixel, pixel, inside - pixel);
    }
}
