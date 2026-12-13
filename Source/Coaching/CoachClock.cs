namespace SpeedrunGym.Coaching;

internal readonly partial struct CoachTime {
    internal static CoachTime Now => new(UnityEngine.Time.frameCount, UnityEngine.Time.timeAsDouble);
}

internal readonly partial struct CoachInterval {
    public override string ToString() => CoachFeedback.FormatInterval(this);
}
