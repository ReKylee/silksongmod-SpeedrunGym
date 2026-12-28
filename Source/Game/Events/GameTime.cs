using System;

namespace SpeedrunGym.Game;

/// <summary>
/// Converts between Unity's clock in seconds and the intervals used to score attempts.
/// Mono rounds TimeSpan.FromSeconds to whole milliseconds and can shorten a deadline
/// by one floating-point step when reading TimeSpan.TotalSeconds.
/// </summary>
internal static class GameTime {
    internal static TimeSpan FromSeconds(double seconds) =>
        TimeSpan.FromTicks((long)Math.Round(seconds * TimeSpan.TicksPerSecond));

    internal static TimeSpan? Margin(float? milliseconds) =>
        milliseconds is { } ms ? FromSeconds(ms / 1000d) : null;

    extension(TimeSpan window) {
        internal double DeadlineAfter(double start) => start + window.Ticks / (double)TimeSpan.TicksPerSecond;
    }
}
