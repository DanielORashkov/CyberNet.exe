using UnityEngine;

/// <summary>A tinted copy of a fighter's drawing that stays where it is and fades out: a trail behind a fast move.</summary>
public class Afterimage : MonoBehaviour
{
    private SpriteRenderer _renderer;
    private Color _color;
    private float _age, _seconds;

    public static Afterimage Spawn(SpriteRenderer source, Color color, float seconds = 0.22f)
    {
        if (source == null || !source.enabled) return null;
        var go = new GameObject("Afterimage") { layer = source.gameObject.layer };
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, source.gameObject.scene);
        go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        go.transform.localScale = source.transform.lossyScale;
        var image = go.AddComponent<Afterimage>();
        image._renderer = go.AddComponent<SpriteRenderer>();
        image._renderer.sprite = source.sprite;
        image._renderer.flipX = source.flipX;
        image._renderer.sortingLayerID = source.sortingLayerID;
        image._renderer.sortingOrder = source.sortingOrder - 1;
        image._renderer.color = image._color = color;
        image._seconds = Mathf.Max(0.01f, seconds);
        return image;
    }

    private void Update()
    {
        _age += Time.deltaTime;
        if (_age >= _seconds)
        {
            Destroy(gameObject);
            return;
        }
        Color color = _color;
        color.a *= 1f - _age / _seconds;
        _renderer.color = color;
    }
}
