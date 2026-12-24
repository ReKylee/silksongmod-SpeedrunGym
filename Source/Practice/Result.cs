namespace SpeedrunGym.Practice;

internal enum Verdict { Good, Almost, Missed, Observed }

internal readonly struct Result(Technique technique, Verdict verdict, string message,
    Measurements measurements, string? compact) {
    internal Technique Technique { get; } = technique;
    internal Verdict Verdict { get; } = verdict;
    internal string Message { get; } = message;
    internal Measurements Measurements { get; } = measurements;
    internal string? Compact { get; } = compact;
}
