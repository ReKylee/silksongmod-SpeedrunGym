using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Game;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

/// <summary>
/// Shows a sequence in the journal or as a compact pin. Pins omit passive cues.
/// </summary>
internal sealed class PromptStrip {
    private readonly JournalArt art;
    private readonly bool compact;
    private readonly List<InputGroup> groups = [];
    private int used;
    private (int Done, float Direction) highlighted;
    internal readonly RectTransform Root;

    internal PromptStrip(RectTransform parent, JournalArt art, bool compact) {
        this.art = art;
        this.compact = compact;
        Root = Row(parent, "Inputs", 0, alignment: TextAnchor.UpperCenter);
    }

    internal void Bind(Sequence sequence) {
        Highlight(0, 0);
        used = 0;
        var prompts = sequence.Prompts;
        for (int i = 0; i < prompts.Count;) {
            int first = i++;
            if (compact && prompts[first].Key is null) continue;
            // Several inputs may confirm on the same observation without being a chord.
            while (i < prompts.Count && prompts[i].Together) i++;
            if (used == groups.Count) groups.Add(new InputGroup(Root, art, compact, used > 0));
            groups[used].Show(prompts, first, i);
            used++;
        }
        for (int i = used; i < groups.Count; i++) groups[i].Hide();
    }

    /// <summary>
    /// Highlights the prompts reached after <paramref name="done"/> confirmed actions.
    /// Prompts at the same <see cref="Prompt.Position"/> light up together.
    /// </summary>
    /// <param name="done">
    /// Zero clears the strip. <see cref="int.MaxValue"/> confirms the whole sequence,
    /// including the end of a variable-length path.
    /// </param>
    /// <param name="direction">
    /// The horizontal input for newly confirmed movement prompts.
    /// </param>
    internal void Highlight(int done, float direction) {
        if (highlighted == (done, direction)) return;
        for (int i = 0; i < used; i++) groups[i].Highlight(highlighted.Done, done, direction);
        highlighted = (done, direction);
    }

    private sealed class InputGroup {
        private readonly JournalArt art;
        private readonly bool compact;
        private readonly RectTransform root;
        private readonly LayoutElement size;
        private readonly Text caption;
        private readonly List<PromptCell> inputs = [];
        private readonly Image? line, point;
        private int count;
        private int KeyHeight => compact ? 46 : 56;

        internal InputGroup(RectTransform parent, JournalArt art, bool compact, bool connected) {
            this.art = art;
            this.compact = compact;
            if (connected) {
                var gap = Box(parent, "Then");
                gap.Size(26, KeyHeight).preferredWidth = compact ? 32 : 68;
                line = Box(gap, "Needle").Paint(null, new Color(Gold.r, Gold.g, Gold.b, .8f));
                point = Box(gap, "Point").Paint(art.Selector, Gold);
                var tip = point.rectTransform;
                tip.anchorMin = tip.anchorMax = Right;
                tip.anchoredPosition = new Vector2(-10, 0);
                tip.sizeDelta = new Vector2(40, 34);
                tip.localScale = new Vector3(-1, 1, 1);
            }
            root = Row(parent, "Input", 0, alignment: TextAnchor.UpperCenter);
            size = root.Size();
            caption = art.Text(root, "", compact ? 16 : 21, Ivory, TextAnchor.UpperCenter);
            caption.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            caption.Fit(compact ? 13 : 15, caption.fontSize);
            if (compact) caption.gameObject.AddComponent<Shadow>();
        }

        private void ShowNeedle() {
            if (line == null || point == null) return;
            line.transform.parent.SetVisible(true);
            // Keep a whole number of screen pixels even on rows between pixel centers.
            float scale = line.canvas?.scaleFactor ?? 1;
            float height = scale > 0 ? Mathf.Max(1, Mathf.Round(scale)) / scale : 1;
            line.rectTransform.TopRow((KeyHeight - height) / 2, height, 4);
            line.rectTransform.offsetMax = new Vector2(-12, line.rectTransform.offsetMax.y);
            point.sprite = art.Selector;
        }

        internal void Show(IReadOnlyList<Prompt> prompts, int first, int end) {
            root.SetVisible(true);
            ShowNeedle();
            count = 0;
            float width = 0, minimum = 0;
            string text = "";
            string? lastVerb = null;
            for (int i = first; i < end; i++) {
                var prompt = prompts[i];
                if (compact && prompt.Key is null) continue;
                if (count == inputs.Count) inputs.Add(new PromptCell(root, art, compact, KeyHeight, count > 0));
                var cell = inputs[count++];
                cell.Show(prompt);
                width += cell.Width;
                minimum += cell.Minimum;
                if (count > 1) text += lastVerb == prompt.Verb && prompt.Key is Control.Axis ? ", " : " and ";
                text += Describe(prompt, lastVerb);
                lastVerb = prompt.Verb;
            }
            for (int i = count; i < inputs.Count; i++) inputs[i].Hide();

            bool textOnly = width == 0;
            caption.text = text;
            caption.alignment = textOnly ? TextAnchor.MiddleCenter : TextAnchor.UpperCenter;
            caption.rectTransform.TopRow(textOnly ? 0 : KeyHeight + 5, textOnly ? KeyHeight : 39);
            float label = Mathf.Ceil(caption.preferredWidth) + 8;
            size.minWidth = Mathf.Max(minimum, label * .48f);
            size.preferredWidth = Mathf.Max(width, label);
            size.preferredHeight = textOnly ? KeyHeight : KeyHeight + 44;
        }

        private static string Describe(Prompt prompt, string? lastVerb) {
            static string Start(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
            if (prompt.Key == null) return Start(prompt.Label);
            if (prompt.Verb.Length == 0 || prompt.Verb == lastVerb) return prompt.Label;

            string verb = lastVerb == null ? Start(prompt.Verb) : prompt.Verb;
            return prompt.Label.Length == 0 ? verb : $"{verb} {prompt.Label}";
        }

        internal void Hide() {
            root.SetVisible(false);
            if (line != null) line.transform.parent.SetVisible(false);
        }

        internal void Highlight(int previous, int done, float direction) {
            bool complete = true;
            for (int i = 0; i < count; i++) {
                var cell = inputs[i];
                bool reached = cell.Position <= done;
                complete &= reached;
                // A retry can start before the last highlight fades. Only preserve earlier directions while advancing.
                if (done <= previous || reached && cell.Position > previous) cell.Confirm(reached, direction);
            }
            caption.color = complete ? Jade : Ivory;
        }
    }

    private sealed class PromptCell {
        private readonly JournalArt art;
        private readonly RectTransform root;
        private readonly RectTransform? plus;
        private readonly LayoutElement size;
        private readonly Image? check;
        private readonly int height;
        private Keycap? primary;
        private Keycap? secondary;
        private GlyphImage? cue;

        internal PromptCell(RectTransform parent, JournalArt art, bool compact, int height, bool joined) {
            this.art = art;
            this.height = height;
            if (joined) {
                plus = Box(parent, "Together");
                plus.Size(22, height);
                Box(plus, "Across").Paint(null, Gold).rectTransform.At(Center, 0, 0, 16, 2);
                Box(plus, "Down").Paint(null, Gold).rectTransform.At(Center, 0, 0, 2, 16);
                var center = Box(plus, "Center").Paint(null, Ivory).rectTransform;
                center.At(Center, 0, 0, 5, 5);
                center.localRotation = Quaternion.Euler(0, 0, 45);
            }
            root = Box(parent, "Action");
            size = root.Size(height: height);
            if (compact) {
                check = Box(root, "Confirmed").Paint(art[Motif.Checked], Jade);
                check.rectTransform.At(Vector2.one, 3, 5, 20, 20);
                check.enabled = false;
                check.gameObject.AddComponent<Shadow>();
            }
        }

        internal int? Position { get; private set; }
        internal float Width => size.preferredWidth + (plus ? 22 : 0);
        internal float Minimum => size.minWidth + (plus ? 22 : 0);

        internal void Show(Prompt prompt) {
            Position = prompt.Position == 0 ? int.MaxValue : prompt.Position;
            root.SetVisible(true);
            plus?.SetVisible(true);
            size.preferredWidth = ShowGlyph(prompt);
            size.minWidth = Mathf.Min(size.preferredWidth, height + 12);
            if (check) check!.transform.SetAsLastSibling();
        }

        internal void Hide() {
            root.SetVisible(false);
            plus?.SetVisible(false);
        }

        private float ShowGlyph(Prompt prompt) {
            var key = prompt.Key;
            primary?.Face.SetVisible(key != null);
            secondary?.Face.SetVisible(key is Control.Axis);
            if (prompt.EffectFrame is { } frame && art.Icons.Impact(frame) is { } slash) {
                if (cue == null) {
                    cue = art.Illustration(root, "Contact", height, height);
                    cue.rectTransform.localRotation = Quaternion.Euler(0, 0, -38);
                    cue.rectTransform.localScale = Vector3.one * 1.3f;
                }
                cue.transform.parent.SetVisible(true);
                cue.Illustrate(slash);
                return height;
            }
            if (cue) cue!.transform.parent.SetVisible(false);
            if (key == null) return 0;

            primary ??= new Keycap(root, art, check != null);
            if (key is Control.Key button) return primary.Set(button, 0, 1, height);

            var axis = (Control.Axis)key;
            secondary ??= new Keycap(root, art, check != null);
            return 2 * Mathf.Max(primary.Set(axis.Negative, 0, .5f, height), secondary.Set(axis.Positive, .5f, 1, height));
        }

        internal void Confirm(bool matched, float horizontal) {
            bool pair = secondary != null && secondary.Face.gameObject.activeSelf;
            primary?.Tint(matched && (!pair || horizontal <= 0));
            secondary?.Tint(matched && horizontal >= 0);
            if (check) check!.enabled = matched;
        }
    }

    private sealed class Keycap {
        private readonly Text caption;
        internal readonly GlyphImage Face;

        internal Keycap(RectTransform parent, JournalArt art, bool compact) {
            Face = art.Glyph(parent, "Binding", Color.white);
            caption = art.Text(Face.rectTransform, "", 22, Ivory, TextAnchor.MiddleCenter);
            caption.rectTransform.Fill(3, 0, 3);
            caption.Fit(10, 22);
            if (compact) {
                Face.gameObject.AddComponent<Shadow>();
                caption.gameObject.AddComponent<Shadow>();
            }
        }

        internal float Set(Control.Key key, float start, float end, int height) {
            var (sprite, text) = PromptDevice.Binding(key);
            Face.Bind(sprite);
            Face.enabled = sprite;
            var rect = Face.rectTransform;
            rect.anchorMin = new Vector2(start, 1);
            rect.anchorMax = new Vector2(end, 1);
            rect.offsetMin = new Vector2(2, -height);
            rect.offsetMax = new Vector2(-2, 0);
            caption.text = text;
            float width = sprite ? height * sprite!.rect.width / sprite.rect.height : caption.preferredWidth + 12;
            return Mathf.Clamp(width, height, 108) + 4;
        }

        internal void Tint(bool matched) {
            Face.color = matched ? Jade : Color.white;
            caption.color = matched ? Jade : Ivory;
        }
    }
}
