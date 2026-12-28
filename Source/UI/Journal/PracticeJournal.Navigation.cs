using System.Collections.Generic;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed partial class PracticeJournal {
    private sealed class Chapter(TabButton tab, RectTransform page, Category? category) {
        internal TabButton Tab => tab;
        internal RectTransform Page => page;
        internal Category? Category => category;
        internal Selectable? Focus;
    }

    private readonly List<Selectable> order = [];
    private GameObject? focused;

    /// <summary>
    /// Run before the game reads its menu input. Check <see cref="BlocksGameInput"/>
    /// afterwards since the close button may still need to consume this frame.
    /// </summary>
    internal void Update() {
        input.Advance();
        if (!IsOpen) {
            if (GamePaused && device.Changed()) RefreshLauncherGlyph();
            if (ShortcutEditor.Pressed(settings.MenuShortcut.Value) || GamePaused && JournalKeys.OpenPressed)
                Open();
            return;
        }
        if (device.Changed()) {
            RefreshMenuGlyphs();
            if (current?.Category != null) browser.RefreshBindings();
        }
        if (shortcuts.Busy) {
            shortcuts.Capture(JournalKeys.BackPressed);
            return;
        }

        bool typing = current?.Category != null && browser.Search.isFocused;
        if (JournalKeys.BackPressed) {
            if (typing) {
                browser.Search.DeactivateInputField();
                current!.Tab.Button.Select();
            } else Close();
            return;
        }
        if (!typing) {
            if (ShortcutEditor.Pressed(settings.MenuShortcut.Value)) {
                Close();
                return;
            }
            int change = JournalKeys.ChapterChange;
            if (change != 0) {
                int index = (chapters.IndexOf(current!) + change + chapters.Count) % chapters.Count;
                Select(chapters[index]);
            } else if (current?.Category != null) browser.HandleFilterShortcuts();
        }

        if (Screen.width != width || Screen.height != height) {
            Resize();
            Select(current!);
        }
        if (Input.GetKeyDown(KeyCode.Tab))
            MoveFocus(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));

        var selected = input.Selected;
        // A click on the page background clears Unity's selection. Directional
        // navigation needs a starting point when the player switches back to the pad.
        if (!selected || !selected!.activeInHierarchy) {
            current!.Tab.Button.Select();
            selected = input.Selected;
        }
        if (selected && selected != focused) {
            focused = selected;
            ScrollPane.Reveal(selected!);
        }
    }

    private void Select(Chapter next) {
        shortcuts.Cancel();
        if (current != null && current.Page.gameObject.activeInHierarchy) {
            Remember();
            current.Tab.Select(false);
            if (current.Page != next.Page) current.Page.SetVisible(false);
        }
        current = next;
        next.Tab.Select(true);
        next.Page.SetVisible(true);
        if (next.Category is { } category) {
            browser.Open(category, window.sizeDelta.x - 68);
        } else {
            preferences.Refresh();
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(window);
        if (next.Focus && CanFocus(next.Focus!)) next.Focus!.Select();
        else next.Tab.Button.Select();
    }

    private void Remember() {
        if (current == null) return;
        if (current.Category != null) browser.Leave();
        var selected = input.Selected;
        if (selected && selected!.transform.IsChildOf(current.Page)) current.Focus = selected.GetComponent<Selectable>();
    }

    private static bool CanFocus(Selectable control) => control.isActiveAndEnabled
        && control.IsInteractable() && control.navigation.mode != Navigation.Mode.None;

    private void MoveFocus(bool reverse) {
        order.Clear();
        window.GetComponentsInChildren(false, order);
        int index = order.FindIndex(control => control.gameObject == input.Selected);
        if (index < 0 && reverse) index = 0;
        for (int i = 0; i < order.Count; i++) {
            index = (index + (reverse ? -1 : 1) + order.Count) % order.Count;
            var next = order[index];
            if (!CanFocus(next)) continue;
            next.Select();
            return;
        }
    }
}
