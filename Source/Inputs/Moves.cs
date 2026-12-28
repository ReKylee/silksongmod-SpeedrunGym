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
    internal static readonly Move<Landing> Landing = new(LandingHook.Landed.Events, new Prompt(null, "land"));
    internal static readonly Move<Jump> Jump = Timed(Control.Jump, JumpHook.Jumped.Events);
    internal static readonly Move<DoubleJump> DoubleJump = new(HeroEvents.DoubleJumped(),
        [.. Jump.Prompts, Control.Jump.Release, Control.Jump.Press.WithContext("near target")]);
    private static readonly Prompt ApproachWall = Control.Move.Press.WithContext("toward wall");
    internal static readonly Move<WallJump> WallJump = new(WallJumpHook.Launched.Events,
        ApproachWall, new Prompt(null, "cling"), Control.Jump.Press);
    internal static readonly Move<GameEvent> WallJumpAttempt = new(WallJumpHook.ObserveAttempts(),
        ApproachWall, Control.Jump.Buffer.WithContext("before contact"));
    internal static readonly Move<Apex> Apex = new(ApexHook.Observe(Control.Jump.Releases));
    internal static readonly Move<Vault> Vault = new(VaultHook.DashVaults(),
        new Prompt(null, "approach low ledge"), Control.Sprint.Press);

    internal static readonly Move<Dash> Dash = Timed(Control.Sprint, DashHook.Dashed.Events);
    internal static readonly Move<DownDashEnd> DownDashEnd = new(DownDashHook.Ended.Events);
    internal static readonly Move<Sprint> Sprint = Timed(Control.Sprint, HeroStateHook.SprintStarted.Events, hold: true);
    internal static readonly Move<Clawline> Clawline = new(
        ClawlineHitHook.Events.OfType<GameEvent?, Clawline>(), Control.Clawline.Press);
    private static readonly Prompt Hit = new(null, "Hit") { EffectFrame = "impact_slashes_050000" };
    internal static readonly Move<ClawlineHit> ClawlineHit = new(ClawlineHitHook.Events.OfType<GameEvent?, ClawlineHit>(), Hit);
    internal static readonly Move<Float> Float = new(HeroEvents.CloakOpened(), Control.Jump.Hold);
    internal static readonly Move<Bind> Bind = new(HeroStateHook.BindStarted.Events, Control.Bind.Hold);

    internal static readonly Move<Slash> Slash = Timed(Control.Attack, SlashHook.Swung.Events);
    internal static readonly Move<SprintAttack> SprintAttack = new(SprintAttackHook.Attacked.Events, [.. Sprint.Prompts, .. Slash.Prompts]);
    internal static readonly Move<Cast> Casts = new(CastHook.SkillCast.Events, Control.Skill.Press);
    internal static readonly Move<SpearWindup> SpearWindup = Timed(Control.Skill, SpearHook.Started());
    internal static readonly Move<VerticalToolInput> ToolSelected = new(SpearHook.ToolSelected.Events);
    internal static readonly Move<SpearEnd> SpearEnd = new(SpearHook.Ended());
    internal static readonly Move<SpearContact> SpearContact = new(
        SpearHook.ObserveContact(SpearWindup.Events, SpearEnd.Events));
    internal static readonly Move<Circlet> Circlet = new(CircletHook.Started.Events, [.. Float.Prompts]);
    internal static readonly Move<CircletEnd> CircletEnd = new(CircletHook.Ended.Events, new Prompt(null, "slash ends"));
    internal static readonly Move<SilkHit> SilkHit = new(SilkHitHook.Hit.Events);

    internal static readonly Move<RoomExit> RoomExit = new(TransitionHook.RoomExited(), new Prompt(null, "room edge"));
    internal static readonly Move<RoomEntry> RoomEntry = new(TransitionHook.RoomEntered(),
        [.. Sprint.Prompts, .. RoomExit.Prompts, Control.Sprint.Release]);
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
    internal static readonly Move<PogoHit> PogoHit = new(PogoHitHook.Bounced.Events,
        [.. Jump.Prompts, .. Pogo.Prompts, Hit]);
    // A single downward strike can trigger both an object bounce and the attack's own recoil.
    internal static readonly Move<PogoHit> PogoContact = new(
        PogoHit.Events.Merge(ObjectPogoHook.Hit.Events).DistinctUntilChangedBy(hit => hit.Frame).Share(),
        [.. PogoHit.Prompts]);
    internal static readonly Pattern<Slash> Dive = Pogo.Where(slash => slash.Downspike);

    // A new launch or attack can replace the action being measured. Landing, Jump
    // and Dash remain separate because they also finish many of these sequences.
    internal static readonly Pattern<GameAction> Relaunch = DoubleJump | WallJump | Clawline;
    internal static readonly Pattern<GameAction> Attack = Slash | SprintAttack | Casts;
    internal static readonly Pattern<GameAction> FlightInterrupted = Relaunch | Attack | Bind | Float;

    internal static Pattern<Cast> Cast(Skill skill) => Casts.Where(cast => cast.Skill == skill);

    // Down modifies one confirmed action. It may already be held when that action starts.
    private static Pattern<T> Downward<T>(Pattern<T> action, Func<T, Direction> direction) =>
        action.Where(value => direction(value) == Direction.Down) with {
            Prompts = [Control.Down.Press, action.Prompts.Single() with { Together = true }]
        };

    private static Move<T> Timed<T>(Control.TimedKey key, Observable<T> events, bool hold = false)
        where T : InputEvent => new(key.Timing.Bind(events), key.Timing, hold ? key.Hold : key.Press);

    extension(Direction direction) {
        internal bool IsHorizontal => direction is Direction.Left or Direction.Right;
    }
}
