using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Combat;

// Measure the swing from the first available frame after this dash.
internal struct DashSlash {
    private ActionWindow attack;
    private bool facingRight;

    internal readonly bool Active => attack.Active;
    internal readonly Watch Waiting => attack.Waiting;
    internal readonly bool Expired(Tick now) => attack.Expired(now);

    internal void Begin(in DashObservation dash, bool available = false, int timeoutMs = 1200) {
        facingRight = dash.FacingRight;
        attack.Begin(QueuedAction.Attack, dash.Time, new(available, dash.AttackQueued), timeoutMs);
    }

    internal void Observe(in ActionObservation observation) => attack.Observe(observation);

    internal bool TryFinish(in AttackObservation swing, out Interval? delay, out bool turned) {
        delay = attack.Delay(swing.Time);
        turned = swing.FacingRight != facingRight;
        bool matched = Active && !Expired(swing.Time) && swing.Direction == Swing.Side;
        this = default;
        return matched;
    }
}
