using System;
using System.Linq;
using R3;
using SpeedrunGym.Game;
using SpeedrunGym.Game.Hooks;
using SpeedrunGym.Sequences;

namespace SpeedrunGym.Inputs;

/// <summary>
/// Each confirmed move declares its event source and default prompts here.
/// Variants refine those moves without opening another subscription.
/// </summary>
internal static class Moves {
    internal static readonly InputTiming SlashTiming = new(Control.Attack, input => input.Hero.CanAttack());
    internal static readonly InputTiming SkillTiming = new(Control.Skill, input => input.CanCastSpear);

    internal static readonly Hook<Landing> Landing = new(new Prompt(null, "land"));

    // CanJump consumes ledge grace in the air. The grounded branch has no side effects.
    internal static readonly Hook<Jump> Jump = Timed<Jump>(
        new(Control.Jump, input => input.Hero.cState.onGround && input.Hero.CanJump()), JumpHook.Reset);
    internal static readonly Move<DoubleJump> DoubleJump = new(HeroEvents.DoubleJumped(),
        [.. Jump.Prompts, .. Control.Jump.Released.Prompts, Control.Jump.Press.WithContext("near target")]);
    private static readonly Prompt ApproachWall = Control.Move.Press.WithContext("toward wall");
    internal static readonly Hook<WallJump> WallJump = new(
        ApproachWall, new Prompt(null, "cling"), Control.Jump.Press);
    internal static readonly Hook<GameEvent> WallJumpAttempt = new(WallJumpHook.ObserveAttempts,
        prompts: [ApproachWall, Control.Jump.Buffer.WithContext("before contact")]);
    internal static readonly Move<Apex> Apex = new(ApexHook.Observe(Control.Jump.Released.Events));
    internal static readonly Move<Vault> Vault = new(VaultHook.DashVaults(),
        new Prompt(null, "approach low ledge"), Control.Sprint.Press);

    internal static readonly Hook<Dash> Dash = Timed<Dash>(Control.Sprint.Timing);
    internal static readonly Hook<DownDashEnd> DownDashEnd = new();
    internal static readonly Hook<Sprint> Sprint = Timed<Sprint>(Control.Sprint.Timing, hold: true);
    internal static readonly Hook<Clawline> Clawline = new(Control.Clawline.Press);
    private static readonly Prompt Hit = new(null, "Hit") { EffectFrame = "impact_slashes_050000" };
    internal static readonly Move<ClawlineHit> ClawlineHit = new(ClawlineHitHook.ClawlineConnected(), Hit);
    internal static readonly Hook<Float> Float = new(Control.Jump.Hold);
    internal static readonly Hook<Bind> Bind = new(Control.Bind.Hold);

    internal static readonly Hook<Slash> Slash = Timed<Slash>(SlashTiming);
    internal static readonly Hook<SprintAttack> SprintAttack = new([.. Sprint.Prompts, .. Slash.Prompts]);
    internal static readonly Hook<Cast> Casts = new(Control.Skill.Press);
    internal static readonly Move<SpearWindup> SpearWindup = Timed(SkillTiming, SpearHook.Started());
    internal static readonly Hook<VerticalToolInput> ToolSelected = new(
        events => events.Do(onDispose: SpearHook.CancelSelection).Share());
    internal static readonly Move<SpearEnd> SpearEnd = new(SpearHook.Ended());
    internal static readonly Hook<SpearContact> SpearContact = new(SpearHook.ObserveContact);
    internal static readonly Hook<Circlet> Circlet = new([.. Float.Prompts]);
    internal static readonly Hook<CircletEnd> CircletEnd = new(new Prompt(null, "slash ends"));
    internal static readonly Hook<SilkHit> SilkHit = new();

    internal static readonly Move<RoomExit> RoomExit = new(TransitionHook.RoomExited(), new Prompt(null, "room edge"));
    internal static readonly Move<RoomEntry> RoomEntry = new(TransitionHook.RoomEntered(),
        [.. Sprint.Prompts, .. RoomExit.Prompts, .. Control.Sprint.Released.Prompts]);
    internal static readonly Move<Brew> StartBrew = new(BrewHook.Events.OfType<GameEvent?, Brew>(),
        [.. Dash.Prompts, .. Jump.Prompts, new(Control.Skill, "Brew")]);
    internal static readonly Move<BrewBurst> BrewBurst = new(BrewHook.Events.OfType<GameEvent?, BrewBurst>(), new Prompt(null, "drink"));
    internal static readonly Move<BrewEnd> BrewEnd = new(BrewHook.Events.OfType<GameEvent?, BrewEnd>());

    internal static readonly Pattern<Jump> ShortJump = Jump with { Prompts = [Control.Jump.Short] };
    internal static readonly Pattern<Jump> SprintLaunch = Jump.Where(jump => jump.Sprinting) with {
        Prompts = [.. Sprint.Prompts, .. Jump.Prompts]
    };
    internal static readonly Pattern<Dash> AirDash = Dash.Where(dash => dash.Airborne);
    internal static readonly Pattern<Dash> ForwardDash = Dash.Where(dash => dash.Direction.IsHorizontal);
    internal static readonly Pattern<Dash> ForwardAirDash = AirDash.Where(dash => dash.Direction.IsHorizontal);
    internal static readonly Pattern<Dash> DownDash = Downward(Dash, dash => dash.Direction);

    internal static readonly Pattern<Slash> AirSlash = Slash.Where(slash => slash.Airborne);
    internal static readonly Pattern<Slash> TurnSlash = Slash with {
        Prompts = [Control.Move.Turn, Slash.Prompts.Single() with { Together = true }]
    };
    internal static readonly Pattern<Slash> GroundSlash = Slash.Where(slash => !slash.Airborne);

    // Pogo Spear works even on a miss. Use PogoHit when contact matters.
    internal static readonly Pattern<Slash> Pogo = Downward(Slash, slash => slash.Direction);
    internal static readonly Hook<PogoHit> PogoHit = new(
        [.. Jump.Prompts, .. Pogo.Prompts, Hit]);
    // A single downward strike can trigger both an object bounce and the attack's own recoil.
    internal static readonly Hook<PogoHit> PogoContact = new(
        objects => PogoHit.Events.Merge(objects).DistinctUntilChangedBy(hit => hit.Frame),
        prompts: [.. PogoHit.Prompts]);
    internal static readonly Pattern<Slash> Dive = Pogo.Where(slash => slash.Downspike);

    internal static Pattern<Cast> Cast(Skill skill) => Casts.Where(cast => cast.Skill == skill);

    // Down modifies one confirmed action. It may already be held when that action starts.
    private static Pattern<T> Downward<T>(Pattern<T> action, Func<T, Direction> direction) =>
        action.Where(value => direction(value) == Direction.Down) with {
            Prompts = [Control.Down.Press, action.Prompts.Single() with { Together = true }]
        };

    private static Hook<T> Timed<T>(InputTiming timing, Action? reset = null, bool hold = false) where T : InputEvent =>
        new(events => timing.Bind(reset == null ? events : events.Do(onDispose: reset)),
            timing, hold ? timing.Button.Hold : timing.Button.Press);

    private static Move<T> Timed<T>(InputTiming timing, Observable<T> events) where T : InputEvent =>
        new(timing.Bind(events), timing, timing.Button.Press);

    extension(Direction direction) {
        internal bool IsHorizontal => direction is Direction.Left or Direction.Right;
    }
}
