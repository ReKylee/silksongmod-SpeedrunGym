using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Source.Menu;

// Native menu sprites are borrowed. The sheet and the cached atlas clones are released on shutdown.
internal sealed class JournalArt : IDisposable {
    private readonly Texture2D texture = new(2, 2, TextureFormat.RGBA32, false);
    private readonly Sprite[] sheet = new Sprite[16];

    private readonly List<Image> handles = [];
    private readonly List<(Image Image, float Height)> cursors = [];
    private Sprite? handle;
    private Sprite? cursor;

    internal TechniqueIcons Techniques { get; } = new();

    internal Sprite Window => sheet[0];
    internal Sprite Panel => sheet[1];
    internal Sprite Button => sheet[2];
    internal Sprite Readout => sheet[3];
    internal Sprite Search => sheet[4];
    internal Sprite Close => sheet[5];
    internal Sprite Reset => sheet[6];
    internal Sprite Copy => sheet[7];
    internal Sprite Book => sheet[8];
    internal Sprite Play => sheet[9];
    internal Sprite Expand => sheet[10];
    internal Sprite Next => sheet[11];
    internal Sprite Empty => sheet[12];
    internal Sprite Checked => sheet[13];
    internal Sprite Star => sheet[14];
    internal Sprite Wings => sheet[15];

    internal JournalArt() {
        try {
            using var stream = typeof(JournalArt).Assembly.GetManifestResourceStream("SpeedrunGym.Journal.png")
                ?? throw new InvalidDataException("Missing journal artwork.");
            using var reader = new BinaryReader(stream);
            texture.wrapMode = TextureWrapMode.Clamp;
            if (!texture.LoadImage(reader.ReadBytes((int)stream.Length), true) || texture.width != 256 || texture.height != 256)
                throw new InvalidDataException("Invalid journal artwork.");

            // Four 64 px cells per row, starting at the top. The frames have 8 px of padding.
            for (int i = 0; i < sheet.Length; i++) {
                bool frame = i < 4;
                int inset = frame ? 8 : 0;
                int size = 64 - 2 * inset;
                var rect = new Rect(i % 4 * 64 + inset, (3 - i / 4) * 64 + inset, size, size);
                sheet[i] = Sprite.Create(texture, rect, new Vector2(.5f, .5f), frame ? 160 : 100,
                    0, SpriteMeshType.FullRect, frame ? new Vector4(16, 16, 16, 16) : Vector4.zero);
            }
        } catch {
            Dispose();
            throw;
        }
    }

    internal static Image Frame(Image image, Sprite sprite) {
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        return image;
    }

    internal void StyleHandle(Image image) {
        image.preserveAspect = true;
        image.sprite = handle ? handle : Star;
        handles.Add(image);
    }

    internal void StyleCursor(Image image, float height) {
        cursors.Add((image, height));
        ApplyCursor(image, height);
    }

    private void ApplyCursor(Image image, float height) {
        image.preserveAspect = true;
        image.sprite = cursor ? cursor : Star;
        // The game cursor has transparent margins. The fallback fills its whole cell.
        float size = cursor ? height : height * .48f;
        image.rectTransform.sizeDelta = new Vector2(size, size);
    }

    internal Font? RefreshMenu(Image crest) {
        var ui = UIManager._instance;
        var screen = ui ? (ui.optionsMenuScreen ? ui.optionsMenuScreen : ui.pauseMenuScreen) : null;
        var fleur = screen ? Decoration(screen!.topFleur) : null;
        if (!fleur && ui) fleur = Decoration(ui.saveProfileTopFleur);
        crest.sprite = fleur ? fleur : Wings;
        MenuSelectable? button = screen ? screen!.backButton : null;
        if (!button && screen) button = screen!.defaultHighlight as MenuSelectable;
        cursor = button ? Decoration(button!.leftCursor) : null;
        foreach (var (image, height) in cursors) ApplyCursor(image, height);

        var slider = ui && ui.masterSlider ? ui.masterSlider.slider : null;
        handle = slider && slider!.handleRect ? Decoration(slider.handleRect) : null;
        foreach (var image in handles) image.sprite = handle ? handle : Star;

        var title = screen ? screen!.transform.Find("Title") : null;
        if (title && title!.TryGetComponent<Text>(out var label)) return label.font;
        var text = button ? button!.GetComponentInChildren<Text>(true) : null;
        return text ? text!.font : null;
    }

    private static Sprite? Decoration(Component root) {
        if (!root) return null;
        var image = root.GetComponentInChildren<Image>(true);
        if (image && image.sprite) return image.sprite;
        var renderer = root.GetComponentInChildren<SpriteRenderer>(true);
        return renderer ? renderer.sprite : null;
    }

    public void Dispose() {
        Techniques.Dispose();
        foreach (var sprite in sheet)
            if (sprite) Object.Destroy(sprite);
        if (texture) Object.Destroy(texture);
    }
}
