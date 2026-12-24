using System;
using System.Collections.Generic;
using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

internal sealed class PracticeSession {
    private readonly TechniqueState[] techniques = new TechniqueState[Technique.All.Count];
    private readonly Queue<Result> pending = new(4);

    internal PracticeSession(GameCapabilities capabilities) {
        Capabilities = capabilities;
        foreach (var entry in Technique.All) {
            var state = new TechniqueState(this, entry);
            techniques[entry.Index] = state;
            entry.Compose(this, state);
        }
    }

    internal bool Enabled { get; set; } = true;
    internal GameCapabilities Capabilities { get; }
    internal PinnedInputs Progress { get; } = new();
    internal TechniqueState this[Technique key] => techniques[key.Index];

    internal JumpActions Jumps { get; } = new();
    internal WallTiming Walls { get; } = new();
    internal SprintTiming Sprints { get; } = new();
    internal ContactDashes Contacts { get; } = new();
    internal DashCancels Cancels { get; } = new();
    internal AirActions Air { get; } = new();
    internal NailResets Nail { get; } = new();
    internal Silkspear Spears { get; } = new();
    internal Circlet Circlet { get; } = new();
    internal SilkCapacity Silk { get; } = new();

    internal Watch WatchedInputs {
        get {
            Watch inputs = Watch.None;
            foreach (var entry in Technique.All)
                if (this[entry].Active) inputs |= entry.Watch;
            return inputs;
        }
    }

    internal event Action<string, string>? NoticeReady;
    internal void Notice(string title, string message) => NoticeReady?.Invoke(title, message);

    internal void Publish(in Result result) => pending.Enqueue(result);
    internal bool TryRead(out Result result) => pending.TryDequeue(out result);
    internal void ClearFeedback() => pending.Clear();
}
