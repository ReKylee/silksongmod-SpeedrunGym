using UnityEngine;

namespace SpeedrunGym.Display;

/// <summary>
/// Maps world positions to the HUD canvas for the current render pass.
/// </summary>
internal readonly struct Projection(RectTransform canvas, Camera? camera) {
    internal Rect Bounds { get; } = canvas.rect;

    /// <summary>
    /// Returns false when the camera is unavailable or <paramref name="world"/> is behind it.
    /// Points outside <see cref="Bounds"/> still project so callers can clamp them to the screen.
    /// </summary>
    internal bool Locate(Vector3 world, out Vector2 local) {
        local = default;
        if (!camera || !camera!.isActiveAndEnabled) return false;
        var pixel = camera.WorldToScreenPoint(world);
        // The HUD is a screen-space overlay, so its local conversion uses no camera.
        return pixel.z > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, pixel, null, out local);
    }
}
