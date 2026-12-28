using System;
using System.Collections.Generic;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.Movement;
using SpeedrunGym.Tools;
using UnityEngine;
using static SpeedrunGym.Display.Widgets;
using static SpeedrunGym.Sequences.Feedback;

namespace SpeedrunGym.Journal;

internal sealed partial class SettingsPages {
    internal void Feedback(RectTransform parent, PracticeTools tools) {
        Columns(parent, out var left, out var right);
        Cards(controls.Section(left, "Result cards", "World cues stay where you performed the move."));
        var timing = controls.Section(left, "Timing details");
        Toggle(timing, "Show milliseconds", settings.ShowTiming);
        Toggle(timing, "Show frame counts", settings.ShowFrames);
        var pins = controls.Section(left, "Pinned inputs", "Use the star beside a technique or variation.");
        Toggle(pins, "Show inputs", settings.PinEnabled);
        Adjust(pins, "Background opacity", settings.BackgroundOpacity, "%");
        Choice(pins, "Position", settings.PinPosition, new("Top center", StripPosition.TopCenter),
            new("Bottom center", StripPosition.BottomCenter), new("Bottom left", StripPosition.BottomLeft),
            new("Bottom right", StripPosition.BottomRight));
        var all = Row(controls.Section(left, "All techniques"), "Tracking");
        Command(all, "Enable all", () => settings.SetAll(true));
        Command(all, "Disable all", () => settings.SetAll(false));

        Heights(controls.Section(right, "Jump height",
            "Green marks the target. Gold shows your last jump. Blue marks the cloak press."));
        var speed = controls.Section(right, "Speedometer", "Top speed stays until you reset it.");
        Toggle(speed, "Show speedometer", settings.SpeedEnabled);
        Choice(speed, "Measurement", settings.SpeedMode, new("Horizontal", SpeedMeasurement.Horizontal),
            new("Total", SpeedMeasurement.Total));
        Choice(speed, "Position", settings.SpeedPosition, new("Bottom left", SpeedometerPosition.BottomLeft),
            new("Bottom right", SpeedometerPosition.BottomRight));
        Command(speed, "Reset top speed", tools.ResetTop);
    }

    private void Cards(RectTransform cards) {
        Choice(cards, "Position", settings.Placement, new("Top right", ToastPlacement.TopRight),
            new("In world", ToastPlacement.World), new("Both", ToastPlacement.Both));
        var history = Choice(cards, "Corner history", settings.LastThree,
            new("Last three", true), new("Latest only", false));
        var entry = PogoDash.Definition;
        var report = new List<Feedback>(2);
        Append(report, [new Duration("Dash delay", TimeSpan.FromMilliseconds(100), "Repress Sprint sooner.") {
            Frames = 6
        }], TimeSpan.FromMilliseconds(entry.DefaultMarginMs!.Value));
        var sample = new Result(entry, entry.Sequences[0], Grade(report), report);
        var corner = Preview(cards, sample, compact: false);
        var world = Preview(cards, sample, compact: true);
        refresh.Add(() => {
            bool detailed = settings.Placement.Value != ToastPlacement.World;
            history.SetVisible(detailed);
            corner.SetVisible(detailed);
            world.SetVisible(settings.Placement.Value != ToastPlacement.TopRight);
        });
        Adjust(cards, "Display time", settings.Duration, " s");
        Toggle(cards, "Show good attempts", settings.ShowGood);
        Toggle(cards, "Show ungraded attempts", settings.ShowObserved);
        Art.Text(cards, "Hidden results still count in the journal.", 16, Silver);
    }

    private RectTransform Preview(RectTransform parent, Result sample, bool compact) {
        var row = Row(parent, "Preview");
        var tile = new ResultTile(row, Art);
        var size = tile.Root.Size();
        refresh.Add(() => {
            var entry = sample.Technique;
            if (compact)
                tile.Glance(sample.Outcome, ResultText.Compact(sample) ?? entry.ShortName, entry.ShortName);
            else
                tile.Show(sample.Outcome, entry.Name, ResultText.Message(sample),
                    ResultText.Details(sample, settings.ShowTiming.Value, settings.ShowFrames.Value));
            size.preferredWidth = tile.Root.sizeDelta.x;
            size.preferredHeight = tile.Root.sizeDelta.y;
        });
        return row;
    }

    private void Heights(RectTransform parent) {
        Choice(parent, "Side", settings.Side, new("Behind Hornet", RulerSide.Behind),
            new("Facing side", RulerSide.FacingSide), new("Left", RulerSide.Left), new("Right", RulerSide.Right));
        Toggle(parent, "Always show lines", settings.AlwaysShowLines);
        Toggle(parent, "Head line", settings.ShowHead);
        Toggle(parent, "Cloak repress", settings.ShowCloak);
        Toggle(parent, "Last attempt", settings.ShowPrevious);
        Toggle(parent, "Regular jumps", settings.GroundGuide);
        Toggle(parent, "Sprint jumps", settings.SprintGuide);
        Toggle(parent, "Neutral pogos", settings.PogoGuide);
        Choice(parent, "Walljumps", settings.WallHeight, new("Off", WallHeightMode.Off),
            new("Lines only", WallHeightMode.LinesOnly), new("Timed jumps", WallHeightMode.WithTiming),
            new("Every walljump", WallHeightMode.EveryWallJump));
        Choice(parent, "Stepjump gain", settings.StepHeight, new("Off", StepJumpMode.Off),
            new("Every attempt", StepJumpMode.EveryJump), new("Extra height only", StepJumpMode.OnlyStepjump),
            new("No gain only", StepJumpMode.WarnNonStepjump));
    }
}
