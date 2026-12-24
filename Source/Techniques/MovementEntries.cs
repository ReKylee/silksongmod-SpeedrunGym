using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal static class MovementEntries {
    internal static readonly Definition[] Items = [
        new(Technique.NeutralPogo, "neutral-pogo", "Neutral pogo", Category.Movement, "Pogos", "prompt_nail_art",
            [Line(Jump, Pogo, At(Mark.ReleaseMove, Release(Control.Move)),
                At(Mark.Buffer, Buffer(Control.Jump)), At(Mark.Landing, Cue("land")), At(Mark.Finish, Press(Control.Move)))],
            "Buffer Jump just before landing. Release Left and Right until you touch down to skip the stun. You can keep holding Down.",
            "End the pogo on landing and jump again immediately.",
            timing: new(60, [Metric.Direction, Metric.Jump], landingMs: 40), name: "Neutral Pogos",
            aliases: "Pogo NILs Pogo lag canceling",
            resources: [
                MovementGuide("neutral-pogos--pogo-nils--pogo-lag-canceling"),
                MovementClip("Neutral landing", "npogo.gif"),
                MovementClip("Pogo height", "ox-pogo-examples.mp4", "Ox"),
                Video(19, 21, "Jump buffer"),
            ]),

        new(Technique.JumpDash, "jump-dash", "Jump dash", Category.Movement, "Dashes", "prompt_swiftstep",
            [Variant("Sequential", Jump, EndDash, At(Mark.Landing, Cue("land"), Cue("repeat"))),
            Variant("Together", Together(Mark.Finish, Press(Control.Jump), Press(Control.Dash)), At(Mark.Landing, Cue("land"), Cue("repeat")))],
            "Use a low air dash so landing refreshes the next dash.",
            "Jump and dash together, or dash on the first allowed update.",
            timing: new(60, [Metric.Dash]), name: "Jump dashing",
            resources: [
                MovementGuide("jump-dashing"),
                MovementClip("Low air dash", "jump-dashing.gif"),
            ]),

        new(Technique.PogoDash, "pogo-dash", "Pogo dash", Category.Movement, "Pogos", "prompt_nail_art",
            [Line(Sprint, Jump, ReleaseSprint, Pogo, EndDash)],
            "Buffer each transition. Release Sprint only for the pogo.",
            "Start the pogo and next dash as soon as each becomes available.",
            timing: new(60, [Metric.Pogo, Metric.Dash]),
            name: "Pogo Dashing", aliases: "Dive dashing Wave dashing",
            resources: [
                MovementGuide("pogo-dashing--dive-dashing--wave-dashing"),
                MovementClip("Pogo dash chain", "pogo-dashing.gif"),
                MovementClip("Sprint release", "pogo-dashing-slow.gif", "Slow motion"),
                Video(20, 33),
            ]),

        new(Technique.TransitionDash, "transition-dash", "Transition dash", Category.Movement, "Dashes", "prompt_swiftstep",
            [Line(Sprint, At(Mark.Gate, Cue("room edge")), ReleaseSprint, EndDash)],
            "Release Sprint as you leave through the side of a room. Press it again as the next room opens.",
            "Dash as soon as control returns.", timing: new(60, [Metric.Dash]), aliases: "Dash out of transitions",
            resources: [Video(26, 38)]),

        new(Technique.CoyoteJump, "coyote-jump", "Coyote jump", Category.Movement, "Jumps", "Hornet_Double_Jump_Prompt",
            [Line(Dash,
                At(Mark.Buffer, Buffer(Control.Jump)), At(Mark.Finish, Cue("leave the ledge")))],
            "Buffer Jump near the edge to take off farther across the gap.",
            "Leave the ledge before the ground jump starts.",
            name: "Coyote Jumps",
            resources: [
                MovementGuide("coyote-jumps"),
                MovementClip("Ledge jump", "coyote-jump.gif"),
                MovementClip("Takeoff", "coyote-jump-slow.gif", "Slow motion"),
            ]),

        new(Technique.LazymanJump, "lazyman-jump", "Lazyman jump", Category.Movement, "Jumps", "prompt_swiftstep",
            [Line([.. StepStart,
                At(Mark.Buffer, new Prompt(Control.Jump, Gesture.BufferHold))])],
            "Keep Jump held as Hornet dips. A Lazyman jump rises about 0.3 units higher than a normal jump.",
            "Keep Jump held until takeoff.",
            name: "Lazyman Jumps",
            resources: [
                MovementGuide("stepjumps--lazyman-jumps"),
                MovementClip("Hold through the peck", "lazyman-slow.gif", "Slow motion"),
                MovementClip("Height comparison", "stepjump-comparison.mp4"),
            ]),

        new(Technique.StepJump, "stepjump", "Stepjump", Category.Movement, "Jumps", "prompt_swiftstep",
            [Line([.. StepStart,
                At(Mark.Buffer, Buffer(Control.Jump)),
                At(Mark.ReleaseJump, Release(Control.Jump, "during peck")), At(Mark.Finish, Hold(Control.Jump))])],
            "Release Jump as Hornet dips, then press and hold it again. A good Stepjump rises about 0.6 units higher than a normal jump.",
            "Press Jump again on the next input frame.",
            timing: new(80, [Metric.Repress]), name: "Stepjumps",
            resources: [
                MovementGuide("stepjumps--lazyman-jumps"),
                MovementClip("Jump repress", "stepjump-slow.gif", "Slow motion"),
                MovementClip("Height comparison", "stepjump-comparison.mp4"),
            ]),

        new(Technique.WallJump, "walljump", "Queued walljump", Category.Movement, "Jumps", "Wall_Jump_Prompt",
            [Line(At(Mark.Move, Press(Control.Move, "toward wall")),
                At(Mark.Buffer, Buffer(Control.Jump, "before contact")))],
            "Queue Jump while approaching the wall. Use Wall cling to time a jump from contact.",
            "Jump as soon as the wall comes within reach.", timing: new(60, [Metric.WallJump])),

        new(Technique.Vault, "vault", "Mantle skip", Category.Movement, "Dashes", "prompt_swiftstep",
            [Line(At(Mark.Ready, Cue("approach low ledge")), EndDash)],
            "Dash into a low ledge to clear it without jumping.",
            "Clear the ledge with both feet.", aliases: "Dash vault"),

        new(Technique.DashBind, "dash-bind", "Dash bind", Category.Movement, "Dashes", "prompt_silkheart",
            [Line(Dash, At(Mark.Finish, Hold(Control.Cast)))],
            "Bind just after an air dash to keep moving forward without losing height.",
            "Start binding after the dash while still airborne.",
            name: "Dash Bind Stalling",
            resources: [
                MovementGuide("dash-bind-stalling"),
                MovementClip("Coyote jump into bind", "bind-dash-stalling.gif"),
            ]),

        new(Technique.DownDashGlide, "down-dash-glide", "Down dash glide", Category.Movement, "Pogos", "prompt_hornet_umbrella",
            [Line([.. PogoThrough, DownDash])],
            "Dash down after a pogo hit for a brief burst of speed along the floor.",
            "Hit with the pogo, then dash downward.",
            name: "Down Dash Glide (DDG)",
            resources: [
                MovementGuide("down-dash-glide-ddg"),
                MovementClip("Glide between pogos", "ddg.gif"),
                MovementClip("Down dash", "ddg-slow.gif", "Slow motion"),
            ]),

        new(Technique.ClawlineDash, "clawline-dash", "Clawline dash", Category.Movement, "Clawline", "prompt_hornet_needle_throw",
            [Line(Clawline, EndDash, At(Mark.Ready, Cue("pogo dashes"), Cue("repeat")))],
            "Cross flat ground faster by weaving Clawline into your pogo dashes. Only the first dash is timed.",
            "Dash as soon as Clawline releases control.",
            timing: new(60, [Metric.Dash]),
            name: "Clawline Pogo Dashing",
            resources: [
                MovementGuide("clawline-pogo-dashing"),
                MovementClip("Full silk", "clawline-pogo-dash.gif"),
                MovementClip("Silk refilling", "clawline-regen-dash.gif"),
            ]),

        new(Technique.PogoDashThrough, "pogo-dash-through", "Pogo dash through", Category.Movement, "Pogos", "prompt_hornet_needle_throw",
            [Variant("Pogo", [.. PogoThrough, EndDash]),
            Variant("Clawline", Clawline, Hit, EndDash)],
            "Dash through the enemy during the brief protection after a hit.",
            "Dash horizontally as soon as the pogo or Clawline connects.",
            name: "Pogo / Clawline Dashing through enemies",
            aliases: "Dash throughs Harpoon",
            resources: [
                MovementGuide("pogo--clawline-dashing-through-enemies"),
                MovementClip("Pogo", "pogo-dash-through.gif"),
                MovementClip("Clawline", "clawline-dash-through.gif"),
                Video(26, 53),
            ]),

        new(Technique.DashAttackDash, "dash-attack-dash", "Dash attack dashing", Category.Movement, "Dashes", "prompt_swiftstep",
            [Line([.. SprintAttack, ReleaseSprint, At(Mark.Ready, Cue("brief pause")), EndDash])],
            "Release Sprint during the attack so you can dash again as it ends.",
            "Dash as soon as the attack ends.",
            timing: new(60, [Metric.Dash]),
            name: "Dash Attack Dashing",
            resources: [
                MovementGuide("dash-attack-dashing"),
                MovementClip("Sprint repress", "dash-attack-dashing.gif"),
            ]),

        new(Technique.BrewMovement, "brew-movement", "Brew movement", Category.Movement, "Tools", "Flea Brew",
            [Line(Dash, Jump, At(Mark.Cast, Press(Control.QuickCast, "Brew")),
                At(Mark.Burst, Cue("drink")), EndDash)],
            "Drink Flea Brew just before a room transition to spend less time standing still.",
            "Finish the brew before landing.",
            name: "Flea Brew / Trans-Brews",
            resources: [
                MovementGuide("flea-brew--trans-brews"),
                MovementClip("Brew during a transition", "trans-brew.gif"),
            ]),
    ];
}
