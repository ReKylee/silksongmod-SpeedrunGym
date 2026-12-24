using System;
using System.Collections.Generic;
using InControl;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Game;
using SpeedrunGym.Inputs;
using SpeedrunGym.Techniques;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

// One observer per visible surface, regardless of how many bindings its strips show.
internal sealed class PromptDevice : IDisposable {
    private HeroActions? actions;
    private BindingSourceType source;
    private InputDeviceStyle style;
    private bool dirty = true;

    internal bool Changed() {
        var input = InputHandler.SilentInstance;
        var current = input ? input.inputActions : null;
        if (!ReferenceEquals(current, actions)) {
            Dispose();
            actions = current;
            if (actions != null) {
                foreach (var key in GameBindings.Buttons)
                    GameBindings.Resolve(actions, key).OnBindingsChanged += Invalidate;
            }
        }
        if (input && (input.lastActiveController != source || input.lastInputDeviceStyle != style)) {
            source = input.lastActiveController;
            style = input.lastInputDeviceStyle;
            dirty = true;
        }
        bool refresh = dirty;
        dirty = false;
        return refresh;
    }

    private void Invalidate() => dirty = true;

    public void Dispose() {
        if (actions != null) {
            foreach (var key in GameBindings.Buttons)
                GameBindings.Resolve(actions, key).OnBindingsChanged -= Invalidate;
        }
        actions = null;
        dirty = true;
    }

    internal static (Sprite? Glyph, string Text) Binding(Control key) {
        var input = InputHandler.SilentInstance;
        if (!input || input.inputActions == null) return (null, "?");
        var action = GameBindings.Resolve(input.inputActions, key);
        var ui = UIManager._instance;
        var skins = ui ? ui.uiButtonSkins : null;
        var skin = skins ? skins!.GetButtonSkinFor(action) : null;
        string text = skin?.symbol ?? "";
        if (skin != null && skin.sprite) return (skin.sprite, text);
        if (text.Length == 0) {
            bool controller = IsPad(input.lastActiveController);
            foreach (var item in action.Bindings) {
                if (controller != IsPad(item.BindingSourceType)) continue;
                text = item.Name;
                break;
            }
        }
        if (text.Length == 0) text = "Unbound";
        return (skins ? (text.Length == 1 ? skins!.blankKey : skins!.rectangleKey) : null, text);
    }

    private static bool IsPad(BindingSourceType source) =>
        source is BindingSourceType.DeviceBindingSource or BindingSourceType.UnknownDeviceBindingSource;
}

internal sealed class PromptStrip {
    private readonly JournalArt art;
    private readonly bool compact;
    private readonly List<StepView> cells = [];
    private int used;
    private Mark highlighted;
    internal readonly RectTransform Root;

    internal PromptStrip(RectTransform parent, JournalArt art, bool compact) {
        this.art = art;
        this.compact = compact;
        Root = Row(parent, "Inputs", 0, alignment: TextAnchor.UpperCenter);
    }

    internal void Bind(Sequence sequence) {
        Highlight(Mark.None, 0);
        used = 0;
        foreach (var group in sequence.Groups) {
            if (compact && !HasInput(group)) continue;
            foreach (var prompt in group.Prompts) {
                if (used == cells.Count) cells.Add(new StepView(Root, art, compact));
                cells[used].Show(group.Mark, prompt, used > 0);
                used++;
            }
        }
        for (int i = used; i < cells.Count; i++) cells[i].Root.SetVisible(false);
    }

    private static bool HasInput(Group group) {
        foreach (var prompt in group.Prompts)
            if (prompt.Key.HasValue) return true;
        return false;
    }

    internal void Highlight(Mark confirmed, float direction) {
        var changed = highlighted ^ confirmed;
        if (changed == Mark.None) return;
        highlighted = confirmed;
        for (int i = 0; i < used; i++) {
            var cell = cells[i];
            if ((changed & cell.Checkpoint) != 0) cell.Confirm((confirmed & cell.Checkpoint) != 0, direction);
        }
    }

    private sealed class StepView {
        private const int Height = 44;
        private readonly JournalArt art;
        private readonly LayoutElement size;
        private readonly Image join;
        private readonly Text label;
        private readonly Text cue;
        private readonly Image? check;
        private readonly RectTransform body;
        private bool action;
        private Keycap? primary;
        private Keycap? secondary;
        internal readonly RectTransform Root;

        internal StepView(RectTransform parent, JournalArt art, bool compact) {
            this.art = art;
            Root = Box(parent, "Step");
            size = Root.Size();
            join = Box(Root, "Then").Paint(art[Motif.Next], Gold);
            body = Box(Root, "Action");
            label = art.Text(body, "", 16, Ivory, TextAnchor.MiddleCenter);
            cue = art.Text(body, "", 15, Gold, TextAnchor.UpperCenter);
            label.resizeTextForBestFit = cue.resizeTextForBestFit = true;
            label.resizeTextMinSize = cue.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 16;
            cue.resizeTextMaxSize = 15;
            if (compact) {
                check = Box(body, "Confirmed").Paint(art[Motif.Checked], Jade);
                check.rectTransform.At(Vector2.one, 3, 5, 20, 20);
                check.enabled = false;
                foreach (var item in new Graphic[] { label, cue, join, check }) item.gameObject.AddComponent<Shadow>();
            }
        }

        internal Mark Checkpoint { get; private set; }

        internal void Show(Mark checkpoint, Prompt prompt, bool connected) {
            Checkpoint = checkpoint;
            Root.SetVisible(true);
            int gap = !connected ? 0 : prompt.Together ? 16 : 25;
            join.enabled = connected;
            join.sprite = art[prompt.Together ? Motif.Close : Motif.Next];
            join.rectTransform.At(Vector2.up, (gap - 18) / 2f, -13, 18, 18);
            join.rectTransform.localRotation = Quaternion.Euler(0, 0, prompt.Together ? 45 : 0);
            body.Fill(gap);
            label.text = prompt.Label;
            cue.text = prompt.Cue;
            action = prompt.Key.HasValue;
            label.color = action ? Ivory : Gold;
            label.rectTransform.TopRow(action ? Height + 1 : 0, action ? 22 : Height);
            cue.rectTransform.TopRow(Height + 23, 32);
            float width = Mathf.Max(label.preferredWidth, cue.preferredWidth) + 8;
            bool move = prompt.Key == Control.Move;
            if (primary != null) primary.Face.SetVisible(action);
            if (secondary != null) secondary.Face.SetVisible(move);
            if (prompt.Key is { } key) {
                primary ??= new Keycap(body, art, check != null);
                float w = primary.Set(move ? Control.Left : key, 0, move ? .5f : 1);
                if (move) {
                    secondary ??= new Keycap(body, art, check != null);
                    w = 2 * Mathf.Max(w, secondary.Set(Control.Right, .5f, 1));
                }
                width = Mathf.Max(width, w);
            }
            if (check) check!.transform.SetAsLastSibling();
            size.minWidth = gap + (move ? 70 : 40);
            size.preferredWidth = gap + Mathf.Ceil(width);
            size.preferredHeight = action ? prompt.Cue.Length == 0 ? 68 : 92 : Height;
        }

        internal void Confirm(bool matched, float horizontal) {
            bool pair = secondary != null && secondary.Face.gameObject.activeSelf;
            primary?.Tint(matched && (!pair || horizontal <= 0));
            secondary?.Tint(matched && horizontal >= 0);
            label.color = matched ? Jade : action ? Ivory : Gold;
            if (check) check!.enabled = matched;
        }
    }

    private sealed class Keycap {
        private readonly Text caption;
        private readonly Sprite backdrop;
        internal readonly Image Face;

        internal Keycap(RectTransform parent, JournalArt art, bool compact) {
            backdrop = art[Motif.Button];
            Face = Box(parent, "Binding").Paint(backdrop, Color.white);
            caption = art.Text(Face.rectTransform, "", 19, Ivory, TextAnchor.MiddleCenter);
            caption.rectTransform.Fill(3, 0, 3);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 10;
            caption.resizeTextMaxSize = 19;
            if (compact) {
                Face.gameObject.AddComponent<Shadow>();
                caption.gameObject.AddComponent<Shadow>();
            }
        }

        internal float Set(Control key, float start, float end) {
            var (sprite, text) = PromptDevice.Binding(key);
            Face.sprite = sprite ? sprite : backdrop;
            Face.type = sprite ? Image.Type.Simple : Image.Type.Sliced;
            var rect = Face.rectTransform;
            rect.anchorMin = new Vector2(start, 1);
            rect.anchorMax = new Vector2(end, 1);
            rect.offsetMin = new Vector2(2, -44);
            rect.offsetMax = new Vector2(-2, 0);
            caption.text = text;
            float width = sprite ? 44 * sprite!.rect.width / sprite.rect.height : caption.preferredWidth + 12;
            return Mathf.Clamp(width, 44, 96) + 4;
        }

        internal void Tint(bool matched) {
            Face.color = matched ? Jade : Color.white;
            caption.color = matched ? Jade : Ivory;
        }
    }
}
