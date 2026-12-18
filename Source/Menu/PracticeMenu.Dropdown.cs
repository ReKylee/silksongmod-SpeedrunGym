using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

internal sealed class PracticeDropdown : Dropdown {
    private ScrollRect? popupScroll;
    internal bool IsExpanded { get; private set; }
    internal int LastDismissedFrame { get; private set; } = -1;

    internal static PracticeDropdown Create(RectTransform parent, Font font, JournalArt art) {
        var root = Rect("Choice", parent);
        Stretch(root);
        var dropdown = root.gameObject.AddComponent<PracticeDropdown>();
        dropdown.targetGraphic = JournalArt.Frame(Image(root, Color.white, true), art.Button);
        dropdown.colors = PracticeMenu.ButtonColors();
        dropdown.captionText = Label(root, "Current choice", font, MenuPalette.Text);
        dropdown.captionText.rectTransform.offsetMin = new Vector2(14f, 0f);
        dropdown.captionText.rectTransform.offsetMax = new Vector2(-36f, 0f);
        var arrow = Rect("Open choices", root);
        arrow.anchorMin = arrow.anchorMax = new Vector2(1, .5f);
        arrow.sizeDelta = new Vector2(24, 24);
        arrow.anchoredPosition = new Vector2(-21, 0);
        Image(arrow, MenuPalette.Accent, false).sprite = art.Expand;

        var template = Rect("Options", root);
        template.anchorMin = Vector2.zero;
        template.anchorMax = Vector2.right;
        template.pivot = Vector2.up;
        template.sizeDelta = new Vector2(0f, 280f);
        template.anchoredPosition = new Vector2(0f, -4f);
        JournalArt.Frame(Image(template, Color.white, true), art.Panel);
        var viewport = Rect("Viewport", template);
        Stretch(viewport);
        viewport.offsetMax = new Vector2(-16f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect("Content", viewport);
        content.anchorMin = Vector2.up;
        content.anchorMax = Vector2.one;
        content.pivot = Vector2.up;
        content.sizeDelta = new Vector2(0f, 44f);
        var item = Rect("Option", content);
        item.anchorMin = Vector2.up;
        item.anchorMax = Vector2.one;
        item.pivot = Vector2.up;
        item.sizeDelta = new Vector2(0f, 44f);
        var toggle = item.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = JournalArt.Frame(Image(item, Color.white, true), art.Button);
        toggle.colors = PracticeMenu.ButtonColors(Color.clear);
        toggle.navigation = new Navigation { mode = Navigation.Mode.Explicit };
        var check = Rect("Selected", item);
        check.anchorMin = check.anchorMax = new Vector2(0, .5f);
        check.sizeDelta = new Vector2(22, 22);
        check.anchoredPosition = new Vector2(18, 0);
        var indicator = Image(check, MenuPalette.Accent, false);
        indicator.sprite = art.Checked;
        toggle.graphic = indicator;
        var itemLabel = Label(item, "Name", font, MenuPalette.Text);
        itemLabel.rectTransform.offsetMin = new Vector2(34, 0);
        itemLabel.rectTransform.offsetMax = new Vector2(-8f, 0f);

        var scroll = template.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.inertia = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 44f;
        var track = Rect("Scrollbar", template);
        track.anchorMin = Vector2.right;
        track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(-12f, 0f);
        track.offsetMax = Vector2.zero;
        Image(track, MenuPalette.Control, true);
        var handle = Rect("Handle", track);
        Stretch(handle);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = Image(handle, MenuPalette.Accent, true);
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        dropdown.template = template;
        dropdown.itemText = itemLabel;
        template.gameObject.SetActive(false);
        return dropdown;
    }

    private static RectTransform Rect(string name, RectTransform parent) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Image Image(RectTransform rect, Color color, bool raycastTarget) {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private static Text Label(RectTransform parent, string name, Font font, Color color) {
        var rect = Rect(name, parent);
        Stretch(rect);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = 18;
        label.color = color;
        label.alignment = TextAnchor.MiddleLeft;
        label.supportRichText = false;
        label.raycastTarget = false;
        return label;
    }

    internal void ClosePopup() {
        LastDismissedFrame = Time.frameCount;
        IsExpanded = false;
        Hide();
    }

    public override void OnPointerClick(PointerEventData eventData) {
        base.OnPointerClick(eventData);
        RevealSelection();
    }

    public override void OnSubmit(BaseEventData eventData) {
        base.OnSubmit(eventData);
        RevealSelection();
    }

    protected override GameObject CreateDropdownList(GameObject template) {
        var popup = base.CreateDropdownList(template);
        popupScroll = popup.GetComponent<ScrollRect>();
        var menuCanvas = GetComponentInParent<Canvas>(true);
        var popupCanvas = popup.GetComponent<Canvas>();
        // Native dropdowns use sorting order 30000, which is also this menu's order.
        // Raise the list so its input blocker can cover the rest of the modal.
        if (menuCanvas && popupCanvas) popupCanvas.sortingOrder = menuCanvas.sortingOrder + 2;
        IsExpanded = true;
        return popup;
    }

    protected override DropdownItem CreateItem(DropdownItem itemTemplate) {
        var item = base.CreateItem(itemTemplate);
        if (popupScroll) {
            var focus = item.gameObject.AddComponent<PracticeMenuFocus>();
            focus.Initialize(popupScroll!, item.rectTransform);
        }
        return item;
    }

    protected override void DestroyDropdownList(GameObject dropdownList) {
        IsExpanded = false;
        popupScroll = null;
        base.DestroyDropdownList(dropdownList);
    }

    protected override void DestroyBlocker(GameObject blocker) {
        if (IsExpanded) LastDismissedFrame = Time.frameCount;
        IsExpanded = false;
        base.DestroyBlocker(blocker);
    }

    private static void RevealSelection() {
        var events = EventSystem.current;
        if (!events || !events.currentSelectedGameObject) return;
        var focus = events.currentSelectedGameObject.GetComponent<PracticeMenuFocus>();
        if (focus) focus.Reveal();
    }
}
