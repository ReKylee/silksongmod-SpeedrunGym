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
}
