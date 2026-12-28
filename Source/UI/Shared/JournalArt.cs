using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

/// <summary>
/// Cells in Journal.png, read left to right from the top.
/// </summary>
internal enum Motif {
    Window, Panel, Button, Readout,
    Search, Close, Reset, Copy,
    Book, Play, Expand, Next,
    Empty, Checked, Star, Wings
}

/// <summary>
/// Owns the journal sheet and fallback font. The game owns the menu art and fonts
/// found by <see cref="Refresh"/>.
/// </summary>
internal sealed class JournalArt : IDisposable {
    private const int CellsPerSide = 4;
    private const int CellSize = 64;
    private readonly Texture2D sheet = new(2, 2, TextureFormat.RGBA32, false);
    private readonly Sprite[] tiles = new Sprite[CellsPerSide * CellsPerSide];
    private readonly Font? serif;
    private Font DefaultHeading => serif ? serif! : Body;
    internal readonly Font Body = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    internal Font Heading { get; private set; }
    internal Sprite Selector { get; private set; }
    internal Sprite Crest { get; private set; }
    internal Sprite Thumb { get; private set; }
    internal Sprite this[Motif motif] => tiles[(int)motif];

    internal JournalArt() {
        try {
            LoadSheet();
        } catch {
            Dispose();
            throw;
        }
        try {
            serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "DejaVu Serif" }, 34);
        } catch (Exception) {
            // System fonts aren't exposed on every platform.
        }
        Heading = DefaultHeading;
        Selector = Thumb = this[Motif.Star];
        Crest = this[Motif.Wings];
    }

    private void LoadSheet() {
        using var png = typeof(JournalArt).Assembly.GetManifestResourceStream("SpeedrunGym.Journal.png")
            ?? throw new InvalidDataException("Journal.png is missing");
        using var reader = new BinaryReader(png);
        const int size = CellSize * CellsPerSide;
        if (!sheet.LoadImage(reader.ReadBytes(checked((int)png.Length)), true)
            || sheet.width != size || sheet.height != size)
            throw new InvalidDataException($"Expected a {size} by {size} journal sheet");
        sheet.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < tiles.Length; i++) {
            bool frame = i <= (int)Motif.Readout;
            int pad = frame ? 8 : 0;
            int side = CellSize - pad * 2;
            int column = i % CellsPerSide;
            int row = CellsPerSide - 1 - i / CellsPerSide;
            var cell = new Rect(CellSize * column + pad, CellSize * row + pad, side, side);
            tiles[i] = Sprite.Create(sheet, cell, Center, frame ? 160 : 100, 0, SpriteMeshType.FullRect,
                frame ? Vector4.one * 16 : Vector4.zero);
        }
    }

    /// <summary>
    /// Reacquires menu art when a view opens. A scene change can replace the game's menu.
    /// </summary>
    internal void Refresh() {
        var ui = UIManager._instance;
        var page = ui ? (ui.optionsMenuScreen ? ui.optionsMenuScreen : ui.pauseMenuScreen) : null;
        MenuSelectable? button = page ? page!.backButton : null;
        if (!button && page) button = page!.defaultHighlight as MenuSelectable;
        var title = page ? page!.transform.Find("Title") : null;
        var label = title ? title!.GetComponent<Text>() : null;
        if (!label && button) label = button!.GetComponentInChildren<Text>(true);
        Heading = label && label!.font ? label.font : DefaultHeading;
        var slider = ui && ui.masterSlider ? ui.masterSlider.slider : null;
        Thumb = FindArt(slider ? slider!.handleRect : null) ?? this[Motif.Star];
        Selector = FindArt(button ? button!.leftCursor : null) ?? this[Motif.Star];
        Crest = FindArt(page ? page!.topFleur : null) ?? FindArt(ui ? ui.saveProfileTopFleur : null) ?? this[Motif.Wings];
    }

    private static Sprite? FindArt(Component? root) {
        if (!root) return null;
        var image = root!.GetComponentInChildren<Image>(true);
        if (image && image.sprite) return image.sprite;
        var renderer = root.GetComponentInChildren<SpriteRenderer>(true);
        return renderer && renderer.sprite ? renderer.sprite : null;
    }

    internal Text Text(RectTransform parent, string message, int size = 18, Color? ink = null,
        TextAnchor alignment = TextAnchor.MiddleLeft) =>
        Box(parent, "Text").Label(Body, message, size, ink ?? Ivory, alignment);

    public void Dispose() {
        if (serif) Object.Destroy(serif);
        foreach (var tile in tiles)
            if (tile) Object.Destroy(tile);
        if (sheet) Object.Destroy(sheet);
    }
}
