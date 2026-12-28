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
    private Texture2D? buttonAtlas, sharpButtons;
    private readonly Font? serif;
    private Font DefaultHeading => serif ? serif! : Body;
    internal Illustrations Icons { get; } = new();
    internal readonly Font Body = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    internal Font Heading { get; private set; }
    internal Sprite Selector { get; private set; }
    internal Sprite Crest { get; private set; }
    internal Sprite? Backboard { get; private set; }
    internal Sprite? BottomFleur { get; private set; }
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
        Selector = this[Motif.Star];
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
        var cameras = GameCameras.SilentInstance;
        if (!Backboard && cameras && cameras.hudCamera) {
            var board = cameras.hudCamera.transform.Find("In-game/Inventory/Journal/Return Action/Backboard");
            if (board && board.TryGetComponent<SpriteRenderer>(out var renderer)) Backboard = renderer.sprite;
        }
        var ui = UIManager._instance;
        var page = ui ? (ui.optionsMenuScreen ? ui.optionsMenuScreen : ui.pauseMenuScreen) : null;
        MenuSelectable? button = page ? page!.backButton : null;
        if (!button && page) button = page!.defaultHighlight as MenuSelectable;
        var title = page ? page!.transform.Find("Title") : null;
        var label = title ? title!.GetComponent<Text>() : null;
        if (!label && button) label = button!.GetComponentInChildren<Text>(true);
        Heading = label && label!.font ? label.font : DefaultHeading;
        Selector = FindArt(button ? button!.leftCursor : null) ?? this[Motif.Star];
        Crest = FindArt(ui && ui.pauseMenuScreen ? ui.pauseMenuScreen.topFleur : null)
            ?? FindArt(page ? page!.topFleur : null) ?? FindArt(ui ? ui.saveProfileTopFleur : null) ?? this[Motif.Wings];
        BottomFleur = FindArt(page ? page!.bottomFleur : null)
            ?? FindArt(ui && ui.pauseMenuScreen ? ui.pauseMenuScreen.bottomFleur : null);
    }

    private static Sprite? FindArt(Component? root) {
        if (!root) return null;
        var image = root!.GetComponentInChildren<Image>(true);
        if (image && image.sprite) return image.sprite;
        var renderer = root.GetComponentInChildren<SpriteRenderer>(true);
        return renderer && renderer.sprite ? renderer.sprite : null;
    }

    internal GlyphImage Glyph(Transform parent, string name, Color ink) {
        var glyph = Box(parent, name).gameObject.AddComponent<GlyphImage>();
        glyph.Art = this;
        glyph.raycastTarget = false;
        glyph.preserveAspect = true;
        glyph.color = ink;
        return glyph;
    }

    internal GlyphImage Illustration(RectTransform parent, string name, int width, int height) {
        var slot = Box(parent, name);
        slot.Size(width, height);
        slot.sizeDelta = new Vector2(width, height);
        var image = Glyph(slot, "Artwork", Ivory);
        // Other sprites can occupy the transparent corners of a tightly packed sprite.
        image.useSpriteMesh = true;
        return image;
    }

    // The game shares its button sheet with the pause menu. Bias the copy toward the
    // larger mip levels so small glyphs keep their fine strokes at fractional UI scales.
    internal Texture ButtonSheet(Texture2D atlas) {
        if (buttonAtlas == atlas && sharpButtons) return sharpButtons!;
        if (buttonAtlas || atlas.mipmapCount == 1 || (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) == 0)
            return atlas;
        buttonAtlas = atlas;
        if (sharpButtons) Object.Destroy(sharpButtons);
        sharpButtons = new Texture2D(atlas.width, atlas.height, atlas.format, atlas.mipmapCount, !atlas.isDataSRGB);
        sharpButtons.Apply(false, true);
        Graphics.CopyTexture(atlas, sharpButtons);
        sharpButtons.filterMode = FilterMode.Trilinear;
        sharpButtons.mipMapBias = -.8f;
        return sharpButtons;
    }

    internal Text Text(RectTransform parent, string message, int size = 18, Color? ink = null,
        TextAnchor alignment = TextAnchor.MiddleLeft) =>
        Box(parent, "Text").Label(Body, message, size, ink ?? Ivory, alignment);

    public void Dispose() {
        Icons.Dispose();
        if (sharpButtons) Object.Destroy(sharpButtons);
        if (serif) Object.Destroy(serif);
        foreach (var tile in tiles)
            if (tile) Object.Destroy(tile);
        if (sheet) Object.Destroy(sheet);
    }
}

/// <summary>
/// Keeps Unity's packed sprite coordinates while sampling the journal's filtered atlas.
/// </summary>
internal sealed class GlyphImage : Image {
    private Texture? atlas;
    internal JournalArt Art { get; set; } = null!;

    public override Texture mainTexture => atlas ? atlas! : base.mainTexture;

    internal void Bind(Sprite? button) {
        atlas = button ? Art.ButtonSheet(button!.texture) : null;
        sprite = button;
    }

    internal void Illustrate(Sprite icon, Texture? sheet = null) {
        atlas = sheet;
        sprite = icon;

        // Packed sprites keep their original transparent margins. Fit the packed
        // rectangle to the slot, then center its visible part inside the row.
        var slot = ((RectTransform)rectTransform.parent).rect.size;
        var padding = UnityEngine.Sprites.DataUtility.GetPadding(icon);
        var size = icon.rect.size;
        float scale = Mathf.Min(slot.x / (size.x - padding.x - padding.z),
            slot.y / (size.y - padding.y - padding.w));
        var offset = new Vector2(padding.z - padding.x, padding.w - padding.y) * (.5f * scale);
        rectTransform.At(Center, offset.x, offset.y, size.x * scale, size.y * scale);
    }
}
