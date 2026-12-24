using System;
using System.Text;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

internal static class Metrics {
    internal static string Label(Metric key) => key switch {
        Metric.HeightAlignment => "Pogo landing",
        Metric.Direction => "Move again",
        Metric.WallJump => "Walljump",
        Metric.SecondSlash => "Second slash",
        Metric.MiddleSlash => "Middle slash",
        Metric.FinalSlash => "Final slash",
        Metric.CastDelay => "Cast",
        Metric.CastDirection => "Movement at cast",
        Metric.WallCling => "Cling",
        Metric.Repress => "Jump repress",
        Metric.WallRise => "Rise",
        Metric.HeightGain => "Gain vs regular jump",
        Metric.CoyoteWindow => "Time off ledge",
        Metric.Coyote => "Past ledge window",
        Metric.LandingOffset => "Cast vs landing",
        Metric.Gap => "Release gap",
        Metric.QueueWait => "Time in queue",
        _ => key.ToString()
    };

    internal static bool Timed(Metric metric) => metric is not
        (Metric.CastDirection or Metric.HeightGain or Metric.WallRise or Metric.Peak or Metric.Distance or Metric.Damage);

    internal static string Correction(Technique technique, Metric metric) => (technique, metric) switch {
        (_, Metric.Pogo) => "Press Down and Attack sooner.",
        (Technique.PogoDash, Metric.Dash) => "Repress Sprint as the pogo ends.",
        (Technique.DashAttackDash, _) => "Release and repress Sprint sooner.",
        (Technique.TransitionDash, _) => "Press Dash sooner as the room opens.",
        (_, Metric.Dash) => "Dash sooner.",
        (_, Metric.MiddleSlash) => "Slash sooner after the first dash.",
        (_, Metric.FinalSlash) => "Slash sooner after the air dash.",
        (_, Metric.CastDelay) => "Cast sooner.",
        (_, Metric.Repress) => "Repress Jump sooner.",
        _ => "Attack sooner after the dash."
    };

    internal static string? Format(in Result result, bool timing, bool frames) {
        StringBuilder? text = null;
        for (int i = 0; i < Measurements.Capacity; i++) {
            if (result.Measurements[i] is not { } sample || !timing && Timed(sample.Metric)) continue;
            text ??= new StringBuilder();
            if (text.Length != 0) text.AppendLine();
            text.Append(Label(sample.Metric)).Append("  ");
            string value = sample.Metric switch {
                Metric.CastDirection => sample.Value == 0 ? "Neutral" : "Move held",
                Metric.Damage => $"{sample.Value:0}",
                Metric.HeightGain => $"{sample.Value:+0.000;-0.000;0.000} units",
                Metric.Peak or Metric.Distance or Metric.WallRise => $"{sample.Value:0.00} units",
                Metric.LandingOffset or Metric.HeightAlignment or Metric.WallJump => $"{sample.Value:+0;-0;0} ms",
                Metric.Gap or Metric.Duration or Metric.QueueWait or Metric.CoyoteWindow => $"{sample.Value:0} ms",
                _ => sample.Value switch {
                    0 => "0 ms  First opportunity",
                    > 0 and < .5 => "<1 ms",
                    _ => $"{sample.Value:+0;-0;0} ms"
                }
            };
            text.Append(value);
            if (frames && sample.Frames is { } count)
                text.Append(" (").Append(count).Append(Math.Abs(count) == 1 ? " frame)" : " frames)");
        }
        if (text is null) return result.Detail;
        if (!string.IsNullOrEmpty(result.Detail)) text.AppendLine().Append(result.Detail);
        return text.ToString();
    }
}
