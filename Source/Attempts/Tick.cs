namespace SpeedrunGym.Attempts;

internal readonly struct Tick(int frame, double seconds) {
    internal int Frame { get; } = frame;
    internal double Seconds { get; } = seconds;

    internal bool Within(Tick? earlier, double ms) =>
        earlier is { } start && Seconds >= start.Seconds && (this - start).Milliseconds <= ms + 1e-6;

    public static Interval operator -(Tick end, Tick start) =>
        new(end.Frame - start.Frame, (end.Seconds - start.Seconds) * 1000);
}
