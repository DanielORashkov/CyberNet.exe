using UnityEngine;

/// <summary>
/// Draws a picture on past its edge. A phone shows other parts of a stage than a computer: more sky above it, more of the
/// ground below it. What it draws are sprites of their own; the pictures themselves stay as they are.
/// </summary>
public static class TouchEdge
{
    /// <summary>Goes on above a piece with its topmost row of pixels.</summary>
    public static GameObject Up(SpriteRenderer piece, float height)
    {
        Rect all = piece.sprite.rect;
        // The middle of the pixels: at their edge the browser would mix them with the next row.
        return On(piece, "_top", new Rect(all.x, all.yMax - 0.6f, all.width, 0.2f), piece.bounds.max.y - piece.bounds.size.y / all.height * 0.2f, height, false);
    }

    /// <summary>Goes on below a piece with the piece itself, mirrored. (Its lowest row of pixels is left out.)</summary>
    public static GameObject Down(SpriteRenderer piece)
    {
        Rect all = piece.sprite.rect;
        Bounds drawn = piece.bounds;
        return On(piece, "_below", new Rect(all.x, all.y + 1.5f, all.width, all.height - 2f), drawn.min.y + drawn.size.y / all.height, drawn.size.y, true);
    }

    /// <summary>Draws a part of a piece's picture as wide as the piece: up from there, or mirrored down from there.</summary>
    private static GameObject On(SpriteRenderer piece, string suffix, Rect part, float from, float height, bool down)
    {
        Sprite sprite = Sprite.Create(piece.sprite.texture, part, new Vector2(0.5f, 0f), piece.sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        SpriteRenderer look = Look(piece.name + suffix, piece, sprite);
        look.color = piece.color;
        look.flipX = piece.flipX;
        look.flipY = down;
        Stretch(look, new Vector3(piece.bounds.center.x, from, piece.transform.position.z - 0.01f), piece.bounds.size.x, height);
        return look.gameObject;
    }

    /// <summary>A shadow over a part of the stage: nothing at its top, black at its bottom.</summary>
    /// <param name="like">It is drawn like this one, right in front of it.</param>
    public static GameObject Shade(SpriteRenderer like, Rect area)
    {
        const int Steps = 32;
        var shade = new Texture2D(1, Steps, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int i = 0; i < Steps; i++) shade.SetPixel(0, i, new Color(0f, 0f, 0f, 1f - i / (Steps - 1f)));
        shade.Apply();
        SpriteRenderer look = Look("Shade", like, Sprite.Create(shade, new Rect(0f, 0f, 1f, Steps), new Vector2(0.5f, 0f), 1f, 0, SpriteMeshType.FullRect));
        look.sortingOrder++;
        Stretch(look, new Vector3(area.center.x, area.yMin, like.transform.position.z), area.width, area.height);
        return look.gameObject;
    }

    private static SpriteRenderer Look(string name, SpriteRenderer like, Sprite sprite)
    {
        var edge = new GameObject(name) { layer = like.gameObject.layer };
        edge.transform.SetParent(like.transform.parent, false);
        SpriteRenderer look = edge.AddComponent<SpriteRenderer>();
        look.sprite = sprite;
        look.sharedMaterial = like.sharedMaterial;
        look.sortingLayerID = like.sortingLayerID;
        look.sortingOrder = like.sortingOrder;
        return look;
    }

    /// <param name="at">The middle of its lower edge (or of its upper edge, if it is upside down).</param>
    private static void Stretch(SpriteRenderer look, Vector3 at, float width, float height)
    {
        look.transform.position = at;
        Vector3 size = look.bounds.size, scale = look.transform.localScale;
        look.transform.localScale = new Vector3(scale.x * width / Mathf.Max(0.0001f, size.x), scale.y * height / Mathf.Max(0.0001f, size.y), 1f);
    }
}
