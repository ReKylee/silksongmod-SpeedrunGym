using HutongGames.PlayMaker;
using SpeedrunGym.Attempts;
using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Game;

internal sealed class CombatPractice {
    private enum AttackOrigin { Pogo, Sprint }

    private readonly PracticeSession session;
    private readonly PlayerInputs inputs;
    private readonly NailResets nail;
    private readonly DashCancels cancels;
    private readonly ContactDashes contacts;
    private readonly AirActions aerial;
    private readonly Silkspear spear;
    private readonly SpearProbe spearProbe;
    private readonly CircletEffects effects;
    private Pending<AttackOrigin> opening;
    private bool sprinting;
    private Tick? spentAt;
    private bool watchNail, watchCancels, watchPogo, watchClawline, watchSpear, watchAirActions;

    internal CombatPractice(PracticeSession session, PlayerInputs inputs) {
        this.session = session;
        this.inputs = inputs;
        nail = new(session);
        cancels = new(session);
        contacts = new(session);
        aerial = new(session);
        spear = new(session);
        spearProbe = new(spear);
        effects = new(session);
    }

    internal bool NeedsUpdate { get; private set; }
    internal bool Capacity { get; private set; }
    internal bool PinCapacity { get; private set; }
    internal bool Circlet { get; private set; }
    internal Watch Inputs { get; private set; }
    internal Watch Waiting {
        get {
            var watch = Watch.None;
            if (contacts.NeedsDash || cancels.Dash.Active) watch |= Watch.Dash;
            if (nail.Swing.Active || contacts.Slash.Active || cancels.Slash.Active) watch |= Watch.Attack;
            if (spear.Waiting) watch |= Watch.QuickCast;
            return watch;
        }
    }

    internal void Configure() {
        Capacity = session.Tracks(Technique.SilkCapacity);
        PinCapacity = session.Pinned?.Technique == Technique.SilkCapacity && session.Watches(Technique.SilkCapacity);
        if (!PinCapacity) spentAt = null;
        Circlet = session.Watches(Technique.SawtoothFloat) || session.Watches(Technique.SawtoothDoubleJump)
            || session.Watches(Technique.SawtoothPogo) || session.Watches(Technique.SawtoothTurnaround)
            || session.Watches(Technique.SawtoothRetrigger);
        watchSpear = session.Watches(Technique.Silkspear) || session.Watches(Technique.WallSpear)
            || session.Watches(Technique.TurnaroundSpear) || session.Watches(Technique.LandingSpear)
            || session.Watches(Technique.PogoSpear) || session.Watches(Technique.DashAttackSpear)
            || session.Watches(Technique.SpearDirection);
        watchNail = session.Watches(Technique.NeedleReset);
        watchAirActions = session.Watches(Technique.BrewMovement) || session.Watches(Technique.DashBind);
        watchCancels = cancels.Enabled;
        watchPogo = contacts.WatchesPogo;
        watchClawline = contacts.WatchesClawline;
        NeedsUpdate = watchNail || watchAirActions || watchCancels || watchPogo || watchClawline || watchSpear || Circlet || PinCapacity;
        Inputs = Watch.None;
        if (watchNail || watchCancels || watchClawline) Inputs |= Watch.Dash;
        if (watchNail || watchCancels || watchPogo || watchClawline) Inputs |= Watch.Attack;
        if (Circlet) Inputs |= Watch.Jump;
        if (session.Watches(Technique.DashAttackSpear) || session.Watches(Technique.PogoSpear)) Inputs |= Watch.QuickCast;

        if (!watchNail) nail.Cancel();
        if (!watchCancels) cancels.Clear();
        if (!Circlet) effects.Reset();
        if (!watchPogo && !watchClawline) contacts.Reset();
        if (!watchAirActions) aerial.Reset();
        if (!watchSpear) {
            spear.Reset();
            spearProbe.Unsubscribe();
        }
        else if (!session.Watches(Technique.WallSpear)) spearProbe.Unsubscribe();
        if (!watchSpear && !watchPogo) opening.Clear();
    }

    internal void BeforeHero(HeroController hero, Tick now) {
        if (watchNail) {
            nail.Expire(now);
            bool request = nail.WaitingForDash && !hero.cState.onGround
                && (inputs.Pressed(Control.Dash) || GameBindings.Queued(hero, Control.Dash));
            nail.BeforeHero(now, hero.cState.airDashing || hero.cState.dashing ? 0 : hero.attack_cooldown,
                request, hero.airDashed);
        }
        if (Circlet) {
            effects.Observe(now, hero.cState.facingRight);
            if (inputs.Released(Control.Jump)) effects.JumpReleased(now);
        }
        if (watchCancels || watchSpear) {
            if (hero.cState.isSprinting && !sprinting && !opening.Active) {
                if (watchCancels) cancels.OnSprint();
                session.Confirm(Technique.DashAttackSpear, Mark.Sprint);
            }
            sprinting = hero.cState.isSprinting;
            if (watchCancels && inputs.Released(Control.Dash)) cancels.OnRelease();
        }
        Expire(now);
    }

    internal void AfterHero(HeroController hero, Tick now) {
        if (watchAirActions) aerial.Observe(now, !hero.cState.onGround, hero.cState.isBinding);
        if (watchSpear) spear.FinishFrame(now);
        if (Circlet) effects.Observe(now, hero.cState.facingRight);
        Expire(now);
    }

    private void Expire(Tick now) {
        if (opening.Active && !opening.Recent(now, 1200)) {
            if (watchSpear) spear.Expire(SpearSource, now);
            opening.Clear();
        }
        if (watchPogo || watchClawline) contacts.Expire(now);
        if (watchCancels) cancels.Expire(now);
    }

    internal void Observe(Tick now, Control control, ActionSample sample) {
        if (control == Control.Dash) {
            contacts.Dash.Observe(now, control, sample);
            cancels.Dash.Observe(now, control, sample);
        }
        else {
            nail.Swing.Observe(now, control, sample);
            contacts.Slash.Observe(now, control, sample);
            cancels.Slash.Observe(now, control, sample);
        }
    }

    internal void BeforeAction(Tick now, Control control) {
        if (control == Control.Dash) {
            contacts.Dash.BeforeAction(now, control);
            cancels.Dash.BeforeAction(now, control);
        }
        else {
            nail.Swing.BeforeAction(now, control);
            contacts.Slash.BeforeAction(now, control);
            cancels.Slash.BeforeAction(now, control);
        }
    }

    internal void OnJump(Tick now) {
        if (watchCancels) cancels.OnJump(now);
        if (watchNail) nail.OnJump();
        if (watchPogo) contacts.OnJump();
        if (watchAirActions) aerial.OnJump(now);
        if (watchSpear) session.Confirm(Technique.LandingSpear, Mark.Jump);
        if (Circlet) effects.OnJump();
    }

    internal void OnLanding(Tick now) {
        contacts.EndClawline();
        contacts.EndPogo();
        if (watchAirActions) aerial.OnLanding();
        if (Circlet) effects.OnLanding();
        if (watchSpear) spear.OnLanding(now);
        if (watchCancels) cancels.OnLanding();
    }

    internal void OnCooldownReset(Tick now, float before) {
        if (watchNail) nail.OnCooldownReset(now, before);
    }

    internal bool OnDash(HeroController hero, in DashObservation dash) {
        bool claimed;
        if (contacts.Active) {
            cancels.Interrupt();
            bool canAttack = contacts.Dash.Active && dash.Downward && session.Watches(Technique.ClawlineCombo)
                && GameBindings.AcceptsInput(hero) && hero.CanAttack();
            claimed = contacts.OnDash(dash, Protected(hero), canAttack);
        }
        else {
            contacts.CancelSlash();
            claimed = watchCancels && cancels.OnDash(dash);
        }
        if (watchNail) {
            if (claimed) nail.Cancel();
            else nail.OnDash(dash);
        }
        if (watchAirActions) aerial.OnDash(dash);
        ClearOpening();
        return claimed;
    }

    internal void OnAttack(in AttackObservation attack) {
        if (PinCapacity) AfterSpend(attack.Time);
        contacts.OnSwing(attack);
        if (Circlet) effects.OnSwing();
        if (watchNail) nail.OnSwing(attack);
        if (watchCancels) cancels.OnSwing(attack);
        if (!opening.Active || opening.Value != AttackOrigin.Sprint || opening.At.Frame != attack.Time.Frame) {
            ClearOpening();
            contacts.EndPogo();
        }
    }

    internal void OnDownAttack(Tick now) {
        if (PinCapacity) AfterSpend(now);
        if (watchNail) nail.Cancel();
        if (watchCancels) cancels.Interrupt();
        if (Circlet) effects.DownAttack(now);
        if (watchPogo || watchClawline || watchSpear) contacts.OnDownAttack(now);
        if (!watchPogo && !watchSpear) return;
        if (!opening.Active || opening.Value != AttackOrigin.Pogo || opening.At.Frame != now.Frame)
            Open(AttackOrigin.Pogo, now);
        if (watchSpear) session.Confirm(Technique.PogoSpear, Mark.DownAttack);
    }

    private static bool Protected(HeroController hero) => hero.cState.downspikeInvulnerabilitySteps > 0;

    internal void OnBounce(HeroController hero, Tick now, bool harpoon) {
        if (contacts.IsClawlineRecoil(harpoon)) {
            ClearOpening();
            if (watchClawline) contacts.OnRecoil(now, Protected(hero));
            return;
        }

        if (!(watchPogo || watchSpear) || hero.isDashStabBouncing || opening.Active && opening.Value == AttackOrigin.Sprint) return;
        if (watchPogo) contacts.OnPogo(now, Protected(hero));
        if (!opening.Active) Open(AttackOrigin.Pogo, now);
        else opening.Set(now, AttackOrigin.Pogo);
    }

    private Technique SpearSource => opening.Value == AttackOrigin.Pogo ? Technique.PogoSpear : Technique.DashAttackSpear;

    private void Open(AttackOrigin origin, Tick now) {
        ClearOpening();
        opening.Set(now, origin);
        if (watchSpear) spearProbe.Open(SpearSource, now);
    }

    private void ClearOpening() {
        if (opening.Active && watchSpear) spear.CancelOpener(SpearSource);
        opening.Clear();
    }

    internal void OnState(HeroController hero, Fsm fsm, FsmState state, Tick now) {
        if (!NeedsUpdate) return;
        if ((watchSpear || watchPogo || watchCancels) && fsm == hero.sprintFSM?.Fsm) {
            if (state.Name == "Start Attack") {
                contacts.Reset();
                if (watchPogo || watchSpear) Open(AttackOrigin.Sprint, now);
                if (watchSpear) {
                    session.Confirm(Technique.DashAttackSpear, Mark.Sprint);
                    session.Confirm(Technique.DashAttackSpear, Mark.SprintAttack);
                }
                if (watchCancels) {
                    cancels.OnSprintAttack(now);
                    if (inputs.Released(Control.Dash)) cancels.OnRelease();
                }
            }
            else if ((watchPogo || watchSpear) && state.Name is "Hit Enemy" or "Dash Stab Bounce" or "SF Dash Stab Bounce") {
                contacts.EndPogo();
                if (!opening.Active || opening.Value != AttackOrigin.Sprint) Open(AttackOrigin.Sprint, now);
            }
        }
        else if (fsm == hero.harpoonDashFSM?.Fsm) OnClawline(hero, state.Name, now);
        else if (watchSpear && fsm == hero.silkSpecialFSM?.Fsm) OnSpear(hero, state.Name, now);
        else if (watchAirActions && fsm == hero.toolsFSM?.Fsm) {
            if (state.Name == "Flea Brew Start") aerial.OnBrew(now, !hero.cState.onGround);
            else if (state.Name == "Flea Brew Burst") aerial.Burst(now);
        }
        else if (Circlet) effects.Enter(hero, fsm, state.Name, now);
    }

    private void OnClawline(HeroController hero, string state, Tick now) {
        if (state == "Take Control") {
            ClearOpening();
            contacts.Reset();
            if (watchCancels) cancels.Interrupt();
            if (watchNail) nail.Cancel();
            return;
        }
        if (!watchClawline && !watchPogo && !watchSpear) return;
        switch (state) {
            case "Dash": case "Dash To Enemy": contacts.OnClawline(now, state == "Dash To Enemy", watchClawline); break;
            case "Enemy Bounce": contacts.OnEnemyBounce(Protected(hero)); break;
            case "Crust Wall": case "Tink Bounce?": case "Hook Bounce": contacts.OnObstacle(); break;
            case "Idle": contacts.OnIdle(); break;
            case "Cancel All": contacts.EndClawline(); break;
        }
    }

    internal void BeforeSkill(HeroController hero, Tick now) =>
        spearProbe.Sample(hero, now, inputs.Pressed(Control.QuickCast));

    internal void BeforeThrow(HeroController hero, Tick now) {
        if (watchCancels) cancels.Interrupt();
        if (!watchSpear || !opening.Active) return;
        if (SpearProbe.IsSpear(hero.willThrowTool)) spearProbe.Capture(hero, now);
        else ClearOpening();
    }

    internal void DirectionalCast(HeroController hero, Tick now) {
        if (opening.Active && session.Watches(Technique.SpearDirection)
            && GameBindings.Pressed(hero, Control.QuickCast)
            && GameBindings.Vertical(hero))
            spear.DirectionalInput(now);
    }

    private void OnSpear(HeroController hero, string state, Tick now) {
        switch (state) {
            case "N Throw Start":
                contacts.CancelSlash();
                cancels.Interrupt();
                spear.Start(now, opening.Recent(now, 1200) ? SpearSource : null, hero.animCtrl.IsPlayingTurn());
                opening.Clear();
                if (session.Watches(Technique.WallSpear)) spearProbe.WatchHits(hero);
                break;
            case "Start Throw": spear.OnRelease(); break;
            case "N Throw Recover": case "Special End": spear.Recover(); break;
            case "Cancel All": spear.CancelThrow(); break;
        }
    }

    internal Silkspear Spear => spear;
    internal CircletEffects Effects => effects;

    internal int BeforeSpend(HeroController hero) {
        spentAt = null;
        session.Cancel(Technique.SilkCapacity);
        var data = hero.playerData;
        if (!FullSpool(data) || !hero.willThrowTool || hero.willThrowTool.Type != ToolItemType.Skill) return 0;
        return data.silk;
    }

    internal void SpentSilk(Tick now) {
        spentAt = now;
        session.Confirm(Technique.SilkCapacity, Mark.Cast);
    }

    private void AfterSpend(Tick now) {
        if (now.Within(spentAt, 800)) {
            session.Confirm(Technique.SilkCapacity, Mark.Attack);
            session.Confirm(Technique.SilkCapacity, Mark.Finish);
        }
        spentAt = null;
    }

    private static bool FullSpool(PlayerData data) => data.silk >= data.CurrentSilkMax && data.silk >= data.SilkSkillCost;

    internal void OnSilkGain(PlayerData data, HitInstance hit) {
        bool generates = hit.SilkGeneration == HitSilkGeneration.Full
            || hit.SilkGeneration == HitSilkGeneration.FirstHit && hit.IsFirstHit;
        if (!generates || !FullSpool(data)) return;
        if (Skill(AttackToolBinding.Neutral) || Skill(AttackToolBinding.Up) || Skill(AttackToolBinding.Down))
            session.Report(Technique.SilkCapacity, Verdict.Observed, "Full spool. Cast before the next hit.");
    }

    private static bool Skill(AttackToolBinding binding) {
        var tool = ToolItemManager.GetBoundAttackTool(binding, ToolEquippedReadSource.Active, out _);
        return tool && tool!.Type == ToolItemType.Skill;
    }

    internal void Reset() {
        opening.Clear();
        sprinting = false;
        spentAt = null;
        nail.Clear();
        cancels.Clear();
        contacts.Reset();
        aerial.Reset();
        spear.Reset();
        spearProbe.Unsubscribe();
        effects.Reset();
    }
}
