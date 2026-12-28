using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace SpeedrunGym.Journal;

/// <summary>
/// Only links to the curated movement guide, clips and video tutorials can leave the journal.
/// Clipboard access stays on the Unity thread. Launching the browser may take longer.
/// </summary>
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
            // Doorstop's preload also loads into child processes unless removed here.
            request = new ProcessStartInfo("xdg-open", url) { UseShellExecute = false };
            request.EnvironmentVariables.Remove("LD_PRELOAD");
        }
        using var process = Process.Start(request);
    }
}
