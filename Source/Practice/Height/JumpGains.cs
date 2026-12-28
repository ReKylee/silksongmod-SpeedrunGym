using System;
using System.Collections.Generic;
using SpeedrunGym.Game;
using SpeedrunGym.Movement;
using SpeedrunGym.Techniques;
using SpeedrunGym.Techniques.Movement;

namespace SpeedrunGym.Practice;

/// <summary>
/// A tracked jump and a gain-only listener can finish the same ascent in either order.
/// Deliver the gain with the matching result so the HUD can avoid showing it twice.
/// </summary>
internal sealed class JumpGains(Settings settings) {
    private JumpRise? pending;
    private readonly List<(JumpRise Rise, Result Result)> scores = new(2);

    /// <summary>
    /// Scores for this update are borrowed for the callback. Several techniques can
    /// measure one apex, sometimes from different launches during a Jump repress.
    /// </summary>
    internal event Action<JumpRise, IReadOnlyList<(JumpRise Rise, Result Result)>>? StepGain;

    private bool Enabled => settings.Enabled.Value && settings.ShowObserved.Value &&
        settings.StepHeight.Value != StepJumpMode.Off;

    internal bool Watches(Technique technique) => Enabled &&
        (technique == StepJump.Definition || technique == LazymanJump.Definition);

    internal void Observe(JumpRise rise, Result? grade, Technique technique) {
        if (!Enabled) return;
        if (Watches(technique)) pending = rise;
        if (grade != null) scores.Add((rise, grade));
    }

    /// <summary>
    /// Resolve the notice after all matches for this apex have arrived.
    /// </summary>
    internal void Flush() {
        if (pending == null && scores.Count == 0) return;
        try {
            if (pending is not { } jump || !Enabled) return;
            var mode = jump.AboveFullHeight ? StepJumpMode.OnlyStepjump : StepJumpMode.WarnNonStepjump;
            if (settings.StepHeight.Value == StepJumpMode.EveryJump || settings.StepHeight.Value == mode)
                StepGain?.Invoke(jump, scores);
        } finally {
            Reset();
        }
    }

    internal void Reset() {
        pending = null;
        scores.Clear();
    }
}
