using System.Collections.Generic;
using InControl;
using UnityEngine.UI;
using UnityEngine;
using SpeedrunGym.Game;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.UI.Widgets;

namespace SpeedrunGym.UI;

internal sealed class PromptStrip(RectTransform parent, JournalArt art, PlayerInputReader inputs, bool compact) {
    private readonly List<Cell> cells = [];
    private int visible;
    private ulong highlighted;
    internal readonly RectTransform Root = Row(parent, "Inputs", 0, alignment: TextAnchor.UpperCenter);

    internal void Bind(Sequence sequence) {
        visible = 0;
        highlighted = 0;
        bool adjacent = false;
        foreach (var step in sequence.Steps) {
            foreach (var prompt in step.Prompts) {
                if (compact && prompt.Key == null) {
                    adjacent = false;
                    continue;
                }
                if (visible == cells.Count) cells.Add(new Cell(Root, art, compact));
                cells[visible].Bind(inputs, prompt, step.Mask, visible != 0, adjacent && prompt.Together);
                visible++;
                adjacent = true;
            }
        }
        for (int i = visible; i < cells.Count; ++i) cells[i].Root.SetVisible(false);
    }

    internal void Highlight(ulong confirmed) {
        ulong changed = confirmed ^ highlighted;
        if (changed == 0) return;
        highlighted = confirmed;
        float direction = inputs.Horizontal;
        for (int i = 0; i < visible; ++i) {
            var cell = cells[i];
            if ((changed & cell.Mask) != 0) cell.Highlight((cell.Mask & confirmed) != 0, direction);
        }
    }

    internal const int KeyHeight = 44;

    private sealed class Cell {
        private readonly JournalArt art;
        private readonly LayoutElement size;
        private readonly RectTransform body;
        private readonly Image join;
        private readonly Text name, cue;
        private readonly Image? check;
        private Keycap? first, second;
        private Control? key;
        private bool movement;

        internal readonly RectTransform Root;
        internal ulong Mask { get; private set; }

        internal Cell(RectTransform parent, JournalArt art, bool compact) {
            this.art = art;
            Root = Box(parent, "Prompt");
            size = Root.Size();
            join = Box(Root, "Connector").Paint(art[Motif.Next], Gold);
            join.rectTransform.anchorMin = join.rectTransform.anchorMax = Vector2.up;
            join.rectTransform.pivot = Center;
            join.rectTransform.sizeDelta = new Vector2(18, 18);
            body = Box(Root, "Action");
            name = art.Text(body, "", 16, Ivory, TextAnchor.MiddleCenter);
            cue = art.Text(body, "", 15, Gold, TextAnchor.UpperCenter);
            name.resizeTextForBestFit = cue.resizeTextForBestFit = true;
            name.resizeTextMinSize = cue.resizeTextMinSize = 12;
            name.resizeTextMaxSize = 16;
            cue.resizeTextMaxSize = 15;
            if (!compact) return;
            check = Box(body, "Confirmed").Paint(art[Motif.Checked], Jade);
            check.rectTransform.At(Vector2.one, 3, 5, 20, 20);
            foreach (var item in new Graphic[] { name, cue, join, check }) item.gameObject.AddComponent<Shadow>();
        }

        internal void Bind(PlayerInputReader inputs, Prompt prompt, ulong mask, bool connected, bool together) {
            Root.SetVisible(true);
            Mask = mask;
            key = prompt.Key;
            int gap = !connected ? 0 : together ? 16 : 25;
            join.enabled = connected;
            join.sprite = art[together ? Motif.Close : Motif.Next];
            var connector = join.rectTransform;
            connector.anchoredPosition = new Vector2(gap * .5f, -KeyHeight * .5f);
            connector.localRotation = Quaternion.Euler(0, 0, together ? 45 : 0);
            body.Fill(gap);
            name.text = prompt.Label;
            cue.text = prompt.Cue;
            name.rectTransform.TopRow(key == null ? 0 : KeyHeight + 1, key == null ? KeyHeight : 22);
            cue.rectTransform.TopRow(KeyHeight + 23, 32);

            movement = key == inputs.Inputs.Move;
            float width = Mathf.Max(name.preferredWidth, cue.preferredWidth) + 8;
            first?.Face.SetVisible(key != null);
            second?.Face.SetVisible(movement);
            if (key != null) {
                first ??= new Keycap(body, art, check != null);
                float keys = first.Bind(inputs, movement ? inputs.Inputs.Left : key, 0, movement ? .5f : 1);
                if (movement) {
                    second ??= new Keycap(body, art, check != null);
                    keys = 2 * Mathf.Max(keys, second.Bind(inputs, inputs.Inputs.Right, .5f, 1));
                }
                width = Mathf.Max(width, keys);
            }

            size.minWidth = gap + (movement ? 70 : 40);
            size.preferredWidth = gap + Mathf.Ceil(width);
            size.preferredHeight = key == null ? KeyHeight : KeyHeight + 23 + (prompt.Cue.Length == 0 ? 0 : 32);
            if (check) check!.transform.SetAsLastSibling();
            Highlight(false, 0);
        }

        internal void Highlight(bool matched, float direction) {
            name.color = matched ? Jade : key == null ? Gold : Ivory;
            if (check) check!.enabled = matched;
            first?.Tint(matched && (!movement || direction <= 0));
            second?.Tint(matched && direction >= 0);
        }
    }

    private sealed class Keycap {
        private readonly Text caption;
        private readonly Sprite blank;
        internal readonly Image Face;

        internal Keycap(RectTransform parent, JournalArt art, bool compact) {
            blank = art[Motif.Button];
            Face = Box(parent, "Binding").Paint(blank, Color.white);
            caption = art.Text(Face.rectTransform, "", 19, Ivory, TextAnchor.MiddleCenter);
            caption.rectTransform.Fill(3, 0, 3);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 10;
            caption.resizeTextMaxSize = 19;
            if (!compact) return;
            Face.gameObject.AddComponent<Shadow>();
            caption.gameObject.AddComponent<Shadow>();
        }

        internal float Bind(PlayerInputReader inputs, Control key, float left, float right) {
            var (icon, text) = Legend(inputs, key);
            caption.text = text;
            Face.sprite = icon ? icon : blank;
            Face.type = icon ? Image.Type.Simple : Image.Type.Sliced;
            var rect = Face.rectTransform;
            rect.anchorMin = new Vector2(left, 1);
            rect.anchorMax = new Vector2(right, 1);
            rect.offsetMin = new Vector2(2, -KeyHeight);
            rect.offsetMax = new Vector2(-2, 0);
            float width = icon ? KeyHeight * icon!.rect.width / icon.rect.height : caption.preferredWidth + 12;
            return Mathf.Clamp(width, 44, 96) + 4;
        }

        private static (Sprite? Icon, string Text) Legend(PlayerInputReader inputs, Control key) {
            if (inputs.Binding(key) is not { } action) return (null, "?");
            var ui = UIManager._instance;
            var skins = ui ? ui.uiButtonSkins : null;
            var skin = skins ? skins!.GetButtonSkinFor(action) : null;
            string text = skin?.symbol ?? "";
            if (skin != null && skin.sprite) return (skin.sprite, text);
            if (text.Length == 0) {
                foreach (var source in action.Bindings) {
                    if (Gamepad(source.BindingSourceType) != Gamepad(inputs.Source)) continue;
                    text = source.Name;
                    break;
                }
            }
            if (text.Length == 0) text = "Unbound";
            return (skins ? text.Length == 1 ? skins!.blankKey : skins!.rectangleKey : null, text);

            static bool Gamepad(BindingSourceType source) =>
                source is BindingSourceType.DeviceBindingSource or BindingSourceType.UnknownDeviceBindingSource;
        }

        internal void Tint(bool matched) {
            Face.color = matched ? Jade : Color.white;
            caption.color = matched ? Jade : Ivory;
        }
    }
}
