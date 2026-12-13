namespace SpeedrunGym.Coaching;

internal struct StepJumpInputs {
    private CoachTime releasedAt;
    private CoachTime? firstRepressUpdate;
    internal bool Released { get; private set; }
    internal bool Repressed { get; private set; }
    internal bool ReleasedInAnticipation { get; private set; }
    internal bool HoldBroken { get; private set; }
    internal bool HoldUncertain { get; private set; }
    internal CoachInterval? RepressDelay { get; private set; }
    internal CoachInterval? RepressLateness { get; private set; }

    internal void Observe(ButtonEdge edge, bool inAnticipation, CoachTime now) {
        if (Released && !Repressed && now.Frame > releasedAt.Frame) firstRepressUpdate ??= now;
        if (edge == ButtonEdge.Released && Repressed) {
            HoldBroken = true;
        } else if (edge == ButtonEdge.Released && !Released) {
            Released = true;
            ReleasedInAnticipation = inAnticipation;
            releasedAt = now;
        } else if (edge == ButtonEdge.Pressed && Released && !Repressed) {
            Repressed = true;
            RepressDelay = now - releasedAt;
            RepressLateness = firstRepressUpdate is { } first ? now - first : null;
        }
    }

    internal void OnLogicalReset() {
        HoldUncertain = true;
    }
}
