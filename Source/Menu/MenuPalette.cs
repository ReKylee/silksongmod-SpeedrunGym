using SpeedrunGym.Coaching;
using UnityEngine;

namespace SpeedrunGym.Source.Menu;

internal static class MenuPalette {
    internal static readonly Color Surface = new(0.067f, 0.079f, 0.121f);
    internal static readonly Color Control = new(0.12f, 0.14f, 0.19f, 0.62f);
    internal static readonly Color Border = new(0.245f, 0.263f, 0.278f);
    internal static readonly Color Text = new(0.953f, 0.925f, 0.875f);
    internal static readonly Color Muted = new(0.710f, 0.725f, 0.725f);
    internal static readonly Color Accent = new(0.894f, 0.776f, 0.604f);
    internal static readonly Color Selected = new(1f, .83f, .73f, .76f);
    internal static readonly Color Good = new(0.549f, 0.784f, 0.682f);
    internal static readonly Color Almost = new(0.894f, 0.733f, 0.463f);
    internal static readonly Color Missed = new(0.898f, 0.545f, 0.518f);
    internal static readonly Color Observed = new(0.624f, 0.745f, 0.863f);

    internal static Color Outcome(CoachVerdict verdict) => verdict switch {
        CoachVerdict.Good => Good,
        CoachVerdict.Almost => Almost,
        CoachVerdict.Missed => Missed,
        CoachVerdict.Interrupted => new(.69f, .64f, .75f),
        _ => Observed,
    };
}
