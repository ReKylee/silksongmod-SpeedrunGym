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
    internal Watch Waiting => nail.Waiting | contacts.Waiting | cancels.Waiting | spear.Waiting;

    internal void Configure() {
        Capacity = session.Options.Tracks(Technique.SilkCapacity);
        PinCapacity = session.Progress.Selected?.Technique == Technique.SilkCapacity && session.Options.Watches(Technique.SilkCapacity);
        if (!PinCapacity) spentAt = null;
        Circlet = session.Options.Watches(Technique.SawtoothFloat) || session.Options.Watches(Technique.SawtoothDoubleJump)
            || session.Options.Watches(Technique.SawtoothPogo) || session.Options.Watches(Technique.SawtoothTurnaround)
            || session.Options.Watches(Technique.SawtoothRetrigger);
        watchSpear = session.Options.Watches(Technique.Silkspear) || session.Options.Watches(Technique.WallSpear)
            || session.Options.Watches(Technique.TurnaroundSpear) || session.Options.Watches(Technique.LandingSpear)
            || session.Options.Watches(Technique.PogoSpear) || session.Options.Watches(Technique.DashAttackSpear)
            || session.Options.Watches(Technique.SpearDirection);
        watchNail = session.Options.Watches(Technique.NeedleReset);
        watchAirActions = session.Options.Watches(Technique.BrewMovement) || session.Options.Watches(Technique.DashBind);
        watchCancels = cancels.Enabled;
        watchPogo = contacts.WatchesPogo;
        watchClawline = contacts.WatchesClawline;
        NeedsUpdate = watchNail || watchAirActions || watchCancels || watchPogo || watchClawline || watchSpear || Circlet || PinCapacity;
        Inputs = Watch.None;
        if (watchNail || watchCancels || session.Options.Watches(Technique.ClawlineDash)) Inputs |= Watch.Dash;
        if (watchNail || session.Options.Watches(Technique.DashSlashReset) || session.Options.Watches(Technique.TripleHit)
            || session.Options.Watches(Technique.PogoDashSlash) || session.Options.Watches(Technique.ClawlineCombo)) Inputs |= Watch.Attack;
        if (Circlet) Inputs |= Watch.Jump;
        if (session.Options.Watches(Technique.DashAttackSpear) || session.Options.Watches(Technique.PogoSpear)) Inputs |= Watch.QuickCast;

        if (!watchNail) nail.Reset();
        if (!watchCancels) cancels.Reset();
        if (!Circlet) effects.Reset();
        if (!watchPogo && !watchClawline) contacts.Reset();
        if (!watchAirActions) aerial.Reset();
        if (!watchSpear) {
            spear.Reset();
            spearProbe.Unsubscribe();
        }
        else if (!session.Options.Watches(Technique.WallSpear)) spearProbe.Unsubscribe();
        if (!watchSpear && !watchPogo) opening.Clear();
    }

    internal void BeforeHero(HeroController hero, Tick now) {
        Expire(now);
        if (watchNail) {
            bool request = nail.WaitingForDash && !hero.cState.onGround
                && (inputs[Control.Dash].Pressed || GameBindings.Queued(hero, Control.Dash));
            nail.BeforeHero(now, hero.cState.airDashing || hero.cState.dashing ? 0 : hero.attack_cooldown,
                request, hero.airDashed);
        }
        if (Circlet) {
            effects.Observe(now, hero.cState.facingRight);
            if (inputs[Control.Jump].Released) effects.JumpReleased(now);
        }
        if ((watchCancels || watchSpear) && hero.cState.isSprinting != sprinting) {
            sprinting = hero.cState.isSprinting;
            if (watchCancels) cancels.OnSprint(sprinting);
            if (watchSpear && !opening.Active) spear.OnSprint(sprinting);
        }
        if (watchCancels && inputs[Control.Dash].Released) cancels.OnRelease();
    }

    internal void AfterHero(HeroController hero, Tick now) {
        if (watchAirActions) aerial.Observe(now, !hero.cState.onGround, hero.cState.isBinding);
        if (watchSpear) spear.FinishFrame(now);
        if (Circlet) effects.Observe(now, hero.cState.facingRight);
    }

    private void Expire(Tick now) {
        if (watchNail) nail.Expire(now);
        if (Circlet) effects.Expire(now);
        if (spentAt.HasValue && !now.Within(spentAt, 800)) {
            session.Progress.Cancel(Technique.SilkCapacity);
            spentAt = null;
        }
        if (opening.Active && !opening.Recent(now, 1200)) {
            if (watchSpear) spear.Expire(SpearSource, now);
            if (watchPogo && opening.Value == AttackOrigin.Pogo && !contacts.Active) contacts.EndPogo();
            opening.Clear();
        }
        if (watchPogo || watchClawline) contacts.Expire(now);
        if (watchCancels) cancels.Expire(now);
    }

    internal void Observe(in ActionObservation observation) {
        if (watchNail) nail.Observe(observation);
        if (watchPogo || watchClawline) contacts.Observe(observation);
        if (watchCancels) cancels.Observe(observation);
    }

    internal void OnJump(Tick now) {
        if (watchCancels) cancels.OnJump(now);
        if (watchNail) nail.OnJump();
        if (watchPogo) contacts.OnJump();
        if (watchAirActions) aerial.OnJump(now);
        if (watchSpear) spear.OnJump();
        if (Circlet) effects.OnJump();
    }

    internal void OnLanding(Tick now) {
        if (watchNail) nail.OnLanding();
        if (watchClawline || watchPogo || watchSpear) contacts.EndClawline();
        if (watchPogo) contacts.EndPogo();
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
            bool canAttack = dash.Downward && contacts.CanStartCombo && GameBindings.AcceptsInput(hero) && hero.CanAttack();
            claimed = contacts.OnDash(dash, Protected(hero), canAttack);
        }
        else {
            contacts.CancelSlash();
            claimed = watchCancels && cancels.OnDash(dash);
        }
        if (watchNail) {
            if (claimed) nail.Reset();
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
        if (watchNail) nail.Reset();
        if (watchCancels) cancels.Interrupt();
        if (Circlet) effects.DownAttack(now);
        if (watchPogo || watchClawline || watchSpear) contacts.OnDownAttack(now);
        if (!watchPogo && !watchSpear) return;
        if (!opening.Active || opening.Value != AttackOrigin.Pogo || opening.At.Frame != now.Frame)
            Open(AttackOrigin.Pogo, now);
        if (watchSpear) session.Progress.Confirm(Technique.PogoSpear, Mark.DownAttack);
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

    internal bool NeedsState(Fsm fsm, HeroController hero, string state) =>
        (watchSpear || watchPogo || watchCancels) && fsm == hero.sprintFSM?.Fsm
        || (watchClawline || watchPogo || watchSpear || watchCancels || watchNail) && fsm == hero.harpoonDashFSM?.Fsm
        || watchSpear && fsm == hero.silkSpecialFSM?.Fsm
        || watchAirActions && fsm == hero.toolsFSM?.Fsm
        || Circlet && CircletEffects.NeedsState(fsm, state);

    internal void OnState(HeroController hero, Fsm fsm, FsmState state, Tick now) {
        if (fsm == hero.sprintFSM?.Fsm) {
            if (state.Name == "Start Attack") {
                contacts.Reset();
                if (watchPogo || watchSpear) Open(AttackOrigin.Sprint, now);
                if (watchSpear) {
                    session.Progress.Confirm(Technique.DashAttackSpear, Mark.Sprint);
                    session.Progress.Confirm(Technique.DashAttackSpear, Mark.SprintAttack);
                }
                if (watchCancels) {
                    cancels.OnSprintAttack(now);
                    if (inputs[Control.Dash].Released) cancels.OnRelease();
                }
            }
            else if ((watchPogo || watchSpear) && state.Name is "Hit Enemy" or "Dash Stab Bounce" or "SF Dash Stab Bounce") {
                contacts.EndPogo();
                if (!opening.Active || opening.Value != AttackOrigin.Sprint) Open(AttackOrigin.Sprint, now);
            }
        }
        else if (fsm == hero.harpoonDashFSM?.Fsm) OnClawline(hero, state.Name, now);
        else if (fsm == hero.silkSpecialFSM?.Fsm) OnSpear(hero, state.Name, now);
        else if (fsm == hero.toolsFSM?.Fsm) {
            if (state.Name == "Flea Brew Start") aerial.OnBrew(now, !hero.cState.onGround);
            else if (state.Name == "Flea Brew Burst") aerial.Burst(now, !hero.cState.onGround);
        }
        else effects.Enter(hero, fsm, state.Name, now);
    }

    private void OnClawline(HeroController hero, string state, Tick now) {
        if (state == "Take Control") {
            ClearOpening();
            contacts.Reset();
            if (watchCancels) cancels.Interrupt();
            if (watchNail) nail.Reset();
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
        spearProbe.Sample(hero, now, inputs[Control.QuickCast].Pressed);

    internal void BeforeThrow(HeroController hero, Tick now) {
        if (watchCancels) cancels.Interrupt();
        if (!watchSpear || !opening.Active) return;
        if (SpearProbe.IsSpear(hero.willThrowTool)) spearProbe.Capture(hero, now);
        else ClearOpening();
    }

    internal void DirectionalCast(HeroController hero, Tick now) {
        if (opening.Active && session.Options.Watches(Technique.SpearDirection)
            && GameBindings.LogicalPressed(hero, Control.QuickCast)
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
                if (session.Options.Watches(Technique.WallSpear)) spearProbe.WatchHits(hero);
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
        session.Progress.Cancel(Technique.SilkCapacity);
        var data = hero.playerData;
        if (!FullSpool(data) || !hero.willThrowTool || hero.willThrowTool.Type != ToolItemType.Skill) return 0;
        return data.silk;
    }

    internal void SpentSilk(Tick now) {
        spentAt = now;
        session.Progress.Confirm(Technique.SilkCapacity, Mark.Cast);
    }

    private void AfterSpend(Tick now) {
        if (!spentAt.HasValue) return;
        if (now.Within(spentAt, 800)) {
            session.Progress.Confirm(Technique.SilkCapacity, Mark.Attack);
            session.Progress.Confirm(Technique.SilkCapacity, Mark.Finish);
        }
        else session.Progress.Cancel(Technique.SilkCapacity);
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
        nail.Reset();
        cancels.Reset();
        contacts.Reset();
        aerial.Reset();
        spear.Reset();
        spearProbe.Unsubscribe();
        effects.Reset();
    }
}
