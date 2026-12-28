using System;
using SpeedrunGym.Configuration;
using SpeedrunGym.Tools;
using UnityEngine;
using UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed partial class SettingsPages : IDisposable {
    private Action? stopPlacementUpdates;

    public void Dispose() => stopPlacementUpdates?.Invoke();

    internal void Tools(RectTransform parent, PracticeTools tools, Action close) {
        Columns(parent, out var left, out var right);
        var targets = tools.Targets;
        var dummy = controls.Section(left, "Training dummy");
        var hint = Art.Text(dummy, "", 20, Silver);
        var actions = Row(dummy, "Targets", 36, alignment: TextAnchor.MiddleLeft);
        var spawn = Command(actions, "Spawn dummy", () => {
            if (targets.Spawn()) close();
            else {
                Refresh();
                hint.text = "Could not place a dummy here.";
                hint.color = Gold;
            }
        });
        var remove = Command(actions, "Remove all", () => {
            targets.DespawnAll();
            Refresh();
        });
        refresh.Add(RefreshPlacement);
        targets.PlacementChanged += RefreshPlacement;
        stopPlacementUpdates = () => targets.PlacementChanged -= RefreshPlacement;

        void RefreshPlacement() {
            if (!hint || !hint.isActiveAndEnabled) return;
            var placement = targets.Placement;
            bool ready = placement == TargetPlacement.Ready;
            hint.text = placement switch {
                TargetPlacement.Ready => "Place a target beside Hornet.",
                TargetPlacement.NoHero => "Load a save to place a dummy.",
                _ => "Resume play and wait until Hornet can move."
            };
            hint.color = ready ? Silver : Gold;
            spawn.interactable = ready;
            remove.interactable = targets.CanRemove;
        }

        var off = new Option<DummyContactDamage>("Off", DummyContactDamage.Off);
        var damage = new Option<DummyContactDamage>("Normal damage", DummyContactDamage.Damage);
        if (PracticeTargets.SupportsContact(DummyContactDamage.EffectOnly)) {
            Choice(dummy, "Contact damage", settings.ContactDamage, off,
                new("Hit effects", DummyContactDamage.EffectOnly), damage);
            Art.Text(dummy, "Hit effects make Hornet flinch without losing health.", 20, Silver);
        } else {
            Choice(dummy, "Contact damage", settings.ContactDamage, off, damage);
            Art.Text(dummy, "This version uses Off in place of Hit effects.", 20, Gold);
        }
        Toggle(dummy, "Allow knockback", settings.TakeKnockback);
        var craw = controls.Section(left, "Greymoor craw", "Choose when the first craw dives.");
        Choice(craw, "Dive timing", settings.Craw, new("Normal", CrawMode.Normal), new("First flap", CrawMode.Early),
            new("One extra flap", CrawMode.Late1), new("Two extra flaps", CrawMode.Late2));

        var tint = controls.Section(right, "Enemy visibility");
        Toggle(tint, "Tint unhittable enemies", settings.TintEnabled);
        var chip = Box(Field(tint, "Tint preview"), "Tint");
        chip.Size(NumberField.ValueWidth, 28);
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
