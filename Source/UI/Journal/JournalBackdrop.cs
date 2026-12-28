using SpeedrunGym.Game;
using UnityEngine;
using UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Take one soft snapshot of the world before the HUD and pause menu render.
/// The journal keeps its solid background when the camera has no color texture.
/// </summary>
internal sealed class JournalBackdrop {
    private readonly RawImage image;
    private RenderTexture? snapshot;

    internal JournalBackdrop(RectTransform parent) {
        var rect = Box(parent, "World");
        rect.Fill();
        image = rect.gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.color = new Color(.65f, .73f, .90f, .26f);
        image.enabled = false;
    }

    internal void Capture() => Camera.onPostRender += CaptureWorld;

    private void CaptureWorld(Camera camera) {
        var rig = GameCameras.SilentInstance;
        if (!rig || camera != rig.mainCamera) return;
        Camera.onPostRender -= CaptureWorld;
        if (!image || camera.activeTexture is not { } source) return;

        var previous = RenderTexture.active;
        RenderTexture? reduced = null;
        try {
            // Halving in stages averages adjacent pixels. One large reduction would alias.
            int width = source.width, height = source.height;
            while (height > 42 && width > 1) {
                width /= 2;
                height /= 2;
                var next = RenderTexture.GetTemporary(width, height);
                next.filterMode = FilterMode.Bilinear;
                next.wrapMode = TextureWrapMode.Clamp;
                var input = reduced;
                reduced = next;
                try { Graphics.Blit(input ?? source, next); }
                finally { if (input) RenderTexture.ReleaseTemporary(input); }
            }
            image.texture = reduced;
            image.enabled = reduced;
            snapshot = reduced;
        } catch (System.Exception error) {
            if (reduced) RenderTexture.ReleaseTemporary(reduced);
            Log.Error("Could not capture the journal backdrop", error);
        } finally {
            RenderTexture.active = previous;
        }
    }

    internal void Clear() {
        Camera.onPostRender -= CaptureWorld;
        // Unity can destroy the canvas before the plugin releases the snapshot.
        if (image) {
            image.enabled = false;
            image.texture = null;
        }
        if (snapshot) RenderTexture.ReleaseTemporary(snapshot);
        snapshot = null;
    }
}
