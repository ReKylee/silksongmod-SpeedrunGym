using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

internal sealed class PracticeOptions(PinnedInputs progress) {
    private readonly (bool Track, TimingRule Timing)[] selection = new (bool, TimingRule)[Catalog.All.Count];

    internal bool Enabled { get; set; } = true;

    internal void Select(Technique key, bool track, float? inputMs = null, float? landingMs = null) {
        var rule = Catalog.Get(key).Timing.WithMargins(inputMs, landingMs);
        selection[(int)key] = (track, rule);
    }

    internal TimingRule TimingFor(Technique key) => selection[(int)key].Timing;
    internal bool Tracks(Technique key) => Enabled && selection[(int)key].Track;
    internal bool Watches(Technique key) => Enabled && (selection[(int)key].Track || progress.Selected?.Technique == key);
}
