using SpeedrunGym.Attempts;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

// Each bit represents a confirmed action group. Later inputs cannot fill gaps in a sequence.
internal sealed class PinnedInputs {
    private Tick last;
    private bool Finished => (Matched & Mark.Finish) != 0;

    internal Sequence? Selected { get; private set; }
    internal Mark Matched { get; private set; }

    internal void Select(Sequence? next) {
        if (next == Selected) return;
        Selected = next;
        Clear();
    }

    internal void Confirm(Tick now, Technique technique, Mark mark, int variant) {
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

    internal void Expire(Tick now, bool sprinting) {
        if (Matched == Mark.None || now.Within(last, Finished ? 500 : 800)) return;
        if (Matched == Mark.Sprint && sprinting) return;
        Clear();
    }

    internal void Clear() => Matched = Mark.None;
}
