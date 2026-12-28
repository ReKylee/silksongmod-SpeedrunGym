using System.Collections.Generic;
using System.Threading.Tasks;
using SpeedrunGym.Display;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class References {
    private const int Gap = 18;
    private const int Height = 40;
    private readonly List<Link> links = [];
    private readonly JournalControls controls;
    private readonly RectTransform list;
    private readonly LayoutElement size;
    internal readonly RectTransform Root;

    internal References(RectTransform parent, JournalControls controls) {
        this.controls = controls;
        Root = Column(parent, "Sources", 18);
        controls.DecoratedRule(Root).Size(height: 2);
        list = Box(Root, "Guides and clips");
        size = list.Size();
    }

    internal void Bind(IReadOnlyList<Resource> resources, float width) {
        while (links.Count < resources.Count) links.Add(new Link(list, controls));
        for (int i = 0; i < links.Count; i++) {
            links[i].Root.SetVisible(i < resources.Count);
            if (i < resources.Count) links[i].Bind(resources[i], width);
        }

        // Keep each timestamp and copy button on the same line as its title.
        float top = 0;
        int first = 0;
        while (first < resources.Count) {
            int end = first + 1;
            float used = links[first].Width;
            while (end < resources.Count && used + Gap + links[end].Width <= width) {
                used += Gap + links[end].Width;
                end++;
            }

            float left = -used / 2;
            for (; first < end; first++) {
                var link = links[first];
                link.Root.At(Top, left + link.Width / 2, -top, link.Width, Height);
                left += link.Width + Gap;
            }
            top += Height;
        }
        size.minHeight = size.preferredHeight = top;
    }

    private sealed class Link {
        private const int CopyWidth = 34;
        private readonly Text title, detail;
        private readonly RectTransform underline;
        private Resource current = null!;
        private int revision;
        internal readonly RectTransform Root;
        internal float Width { get; private set; }

        internal Link(RectTransform parent, JournalControls controls) {
            Root = Box(parent, "Reference");
            var open = controls.ActionButton(Root, "Open", () => Activate(copy: false), out title, plain: true);
            var face = (RectTransform)open.transform;
            face.Fill(right: CopyWidth);
            title.color = Gold;
            title.fontSize = 21;
            title.Fit(13, 21);
            detail = controls.Art.Text(face, "", 18, Silver, TextAnchor.MiddleRight);
            underline = JournalControls.Rule(face);
            underline.TopRow(34, 2, 2);

            var copy = controls.Symbol(Root, "Copy link", Motif.Copy, () => Activate(copy: true), out var icon, plain: true);
            ((RectTransform)copy.transform).At(Right, 0, 0, CopyWidth, Height);
            icon.rectTransform.sizeDelta = Vector2.one * 19;
            icon.color = Silver;
        }

        internal void Bind(Resource source, float width) {
            revision++;
            current = source;
            detail.text = source.Detail;
            float note = source.Detail.Length == 0 ? 0 : Mathf.Ceil(detail.preferredWidth) + 8;
            detail.rectTransform.At(Right, -2, 0, note, Height);
            ShowTitle();
            // Leave room for a brief copy or browser status, even for a short clip name.
            float text = Mathf.Ceil(title.preferredWidth) + note + 4;
            Width = Mathf.Min(width, Mathf.Max(90, text) + CopyWidth);
        }

        private void ShowTitle() {
            title.text = current.Title;
            detail.SetVisible(current.Detail.Length > 0);
            title.rectTransform.Fill(2, 0, 2 + detail.rectTransform.sizeDelta.x);
            underline.SetVisible(true);
        }

        private async void Activate(bool copy) {
            // A different technique can reuse this link while the browser is opening.
            int ticket = ++revision;
            string message = await ReferenceAction.Run(current.Url, copy);
            if (revision != ticket || !title || !title.isActiveAndEnabled) return;
            detail.SetVisible(false);
            underline.SetVisible(false);
            title.rectTransform.Fill();
            title.text = message;
            await Task.Delay(1600);
            if (revision == ticket && title) ShowTitle();
        }
    }
}
