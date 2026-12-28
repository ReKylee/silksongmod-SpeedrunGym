using System;
using SpeedrunGym.Game;

namespace SpeedrunGym.Sequences;

internal static class Conditions {
    extension(GameEvent action) {
        /// <summary>
        /// Checks an inclusive time window anchored to <paramref name="after"/>.
        /// Reuse the same anchor when several actions share one deadline.
        /// </summary>
        internal bool Within(TimeSpan window, GameEvent after) =>
            action.Time >= after.Time && action.Time <= window.DeadlineAfter(after.Time);
    }

    extension(InputEvent action) {
        /// <summary>
        /// Allow time spent waiting for the game to return control. If readiness
        /// was unavailable, use the full interval for recognition only.
        /// </summary>
        internal bool RespondedWithin(TimeSpan window, GameEvent after) =>
            action.Time >= after.Time && (action.DelayAfter(after) ?? action.ElapsedSince(after)) <= window;
    }
}
