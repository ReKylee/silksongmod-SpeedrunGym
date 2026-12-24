namespace SpeedrunGym.Practice;

internal enum MetricFormat {
	Delay,
	Duration,
	Offset,
	Units,
	Gain,
	Count
}

internal sealed class Metric(
	string label,
	MetricFormat format = MetricFormat.Delay,
	double minimumScale = 0,
	string? zeroLabel = null) {
	internal Metric(string label, string zero, string one) : this(label, MetricFormat.Count, 1, zero) {
		OneLabel = one;
	}

	internal string Label => label;
	internal double MinimumScale => minimumScale;
	internal bool Signed => format is MetricFormat.Offset or MetricFormat.Gain;
	internal bool Timed => format is MetricFormat.Delay or MetricFormat.Duration or MetricFormat.Offset;
	internal string Unit => Timed ? " ms" : format is MetricFormat.Units or MetricFormat.Gain ? " units" : "";
	internal string ZeroLabel => zeroLabel ?? "0";
	internal string? OneLabel { get; }

	internal string Format(double value) => format switch {
		MetricFormat.Count when OneLabel != null      => value == 0 ? ZeroLabel : OneLabel,
		MetricFormat.Count                            => $"{value:0}",
		MetricFormat.Gain                             => $"{value:+0.000;-0.000;0.000}{Unit}",
		MetricFormat.Units                            => $"{value:0.00}{Unit}",
		MetricFormat.Duration                         => $"{value:0}{Unit}",
		MetricFormat.Delay when value == 0            => "0 ms  First opportunity",
		MetricFormat.Delay when value is > 0 and < .5 => "<1 ms",
		_                                             => $"{value:+0;-0;0}{Unit}"
	};
}
