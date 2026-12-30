using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dresses the fight's menus (pause, options, the end of a match) and its announcements in the colours of the bars. They stay
/// the Darklings menus: only what is drawn changes, nothing about where it is or what it does.
/// </summary>
public static class MenuLook
{
    /// <summary>One pixel of a menu's button, in the menus' own units, and how far its corners are cut.</summary>
    public const float Pixel = 4f;
    public static readonly Vector4 ButtonCuts = new Vector4(4f, 0f, 4f, 0f);
    /// <summary>The line around a menu. (A phone's menu is the whole screen: it has none.)</summary>
    public const string Frame = "Frame";

    public static void Apply(GameplayManager fight)
    {
        TouchLook look = TouchLook.Get();
        PauseMenu pause = fight.PlayerOne.PlayerUI != null ? fight.PlayerOne.PlayerUI.PauseMenu : null;
        OptionsMenu options = Object.FindAnyObjectByType<OptionsMenu>(FindObjectsInactive.Include);
        if (pause != null) Dress(pause.transform, look);
        if (options != null) Dress(options.transform, look);
        if (fight.MatchOverMenu != null) Dress(fight.MatchOverMenu.transform.parent, look);
        Announce(fight.ReadyText, look);
        Announce(fight.WinnerNameText, look);
    }

    private static void Dress(Transform menu, TouchLook look)
    {
        foreach (Image image in menu.GetComponentsInChildren<Image>(true))
        {
            switch (image.name)
            {
                case "PauseMenu_image": case "OptionsMenu_image": case "MatchOverMenu_image": case "MatchOverMenu_image (1)":
                    // The options open over the pause menu, which would shine through.
                    image.color = image.name == "OptionsMenu_image" ? FightHud.Faded(look.panel, 1f) : look.panel;
                    PixelShape frame = PixelShape.Create(image.transform, Frame, Color.clear, look.playerOne, Pixel, Vector4.zero);
                    TouchView.Stretch(frame.rectTransform, -Pixel);
                    frame.transform.SetAsFirstSibling();
                    break;
                case "Prompts_group":
                    image.color = Color.clear; // a black box on the panel
                    break;
                case "WhoPaused_image":
                    image.color = look.pressed;
                    foreach (TextMeshProUGUI title in image.GetComponentsInChildren<TextMeshProUGUI>(true)) title.color = look.line;
                    break;
                case "PauseMenuBorder_image": case "MatchOverMenuBorder_image":
                    image.color = look.playerOne;
                    break;
                default:
                    // The rows of the options: black boxes on the panel.
                    if (image.sprite == null && image.color == Color.black) image.color = look.fill;
                    break;
            }
        }
        foreach (BaseButton button in menu.GetComponentsInChildren<BaseButton>(true))
        {
            Image border = Child(button.transform, "Border_image"), inside = Child(button.transform, "Background_image");
            if (border != null && inside != null) button.gameObject.AddComponent<MenuButton>().Init(border, inside, look);
        }
    }

    private static Image Child(Transform button, string childName)
    {
        foreach (Image image in button.GetComponentsInChildren<Image>(true))
            if (image.name == childName) return image;
        return null;
    }

    /// <summary>ROUND 1, FIGHT!, WINNER: from white into the neon of the city.</summary>
    private static void Announce(TextMeshProUGUI words, TouchLook look)
    {
        if (words == null) return;
        words.enableVertexGradient = true;
        words.colorGradient = new VertexGradient(Color.white, Color.white, look.playerOne, look.playerOne);
    }
}

/// <summary>
/// A menu's button with the corners of our own ones. The Darklings button is still there underneath, unseen: its animation
/// goes on colouring its border when it is chosen, and this shows it.
/// </summary>
public class MenuButton : MonoBehaviour
{
    private Image _border, _inside;
    private PixelShape _box;
    private TouchLook _look;

    /// <summary>It is drawn as the one that would be pressed.</summary>
    public bool Chosen { get; private set; }

    public void Init(Image border, Image inside, TouchLook look)
    {
        _border = border;
        _inside = inside;
        _look = look;
        _box = PixelShape.Create(inside.transform.parent, "Look", look.fill, look.line, MenuLook.Pixel, MenuLook.ButtonCuts);
        _box.transform.SetSiblingIndex(inside.transform.GetSiblingIndex());
        TouchView.Stretch(_box.rectTransform);
        foreach (TextMeshProUGUI words in GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            // CHANGE CHARACTERS is as long as its button.
            words.textWrappingMode = TextWrappingModes.NoWrap;
            words.enableAutoSizing = true;
            words.fontSizeMax = words.fontSize;
            words.fontSizeMin = 14f;
            words.margin = new Vector4(26f, 0f, 26f, 0f);
        }
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (_box == null) return;
        _border.canvasRenderer.SetAlpha(0f);
        _inside.canvasRenderer.SetAlpha(0f);
        // Chosen, its border is pink: by its animation, or by the button's own colours.
        bool chosen = _border.color.g < 0.5f || _border.canvasRenderer.GetColor().g < 0.5f;
        Chosen = chosen;
        _box.Paint(chosen ? _look.pressed : _look.fill, chosen ? Color.white : FightHud.Faded(_look.line, 0.75f));
    }
}
