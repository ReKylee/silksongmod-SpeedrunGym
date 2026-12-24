using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Game;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Tools;
using static SpeedrunGym.UI.Widgets;

namespace SpeedrunGym.UI.Journal;

internal sealed class SettingsPages(JournalControls controls, Settings settings, OptionPicker picker, ShortcutEditor shortcuts) {
    private readonly List<(RectTransform Parent, Action Draw)> rows = [];
    private readonly Dictionary<ConfigEntryBase, Action> updates = new();
    private JournalArt Art => controls.Art;

    private void Bind(RectTransform parent, Action draw, params ConfigEntryBase[] entries) {
        rows.Add((parent, draw));
        foreach (var entry in entries)
            updates[entry] = updates.TryGetValue(entry, out var current) ? current + draw : draw;
    }

    internal void Refresh() {
        foreach (var (parent, draw) in rows)
            if (parent.gameObject.activeInHierarchy) draw();
    }

    private static (RectTransform Left, RectTransform Right) Columns(RectTransform parent) {
        var row = Row(parent, "Columns", 18, alignment: TextAnchor.UpperLeft);
        var left = Column(row, "Left", 16);
        var right = Column(row, "Right", 16);
        left.Size(0, grow: 1);
        right.Size(0, grow: 1);
        return (left, right);
    }

    internal void Tools(RectTransform parent, PracticeTools tools, Action close) {
        var load = Art.Text(parent, "Load a save to place a dummy.", ink: Gold);
        var (left, right) = Columns(parent);
        var target = controls.Section(left, "Training dummy", "Place a target beside Hornet.");
        var actions = Row(target, "Targets");
        var spawn = Command(actions, "Spawn dummy", () => { close(); tools.Targets.Spawn(); });
        var remove = Command(actions, "Remove all", tools.Targets.DespawnAll);
        Bind(parent, () => {
            bool ready = HeroController.UnsafeInstance;
            load.SetVisible(!ready);
            spawn.interactable = remove.interactable = ready;
        });
        Choice(target, "Contact damage", settings.ContactDamage, ("Off", DummyContactDamage.Off),
            ("Hit effects", DummyContactDamage.EffectOnly), ("Normal damage", DummyContactDamage.Damage));
        Art.Text(target, "Hit effects make Hornet flinch without losing health.", 16, Silver);
        Toggle(target, "Allow knockback", settings.TakeKnockback);
        var craw = controls.Section(left, "Greymoor craw", "Choose when the first craw dives.");
        Choice(craw, "Dive timing", settings.Craw, ("Normal", CrawMode.Normal), ("First flap", CrawMode.Early),
            ("One extra flap", CrawMode.Late1), ("Two extra flaps", CrawMode.Late2));
        var tint = controls.Section(right, "Enemy visibility");
        Toggle(tint, "Tint unhittable enemies", settings.TintEnabled);
        var chip = Box(tint, "Tint");
        chip.Size(height: 38);
        var swatch = chip.Paint(null, settings.TintColor.Value);
        Bind(tint, () => swatch.color = settings.TintColor.Value);
        int channel = 0;
        foreach (string label in new[] { "Red", "Green", "Blue", "Opacity" }) {
            int i = channel++;
            Adjust(tint, label, 0, 100, "%", () => settings.TintColor.Value[i] * 100, amount => {
                var value = settings.TintColor.Value;
                value[i] = amount / 100;
                settings.TintColor.Value = value;
                swatch.color = value;
            });
        }
    }

    internal void Feedback(RectTransform parent, PracticeTools tools) {
        var (left, right) = Columns(parent);
        var cards = controls.Section(left, "Result cards", "World cues stay where you performed the move.");
        Choice(cards, "Position", settings.Placement, ("Top right", ToastPlacement.TopRight),
            ("In world", ToastPlacement.World), ("Both", ToastPlacement.Both));
        var history = Choice(cards, "Corner history", settings.LastThree, ("Last three", true), ("Latest only", false));
        var corner = Preview(false);
        var world = Preview(true);
        Bind(cards, () => {
            bool detailed = settings.Placement.Value != ToastPlacement.World;
            history.SetVisible(detailed);
            corner.Root.parent.gameObject.SetActive(detailed);
            world.Root.parent.gameObject.SetActive(settings.Placement.Value != ToastPlacement.TopRight);
        }, settings.Placement);
        Adjust(cards, "Display time", 1, 10, " s", () => settings.Duration.Value, v => settings.Duration.Value = v);
        Toggle(cards, "Show good attempts", settings.ShowGood);
        Toggle(cards, "Show ungraded attempts", settings.ShowObserved);
        Art.Text(cards, "Hidden results still count in the journal.", 16, Silver);

        var timing = controls.Section(left, "Timing details");
        Toggle(timing, "Show milliseconds", settings.ShowTiming);
        Toggle(timing, "Show frame counts", settings.ShowFrames);
        var pins = controls.Section(left, "Pinned inputs", "Use the star beside a technique or variation.");
        Toggle(pins, "Show inputs", settings.PinEnabled);
        Adjust(pins, "Background opacity", 0, 100, "%", () => settings.BackgroundOpacity.Value,
            v => settings.BackgroundOpacity.Value = v);
        Choice(pins, "Position", settings.PinPosition, ("Top center", StripPosition.TopCenter),
            ("Bottom center", StripPosition.BottomCenter), ("Bottom left", StripPosition.BottomLeft),
            ("Bottom right", StripPosition.BottomRight));
        var all = Row(controls.Section(left, "All techniques"), "Tracking");
        Command(all, "Enable all", () => settings.SetAll(true));
        Command(all, "Disable all", () => settings.SetAll(false));

        Heights(controls.Section(right, "Jump height",
            "Green marks the target. Gold shows your last jump. Blue marks the cloak press."));
        var speed = controls.Section(right, "Speedometer", "Top speed stays until you reset it.");
        Toggle(speed, "Show speedometer", settings.SpeedEnabled);
        Choice(speed, "Measurement", settings.SpeedMode, ("Horizontal", SpeedMeasurement.Horizontal),
            ("Total", SpeedMeasurement.Total));
        Choice(speed, "Position", settings.SpeedPosition, ("Bottom left", SpeedometerPosition.BottomLeft),
            ("Bottom right", SpeedometerPosition.BottomRight));
        Command(speed, "Reset top speed", tools.ResetTop);

        ResultTile Preview(bool compact) {
            var definition = settings.Default;
            var target = definition.Timing.Targets.LastOrDefault();
            var sample = target == null ? (Measurement?)null : new Measurement(target, 100, 6);
            var (message, shortText) = sample is { } value ? definition.Timing.Correction(value) : ("Try again.", "Try again");
            var values = new Measurements(sample);
            var row = Row(cards, "Preview");
            var tile = new ResultTile(row, Art);
            var size = tile.Root.Size();
            if (compact) Bind(cards, Draw);
            else Bind(cards, Draw, settings.ShowTiming, settings.ShowFrames);
            return tile;

            void Draw() {
                if (compact) tile.Glance(Verdict.Almost, shortText, definition.ShortName);
                else tile.Show(Verdict.Almost, definition.Name, message,
                    values.Format(settings.ShowTiming.Value, settings.ShowFrames.Value));
                size.preferredWidth = tile.Root.sizeDelta.x;
                size.preferredHeight = tile.Root.sizeDelta.y;
            }
        }
    }

    private void Heights(RectTransform parent) {
        Choice(parent, "Side", settings.Side, ("Behind Hornet", RulerSide.Behind), ("Facing side", RulerSide.FacingSide),
            ("Left", RulerSide.Left), ("Right", RulerSide.Right));
        Toggle(parent, "Always show lines", settings.AlwaysShowLines);
        Toggle(parent, "Head line", settings.ShowHead);
        Toggle(parent, "Cloak repress", settings.ShowCloak);
        Toggle(parent, "Last attempt", settings.ShowPrevious);
        Toggle(parent, "Regular jumps", settings.GroundGuide);
        Toggle(parent, "Sprint jumps", settings.SprintGuide);
        Toggle(parent, "Neutral pogos", settings.PogoGuide);
        Choice(parent, "Walljumps", settings.WallHeight, ("Off", WallHeightMode.Off), ("Lines only", WallHeightMode.LinesOnly),
            ("Timed jumps", WallHeightMode.WithTiming), ("Every walljump", WallHeightMode.EveryWallJump));
        Choice(parent, "Stepjump gain", settings.StepHeight, ("Off", StepJumpMode.Off), ("Every attempt", StepJumpMode.EveryJump),
            ("Extra height only", StepJumpMode.OnlyStepjump), ("No gain only", StepJumpMode.WarnNonStepjump));
    }

    internal void Bindings(RectTransform parent) {
        var menu = controls.Section(parent, "Journal", "Press F8 by default or use the pause menu.");
        Shortcut(menu, "Open Speedrun Gym Plus", settings.MenuShortcut);
        var pins = controls.Section(parent, "Pinned inputs", "Cycle through enabled techniques and their variations.");
        Shortcut(pins, "Toggle inputs", settings.TogglePin);
        Shortcut(pins, "Next sequence", settings.NextPin);
        var tools = controls.Section(parent, "Practice actions");
        Shortcut(tools, "Spawn training dummy", settings.SpawnShortcut);
        Shortcut(tools, "Remove all dummies", settings.ClearShortcut);
    }

    private Button Command(RectTransform parent, string name, Action click) {
        var button = controls.ActionButton(parent, name, click, out _);
        button.Size(0, 46, 1);
        return button;
    }

    private RectTransform Field(RectTransform parent, string name, float width = 0) {
        var row = Row(parent, name, 12);
        Art.Text(row, name).Size(width, 42, width > 0 ? 0 : 1);
        return row;
    }

    private void Shortcut(RectTransform parent, string name, ConfigEntry<KeyboardShortcut> entry) {
        var row = Field(parent, name);
        Text caption = null!;
        var button = controls.ActionButton(row, "Bind", () => shortcuts.Edit(entry, caption), out caption);
        button.Size(300, 46);
        controls.Symbol(row, "Clear", Motif.Close, () => {
            shortcuts.Cancel();
            entry.Value = KeyboardShortcut.Empty;
            caption.text = ShortcutEditor.Describe(entry.Value);
        }, out _).Size(46, 46);
        Bind(parent, () => caption.text = ShortcutEditor.Describe(entry.Value));
    }

    private void Toggle(RectTransform parent, string label, ConfigEntry<bool> setting) {
        var button = controls.Symbol(Field(parent, label), label, Motif.Empty, () => {
            setting.Value = !setting.Value;
            updates[setting]();
        }, out var tick, true);
        button.Size(46, 42);
        Bind(parent, () => {
            tick.sprite = Art[setting.Value ? Motif.Checked : Motif.Empty];
            tick.color = setting.Value ? Jade : Silver;
        }, setting);
    }

    private RectTransform Choice<T>(RectTransform parent, string name, ConfigEntry<T> setting,
        params (string Label, T Value)[] options) {
        var row = Field(parent, name);
        var choice = controls.ActionButton(row, name, () => picker.Show(name, setting, options, updates[setting]), out var caption);
        choice.Size(235, 44);
        caption.rectTransform.Fill(14, 0, 36);
        caption.alignment = TextAnchor.MiddleLeft;
        Box((RectTransform)choice.transform, "Open").Paint(Art[Motif.Expand], Gold).rectTransform.At(Right, -12, 0, 20, 20);
        Bind(parent, () => {
            foreach (var item in options)
                if (EqualityComparer<T>.Default.Equals(setting.Value, item.Value)) caption.text = item.Label;
        }, setting);
        return row;
    }

    private void Adjust(RectTransform parent, string name, float min, float max, string suffix, Func<float> read, Action<float> set) {
        var row = Field(parent, name, 180);
        var value = Art.Text(row, "", 17, Gold, TextAnchor.MiddleRight);
        value.Size(74, 42);
        var slider = controls.Slider(row, min, max, amount => {
            set(amount);
            value.text = $"{amount:0.#}{suffix}";
        });
        value.transform.SetAsLastSibling();
        Bind(parent, () => {
            float current = read();
            slider.SetValueWithoutNotify(current);
            value.text = $"{current:0.#}{suffix}";
        });
    }
}
