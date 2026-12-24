using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Combat;

// Retain the recovery deadline before the second attack overwrites it.
internal struct NailRecovery {
    private const int Lifetime = 1500;
    private Pending<bool> openingSwing;
    private double recoveryEnd;
    private bool reset;

    internal FollowUp Swing;
    internal readonly bool StartedInAir => openingSwing.Value;
    internal readonly bool TooLate => !reset && recoveryEnd > 0 && Swing.Start is { } dash && dash.Seconds >= recoveryEnd;

    internal void Start(Tick now, bool airborne) {
        Clear();
        openingSwing.Set(now, airborne);
    }

    internal void Sample(Tick now, float remaining) {
        if (openingSwing.Active && !Swing.Active && remaining > 0 && float.IsFinite(remaining))
            recoveryEnd = now.Seconds + remaining;
    }

    internal bool AirDash(Tick now, float before, bool queued) {
        if (Swing.Active) {
            if (queued) Swing.ConfirmRequest();
            return false;
        }

        if (!openingSwing.Recent(now, Lifetime)) return false;
        Sample(now, before);
        Swing.Begin(Control.Attack, now, Lifetime, queued: queued);
        return true;
    }

    internal void CooldownReset(Tick now, float before) {
        if (AirDash(now, before, false) || Swing.Active) reset = true;
    }

    internal readonly bool Confirmed(Tick swing) =>
        Swing.Start is { } dash && swing.Seconds >= dash.Seconds && (reset || swing.Seconds < recoveryEnd);

    internal bool Expired(Tick now) =>
        Swing.Active ? Swing.Expired(now) : openingSwing.Active && !openingSwing.Recent(now, Lifetime);

    internal readonly bool Open => openingSwing.Active && !Swing.Active;

    internal void Clear() => this = default;
}
