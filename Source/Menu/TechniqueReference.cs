using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace SpeedrunGym.Source.Menu;

internal static class TechniqueReference {
    private const string Unavailable = "This reference link is unavailable.";

    internal static Task<string> OpenAsync(string url) => OpenAsync(url, Process.Start);

    internal static async Task<string> OpenAsync(string url, Func<ProcessStartInfo, Process?> start) {
        if (!TryGetUri(url, out var uri)) return Unavailable;

        var request = new ProcessStartInfo(uri!.AbsoluteUri) {
            UseShellExecute = true,
            ErrorDialog = false,
        };

        try {
            // Shell startup can stall. Keep it off the game thread and never wait for the browser to exit.
            await Task.Run(() => {
                using var process = start(request);
            }).ConfigureAwait(false);

            // Opening an existing browser can return no process handle. Neither case proves a visible window.
            return "Browser requested. Use Copy link if nothing opens.";
        } catch (Exception) {
            return "Could not start your browser. Use Copy link.";
        }
    }

    internal static string Copy(string url, Action<string> setClipboard) {
        if (!TryGetUri(url, out var uri)) return Unavailable;

        try {
            // The caller owns the Unity clipboard and invokes this on the game thread.
            setClipboard(uri!.AbsoluteUri);
            return "Link copied. Paste it into your browser.";
        } catch (Exception) {
            return "Could not copy the link. Try Open reference.";
        }
    }

    internal static bool TryGetUri(string? url, out Uri? uri) {
        if (!Uri.TryCreate(url, UriKind.Absolute, out uri)
            || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort
            || uri.UserInfo.Length != 0 || uri.Query.Length != 0) return false;

        return uri.Host switch {
            "silksong-megathread.fyi" => uri.AbsolutePath is "/tech/movement/" or "/tech/combat/",
            "github.com" => uri.AbsolutePath is "/jakobhellermann/silksongmod-SpeedrunGym" or "/jakobhellermann/hk-fsms",
            _ => false,
        };
    }
}
