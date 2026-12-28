using System.Collections.Generic;
using System.Threading.Tasks;
using SpeedrunGym.Display;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class References {
    private readonly List<Link> rows = [];
    private readonly JournalControls controls;
    internal readonly RectTransform Root;

    internal References(RectTransform parent, JournalControls controls) {
        this.controls = controls;
        Root = Column(parent, "Sources", 2, 10);
        Root.Frame(controls.Art[Motif.Readout]);
    }

    internal void Bind(IReadOnlyList<Resource> resources) {
        while (rows.Count < resources.Count) rows.Add(new Link(Root, controls));
        for (int i = 0; i < rows.Count; i++) {
            rows[i].Root.SetVisible(i < resources.Count);
            if (i < resources.Count) rows[i].Bind(resources[i]);
        }
    }

    private sealed class Link {
        private readonly Image icon;
        private readonly JournalArt art;
        private readonly Text title, detail;
        private Resource current = null!;
        private int revision;
        internal readonly RectTransform Root;

        internal Link(RectTransform parent, JournalControls controls) {
            art = controls.Art;
            Root = Row(parent, "Reference");
            var open = controls.ActionButton(Root, "Open", () => Activate(copy: false), out title, true);
            open.Size(0, 46, 1);
            var body = (RectTransform)open.transform;
            icon = Box(body, "Source").Paint(art[Motif.Book], Gold);
            icon.rectTransform.At(Left, 10, 0, 26, 26);
            title.alignment = TextAnchor.MiddleLeft;
            title.rectTransform.Fill(48, 0, 200);
            detail = art.Text(body, "", 16, Silver, TextAnchor.MiddleRight);
            detail.rectTransform.At(Right, -8, 0, 188, 46);
            controls.Symbol(Root, "Copy link", Motif.Copy, () => Activate(copy: true), out _).Size(46, 42);
        }

        internal void Bind(Resource source) {
            revision++;
            current = source;
            icon.sprite = art[source.Kind == ResourceKind.Guide ? Motif.Book : Motif.Play];
            title.text = source.Title;
            detail.text = source.Detail;
        }

        private async void Activate(bool copy) {
            // The same row can show another resource by the time the browser opens.
            int ticket = ++revision;
            string message = await ReferenceAction.Run(current.Url, copy);
            if (revision != ticket || !detail || !detail.isActiveAndEnabled) return;
            detail.text = message;
            await Task.Delay(1600);
            if (revision == ticket && detail) detail.text = current.Detail;
        }
    }
}
