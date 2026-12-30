using TMPro;
using UnityEngine;

/// <summary>
/// How everything over the picture looks, on a computer and on a phone: the bars, the phone's buttons and the menus. The
/// colours are the city's: night blue, neon pink, and the light in its windows. Change them in Assets/Resources/TouchLook.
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

    [Header("The fight")]
    [Tooltip("The frame of the player's bars and face, and of the opponent's.")]
    public Color playerOne = new Color(1f, 0.25f, 0.58f);
    public Color playerTwo = new Color(0.3f, 0.88f, 0.93f);
    public Color health = new Color(0.2f, 0.93f, 0.62f);
    [Tooltip("The health bar when little is left.")]
    public Color healthLow = new Color(1f, 0.55f, 0.18f);
    [Tooltip("What was just lost, for a moment.")]
    public Color lost = new Color(1f, 0.93f, 0.95f);
    public Color burst = new Color(1f, 0.83f, 0.2f);
    [Tooltip("What costs health (the attacks on M), and what is refused.")]
    public Color danger = new Color(1f, 0.3f, 0.3f);

    [Header("The phone's buttons")]
    public Color light = new Color(0.4f, 0.87f, 1f);
    public Color medium = new Color(1f, 0.84f, 0.38f);
    public Color heavy = new Color(1f, 0.48f, 0.42f);

    [Header("The menus")]
    [Tooltip("A menu's background.")]
    public Color panel = new Color(0.055f, 0.04f, 0.13f, 0.97f);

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
