using SpeedrunGym.Attempts;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

// Detectors own unfinished sequences. Only completed inputs have a display timeout.
internal sealed class PinnedInputs {
    private Tick now, last;
    private bool Finished => (Matched & Mark.Finish) != 0;

    internal Sequence? Selected { get; private set; }
    internal Mark Matched { get; private set; }
    internal float Horizontal { get; private set; }

    internal void Select(Sequence? next) {
        if (next == Selected) return;
        Selected = next;
        Clear();
    }

    internal void BeginFrame(Tick time, float horizontal) {
        now = time;
        Horizontal = horizontal;
        if (Finished && !time.Within(last, 500)) Clear();
    }

    internal void Confirm(Technique technique, Mark mark, int variant = -1) {
        if (Selected is not { } sequence || sequence.Technique != technique) return;
        // A finishing slash can open the next reset in the very same callback.
        if (Finished && last.Frame == now.Frame) return;
        if (variant >= 0 && sequence.Variant != variant) {
            Clear();
            return;
        }
        if ((sequence.Checkpoints & mark) == 0) return;
        if (Finished || mark == sequence.Groups[0].Mark && last.Frame != now.Frame) Clear();
        Matched |= mark;
        last = now;
    }

    internal void Cancel(Technique technique) {
        if (!Finished && Selected?.Technique == technique) Clear();
    }

    internal void Clear() => Matched = Mark.None;
}
