using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;

namespace SpeedrunGym.Inputs;

internal sealed class PracticeInputs {
    internal readonly Control<JumpLaunch> Jump = new("Jump");
    internal readonly Control<DashMove> Dash = new("Dash", "Sprint", Ability.Dash);
    internal readonly Control<Swing> Attack = new("Attack");
    internal readonly Control<Tick> Cast = new("Cast", "Bind", Ability.Bind);
    internal readonly Control QuickCast = new("Quick Cast", "Skill");
    internal readonly Control<Tick> Harpoon = new("Super Dash", "Clawline", Ability.Clawline);
    internal readonly Control Up = new("Up");
    internal readonly Control Down = new("Down");
    internal readonly Control Left = new("Left");
    internal readonly Control Right = new("Right");
    internal readonly Control Move = new(null, "Move");

    internal Signal<Tick> WallJumped { get; } = new();
    internal Signal<Tick> ScriptedJumped { get; } = new();
    internal Signal<Tick> SprintStarted { get; }
    internal Signal<Tick> SprintStopped { get; } = new();
    internal Signal<Tick> SprintAttack { get; }
    internal ActionTiming DownAttack { get; } = new();

    internal Signal<Swing> Pogo { get; }
    internal Signal<Swing> Needle { get; }
    internal Signal<Swing> SideSlash { get; }
    internal Signal<Swing> VerticalSlash { get; }
    internal Signal<DashMove> DownDash { get; }
    internal Signal<DashMove> ForwardDash { get; }

    internal PracticeInputs() {
        SprintStarted = new(Prompt.Hold(Dash));
        SprintAttack = new(Prompt.Press(Attack));
        (Pogo, Needle) = Attack.Performed.Split(swing => swing.Downward, Ability.None,
            Prompt.Press(Down), Prompt.With(Attack));
        (SideSlash, VerticalSlash) = Attack.Performed.Split(swing => swing.Sideways);
        (DownDash, ForwardDash) = Dash.Performed.Split(dash => dash.Downward, Ability.DownDash,
            Prompt.Press(Down), Prompt.With(Dash));
    }
}

internal enum Edge { None, Pressed, Released }

internal readonly struct ControlState(bool held, Edge edge = Edge.None) {
    internal bool Held { get; } = held;
    internal Edge Edge { get; } = edge;
    internal bool Pressed => Edge == Edge.Pressed;
    internal bool Buffered => Held && !Pressed;
}

internal sealed class Control<T> : Control {
    internal Signal<T> Performed { get; }

    internal Control(string actionName, string? label = null, Ability requires = Ability.None)
        : base(actionName, label, requires) => Performed = new(Prompt.Press(this));
}

internal class Control {
    private ControlState state;
    private int? frame;

    internal int? PendingFrame { get; private set; }
    internal string? ActionName { get; }
    internal string Label { get; }
    internal Ability Requires { get; }
    private ActionTiming? timing;
    internal ActionTiming Timing => timing ??= new();
    internal bool Held => state.Held;
    internal Signal<Tick> Pressed { get; }
    internal Signal<Tick> Released { get; }

    internal Control(string? actionName, string? label = null, Ability requires = Ability.None) {
        ActionName = actionName;
        Label = label ?? actionName!;
        Requires = requires;
        Pressed = new(Prompt.Press(this));
        Released = new(Prompt.Release(this));
    }

    internal ControlState At(int now) => frame == now ? state : new(Held);

    internal bool Changed(int now, bool held) {
        Commit(now, held);
        if (PendingFrame == now || state.Edge == Edge.None) return false;
        PendingFrame = now;
        return true;
    }

    internal void Commit(int now, bool held) {
        bool previous = frame == now && state.Edge != Edge.None ? !Held : Held;
        state = new(held, held == previous ? Edge.None : held ? Edge.Pressed : Edge.Released);
        frame = now;
    }

    internal void Reset(bool held) {
        PendingFrame = frame = null;
        state = new(held);
    }
}

internal readonly struct Prompt(Control? key, string cue = "", bool together = false) {
    internal Control? Key => key;
    internal bool Together => together;
    internal string Label => key?.Label ?? cue;
    internal string Cue => key == null ? "" : cue;

    internal static Prompt Press(Control key, string cue = "") => new(key, cue);
    internal static Prompt With(Control key, string cue = "") => new(key, cue, true);
    internal static Prompt Hold(Control key) => new(key, "hold");
    internal static Prompt Release(Control key) => new(key, "release");
    internal static Prompt Note(string text) => new(null, text);
}
