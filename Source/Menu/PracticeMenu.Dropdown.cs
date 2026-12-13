using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

internal sealed class PracticeDropdown : Dropdown {
    private ScrollRect? popupScroll;
    internal bool IsExpanded { get; private set; }
    internal int LastDismissedFrame { get; private set; } = -1;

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
