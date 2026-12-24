namespace SpeedrunGym.Attempts;

internal struct ContactSpan {
    internal Tick? Since { get; private set; }

    internal void Observe(Tick now, bool touching) {
        if (touching) Since ??= now;
        else Since = null;
    }

    internal readonly Interval? Duration(Tick now) => now - Since;
}
