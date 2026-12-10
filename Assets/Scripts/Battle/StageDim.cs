using UnityEngine;

/// <summary>
/// Darkens the stage behind the fighters for a moment, so a super stands out. It is drawn by the stage camera on
/// top of the background; the fighters, the effects and the HUD are drawn later by other cameras and stay bright.
/// </summary>
public class StageDim : MonoBehaviour
{
    private const float Size = 1200f;
    private static StageDim _current;
    private static Sprite _square;

    private SpriteRenderer _renderer;
    private float _strength, _fadeSeconds, _left;
    private System.Func<bool> _hold;

    public SpriteRenderer Renderer => _renderer;

    /// <summary>Dark for as long as hold says so (the impact freeze), then it fades out.</summary>
    public static StageDim Play(UnityEngine.SceneManagement.Scene scene, float strength, float fadeSeconds, System.Func<bool> hold)
    {
        if (_current == null)
        {
            var go = new GameObject("StageDim") { layer = 0 }; // Default: the stage camera's layer
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.localScale = Vector3.one * Size;
            _current = go.AddComponent<StageDim>();
            _current._renderer = go.AddComponent<SpriteRenderer>();
            _current._renderer.sprite = Square();
            SortingLayer[] layers = SortingLayer.layers;
            _current._renderer.sortingLayerID = layers[layers.Length - 1].id;
            _current._renderer.sortingOrder = short.MaxValue;
        }
        _current._strength = strength;
        _current._left = _current._fadeSeconds = Mathf.Max(0.01f, fadeSeconds);
        _current._hold = hold;
        _current.Show();
        return _current;
    }

    private void Update()
    {
        if (_hold == null || !_hold())
        {
            _hold = null;
            _left -= Time.deltaTime;
        }
        if (_left <= 0f) Destroy(gameObject);
        else Show();
    }

    private void Show() => _renderer.color = new Color(0.02f, 0f, 0.06f, _strength * Mathf.Clamp01(_left / _fadeSeconds));

    private static Sprite Square()
    {
        if (_square != null) return _square;
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        return _square = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }
}
