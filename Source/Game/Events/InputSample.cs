namespace SpeedrunGym.Game;

/// <summary>
/// The game clock and Unity frame at one input edge or change in readiness.
/// </summary>
internal readonly record struct InputSample(double Time) {
    internal int Frame { get; } = UnityEngine.Time.frameCount;
}
