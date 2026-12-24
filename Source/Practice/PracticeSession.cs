using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

internal readonly struct DisplayOptions(bool timing, bool frames, bool good, bool observed) {
    internal bool Timing { get; } = timing;
    internal bool Frames { get; } = frames;
    internal bool Good { get; } = good;
    internal bool Observed { get; } = observed;
}

internal sealed class PracticeSession(GameCapabilities capabilities) {
    private readonly (bool Track, float? Margin)[] selection = new (bool, float?)[Catalog.All.Count];
    private bool showProgress;
    private Tick now;

    internal DisplayOptions Display { get; set; }
    private readonly PinnedInputs pin = new();
    private readonly AttemptHistory?[] histories = new AttemptHistory[Catalog.All.Count];
    private readonly string?[] hints = new string[Catalog.All.Count];

    internal GameCapabilities Capabilities => capabilities;
    internal Sequence? Pinned => pin.Selected;
    internal Mark Matched => pin.Matched;
    internal float Horizontal { get; private set; }
    internal AttemptHistory this[Technique key] => histories[(int)key] ??= new AttemptHistory();
    internal event Action<Result>? ResultReady;
    internal event Action<string, string>? NoticeReady;

    internal void Select(Technique key, bool track, float? margin) => selection[(int)key] = (track, margin);
    internal bool Tracks(Technique key) => selection[(int)key].Track;
    internal bool Watches(Technique key) => Tracks(key) || showProgress && Pinned?.Technique == key;

    internal void Pin(Sequence? selection, bool enabled) {
        showProgress = enabled;
        pin.Select(selection);
        if (!enabled) pin.Clear();
    }

    internal void BeginFrame(Tick time, float horizontal) {
        now = time;
        Horizontal = horizontal;
    }

    internal void Confirm(Technique t, Mark mark, int variant = -1) {
        if (showProgress) pin.Confirm(now, t, mark, variant);
    }

    internal void Cancel(Technique t) => pin.Cancel(t);
    internal void ExpirePin(bool sprinting) => pin.Expire(now, sprinting);
    internal void ClearProgress() => pin.Clear();

    internal string? LastHint(Technique key) => hints[(int)key];
    internal void Hint(Technique t, string? hint) {
        if (hint == null || Tracks(t)) hints[(int)t] = hint;
    }

    internal void Notice(string title, string message) {
        if (Display.Observed) NoticeReady?.Invoke(title, message);
    }

    internal float Margin(Technique key) => selection[(int)key].Margin ?? 0;
    internal float LandingMargin { get; set; }
    internal float? MarginFor(Technique key, Metric metric) => metric switch {
        Metric.HeightAlignment => LandingMargin,
        Metric.Repress when key is Technique.WallCling or Technique.WallJump => null,
        Metric.WallCling when key != Technique.WallCling => null,
        Metric.Direction or Metric.Jump or Metric.WallJump or Metric.Pogo or Metric.Dash or Metric.Slash
            or Metric.SecondSlash or Metric.MiddleSlash or Metric.FinalSlash or Metric.CastDelay
            or Metric.WallCling or Metric.Repress => selection[(int)key].Margin,
        _ => null
    };

    internal Verdict Grade(Technique t, Interval delay) =>
        Interval.WithinMargin(delay.Milliseconds, Margin(t)) ? Verdict.Good : Verdict.Almost;

    internal string? Details(in Result result, bool journal = false) =>
        Metrics.Format(result, journal || Display.Timing, Display.Frames);

    internal void Timing(Technique t, string success, Measure? first, Measure? second = null, string? compact = null) {
        if (!Tracks(t)) return;
        var values = new Measurements(first, second);
        bool pair = t is Technique.PogoDash or Technique.TripleHit;
        if (first is not { } slow || pair && !second.HasValue) {
            Report(t, Verdict.Observed, success, values, compact: compact);
            return;
        }
        if (second is { } other && MarginFor(t, other.Metric).HasValue && other.Value > slow.Value) slow = other;
        bool good = Interval.WithinMargin(slow.Value, Margin(t));
        Report(t, good ? Verdict.Good : Verdict.Almost, good ? success : Metrics.Correction(t, slow.Metric),
            values, compact: good ? compact : Metrics.Label(slow.Metric) + " late");
    }

    internal void RecordOnly(Technique t, Verdict verdict, string message, Measurements measurements = default) {
        if (Tracks(t)) Record(new Result(t, verdict, message, measurements, null, null));
    }

    internal void Report(Technique t, Verdict verdict, string message, Measurements measurements = default,
        string? detail = null, string? compact = null) {
        if (!Tracks(t)) return;
        var result = new Result(t, verdict, message, measurements, detail, compact);
        Record(result);
        if (verdict == Verdict.Good && !Display.Good ||
            verdict == Verdict.Observed && !Display.Observed) return;
        ResultReady?.Invoke(result);
    }

    private void Record(in Result result) {
        hints[(int)result.Technique] = null;
        this[result.Technique].Append(result);
    }
}
