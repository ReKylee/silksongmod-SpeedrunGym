using System;
using SpeedrunGym.Game;
using SpeedrunGym.Tools;
using UnityEngine;
using UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed partial class SettingsPages {
    internal void Tools(RectTransform parent, PracticeTools tools, Action close) {
        var load = Art.Text(parent, "Load a save to place a dummy.", ink: Gold);
        Columns(parent, out var left, out var right);
        var target = controls.Section(left, "Training dummy", "Place a target beside Hornet.");
        var actions = Row(target, "Targets");
        var spawn = Command(actions, "Spawn dummy", () => {
            close();
            tools.Spawn();
        });
        var remove = Command(actions, "Remove all", tools.DespawnAll);
        refresh.Add(() => {
            bool ready = HeroController.UnsafeInstance;
            load.SetVisible(!ready);
            spawn.interactable = remove.interactable = ready;
        });

        Choice(target, "Contact damage", settings.ContactDamage, new("Off", DummyContactDamage.Off),
            new("Hit effects", DummyContactDamage.EffectOnly), new("Normal damage", DummyContactDamage.Damage));
        Art.Text(target, "Hit effects make Hornet flinch without losing health.", 16, Silver);
        Toggle(target, "Allow knockback", settings.TakeKnockback);
        var craw = controls.Section(left, "Greymoor craw", "Choose when the first craw dives.");
        Choice(craw, "Dive timing", settings.Craw, new("Normal", CrawMode.Normal), new("First flap", CrawMode.Early),
            new("One extra flap", CrawMode.Late1), new("Two extra flaps", CrawMode.Late2));

        var tint = controls.Section(right, "Enemy visibility");
        Toggle(tint, "Tint unhittable enemies", settings.TintEnabled);
        var chip = Box(tint, "Tint");
        chip.Size(height: 38);
        var swatch = chip.Paint(null, settings.TintColor.Value);
        refresh.Add(() => swatch.color = settings.TintColor.Value);
        ColorChannel(tint, swatch, "Red", 0);
        ColorChannel(tint, swatch, "Green", 1);
        ColorChannel(tint, swatch, "Blue", 2);
        ColorChannel(tint, swatch, "Opacity", 3);
    }

    private void ColorChannel(RectTransform parent, Image swatch, string label, int channel) {
        var field = new NumberField(parent, controls, label, 0, 100, "%", amount => {
            var color = settings.TintColor.Value;
            color[channel] = amount / 100;
            settings.TintColor.Value = color;
            swatch.color = color;
        });
        refresh.Add(() => field.Show(100 * settings.TintColor.Value[channel]));
    }
}
