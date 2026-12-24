using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice.Sequences;

namespace SpeedrunGym.Practice;

internal sealed class PracticeSession {
    private readonly List<Technique> techniques = [];
    private readonly List<Sequence> allSequences = [];
    private readonly List<Sequence> timed = [];
    private readonly HashSet<Control> controls = [];
    internal event Action<Result>? Feedback;

    internal PracticeInputs Inputs { get; } = new();

    internal PracticeSession(GameVersion version) {
        Version = version;
        Edges = new(Inputs, Landed);
        Walls = new(Landed);
        Sprints = new(Inputs);
        Presses = new(Landed);
        Thrusts = new(Inputs);
        Spear = new(Inputs, Landed);
        Circlet = new(Inputs, Landed);
        TechniqueCatalog.Register(this);
    }

    internal Technique.Builder Movement(string id, string title) => new(this, Category.Movement, id, title);
    internal Technique.Builder Combat(string id, string title) => new(this, Category.Combat, id, title);
    internal Technique.Builder InputTiming(string id, string title) => new(this, Category.InputTiming, id, title);

    internal GameVersion Version { get; }
    internal Ability Abilities { get; set; }
    internal bool Enabled { get; set; } = true;
    internal Tick Now { get; private set; }
    internal Sequence? Pin { get; set; }
    internal IReadOnlyList<Technique> Techniques => techniques;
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

    internal void Add(Technique technique) => techniques.Add(technique);

    internal Sequence Sequence(int timeoutMs = 0, Ability requires = Ability.None, Technique? technique = null,
        string id = "", string label = "") {
        var sequence = new Sequence(this, technique, id, label, requires, timeoutMs);
        allSequences.Add(sequence);
        return sequence;
    }

    internal IEnumerable<Control> Connect() {
        controls.Clear();
        foreach (var sequence in allSequences)
            if (sequence.IsRoot) sequence.Connect(controls);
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

    internal void WatchTimeout(Sequence sequence) => timed.Add(sequence);
    internal void StopTimeout(Sequence sequence) => timed.Remove(sequence);

    internal void Reset() {
        foreach (var sequence in allSequences) sequence.Reset();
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
