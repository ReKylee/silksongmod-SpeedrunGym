using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Display;
using SpeedrunGym.Techniques;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal static class ReferenceAction {
    internal static async Task<string> Run(Uri link, bool copy) {
        if (link is not { IsAbsoluteUri: true, Scheme: "https", UserInfo: "", IsDefaultPort: true,
            Host: "silksong-megathread.fyi" or "youtu.be" }) return "Link unavailable";

        try {
            if (copy) {
                GUIUtility.systemCopyBuffer = link.AbsoluteUri;
                return "Link copied";
            }
            await Task.Run(() => Open(link.AbsoluteUri)).ConfigureAwait(false);
            return "Sent to browser";
        } catch (Exception) {
            return copy ? "Copy failed" : "Try copying the link";
        }
    }

    private static void Open(string url) {
        var request = new ProcessStartInfo(url) { UseShellExecute = true };
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux)) {
            request = new ProcessStartInfo("xdg-open", url) { UseShellExecute = false };
            // Doorstop's preload prevents the browser helper from starting.
            request.EnvironmentVariables.Remove("LD_PRELOAD");
        }
        using var process = Process.Start(request);
    }
}

internal sealed class References(RectTransform root, JournalControls controls) {
    private readonly List<Link> links = [];

    internal void Bind(IReadOnlyList<Resource> resources) {
        root.SetVisible(resources.Count != 0);
        for (int i = 0; i < resources.Count; ++i) {
            if (i == links.Count) links.Add(new Link(root, controls));
            links[i].Bind(resources[i]);
        }
        for (int i = resources.Count; i < links.Count; ++i) links[i].Root.SetVisible(false);
    }

    private sealed class Link {
        internal readonly RectTransform Root;
        private readonly Image icon;
        private readonly JournalArt art;
        private readonly Text title, detail;
        private Resource current;
        private int revision;

        internal Link(RectTransform parent, JournalControls controls) {
            art = controls.Art;
            Root = Row(parent, "Reference");
            var open = controls.ActionButton(Root, "Open", () => Activate(false), out title, true);
            open.Size(0, 46, 1);
            var body = (RectTransform)open.transform;
            icon = Box(body, "Source").Paint(art[Motif.Book], Gold);
            icon.rectTransform.At(Left, 10, 0, 26, 26);
            title.alignment = TextAnchor.MiddleLeft;
            title.rectTransform.Fill(48, 0, 200);
            detail = art.Text(body, "", 16, Silver, TextAnchor.MiddleRight);
            detail.rectTransform.At(Right, -8, 0, 188, 46);
            controls.Symbol(Root, "Copy link", Motif.Copy, () => Activate(true), out _).Size(46, 42);
        }

        internal void Bind(Resource source) {
            revision++;
            current = source;
            Root.SetVisible(true);
            icon.sprite = art[source.Kind == ResourceKind.Guide ? Motif.Book : Motif.Play];
            title.text = source.Title;
            detail.text = source.Detail;
        }

        private async void Activate(bool copy) {
            int ticket = ++revision;
            string message = await ReferenceAction.Run(current.Url, copy);
            if (revision != ticket || !detail || !detail.isActiveAndEnabled) return;
            detail.text = message;
            await Task.Delay(1600);
            if (revision == ticket && detail) detail.text = current.Detail;
        }
    }
}
