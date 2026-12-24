using SpeedrunGym.Attempts;

namespace SpeedrunGym.Combat;

// Remember the original deadline before a dash or the next swing overwrites the cooldown.
internal struct NailRecovery {
    private double deadline;
    private bool reset;

    internal void Sample(Tick now, float remaining) {
        if (remaining > 0 && float.IsFinite(remaining)) deadline = now.Seconds + remaining;
    }

    internal void ConfirmReset() => reset = true;
    internal readonly bool Confirmed(Tick swing) => reset || swing.Seconds < deadline;
    internal readonly bool TooLate(Tick dash) => !reset && deadline > 0 && dash.Seconds >= deadline;
}
