using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace SpeedrunGym.Coaching;

internal enum TechniqueCategory { Movement, Combat, InputTiming }

internal sealed class TechniqueDefinition {
    internal string Id { get; }
    internal string Name { get; }
    internal TechniqueCategory Category { get; }
    internal string InputSequence { get; }
    internal string Description { get; }
    internal string Target { get; }
    internal string SourceLabel { get; }
    internal string SourceUrl { get; }
    internal bool HasTiming { get; }
    internal float DefaultMarginMs { get; }
    internal ConfigEntry<bool> Enabled { get; private set; } = null!;
    internal ConfigEntry<float> MarginMs { get; private set; } = null!;
    internal AttemptHistory History { get; } = new();

    internal TechniqueDefinition(string id, string name, TechniqueCategory category, string sequence,
        string description, string target, bool hasTiming, float marginMs, string sourceLabel, string sourceUrl) {
        Id = id;
        Name = name;
        Category = category;
        InputSequence = sequence;
        Description = description;
        Target = target;
        HasTiming = hasTiming;
        DefaultMarginMs = marginMs;
        SourceLabel = sourceLabel;
        SourceUrl = sourceUrl;
    }

    internal void Bind(ConfigFile config) {
        string section = "Technique - " + Name;
        Enabled = config.Bind(section, "Enabled", Id == "pogo-dash", Description);
        MarginMs = config.Bind(section, "Practice margin in ms", DefaultMarginMs,
            new ConfigDescription("Extra timing allowance for this drill. The target comes from the observed game event; this allowance is a practice setting, not a game buffer or published record.",
                new AcceptableValueRange<float>(0f, 250f)));
        History.Clear();
    }
}

internal static class TechniqueCatalog {
    private const string Community = "https://github.com/Noslepivy/The-Silksong-Speedrunning-Mega-Thread/blob/main/content/tech/";
    private const string Original = "https://github.com/jakobhellermann/silksongmod-SpeedrunGym";
    private const string Native = "https://github.com/jakobhellermann/hk-fsms";

    // The guides specify action order and buffering, not universal millisecond thresholds.
    // One or two 60 Hz frames are starting practice allowances, independently adjustable.
    private const float OneFrame = 1000f / 60f;
    private const float TwoFrames = 2000f / 60f;

    private static readonly TechniqueDefinition[] definitions = [
        Movement("neutral-pogo", "Neutral pogo",
            "{Jump} > {Down} + {Attack} > release {Move} > land > {Move} + {Jump}",
            "Use a short jump. Land without horizontal input, then move and jump again.",
            "Pogo ends at landing; move and jump on their first allowed update.", true, OneFrame, "neutral-pogos--pogo-nils--pogo-lag-canceling"),
        Movement("jump-dash", "Jump dash",
            "{Jump} + {Dash} > land > repeat",
            "Use a low air dash so landing refreshes the next dash.",
            "Jump and dash together, or dash on the first allowed update.", true, OneFrame, "jump-dashing"),
        Movement("pogo-dash", "Pogo dash",
            "hold {Dash} > {Jump} > release {Dash} > {Down} + {Attack} > {Dash}",
            "Buffer each transition. Release Sprint only for the pogo.",
            "No added delay after the down attack or next dash becomes available.", true, TwoFrames, "pogo-dashing--dive-dashing--wave-dashing"),
        Movement("coyote-jump", "Coyote jump",
            "near a ledge: {Dash} > buffer {Jump} > leave the ledge",
            "Queue Jump during the dash to launch beyond the ledge.",
            "An airborne ground jump inside the native grace window. Distance depends on the ledge.", false, OneFrame, "coyote-jumps"),
        Movement("lazyman-jump", "Lazyman jump",
            "{Dash} > release {Dash} > buffer and hold {Jump}",
            "Hold the buffered jump through the peck animation for extra height.",
            "Hold through anticipation. The guide reports roughly 0.3 extra units, not a fixed height.", false, OneFrame, "stepjumps--lazyman-jumps"),
        Movement("stepjump", "Stepjump",
            "{Dash} > release {Dash} > buffer {Jump} > release during peck > hold {Jump}",
            "Release Jump during anticipation, then repress and hold it.",
            "Repress on the next input update. Roughly 0.6 extra units depends on execution and FPS.", true, OneFrame, "stepjumps--lazyman-jumps"),
        new("walljump", "Queued walljump", TechniqueCategory.Movement,
            "toward wall: {Move} > buffer {Jump} before contact",
            "Queue the jump as the wall enters reach while holding a direction.",
            "First native walljump opportunity; accepted queue time is excluded.", true, OneFrame,
            "Original SpeedrunGym checks", Original),
        new("vault", "Dash vault", TechniqueCategory.Movement,
            "approach low ledge > {Dash}",
            "Let the dash lift Hornet over a low ledge.",
            "Feet clear the measured ledge top. There is no fixed timing target.", false, OneFrame,
            "Native vault checks", Native),
        Movement("dash-bind", "Dash bind",
            "in air: {Dash} > hold {Cast}",
            "Bind after an air dash to keep horizontal movement.",
            "Confirm the bind after the dash; gap-specific distance is not graded.", false, TwoFrames, "dash-bind-stalling"),
        Movement("down-dash-glide", "Down dash glide",
            "{Jump} > {Down} + {Attack} > hit > {Down} + {Dash}",
            "Down dash after a pogo hit to carry movement near the floor.",
            "A confirmed pogo hit followed by a native downward dash.", false, TwoFrames, "down-dash-glide-ddg"),
        Movement("clawline-dash", "Clawline dash",
            "{Harpoon} > {Dash}",
            "Follow Clawline with a dash as control returns.",
            "First allowed dash after Clawline.", true, TwoFrames, "clawline-pogo-dashing"),
        Movement("pogo-dash-through", "Pogo dash through",
            "{Jump} > {Down} + {Attack} > hit > {Dash}",
            "Use the protection from a pogo hit to dash through an enemy.",
            "Dash while native pogo protection remains active.", false, OneFrame, "pogo--clawline-dashing-through-enemies"),
        Movement("dash-attack-dash", "Dash attack dashing",
            "hold {Dash} > {Attack} > release {Dash} > brief pause > {Dash}",
            "Chain a dash attack into the next dash.",
            "First allowed dash after the attack. Native recovery is excluded.", true, TwoFrames, "dash-attack-dashing"),
        Movement("brew-movement", "Brew movement",
            "{Dash} > {Jump} > near transition: Brew > {Dash}",
            "Use Flea Brew during downtime or just before a transition.",
            "Confirm the brew completed in the air. Transition savings are not inferred.", false, TwoFrames, "flea-brew--trans-brews"),
        Combat("needle-reset", "Needle dash reset",
            "{Jump} > {Attack} > {Dash} > {Attack}",
            "Dash between needle attacks to reset the attack cooldown.",
            "Native cooldown reset, then the first allowed needle attack. Crest and brew recovery are observed live.", true, TwoFrames, "nail-dash-resets"),
        Combat("pogo-dash-slash", "Pogo dash slash",
            "{Jump} > {Down} + {Attack} > {Dash} > turn + {Attack}",
            "Pass through the target after a pogo, then turn back and attack.",
            "First allowed needle attack after the dash.", true, TwoFrames, "pogo-dash-slash"),
        Combat("clawline-combo", "Clawline combo",
            "{Harpoon} > {Down} + {Dash} > {Attack}",
            "Follow Clawline with a downward dash and needle attack.",
            "First allowed needle attack after the down dash.", true, TwoFrames, "clawline-combos"),
        Combat("spear-cancel", "Silkspear execution",
            "release {Up} and {Down} > {QuickCast}",
            "Cast Silkspear with clear vertical input and enough silk.",
            "Confirm an executed spear. A shorter animation needs separate evidence.", false, TwoFrames, "spear-combat"),
        Combat("landing-spear", "Landing spear",
            "{Jump} > land + {QuickCast}",
            "Cast Silkspear as Hornet lands.",
            "Confirm a landing cast. No published fixed timing window.", false, OneFrame, "landing-spears"),
        Combat("turnaround-spear", "Turnaround spear",
            "face away > turn {Move} > {QuickCast}",
            "Cast during the turn toward the target.",
            "Confirm a cast during the turn. Animation savings remain ungraded.", false, OneFrame, "turn-around-spears"),
        Combat("wall-spear", "Wall-cancel spear",
            "enemy before wall > {QuickCast}",
            "Hit the enemy and the wall behind it with the same spear.",
            "Confirm target damage and the native wall return.", false, TwoFrames, "wall-cancel-spears"),
        Combat("dash-attack-spear", "Dash attack spear",
            "hold {Dash} > {Attack} > release {Up}/{Down} > {QuickCast}",
            "Buffer Silkspear after the dash attack without vertical input.",
            "Confirm the follow-up cast. Spacing changes the result.", false, TwoFrames, "dash-attack-spear"),
        Combat("pogo-spear", "Pogo spear",
            "{Down} + {Attack} > hit > release {Down} > {QuickCast}",
            "Cast Silkspear just after a pogo hit.",
            "Confirm the follow-up cast with vertical input released.", false, TwoFrames, "pogo-spears"),
        Circlet("sawtooth-float", "Float circlet",
            "in air: hold {Jump} to open the cloak near target",
            "Open the cloak with Circlet equipped. An available double jump may trigger first.",
            "The circlet effect deals health damage."),
        Circlet("sawtooth-double-jump", "Double jump circlet",
            "{Jump} > release {Jump} > {Jump} near target",
            "Trigger Circlet with a double jump near the target.",
            "The double-jump circlet deals health damage."),
        Circlet("sawtooth-pogo", "Circlet pogo cancel",
            "{Jump} > cloak or double jump > {Down} + {Attack}",
            "Combine a circlet strike and a pogo on the same target.",
            "Both attacks deal damage to the same target."),
        Combat("sawtooth-turnaround", "Circlet turnaround",
            "face away > {Jump} > cloak > turn + {Attack}",
            "Hit with both circlet sides and the needle. The extra hit was patched in 1.0.28891.",
            "On supported versions, both sides and the needle damage one target.", false, OneFrame, "sawtooth-turn-arounds"),
        Circlet("sawtooth-retrigger", "Circlet retrigger",
            "cloak strike > release {Jump} > slash ends > hold {Jump}",
            "Open the cloak again once the previous slash has ended.",
            "A new circlet effect activates and deals damage."),
        new("sprint-height", "Sprint jump height", TechniqueCategory.InputTiming,
            "hold {Dash} > hold {Jump} > finish the native jump extension",
            "Keep Jump held through the full sprint-jump extension.",
            "Compare height with a matching full-hold jump; the apex alone does not prove a full jump.", false, TwoFrames,
            "Native jump extension and original readout", Original),
        new("jump-repress", "Air jump repress", TechniqueCategory.InputTiming,
            "in air: release {Jump} > hold {Jump}",
            "Repress Jump promptly for the next available air action.",
            "Next input update after release. The available action depends on equipment.", true, OneFrame,
            "Original SpeedrunGym readout", Original),
        Combat("silk-capacity", "Silk capacity",
            "spend silk with {QuickCast} > {Attack} to refill",
            "Watch for needle hits while the silk spool is full.",
            "A full spool is an observation, not an automatic mistake.", false, TwoFrames, "nail-combat"),
        new("spear-direction", "Silkspear direction", TechniqueCategory.InputTiming,
            "release {Up} and {Down} > {QuickCast}",
            "Clear vertical input so a tool selection does not delay Silkspear.",
            "Silkspear input without Up or Down held.", false, OneFrame,
            "Community combat guide", Community + "combat.md#dash-attack-spear"),
    ];

    private static readonly Dictionary<string, TechniqueDefinition> byId = BuildIndex();
    internal static IReadOnlyList<TechniqueDefinition> All => definitions;
    internal static TechniqueDefinition Get(string id) => byId[id];
    internal static bool TryGet(string id, out TechniqueDefinition definition) => byId.TryGetValue(id, out definition!);
    internal static bool IsEnabled(string id) => byId[id].Enabled.Value;

    internal static void BindConfig(ConfigFile config) {
        foreach (var definition in definitions) definition.Bind(config);
    }

    internal static void SetAllEnabled(bool enabled) {
        foreach (var definition in definitions) definition.Enabled.Value = enabled;
    }

    private static Dictionary<string, TechniqueDefinition> BuildIndex() {
        var result = new Dictionary<string, TechniqueDefinition>(definitions.Length, StringComparer.Ordinal);
        foreach (var definition in definitions) result.Add(definition.Id, definition);
        return result;
    }

    private static TechniqueDefinition Movement(string id, string name, string sequence, string description,
        string target, bool timed, float margin, string anchor) =>
        new(id, name, TechniqueCategory.Movement, sequence, description, target, timed, margin,
            "Community movement guide", Community + "movement.md#" + anchor);

    private static TechniqueDefinition Combat(string id, string name, string sequence, string description,
        string target, bool timed, float margin, string anchor) =>
        new(id, name, TechniqueCategory.Combat, sequence, description, target, timed, margin,
            "Community combat guide", Community + "combat.md#" + anchor);

    private static TechniqueDefinition Circlet(string id, string name, string sequence, string description, string target) =>
        new(id, name, TechniqueCategory.Combat, sequence, description, target, false, OneFrame,
            "Native circlet activation and damage", Native);
}
