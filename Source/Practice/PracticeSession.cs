using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice.Sequences;
using SpeedrunGym.Techniques.Combat;
using SpeedrunGym.Techniques.InputTiming;
using SpeedrunGym.Techniques.Movement;

namespace SpeedrunGym.Practice;

internal sealed class PracticeSession {
    private readonly List<Technique> entries = [];
    private readonly List<Sequence> sequences = [];
    private readonly List<Sequence> timed = [];
    private readonly HashSet<Control> controls = [];
    internal event Action<Result>? Feedback;

    internal PlayerInputs Inputs { get; } = new();

    internal PracticeSession(GameVersion version) {
        Version = version;
        Edges = new(Inputs, Landed);
        Walls = new(Landed);
        Sprints = new(Inputs);
        Presses = new(Landed);
        Thrusts = new(Inputs);
        Spear = new(Inputs, Landed);
        Circlet = new(Inputs, Landed);

        var cancel = this.SprintCancel();
        var pogo = this.PogoContact();
        var clawline = this.Clawline();
        NeutralPogo.Define(this);
        JumpDash.Define(this);
        PogoDash.Define(this);
        TransitionDash.Define(this);
        var dip = this.DashIntoDip();
        StepJump.Define(this, dip);
        LazymanJump.Define(this, dip);
        CoyoteJump.Define(this);
        WallJump.Define(this);
        Vault.Define(this);
        DashBind.Define(this);
        DownDashGlide.Define(this, pogo);
        ClawlineDash.Define(this, clawline);
        PogoDashThrough.Define(this, pogo, clawline);
        DashAttackDash.Define(this, cancel);
        BrewMovement.Define(this);

        NeedleReset.Define(this);
        Sequence? pair = null;
        var triple = TripleHit.Define(this, cancel, () => pair?.Tracked == true);
        pair = DashSlashReset.Define(this, cancel, triple);
        PogoDashSlash.Define(this, pogo);
        ClawlineCombo.Define(this, clawline);
        var spear = new SpearPractice(this);
        Silkspear.Define(spear);
        LandingSpear.Define(spear);
        DashAttackSpear.Define(spear);
        PogoSpear.Define(spear);
        TurnaroundSpear.Define(spear);
        WallSpear.Define(spear);
        var circlet = new CircletPractice(this);
        SawtoothFloat.Define(circlet);
        SawtoothDoubleJump.Define(circlet);
        SawtoothPogo.Define(circlet);
        SawtoothTurnaround.Define(circlet);
        SawtoothRetrigger.Define(circlet);
        SilkCapacity.Define(this);

        WallCling.Define(this);
        JumpRepress.Define(this);
        SprintJump.Define(this);
        SpearDirection.Define(spear);
    }

    internal Technique.Builder Movement(string id, string title) => new(this, Category.Movement, id, title);
    internal Technique.Builder Combat(string id, string title) => new(this, Category.Combat, id, title);
    internal Technique.Builder InputTiming(string id, string title) => new(this, Category.InputTiming, id, title);

    internal GameVersion Version { get; }
    internal Ability Abilities { get; set; }
    internal bool Enabled { get; set; } = true;
    internal Tick Now { get; private set; }
    internal Sequence? Pin { get; set; }
    internal IReadOnlyList<Technique> Techniques => entries;
    internal Signal<Tick> Landed { get; } = new();
    internal Signal<bool> Entered { get; } = new();
    internal Signal<Tick> Brewing { get; } = new();
    internal Signal<Tick> Drank { get; } = new();
    internal Signal<bool> ClawlineHit { get; } = new();
    internal Signal<bool> PogoHit { get; } = new();
    internal Signal<Tick> Interrupted { get; } = new();
    internal Signal<Tick> SilkSpent { get; } = new();
    internal Signal<Tick> SilkWasted { get; } = new();
    internal LedgeJumps Edges { get; }
    internal WallJumps Walls { get; }
    internal SprintJumps Sprints { get; }
    internal JumpPresses Presses { get; }
    internal ThrustLandings Thrusts { get; }
    internal DashVaults Vaults { get; } = new();
    internal TimingRule? LandingTiming { get; set; }
    internal Spear Spear { get; }
    internal Circlet Circlet { get; }

    internal void Add(Technique entry) => entries.Add(entry);

    internal Sequence Sequence(int timeoutMs = 0, Ability requires = Ability.None, Technique? entry = null,
        string id = "", string label = "") {
        var sequence = new Sequence(this, entry, id, label, requires, timeoutMs);
        sequences.Add(sequence);
        return sequence;
    }

    internal IEnumerable<Control> Connect() {
        controls.Clear();
        foreach (var entry in entries)
            foreach (var route in entry.Inputs) route.Select();
        foreach (var sequence in sequences) sequence.Connect(controls);
        if (Spear.CastOpening.Observed) {
            controls.Add(Inputs.Up);
            controls.Add(Inputs.Down);
            controls.Add(Inputs.Move);
        }
        return controls;
    }

    internal void BeginFrame(Tick now) {
        Now = now;
        for (int i = timed.Count - 1; i >= 0; i--) timed[i].Expire();
    }

    internal void WatchTimeout(Sequence route) => timed.Add(route);
    internal void StopTimeout(Sequence route) => timed.Remove(route);

    internal void Reset() {
        foreach (var sequence in sequences) sequence.Reset();
        Edges.Reset();
        Walls.Reset();
        Sprints.Reset();
        Presses.Reset();
        Thrusts.Reset();
        Vaults.Reset();
        Spear.Reset();
        Circlet.Reset();
    }

    internal void Publish(Result result) => Feedback?.Invoke(result);
}
