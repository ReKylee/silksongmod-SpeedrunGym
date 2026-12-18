using System;
using System.Collections.Generic;
using System.IO;
using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Source.Menu;

// Only the sprites cut from Journal.png belong to the plugin.
internal sealed class JournalArt : IDisposable {
    private readonly Texture2D texture = new(2, 2, TextureFormat.RGBA32, false);
    private readonly Sprite[] sheet = new Sprite[16];

    private readonly List<Image> handles = [];
    private readonly List<Image> cursors = [];
    private Sprite? handle;
    private Sprite? cursor;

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

    internal void StyleCursor(Image image) {
        image.preserveAspect = true;
        image.sprite = cursor ? cursor : Star;
        cursors.Add(image);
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
        foreach (var image in cursors) image.sprite = cursor ? cursor : Star;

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
        foreach (var sprite in sheet)
            if (sprite) Object.Destroy(sprite);
        if (texture) Object.Destroy(texture);
    }
}

internal sealed class TechniqueIcons {
    private InventoryPane? inventory;
    private Sprite? sprint, wallJump, cloak, clawline, needle, silk;

    internal Sprite Get(TechniqueDefinition technique, Sprite fallback) {
        try {
            var icon = Resolve(technique);
            if (icon) return icon!;
            if (inventory && inventory!.ListIcon) return inventory.ListIcon;
        } catch (Exception exception) {
            Log.Warning($"Could not read the inventory icon for {technique.Name}. {exception.Message}");
        }
        return fallback;
    }

    private Sprite? Resolve(TechniqueDefinition technique) {
        var panes = InventoryPaneList._instance;
        var pane = panes ? panes.GetPane(InventoryPaneList.PaneTypes.Inv) : null;
        if (inventory != pane) ReadInventory(pane);

        return technique.Id switch {
            "walljump" => wallJump,
            "spear-direction" => Tool("Silk Spear"),
            "silk-capacity" or "dash-bind" => silk,
            "sprint-height" or "lazyman-jump" or "stepjump" => sprint,
            _ => technique.Group switch {
                "Sawtooth Circlet" => Tool("Brolly Spike"),
                "Silkspear" => Tool("Silk Spear"),
                "Tools" => Tool("Flea Brew"),
                "Clawline" => clawline,
                "Pogos" or "Needle" => needle,
                "Jumps" or "Jump inputs" => cloak,
                _ => sprint,
            },
        };
    }

    private static Sprite? Tool(string name) {
        if (!ToolItemManager.UnsafeInstance) return null;
        var item = ToolItemManager.GetToolByName(name);
        return item ? item.InventorySpriteBase : null;
    }

    private void ReadInventory(InventoryPane? pane) {
        inventory = pane;
        sprint = wallJump = cloak = clawline = needle = silk = null;
        if (!pane) return;

        // Inactive slots still have their sprites. Read only this pane, once per inventory.
        const string ability = "Inv_0029_spell_core_outer_icons_0000_1_";
        foreach (var renderer in pane!.GetComponentsInChildren<SpriteRenderer>(true)) {
            var sprite = renderer.sprite;
            if (!sprite) continue;
            string name = sprite.name;
            const string clone = "(Clone)";
            if (name.EndsWith(clone, StringComparison.Ordinal)) name = name.Substring(0, name.Length - clone.Length);
            switch (name) {
                case ability + "sprint": sprint = sprite; break;
                case ability + "harpoon_dash": clawline = sprite; break;
                case ability + "wall_jump": wallJump = sprite; break;
                case "Hornet_Inv_pane_icons_0003_needle_sharpened": needle = sprite; break;
                case "silk_heart_inv_icon": silk = sprite; break;
                case "I_spine_cloak":
                case "I_spine_cloak_down":
                case "I_crimson_cloak_down": cloak = sprite; break;
            }
        }
    }
}
