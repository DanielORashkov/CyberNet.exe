using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes the fight's menus, its dialogue and its announcements big enough for fingers and for the screen of a phone. They are
/// the computer's own menus: only sizes and places change, what they do does not. Every change is taken back when the
/// touch screen is put away.
///
/// What only makes sense with a keyboard goes: the TAB, Q and E hints, and the page of the options with the window's size
/// (a phone has no window). What had only a key gets a button: the hitboxes (key 5), in the pause menu.
/// </summary>
[DefaultExecutionOrder(200)] // after the menus have been opened in this frame
public class TouchMenus : MonoBehaviour
{
    /// <summary>A finger needs this much (points).</summary>
    public const float FingerSize = 44f;
    /// <summary>How the menus are built (canvas units): the height of their buttons, and the width of their columns.</summary>
    private const float ButtonHeight = 75f, ColumnWidth = 565f;

    /// <summary>A menu that has to be put in order every time it opens.</summary>
    private class Menu
    {
        public GameObject root;
        public Action opened;
        public bool open;
    }

    private readonly List<Action> _undo = new List<Action>();
    private readonly List<Menu> _menus = new List<Menu>();
    private TouchControls _controls;
    private TouchLayout _layout;
    private GameplayManager _fight;
    private TextMeshProUGUI _hitboxes;
    private PixelShape _hitboxesBox;

    private void Awake() => _controls = GetComponent<TouchControls>();

    private void LateUpdate()
    {
        GameplayManager fight = TouchControls.InUse && _controls.Scene != TouchScene.Platformer ? GameplayManager.Instance : null;
        if (fight == null || fight.PlayerOne == null || _controls.Layout == null)
        {
            Undo();
            return;
        }
        TouchLayout now = _controls.Layout;
        bool same = fight == _fight && _layout != null && now.Width == _layout.Width && now.Height == _layout.Height && now.Safe == _layout.Safe;
        if (!same)
        {
            Undo();
            _fight = fight;
            _layout = now;
            LayOut();
        }
        foreach (Menu menu in _menus)
        {
            bool open = menu.root != null && menu.root.activeInHierarchy;
            if (open && !menu.open) menu.opened();
            menu.open = open;
        }
    }

    private void OnDisable() => Undo();

    private void Undo()
    {
        for (int i = _undo.Count - 1; i >= 0; i--) _undo[i]();
        _undo.Clear();
        _menus.Clear();
        _layout = null;
        _fight = null;
    }

    private void LayOut()
    {
        if (_fight.PlayerOne.PlayerUI != null && _fight.PlayerOne.PlayerUI.PauseMenu != null) LayOutPause(_fight.PlayerOne.PlayerUI.PauseMenu);
        OptionsMenu options = FindAnyObjectByType<OptionsMenu>(FindObjectsInactive.Include);
        if (options != null) LayOutOptions(options);
        if (_fight.MatchOverMenu != null) LayOutMatchOver(_fight.MatchOverMenu);
        LayOutIntro();
        LayOutAnnouncements();
    }

    // ---------------------------------------------------------------- menus

    private void LayOutPause(PauseMenu menu)
    {
        RectTransform panel = Find(menu.transform, "PauseMenu_image"), column = Find(menu.transform, "PauseMenu_verticalLayout");
        if (panel == null || column == null) return;
        Button[] buttons = column.GetComponentsInChildren<Button>(true);
        const float title = 50f, switchWidth = 270f, switchHeight = 95f, between = 20f;
        bool upright = _layout.Upright;

        // As big as they fit, with the free height between them.
        float tall = title + buttons.Length * ButtonHeight + (upright ? switchHeight + 40f : 0f);
        float unit = Mathf.Min(_layout.Safe.height / (tall + (buttons.Length + 1) * 8f), _layout.Safe.width / (upright ? ColumnWidth : ColumnWidth + between + switchWidth), 0.85f);
        float gap = Mathf.Clamp((_layout.Safe.height / unit - tall) / (buttons.Length + 1), 8f, 34f);
        tall = title + buttons.Length * (ButtonHeight + gap);

        Scale(menu.gameObject, unit);
        Place(panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); // the whole screen
        Hide(Find(panel, "Prompts_group")); // TAB = BACK: RESUME does the same
        Hide(Find(panel, MenuLook.Frame));
        // In the middle. On a small phone a little to the left of it: the hitboxes stand beside the column (upright: below it).
        Vector2 middle = FromCenter(_layout.Safe.center) / unit;
        float switchX = middle.x + (_layout.Safe.width / unit - switchWidth) * 0.5f;
        float columnX = upright ? middle.x : Mathf.Min(middle.x, switchX - (switchWidth + ColumnWidth) * 0.5f - between);
        Place(column, Half, Half, new Vector2(columnX, middle.y + (upright ? (switchHeight + 40f) * 0.5f : 0f)), new Vector2(700f, tall));
        Space(column, gap);

        RectTransform hitboxes = AddSwitch(column.parent, () => CyberNetBattleLoader.ToggleHurtboxes());
        hitboxes.sizeDelta = new Vector2(upright ? 550f : switchWidth, upright ? ButtonHeight : switchHeight);
        hitboxes.anchoredPosition = upright
            ? column.anchoredPosition - new Vector2(0f, tall * 0.5f + 40f + ButtonHeight * 0.5f - gap)
            : new Vector2(switchX, middle.y);
        _menus.Add(new Menu
        {
            root = menu.gameObject,
            opened = () =>
            {
                PutInOrder(column);
                if (!upright) return;
                // Clear of QUIT, which would lose him the fight.
                float lowest = float.MaxValue;
                foreach (Button button in buttons)
                {
                    var rect = (RectTransform)button.transform;
                    lowest = Mathf.Min(lowest, hitboxes.parent.InverseTransformPoint(rect.TransformPoint(0f, rect.rect.yMin, 0f)).y);
                }
                hitboxes.localPosition = new Vector3(hitboxes.localPosition.x, lowest - Mathf.Max(40f, gap) - ButtonHeight * 0.5f, 0f);
            }
        });
    }

    private void LayOutOptions(OptionsMenu menu)
    {
        RectTransform panel = Find(menu.transform, "OptionsMenu_image"), page = Find(menu.transform, "Audio_scrollView"), tabs = Find(menu.transform, "Options_horizontalLayout");
        if (panel == null || page == null || tabs == null) return;
        RectTransform rows = Find(page, "PauseMenu_verticalLayout"), close = Find(panel, "Close_button");
        const float header = 100f, rowWidth = 850f, row = 50f;
        float unit = Mathf.Min(_layout.Safe.width / (rowWidth + 60f), _layout.Safe.height / 470f, 0.85f);
        float finger = FingerSize / unit, gap = Mathf.Clamp((_layout.Safe.height / unit - header - 3f * row) / 4f, 40f, 110f);

        Scale(menu.gameObject, unit);
        Place(panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Hide(Find(panel, "Prompts_group"));
        Hide(Find(panel, MenuLook.Frame));
        Hide(tabs); // hidden, but switched on: a page closes with its tab
        Hide(Find(panel, "Line_image"));

        // The title below the notch, with the X at its end: as big as a finger.
        float top = (_layout.Height - _layout.Safe.yMax) / unit;
        RectTransform title = Find(panel, "WhoPaused_image");
        if (title != null) Place(title, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -top - header * 0.5f), new Vector2(0f, header));
        if (close != null)
        {
            float size = Mathf.Max(56f, Mathf.Min(finger, header - 12f));
            Place(close, Vector2.one, Vector2.one, new Vector2(-(_layout.Width - _layout.Safe.xMax) / unit - size * 0.5f - 12f, -top - header * 0.5f), Vector2.one * size);
            Widen(close, Mathf.Max(0f, finger - size) * 0.5f + 12f, Mathf.Max(0f, finger - size) * 0.5f);
        }

        float tall = 3f * row + 3f * gap;
        Place(page, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(FromCenter(_layout.Safe.center).x / unit, -top - header - tall), new Vector2(rowWidth + 50f, tall));
        if (rows != null)
        {
            Space(rows, gap);
            foreach (Slider slider in rows.GetComponentsInChildren<Slider>(true))
                foreach (Graphic piece in slider.GetComponentsInChildren<Graphic>(true))
                {
                    if (piece is TextMeshProUGUI) DontTouch(piece); // a tap on the name of a slider would set it to zero
                    else Widen(piece.rectTransform, 0f, Mathf.Max(0f, (finger - piece.rectTransform.rect.height) * 0.5f));
                }
        }
        _menus.Add(new Menu
        {
            root = menu.gameObject,
            opened = () =>
            {
                BaseTogglesGroup pages = tabs.GetComponent<BaseTogglesGroup>();
                RectTransform sound = Find(tabs, "Audio_button");
                BaseToggle tab = sound != null ? sound.GetComponent<BaseToggle>() : null;
                if (pages != null && tab != null && !page.gameObject.activeSelf) tab.Activate();
                PutInOrder(rows);
                foreach (BaseButton button in panel.GetComponentsInChildren<BaseButton>(true)) button.RememberPosition();
            }
        });
    }

    private void LayOutMatchOver(BaseMenu menu)
    {
        var panel = (RectTransform)menu.transform;
        RectTransform border = Find(panel, "MatchOverMenuBorder_image"), column = Find(panel, "MatchOverMenu_verticalLayout");
        if (column == null) return;
        const float title = 100f;
        float tall = 3f * ButtonHeight + 2f * 30f + 60f, wide = _layout.Upright ? ColumnWidth + 5f : 700f;
        float unit = Mathf.Min(_layout.Safe.height / (tall + title + 30f), _layout.Safe.width / wide, 0.85f);
        Scale(panel.GetComponentInParent<Canvas>(true).gameObject, unit);
        Place(panel, Half, Half, FromCenter(_layout.Safe.center) / unit - new Vector2(0f, title * 0.5f), new Vector2(wide, tall));
        if (border != null) Resize(border, new Vector2(wide, tall));
        Resize(column, new Vector2(wide, tall));
        RectTransform who = Find(panel, "WhoPaused_image"), name = Find(panel, "WhoPaused_text");
        if (who != null) Resize(who, new Vector2(wide, title));
        if (name != null) Resize(name, new Vector2(wide - 50f, 50f));
        _menus.Add(new Menu { root = panel.gameObject, opened = () => PutInOrder(column) });
    }

    // ---------------------------------------------------------------- dialogue and announcements

    private void LayOutIntro()
    {
        // The names stand beside each other: on a narrow screen they are drawn smaller than the rest.
        float unit = _layout.Upright ? _layout.Width / 1300f : _layout.Width / 1920f;
        IntroUI intro = _fight.IntroUI;
        if (intro != null)
        {
            Scale(intro.gameObject, unit);
            RectTransform prompt = Find(intro.transform, "Prompt_text"), bottom = Find(intro.transform, "BottomBar_image"), top = Find(intro.transform, "TopBar_image");
            if (prompt != null) Write(prompt.GetComponent<TextMeshProUGUI>(), "Tap to skip", 15f / unit);
            // The words stay clear of the home bar.
            float low = _layout.Safe.yMin / unit, high = (_layout.Height - _layout.Safe.yMax) / unit;
            if (bottom != null) Resize(bottom, new Vector2(2000f, Mathf.Max(100f, 34f / unit + 2f * low)));
            if (top != null) Resize(top, new Vector2(2000f, Mathf.Max(100f, high + 40f)));
        }
        float text = Mathf.Max(_layout.Width / 1920f, 0.5f), half = _layout.Safe.width * 0.5f / text;
        foreach (PlayerDialogue dialogue in new[] { _fight.PlayerOneDialogue, _fight.PlayerTwoDialogue })
        {
            RectTransform box = dialogue != null ? Find(dialogue.transform, "Dialogue_image") : null;
            if (box == null) continue;
            Scale(dialogue.gameObject, text);
            float x = Mathf.Sign(box.anchoredPosition.x) * Mathf.Min(Mathf.Abs(box.anchoredPosition.x), Mathf.Max(0f, half - box.sizeDelta.x * 0.5f));
            Move(box, FromCenter(_layout.Safe.center).x / text * Vector2.right + new Vector2(x, (PictureMiddle + 20f) / text));
        }
    }

    private void LayOutAnnouncements()
    {
        float unit = _layout.Width / 1920f;
        if (_fight.ReadyText != null) Move(_fight.ReadyText.rectTransform, new Vector2(0f, PictureMiddle / unit));
        if (_fight.WinnerNameText != null) Move(_fight.WinnerNameText.rectTransform, new Vector2(0f, PictureMiddle / unit + 150f));
        if (_fight.MusicMenu == null) return;
        // The name of the music: under the bars instead of where the thumbs are.
        RectTransform music = Find(_fight.MusicMenu.transform, "Music_image");
        if (music == null) return;
        unit = Mathf.Max(unit, 0.48f);
        Scale(_fight.MusicMenu.gameObject, unit);
        Move(music, new Vector2(0f, (_layout.BarsBottom - 10f) / unit - music.sizeDelta.y * 0.5f));
    }

    /// <summary>The middle of the fight's picture above the floor, measured from the middle of the screen (points).</summary>
    private float PictureMiddle =>
        (_layout.FloorLine + Mathf.Min(_layout.BarsBottom, _layout.FloorLine + TouchLayout.SkyAboveFloor * _layout.FarScale)) * 0.5f - _layout.Height * 0.5f;

    // ---------------------------------------------------------------- tools

    private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

    private Vector2 FromCenter(Vector2 point) => point - new Vector2(_layout.Width, _layout.Height) * 0.5f;

    /// <summary>So many points for one unit of this canvas. (All of them are scaled by the width of the screen.)</summary>
    private void Scale(GameObject canvas, float points)
    {
        if (!canvas.TryGetComponent(out CanvasScaler scaler) || !canvas.TryGetComponent(out Canvas target)) return;
        Vector2 before = scaler.referenceResolution;
        float factor = target.scaleFactor;
        scaler.referenceResolution = new Vector2(_layout.Width / points, before.y);
        target.scaleFactor = points * _controls.Page.pixelsPerPoint; // the scaler would do it a frame later
        _undo.Add(() =>
        {
            if (scaler == null) return;
            scaler.referenceResolution = before;
            target.scaleFactor = factor;
        });
    }

    private void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        Vector2 min = rect.anchorMin, max = rect.anchorMax, at = rect.anchoredPosition, big = rect.sizeDelta;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        _undo.Add(() =>
        {
            if (rect == null) return;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.anchoredPosition = at;
            rect.sizeDelta = big;
        });
    }

    private void Move(RectTransform rect, Vector2 position) => Place(rect, rect.anchorMin, rect.anchorMax, position, rect.sizeDelta);

    private void Resize(RectTransform rect, Vector2 size) => Place(rect, rect.anchorMin, rect.anchorMax, rect.anchoredPosition, size);

    private void Space(RectTransform column, float gap)
    {
        VerticalLayoutGroup group = column.GetComponent<VerticalLayoutGroup>();
        if (group == null) return;
        float before = group.spacing;
        group.spacing = gap;
        _undo.Add(() => { if (group != null) group.spacing = before; });
    }

    private void Write(TextMeshProUGUI label, string text, float size)
    {
        if (label == null) return;
        string before = label.text;
        float big = label.fontSize;
        TextWrappingModes wrapping = label.textWrappingMode;
        label.text = text;
        label.fontSize = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        _undo.Add(() =>
        {
            if (label == null) return;
            label.text = before;
            label.fontSize = big;
            label.textWrappingMode = wrapping;
        });
    }

    /// <summary>Neither seen nor touched, but still switched on.</summary>
    private void Hide(RectTransform rect)
    {
        if (rect == null) return;
        if (!rect.TryGetComponent(out CanvasGroup group)) group = rect.gameObject.AddComponent<CanvasGroup>();
        float alpha = group.alpha;
        bool touched = group.blocksRaycasts;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        _undo.Add(() =>
        {
            if (group == null) return;
            group.alpha = alpha;
            group.blocksRaycasts = touched;
        });
    }

    /// <summary>A finger hits it this far outside of what is drawn, too (canvas units).</summary>
    private void Widen(RectTransform rect, float sideways, float upAndDown)
    {
        if (!rect.TryGetComponent(out Graphic graphic)) return;
        Vector4 before = graphic.raycastPadding;
        graphic.raycastPadding = new Vector4(-sideways, -upAndDown, -sideways, -upAndDown);
        _undo.Add(() => { if (graphic != null) graphic.raycastPadding = before; });
    }

    private void DontTouch(Graphic graphic)
    {
        bool before = graphic.raycastTarget;
        graphic.raycastTarget = false;
        _undo.Add(() => { if (graphic != null) graphic.raycastTarget = before; });
    }

    /// <summary>Lays a column out at once, and tells its buttons where they are now.</summary>
    private static void PutInOrder(RectTransform column)
    {
        if (column == null) return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(column);
        foreach (BaseButton button in column.GetComponentsInChildren<BaseButton>(true)) button.RememberPosition();
    }

    /// <summary>The first object with this name, switched on or off.</summary>
    private static RectTransform Find(Transform root, string objectName)
    {
        if (root == null) return null;
        foreach (RectTransform child in root.GetComponentsInChildren<RectTransform>(true))
            if (child.name == objectName) return child;
        return null;
    }

    /// <summary>A button in the menus' look that switches the hitboxes on and off, for the key 5 of the keyboard.</summary>
    private RectTransform AddSwitch(Transform parent, Action toggle)
    {
        TouchLook look = TouchLook.Get();
        _hitboxesBox = PixelShape.Create(parent, "Hitboxes_button", look.fill, look.line, MenuLook.Pixel, MenuLook.ButtonCuts);
        _hitboxesBox.raycastTarget = true;
        RectTransform rect = _hitboxesBox.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Half;
        _hitboxes = look.Text(rect, "", 26f);
        TouchView.Stretch(_hitboxes.rectTransform);
        Button button = _hitboxesBox.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() =>
        {
            toggle();
            ShowSwitch();
        });
        ShowSwitch();
        GameObject made = _hitboxesBox.gameObject;
        _undo.Add(() => { if (made != null) Destroy(made); });
        return rect;
    }

    private void ShowSwitch()
    {
        bool on = TrainingSettings.ShowHurtboxes;
        TouchLook look = TouchLook.Get();
        _hitboxes.text = _layout.Upright ? on ? "Hitboxes on" : "Hitboxes off" : on ? "Hitboxes\non" : "Hitboxes\noff";
        _hitboxesBox.Paint(on ? look.pressed : look.fill, look.line);
    }
}
