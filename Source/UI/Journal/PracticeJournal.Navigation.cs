using System.Collections.Generic;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed partial class PracticeJournal {
    private sealed class Chapter(TabButton tab, RectTransform page, Category? category) {
        internal TabButton Tab => tab;
        internal RectTransform Page => page;
        internal Category? Category => category;
        internal GameObject? Focus;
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
            if (ShortcutEditor.Pressed(settings.MenuShortcut.Value) || GamePaused && JournalKeys.OpenPressed)
                Open();
            return;
        }
        if (shortcuts.Busy) {
            shortcuts.Capture();
            return;
        }

        bool typing = current?.Category != null && browser.Search.isFocused;
        if (JournalKeys.BackPressed) {
            if (options.Open) options.Close();
            else if (typing) {
                browser.Search.DeactivateInputField();
                current!.Tab.Button.Select();
            } else Close();
            return;
        }
        if (!typing && !options.Open) {
            if (ShortcutEditor.Pressed(settings.MenuShortcut.Value)) {
                Close();
                return;
            }
            int change = JournalKeys.ChapterChange;
            if (change != 0) {
                int index = (chapters.IndexOf(current!) + change + chapters.Count) % chapters.Count;
                Select(chapters[index]);
            }
        }

        if (Screen.width != width || Screen.height != height) {
            Resize();
            Select(current!);
        }
        if (current?.Category != null && device.Changed()) browser.RefreshBindings();
        if (Input.GetKeyDown(KeyCode.Tab))
            MoveFocus(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));

        var selected = input.Selected;
        if (selected && selected != focused) {
            focused = selected;
            ScrollPane.Reveal(selected!);
        }
    }

    private void Select(Chapter next) {
        shortcuts.Cancel();
        options.Close();
        if (current != null && current.Page.gameObject.activeInHierarchy) {
            Remember();
            current.Tab.Select(false);
            if (current.Page != next.Page) current.Page.SetVisible(false);
        }
        current = next;
        next.Tab.Select(true);
        next.Page.SetVisible(true);
        if (next.Category is { } category) {
            device.Changed();
            browser.Open(category, window.sizeDelta.x - 68);
        } else {
            device.Dispose();
            preferences.Refresh();
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(window);
        if (next.Focus && next.Focus!.activeInHierarchy) EventSystem.current.SetSelectedGameObject(next.Focus);
        else next.Tab.Button.Select();
    }

    private void Remember() {
        if (current == null) return;
        if (current.Category != null) browser.Leave();
        var selected = input.Selected;
        if (selected && selected!.transform.IsChildOf(current.Page)) current.Focus = selected;
    }

    private void MoveFocus(bool reverse) {
        order.Clear();
        var root = options.Open ? options.Root : window;
        root.GetComponentsInChildren(false, order);
        int index = order.FindIndex(control => control.gameObject == input.Selected);
        if (index < 0 && reverse) index = 0;
        for (int i = 0; i < order.Count; i++) {
            index = (index + (reverse ? -1 : 1) + order.Count) % order.Count;
            var next = order[index];
            if (!next.IsInteractable() || next.navigation.mode == Navigation.Mode.None) continue;
            next.Select();
            return;
        }
    }
}
