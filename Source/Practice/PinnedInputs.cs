using SpeedrunGym.Attempts;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

internal sealed class PinnedInputs {
    private Tick now, last, finished;
    private Mark live, completed;

    internal Sequence? Selected { get; private set; }
    internal Mark Matched => completed != Mark.None ? completed : live;
    internal float Horizontal { get; private set; }

    internal void Select(Sequence? next) {
        if (next == Selected) return;
        Selected = next;
        Clear();
    }

    internal void BeginFrame(Tick time, float horizontal) {
        now = time;
        Horizontal = horizontal;
        if (completed != Mark.None && (!now.Within(finished, 500) || live != Mark.None && now.Frame != finished.Frame))
            completed = Mark.None;
    }

    internal void Confirm(Mark mark, int variant) {
        if (Selected is not { } sequence) return;
        if (variant >= 0 && sequence.Variant != variant) {
            Cancel();
            return;
        }
        if ((sequence.Checkpoints & mark) == 0) return;
        if (mark == Mark.Finish && live == Mark.None && completed != Mark.None && now.Frame == finished.Frame) return;
        if (mark == sequence.Groups[0].Mark && last.Frame != now.Frame) live = Mark.None;
        live |= mark;
        last = now;
        // A slash can finish one reset and start the next on the same frame.
        if (mark == Mark.Finish) {
            completed = live;
            finished = now;
            live = Mark.None;
        }
        else if (finished.Frame != now.Frame) completed = Mark.None;
    }

    internal void Cancel() => live = Mark.None;
    internal void Clear() => completed = live = Mark.None;
}
