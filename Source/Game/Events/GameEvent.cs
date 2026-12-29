using System;

namespace SpeedrunGym.Game;

/// <summary>
/// An event confirmed by the game. The order of callbacks matters even within one input update.
/// </summary>
/// <param name="Time">
/// Unity game time in seconds when the event occurred.
/// </param>
internal abstract record GameEvent(double Time) {
    /// <summary>
    /// The Unity frame that confirmed the event. Several input updates can share a frame.
    /// </summary>
    internal int Frame { get; init; } = UnityEngine.Time.frameCount;

    internal TimeSpan ElapsedSince(GameEvent start) => GameTime.FromSeconds(Time - start.Time);
}

/// <summary>
/// An input can be confirmed outside the input update, as happens with Sprint and spear windup.
/// </summary>
internal abstract record InputEvent(double Time) : GameEvent(Time) {
    internal TimeSpan? InputDelay { get; init; }

    /// <summary>
    /// Several techniques can wait for the same action. Only the part of the delay
    /// after this technique's opening event counts. Unknown readiness stays ungraded.
    /// </summary>
    internal TimeSpan? DelayAfter(GameEvent start) {
        if (Time < start.Time || InputDelay is not { } delay) return null;
        var elapsed = ElapsedSince(start);
        return delay < elapsed ? delay : elapsed;
    }

    /// <summary>
    /// Counts the frames in <see cref="DelayAfter"/> since <paramref name="start"/>.
    /// Returns <see langword="null"/> if the game never reported when the input was available.
    /// </summary>
    internal int? DelayFramesAfter(GameEvent start) {
        if (Time < start.Time || InputDelayFrames is not { } frames) return null;
        int elapsed = Frame - start.Frame;
        return elapsed < 0 ? null : Math.Min(frames, elapsed);
    }

    /// <summary>
    /// Frames between the first opportunity to act and the press. A press buffered
    /// before that opportunity costs zero frames, even if the action starts later.
    /// </summary>
    internal int? InputDelayFrames {
        get => field is null && InputDelay == TimeSpan.Zero ? 0 : field;
        init;
    }
}

/// <summary>
/// A player action that can be part of a chord. <paramref name="InputTick"/> identifies the
/// InControl update when the game confirmed the action. A buffered press may have occurred earlier.
/// </summary>
internal abstract record GameAction(double Time, ulong InputTick) : InputEvent(Time);

internal enum Direction {
    Left,
    Right,
    Up,
    Down
}
