using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace SpeedrunGym.Coaching;

internal enum TechniqueCategory { Movement, Combat, InputTiming }

internal sealed class TechniqueDefinition {
    internal string Id { get; }
    internal string Name { get; }
    internal string OriginalName { get; }
    internal string? Example => Id switch {
        "neutral-pogo" => MovementClip + "npogo.gif",
        "jump-dash" => MovementClip + "jump-dashing.gif",
        "pogo-dash" => MovementClip + "pogo-dashing-slow.gif",
        "coyote-jump" => MovementClip + "coyote-jump-slow.gif",
        "lazyman-jump" => MovementClip + "lazyman-slow.gif",
        "stepjump" => MovementClip + "stepjump-slow.gif",
        "dash-bind" => MovementClip + "bind-dash-stalling.gif",
        "down-dash-glide" => MovementClip + "ddg-slow.gif",
        "clawline-dash" => MovementClip + "clawline-pogo-dash.gif",
        "pogo-dash-through" => MovementClip + "pogo-dash-through.gif",
        "dash-attack-dash" => MovementClip + "dash-attack-dashing.gif",
        "brew-movement" => MovementClip + "trans-brew.gif",
        "needle-reset" => CombatClip + "nail-dash-reset.gif",
        "pogo-dash-slash" => CombatClip + "pogo-dash-slash.gif",
        "clawline-combo" => CombatClip + "clawline-combo.gif",
        "landing-spear" => CombatClip + "landing-spear.gif",
        "turnaround-spear" => CombatClip + "turn-around-spear.gif",
        "wall-spear" => CombatClip + "wall-cancel-spear.gif",
        "dash-attack-spear" => CombatClip + "dash-attack-spear.gif",
        "pogo-spear" => CombatClip + "pogo-spear.gif",
        "sawtooth-turnaround" => CombatClip + "sawtooth-turn-arounds.gif",
        _ => null,
    };
    private const string MovementClip = "https://silksong-megathread.fyi/media/gifs/movement-tech/";
    internal const string CombatClip = "https://silksong-megathread.fyi/media/gifs/combat-tech/";
    internal TechniqueCategory Category { get; }
    internal string Group { get; }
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
        string description, string target, bool hasTiming, float marginMs, string sourceLabel, string sourceUrl,
        string group) {
        Id = id;
        OriginalName = name;
        Name = id switch {
            "neutral-pogo" => "Neutral Pogos",
            "jump-dash" => "Jump dashing",
            "pogo-dash" => "Pogo Dashing",
            "coyote-jump" => "Coyote Jumps",
            "lazyman-jump" => "Lazyman Jumps",
            "stepjump" => "Stepjumps",
            "dash-bind" => "Dash Bind Stalling",
            "down-dash-glide" => "Down Dash Glide (DDG)",
            "clawline-dash" => "Clawline Pogo Dashing",
            "pogo-dash-through" => "Pogo / Clawline Dashing through enemies",
            "dash-attack-dash" => "Dash Attack Dashing",
            "brew-movement" => "Flea Brew / Trans-Brews",
            "needle-reset" => "Nail dash resets",
            "clawline-combo" => "Clawline Combos",
            "spear-cancel" => "Spear Combat",
            "landing-spear" => "Landing Spears",
            "turnaround-spear" => "Turn-around Spears",
            "wall-spear" => "Wall cancel Spears",
            "dash-attack-spear" => "Dash attack Spear",
            "pogo-spear" => "Pogo Spears",
            "sawtooth-turnaround" => "Sawtooth turn-arounds",
            _ => name,
        };
        Category = category;
        Group = group;
        InputSequence = sequence;
        Description = description;
        Target = target;
        HasTiming = hasTiming;
        DefaultMarginMs = marginMs;
        SourceLabel = sourceLabel;
        SourceUrl = sourceUrl;
    }

    internal void Bind(ConfigFile config) {
        string section = "Technique - " + OriginalName;
        Enabled = config.Bind(section, "Enabled", Id == "pogo-dash", Description);
        MarginMs = config.Bind(section, "Practice margin in ms", DefaultMarginMs,
            new ConfigDescription("Extra timing allowance for this drill. The target comes from the observed game event; this allowance is a practice setting, not a game buffer or published record.",
                new AcceptableValueRange<float>(0f, 250f)));
        History.Clear();
    }
}

internal static class TechniqueCatalog {
    private const string Community = "https://silksong-megathread.fyi/tech/";
    private const string Original = "https://github.com/jakobhellermann/silksongmod-SpeedrunGym";
    private const string Native = "https://github.com/jakobhellermann/hk-fsms";

    // The guides specify action order and buffering, not universal millisecond thresholds.
    // One or two 60 Hz frames are starting practice allowances, independently adjustable.
    private const float OneFrame = 1000f / 60f;
    private const float TwoFrames = 2000f / 60f;

    private static readonly TechniqueDefinition[] definitions = [
        Movement("neutral-pogo", "Neutral pogo",
            "{Jump} > {Down} + {Attack} > release {Move} > land > {Move} + {Jump}",
            "Keep the jump low so the pogo ends as you land. Stay neutral until touchdown.",
            "Finish the pogo at landing, then move and jump as soon as control returns.", true, OneFrame, "neutral-pogos--pogo-nils--pogo-lag-canceling", "Pogos"),
        Movement("jump-dash", "Jump dash",
            "Sequential: {Jump} > {Dash} > land > repeat\nTogether: {Jump} + {Dash} > land > repeat",
            "Use a low air dash so landing refreshes the next dash.",
            "Jump and dash together, or dash on the first allowed update.", true, OneFrame, "jump-dashing"),
        Movement("pogo-dash", "Pogo dash",
            "hold {Dash} > {Jump} > release {Dash} > {Down} + {Attack} > {Dash}",
            "Buffer each transition. Release Sprint only for the pogo.",
            "Start the pogo and next dash as soon as each becomes available.", true, TwoFrames, "pogo-dashing--dive-dashing--wave-dashing", "Pogos"),
        Movement("coyote-jump", "Coyote jump",
            "near a ledge: {Dash} > buffer {Jump} > leave the ledge",
            "Queue Jump during the dash to launch beyond the ledge.",
            "Jump just beyond the ledge while the ground-jump grace period is still open.", false, OneFrame, "coyote-jumps", "Jumps"),
        Movement("lazyman-jump", "Lazyman jump",
            "{Dash} > release {Dash} > buffer and hold {Jump}",
            "Hold the buffered jump through the peck animation for extra height.",
            "Keep Jump held through the peck. The extra height varies with execution.", false, OneFrame, "stepjumps--lazyman-jumps", "Jumps"),
        Movement("stepjump", "Stepjump",
            "{Dash} > release {Dash} > buffer {Jump} > release {Jump} during peck > hold {Jump}",
            "Release Jump during anticipation, then repress and hold it.",
            "Repress Jump on the next input update and keep holding it.", true, OneFrame, "stepjumps--lazyman-jumps", "Jumps"),
        new("walljump", "Queued walljump", TechniqueCategory.Movement,
            "toward wall: {Move} > buffer {Jump} before contact",
            "Queue the jump as the wall enters reach while holding a direction.",
            "First native walljump opportunity; accepted queue time is excluded.", true, OneFrame,
            "Original SpeedrunGym checks", Original, "Jumps"),
        new("vault", "Dash vault", TechniqueCategory.Movement,
            "approach low ledge > {Dash}",
            "Let the dash lift Hornet over a low ledge.",
            "Feet clear the measured ledge top. There is no fixed timing target.", false, OneFrame,
            "Native vault checks", Native, "Dashes"),
        Movement("dash-bind", "Dash bind",
            "in air: {Dash} > hold {Cast}",
            "Bind after an air dash to keep horizontal movement.",
            "Confirm the bind after the dash; gap-specific distance is not graded.", false, TwoFrames, "dash-bind-stalling"),
        Movement("down-dash-glide", "Down dash glide",
            "{Jump} > {Down} + {Attack} > hit > {Down} + {Dash}",
            "Down dash after a pogo hit to carry movement near the floor.",
            "Hit with the pogo, then dash downward.", false, TwoFrames, "down-dash-glide-ddg", "Pogos"),
        Movement("clawline-dash", "Clawline dash",
            "{Harpoon} > {Dash}",
            "Follow Clawline with a dash as control returns.",
            "Dash as soon as Clawline releases control.", true, TwoFrames, "clawline-pogo-dashing", "Clawline"),
        Movement("pogo-dash-through", "Pogo dash through",
            "{Jump} > {Down} + {Attack} > hit > {Dash}",
            "Use the protection from a pogo hit to dash through an enemy.",
            "Dash while the pogo hit still protects Hornet.", false, OneFrame, "pogo--clawline-dashing-through-enemies", "Pogos"),
        Movement("dash-attack-dash", "Dash attack dashing",
            "hold {Dash} > {Attack} > release {Dash} > brief pause > {Dash}",
            "Chain a dash attack into the next dash.",
            "First allowed dash after the attack. Native recovery is excluded.", true, TwoFrames, "dash-attack-dashing"),
        Movement("brew-movement", "Brew movement",
            "{Dash} > {Jump} > near transition: Brew > {Dash}",
            "Use Flea Brew during downtime or just before a transition.",
            "Finish the brew in the air. Room-transition savings are not measured.", false, TwoFrames, "flea-brew--trans-brews", "Tools"),
        Combat("needle-reset", "Needle dash reset",
            "Air: {Jump} > {Attack} > {Dash} > {Attack}\nLow jump: {Attack} > short {Jump} > {Dash} > {Attack} > repeat",
            "Swing again before recovery ends. A low jump lets you land and regain your dash sooner.",
            "Swing again before the first recovery ends. Land to refresh the air dash.", true, TwoFrames, "nail-dash-resets"),
        Combat("pogo-dash-slash", "Pogo dash slash",
            "{Jump} > {Down} + {Attack} > {Dash} > turn {Move} + {Attack}",
            "Pass through the target after a pogo, then turn back and attack.",
            "First allowed needle attack after the dash.", true, TwoFrames, "pogo-dash-slash"),
        Combat("clawline-combo", "Clawline combo",
            "{Harpoon} > {Down} + {Dash} > {Attack}",
            "Follow Clawline with a downward dash and needle attack.",
            "Attack as soon as the down dash releases control.", true, TwoFrames, "clawline-combos", "Clawline"),
        Combat("spear-cancel", "Silkspear execution",
            "release {Up} + {Down} > {QuickCast}",
            "Cast Silkspear with clear vertical input and enough silk.",
            "Cast with clear vertical input. Animation savings are not measured.", false, TwoFrames, "spear-combat", "Silkspear"),
        Combat("landing-spear", "Landing spear",
            "{Jump} > land + {QuickCast}",
            "Cast Silkspear as Hornet lands.",
            "Cast as Hornet lands. This sequence is observed without a timing grade.", false, OneFrame, "landing-spears", "Silkspear"),
        Combat("turnaround-spear", "Turnaround spear",
            "face away > turn {Move} > {QuickCast}",
            "Cast during the turn toward the target.",
            "Cast during the turn. Animation savings are not measured.", false, OneFrame, "turn-around-spears", "Silkspear"),
        Combat("wall-spear", "Wall-cancel spear",
            "enemy before wall > {QuickCast}",
            "Hit the enemy and the wall behind it with the same spear.",
            "Damage the target and shorten the spear's return against the wall.", false, TwoFrames, "wall-cancel-spears", "Silkspear"),
        Combat("dash-attack-spear", "Dash attack spear",
            "hold {Dash} > {Attack} > release {Up} + {Down} > {QuickCast}",
            "Buffer Silkspear after the dash attack without vertical input.",
            "Cast after the dash attack with Up and Down released.", false, TwoFrames, "dash-attack-spear", "Silkspear"),
        Combat("pogo-spear", "Pogo spear",
            "{Down} + {Attack} > hit > release {Down} > {QuickCast}",
            "Cast Silkspear just after a pogo hit.",
            "Cast just after the hit with Up and Down released.", false, TwoFrames, "pogo-spears", "Silkspear"),
        Circlet("sawtooth-float", "Float circlet",
            "in air: hold {Jump} to open the cloak near target",
            "Open the cloak with Circlet equipped. An available double jump may trigger first.",
            "The circlet effect deals health damage."),
        Circlet("sawtooth-double-jump", "Double jump circlet",
            "{Jump} > release {Jump} > {Jump} near target",
            "Trigger Circlet with a double jump near the target.",
            "The double-jump circlet deals health damage."),
        Circlet("sawtooth-pogo", "Circlet pogo cancel",
            "{Jump} > hold {Jump} > {Down} + {Attack}",
            "Combine a circlet strike and a pogo on the same target.",
            "Both attacks deal damage to the same target."),
        Combat("sawtooth-turnaround", "Circlet turnaround",
            "face away > {Jump} > hold {Jump} > turn {Move} + {Attack}",
            "Hit with both circlet sides and the needle. The extra hit was patched in 1.0.28891.",
            "Before 1.0.28891, both circlet sides and the needle damage one target.", false, OneFrame, "sawtooth-turn-arounds", "Sawtooth Circlet"),
        Circlet("sawtooth-retrigger", "Circlet retrigger",
            "cloak strike > release {Jump} > slash ends > hold {Jump}",
            "Open the cloak again once the previous slash has ended.",
            "A new circlet effect activates and deals damage."),
        new("sprint-height", "Sprint jump height", TechniqueCategory.InputTiming,
            "hold {Dash} > hold {Jump} > finish the native jump extension",
            "Keep Jump held through the full sprint-jump extension.",
            "Compare height with a matching full-hold jump; the apex alone does not prove a full jump.", false, TwoFrames,
            "Native jump extension and original readout", Original, "Jump inputs"),
        new("jump-repress", "Air jump repress", TechniqueCategory.InputTiming,
            "in air: release {Jump} > hold {Jump}",
            "Repress Jump promptly for the next available air action.",
            "Next input update after release. The available action depends on equipment.", true, OneFrame,
            "Original SpeedrunGym readout", Original, "Jump inputs"),
        Combat("silk-capacity", "Silk capacity",
            "spend silk with {QuickCast} > {Attack} to refill",
            "Watch for needle hits while the silk spool is full.",
            "A full spool is an observation, not an automatic mistake.", false, TwoFrames, "nail-combat"),
        new("spear-direction", "Silkspear direction", TechniqueCategory.InputTiming,
            "release {Up} + {Down} > {QuickCast}",
            "Clear vertical input so a tool selection does not delay Silkspear.",
            "Silkspear input without Up or Down held.", false, OneFrame,
            "Community combat guide", Community + "combat/#dash-attack-spear", "Skill inputs"),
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
        string target, bool timed, float margin, string anchor, string group = "Dashes") =>
        new(id, name, TechniqueCategory.Movement, sequence, description, target, timed, margin,
            "Community movement guide", Community + "movement/#" + anchor, group);

    private static TechniqueDefinition Combat(string id, string name, string sequence, string description,
        string target, bool timed, float margin, string anchor, string group = "Needle") =>
        new(id, name, TechniqueCategory.Combat, sequence, description, target, timed, margin,
            "Community combat guide", Community + "combat/#" + anchor, group);

    private static TechniqueDefinition Circlet(string id, string name, string sequence, string description, string target) =>
        new(id, name, TechniqueCategory.Combat, sequence, description, target, false, OneFrame,
            "Native circlet activation and damage", Native, "Sawtooth Circlet");
}
