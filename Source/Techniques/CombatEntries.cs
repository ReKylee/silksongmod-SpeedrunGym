using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal static class CombatEntries {
    internal static readonly Definition[] Items = [
        new(Technique.NeedleReset, "needle-reset", "Needle dash reset", Category.Combat, "Needle", "prompt_nail_art",
            [Variant("Air", Jump, Slash,
                At(Mark.AirDash, Press(Control.Dash)), EndSlash),
            Variant("Low jump", Slash, At(Mark.Jump, ShortJump),
                At(Mark.AirDash, Press(Control.Dash)), EndSlash, At(Mark.Ready, Cue("repeat")))],
            "Air dash to cancel the first swing. A short jump lets you land sooner and dash again.",
            "Swing on the first frame the dash allows.",
            timing: new(60, [Metric.SecondSlash]), name: "Nail dash resets",
            aliases: "Slash dash slash Nail dash canceling",
            resources: [
                CombatGuide("nail-dash-resets"),
                CombatClip("Air reset", "nail-dash-reset.gif"),
                CombatClip("Low jump reset", "nail-jump-dash.gif"),
                CombatClip("Low jump reset", "nail-jump-dash-slow.gif", "Slow motion"),
                Video(21, 34),
            ]),

        new(Technique.DashSlashReset, "dash-slash-reset", "Dash slash into slash", Category.Combat, "Needle", "prompt_nail_art",
            [Line([.. SprintAttack, .. DashCancel, EndSlash])],
            "Cancel a sprint attack with a ground dash, then swing sideways. Swing early to stay in place or wait a beat to lunge forward.",
            "Time the second swing for the distance you need.", timing: new(60, [Metric.SecondSlash]), aliases: "Dash attack reset",
            resources: [Video(27, 32)]),

        new(Technique.TripleHit, "triple-hit", "Triple hit", Category.Combat, "Needle", "prompt_nail_art",
            [Line([.. SprintAttack, .. DashCancel,
                Together(Mark.MiddlePair, ShortJump, Press(Control.Attack)),
                At(Mark.AirDash, Press(Control.Dash)), EndSlash])],
            "Cancel a sprint attack with a dash. Tap Jump just before the second slash, then air dash low and slash sideways.",
            "Swing as soon as each dash allows.", timing: new(60, [Metric.MiddleSlash, Metric.FinalSlash]), aliases: "Triple hits",
            resources: [Video(28, 37)]),

        new(Technique.PogoDashSlash, "pogo-dash-slash", "Pogo dash slash", Category.Combat, "Needle", "prompt_nail_art",
            [Variant("Turnaround", [.. PogoThrough, Dash, Together(Mark.Finish, Turn, Press(Control.Attack))]),
            Variant("Forward", [.. PogoThrough, Dash, EndSlash])],
            "Turn back after passing through the target, or slash forward to chase it.",
            "Slash horizontally as soon as the dash allows.",
            timing: new(60, [Metric.Slash]),
            resources: [
                CombatGuide("pogo-dash-slash"),
                CombatClip("Turnaround slash", "pogo-dash-slash.gif"),
                Video(21, 52, "Practice spot"),
            ]),

        new(Technique.ClawlineCombo, "clawline-combo", "Clawline combo", Category.Combat, "Clawline", "prompt_hornet_needle_throw",
            [Line(Clawline, DownDash, EndSlash)],
            "Follow Clawline with a downward dash and needle attack.",
            "Attack as soon as the down dash releases control.",
            timing: new(60, [Metric.Slash]), name: "Clawline Combos",
            resources: [
                CombatGuide("clawline-combos"),
                CombatClip("Lace 2", "clawline-combo.gif"),
            ]),

        new(Technique.Silkspear, "spear-cancel", "Silkspear execution", Category.Combat, "Silkspear", "Silk Spear",
            [Line(Cast, At(Mark.Finish, Cue("spear released")))],
            "Let the spear leave Hornet's hand before cancelling the cast.",
            "Finish the throw without interruption.",
            name: "Silkspear release", aliases: "Spear Combat"),

        new(Technique.LandingSpear, "landing-spear", "Landing spear", Category.Combat, "Silkspear", "Silk Spear",
            [Line(Jump, Together(Mark.Finish, Cue("land"), Press(Control.QuickCast)))],
            "Cast on landing to shorten the spear and needle animations.",
            "Start the cast on landing.",
            name: "Landing Spears",
            resources: [
                CombatGuide("landing-spears"),
                CombatClip("Bell Beast", "landing-spear.gif"),
                Video(23, 29),
            ]),

        new(Technique.TurnaroundSpear, "turnaround-spear", "Turnaround spear", Category.Combat, "Silkspear", "Silk Spear",
            [Line(At(Mark.Ready, Cue("face away")), At(Mark.Turn, Turn), Cast)],
            "Cast as Hornet turns toward the enemy to cut off part of the spear animation.",
            "Start the cast during the turn.",
            name: "Turn-around Spears",
            aliases: "Turnaround spear",
            resources: [
                CombatGuide("turn-around-spears"),
                CombatClip("Moorwing", "turn-around-spear.gif"),
                CombatClip("Slower turnaround", "turn-around-spear-2.gif"),
                Video(25, 7),
            ]),

        new(Technique.WallSpear, "wall-spear", "Wall-cancel spear", Category.Combat, "Silkspear", "Silk Spear",
            [Line(At(Mark.Ready, Cue("enemy before wall")), Cast)],
            "Aim through the enemy into a nearby wall to bring the spear back sooner.",
            "Damage the target and shorten the spear's return against the wall.",
            name: "Wall cancel Spears",
            aliases: "Wounces Wall bounce spears",
            resources: [
                CombatGuide("wall-cancel-spears"),
                CombatClip("Grand Mother Silk", "wall-cancel-spear.gif"),
                Video(22, 44),
            ]),

        new(Technique.DashAttackSpear, "dash-attack-spear", "Dash attack spear", Category.Combat, "Silkspear", "Silk Spear",
            [Variant("Low", [.. SprintAttack, At(Mark.Direction, Release(Control.Move)), Cast]),
            Variant("Rising", [.. SprintAttack, At(Mark.Direction, Hold(Control.Move)), Cast])],
            "Let go of Left and Right before casting to stay low. Keep Up and Down clear for Silkspear.",
            "Cast on the first available frame after the dash attack.",
            timing: new(60, [Metric.CastDelay]), name: "Dash attack Spear",
            aliases: "Dash slash into spear",
            resources: [
                CombatGuide("dash-attack-spear"),
                CombatClip("Lace 1", "dash-attack-spear.gif"),
                Video(28, 5, "Low cast"),
            ]),

        new(Technique.PogoSpear, "pogo-spear", "Pogo spear", Category.Combat, "Silkspear", "Silk Spear",
            [Variant("Low", Pogo, Together(Mark.Direction, Release(Control.Down), Release(Control.Move)), Cast),
            Variant("Rising", Pogo, Together(Mark.Direction, Release(Control.Down), Hold(Control.Move)), Cast)],
            "Release directions before casting to stay low. You can still spear if the pogo misses or gets blocked.",
            "Cast on the first available frame after the pogo.",
            timing: new(60, [Metric.CastDelay]), name: "Pogo Spears",
            aliases: "Neutral pogo spear",
            resources: [
                CombatGuide("pogo-spears"),
                CombatClip("Last Judge", "pogo-spear.gif"),
                Video(23, 53, "Cast height"),
            ]),

        new(Technique.SawtoothFloat, "sawtooth-float", "Float circlet", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
            [Line(At(Mark.Effect, Hold(Control.Jump, "open cloak")))],
            "Open the cloak with Circlet equipped. An available double jump may trigger first.",
            "Hit the target with the cloak slash."),

        new(Technique.SawtoothDoubleJump, "sawtooth-double-jump", "Double jump circlet", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
            [Line(DoubleJump)],
            "Trigger Circlet with a double jump near the target.",
            "Deal damage with the double jump."),

        new(Technique.SawtoothPogo, "sawtooth-pogo", "Circlet pogo cancel", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
            [Line(Jump, At(Mark.Effect, Hold(Control.Jump)), Pogo)],
            "Combine a circlet strike and a pogo on the same target.",
            "Damage one target with both hits."),

        new(Technique.SawtoothTurnaround, "sawtooth-turnaround", "Circlet turnaround", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
            [Line(At(Mark.Ready, Cue("face away")), Jump, At(Mark.Effect, Hold(Control.Jump)), Together(Mark.Turn, Turn, Press(Control.Attack)))],
            "Hit with both circlet sides and the needle.",
            "Both circlet sides and the needle damage one target.",
            name: "Sawtooth turn-arounds",
            resources: [
                CombatGuide("sawtooth-turn-arounds"),
                CombatClip("Choir Clapper", "sawtooth-turn-arounds.gif"),
            ]),

        new(Technique.SawtoothRetrigger, "sawtooth-retrigger", "Circlet retrigger", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
            [Line(At(Mark.Effect, Cue("cloak strike")),
                At(Mark.ReleaseJump, Release(Control.Jump)), At(Mark.Ready, Cue("slash ends")), At(Mark.Finish, Hold(Control.Jump)))],
            "Open the cloak again once the previous slash has ended.",
            "Hit with the second cloak slash."),

        new(Technique.SilkCapacity, "silk-capacity", "Silk capacity", Category.Combat, "Needle", "prompt_silkheart",
            [Line(At(Mark.Ready, Cue("full spool")), Cast, Slash)],
            "When the spool is full, hits give no silk. Cast a Silk Skill before your next hit to make room.",
            "Spend silk before the next hit at full capacity."),
    ];
}
