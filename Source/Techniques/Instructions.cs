using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Techniques;

[Flags]
internal enum Mark : ulong {
    None = 0,
    Sprint = 1UL << 0,
    Jump = 1UL << 1,
    ReleaseDash = 1UL << 2,
    Dash = 1UL << 3,
    Attack = 1UL << 4,
    DownAttack = 1UL << 5,
    Contact = 1UL << 6,
    Landing = 1UL << 7,
    Move = 1UL << 8,
    ReleaseMove = 1UL << 9,
    ReleaseJump = 1UL << 10,
    Cling = 1UL << 11,
    Gate = 1UL << 12,
    Clawline = 1UL << 13,
    SprintAttack = 1UL << 14,
    CancelDash = 1UL << 15,
    MiddlePair = 1UL << 16,
    AirDash = 1UL << 17,
    Cast = 1UL << 18,
    Turn = 1UL << 19,
    Effect = 1UL << 20,
    DoubleJump = 1UL << 21,
    Burst = 1UL << 22,
    Ready = 1UL << 23,
    Buffer = 1UL << 24,
    Direction = 1UL << 25,
    Finish = 1UL << 26,
}

internal enum Gesture { Press, Hold, Release, Short, Tap, Buffer, BufferHold, Turn }

internal readonly struct Prompt(Control? key, Gesture gesture, string note = "", bool together = false) {
    internal Control? Key { get; } = key;
    internal bool Together { get; } = together;
    internal string Label { get; } = key switch {
        null => note,
        Control.Dash => "Sprint",
        Control.Cast => "Bind",
        Control.QuickCast => "Skill",
        Control.Harpoon => "Clawline",
        _ => key.ToString()!
    };
    internal string Cue { get; } = key == null ? "" : (gesture switch {
        Gesture.Hold => "hold ",
        Gesture.Release => "release ",
        Gesture.Short => "short ",
        Gesture.Tap => "tap ",
        Gesture.Buffer => "buffer ",
        Gesture.BufferHold => "buffer and hold ",
        Gesture.Turn => "turn ",
        _ => ""
    } + note).TrimEnd();

    internal Prompt Joined() => new(Key, gesture, note, true);
}

internal readonly struct Group(Mark mark, Prompt[] prompts, Step? step = null) {
    internal Mark Mark { get; } = mark;
    internal ReadOnlySpan<Prompt> Prompts => prompts;
    internal Step? Step { get; } = step;

    // Listen for a game action only when the declaration gives this prompt a step.
    internal Group On(Mark actions, Metric? metric = null) => new(Mark, prompts, new Step(actions, Mark, metric));
}

internal sealed class Sequence {
    internal Technique Technique { get; }
    internal string Id { get; }
    internal string Label { get; }
    internal string PinnedTitle { get; }
    internal IReadOnlyList<Group> Groups { get; }
    internal Mark Checkpoints { get; }
    internal int Variant { get; }
    internal bool UsesMovement { get; }
    internal Step[] Steps { get; }

    internal Sequence(Technique entry, int variant, string id, string label, Group[] groups) {
        Technique = entry;
        Variant = variant;
        Id = id.Length == 0 ? entry.Id : $"{entry.Id}/{id}";
        Label = label;
        PinnedTitle = label.Length == 0 ? entry.ShortName : $"{entry.ShortName} ({label})";
        Groups = Array.AsReadOnly(groups);
        Checkpoints = Mark.Finish;
        List<Step>? steps = null;
        foreach (var group in groups) {
            if (group.Step is { } step) (steps ??= []).Add(step);
            Checkpoints |= group.Mark;
            foreach (var prompt in group.Prompts)
                if (prompt.Key == Control.Move) UsesMovement = true;
        }
        Steps = steps?.ToArray() ?? [];
    }
}

internal static class Instructions {
    internal static Prompt Press(Control key, string hint = "") => new(key, Gesture.Press, hint);
    internal static Prompt Hold(Control key, string hint = "") => new(key, Gesture.Hold, hint);
    internal static Prompt Release(Control key, string hint = "") => new(key, Gesture.Release, hint);
    internal static Prompt Buffer(Control key, string hint = "") => new(key, Gesture.Buffer, hint);
    internal static Prompt Cue(string text) => new(null, Gesture.Press, text);
    internal static Prompt Turn => new(Control.Move, Gesture.Turn);
    internal static Prompt ShortJump => new(Control.Jump, Gesture.Short);
    internal static Group At(Mark mark, params Prompt[] prompts) => new(mark, prompts);
    internal static Group Together(Mark mark, Prompt a, Prompt b) => new(mark, [a, b.Joined()]);
    internal static readonly Group Jump = At(Mark.Jump, Press(Control.Jump));
    internal static readonly Group Dash = At(Mark.Dash, Press(Control.Dash));
    internal static readonly Group Sprint = At(Mark.Sprint, Hold(Control.Dash));
    internal static readonly Group ReleaseSprint = At(Mark.ReleaseDash, Release(Control.Dash));
    internal static readonly Group Hit = At(Mark.Contact, Cue("hit"));
    internal static readonly Group Clawline = At(Mark.Clawline, Press(Control.Harpoon));
    internal static readonly Group Pogo = Together(Mark.DownAttack, Press(Control.Down), Press(Control.Attack));
    internal static readonly Group Slash = At(Mark.Attack, Press(Control.Attack));
    internal static readonly Group DownDash = Together(Mark.Dash, Press(Control.Down), Press(Control.Dash));
    internal static readonly Group EndSlash = At(Mark.Finish, Press(Control.Attack));
    internal static readonly Group EndDash = At(Mark.Finish, Press(Control.Dash));
    internal static readonly Group Cast = At(Mark.Cast, Press(Control.QuickCast));
    internal static readonly Group[] SprintAttack = [Sprint, At(Mark.SprintAttack, Press(Control.Attack))];
    internal static readonly Group[] DashCancel = [ReleaseSprint, At(Mark.CancelDash, new Prompt(Control.Dash, Gesture.Tap))];
    internal static readonly Group[] StepStart = [Dash, ReleaseSprint];
    internal static readonly Group[] PogoThrough = [Jump, Pogo, Hit];
    internal static readonly Group[] DoubleJump = [Jump, At(Mark.ReleaseJump, Release(Control.Jump)), At(Mark.DoubleJump, Press(Control.Jump, "near target"))];

    internal static (string Id, string Label, Group[] Groups) Line(params Group[] groups) => ("", "", groups);
    internal static (string Id, string Label, Group[] Groups) Variant(string id, string name, params Group[] groups) => (id, name, groups);
}
