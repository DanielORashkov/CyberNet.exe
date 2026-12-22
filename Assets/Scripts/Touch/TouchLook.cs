using TMPro;
using UnityEngine;

/// <summary>
/// How the touch controls and the phone's bars look: the fonts and colours of the game's menus and HUD. Change them in
/// Assets/Resources/TouchLook.
/// </summary>
[CreateAssetMenu(menuName = "CyberNet/Touch Look")]
public class TouchLook : ScriptableObject
{
    [Tooltip("The font of the menus.")]
    public TMP_FontAsset font;
    [Tooltip("Inside a button, and behind a bar.")]
    public Color fill = new Color(0f, 0f, 0f, 0.6f);
    [Tooltip("The outline of everything, and the text.")]
    public Color line = Color.white;
    [Tooltip("What cannot be used right now.")]
    public Color off = new Color(0.62f, 0.62f, 0.62f);
    [Tooltip("A pressed button (the menus' pink).")]
    public Color pressed = new Color(0.894f, 0f, 0.486f);
    [Tooltip("What costs super meter.")]
    public Color super = new Color(0.576f, 0f, 1f);
    [Tooltip("The empty part of a bar.")]
    public Color empty = new Color(0.27f, 0.27f, 0.27f);

    private static TouchLook _instance;

    public static TouchLook Get()
    {
        if (_instance == null) _instance = Resources.Load<TouchLook>("TouchLook");
        if (_instance == null) _instance = CreateInstance<TouchLook>(); // no font: TextMeshPro's own
        return _instance;
    }

    /// <summary>Text the way the menus write it: wide white capitals.</summary>
    public TextMeshProUGUI Text(Transform parent, string text, float size)
    {
        var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.fontStyle = FontStyles.UpperCase;
        label.color = line;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        return label;
    }
}
