using HutongGames.PlayMaker;
using SpeedrunGym.Attempts;
using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Game;

internal sealed class CombatPractice {
    private readonly PlayerInputs inputs;
    private readonly NailResets nail;
    private readonly DashCancels cancels;
    private readonly ContactDashes contacts;
    private readonly AirActions aerial;
    private readonly SilkCapacity capacity;
    private readonly Silkspear spear;
    private readonly SpearProbe spearProbe;
    private readonly CircletEffects effects;
    private bool sprinting;
    private bool watchAir, watchCancels, watchPogo, watchClawline, watchSpear, watchOpening, watchSprint;

    internal CombatPractice(PracticeSession session, PlayerInputs inputs) {
        this.inputs = inputs;
        nail = session.Nail;
        aerial = session.Air;
        capacity = session.Silk;
        cancels = session.Cancels;
        contacts = session.Contacts;
        spear = session.Spears;
        spearProbe = new(spear);
        effects = new(session.Circlet);
    }

    internal bool NeedsUpdate { get; private set; }
    internal bool WatchesRecovery { get; private set; }
    internal bool Capacity => capacity.Spends.Tracked;
    internal bool PinCapacity { get; private set; }
    internal bool Circlet { get; private set; }
    internal Silkspear Spear => spear;
    internal CircletEffects Effects => effects;
    internal Watch Waiting => nail.Waiting | contacts.Waiting | cancels.Waiting | spear.Waiting;

    internal void Configure() {
        spear.Configure();
        effects.Configure();
        PinCapacity = capacity.Spends.Pinned;
        WatchesRecovery = nail.Enabled;
        watchAir = aerial.Enabled;
        Circlet = effects.Enabled;
        watchSpear = spear.Enabled;
        watchCancels = cancels.Enabled;
        watchPogo = contacts.WatchesPogo;
        watchClawline = contacts.WatchesClawline;
        watchOpening = watchPogo || spear.WatchesOpeners;
        watchSprint = watchCancels || spear.WatchesSprint;
        NeedsUpdate = WatchesRecovery || watchAir || watchCancels || watchPogo || watchClawline
            || watchSpear || Circlet || PinCapacity;

        if (!WatchesRecovery) nail.Reset();
        if (!watchCancels) cancels.Reset();
        if (!Circlet) effects.Reset();
        if (!watchPogo && !watchClawline) contacts.Reset();
        if (!watchAir) aerial.Reset();
        if (!PinCapacity) capacity.Spends.Reset();
        if (!watchSpear) spear.Reset();
        if (!spear.WatchesWall) spearProbe.Unsubscribe();
        if (!watchSprint) sprinting = false;
    }

    internal void BeforeHero(HeroController hero, Tick now) {
        var state = hero.cState;
        if (WatchesRecovery) {
            nail.Expire(now);
            bool request = nail.WaitingForDash && !state.onGround
                && (inputs[Control.Dash].Pressed || GameBindings.Queued(hero, QueuedAction.Dash));
            nail.BeforeHero(now, state.airDashing || state.dashing ? 0 : hero.attack_cooldown, request, hero.airDashed);
        }
        if (Circlet) {
            effects.Expire(now);
            if (effects.Watching) effects.Observe(now, state.facingRight);
            if (inputs[Control.Jump].Released) effects.JumpReleased(now);
        }
        if (watchOpening) spear.Expire(now);
        if (watchPogo || watchClawline) contacts.Expire(now);
        if (PinCapacity) capacity.Spends.Expire(now);
        if (watchCancels) cancels.Expire(now);
        if (watchSprint && state.isSprinting != sprinting) {
            sprinting = state.isSprinting;
            if (watchCancels) cancels.OnSprint(sprinting);
            if (spear.WatchesSprint) spear.OnSprint(sprinting);
        }
        if (watchCancels && inputs[Control.Dash].Released) cancels.OnRelease();
    }

    internal void AfterHero(HeroController hero, Tick now) {
        if (watchAir) aerial.Observe(now, !hero.cState.onGround, hero.cState.isBinding);
        if (watchSpear) spear.FinishFrame(now);
        if (effects.Watching) effects.Observe(now, hero.cState.facingRight);
    }

    internal void Observe(in ActionObservation observation) {
        if (nail.Waiting != Watch.None) nail.Observe(observation);
        if (contacts.Waiting != Watch.None) contacts.Observe(observation);
        if (cancels.Waiting != Watch.None) cancels.Observe(observation);
    }

    internal void OnJump(Tick now) {
        if (watchCancels) cancels.OnJump(now);
        if (WatchesRecovery) nail.OnJump();
        if (watchPogo) contacts.OnJump();
        if (watchAir) aerial.OnJump(now);
        if (watchSpear) spear.OnJump();
        if (Circlet) effects.OnJump();
    }

    internal void OnLanding(Tick now) {
        if (WatchesRecovery) nail.OnLanding();
        if (watchClawline || watchOpening) contacts.EndClawline();
        if (watchPogo) contacts.EndPogo();
        if (watchAir) aerial.OnLanding();
        if (Circlet) effects.OnLanding();
        if (watchSpear) spear.OnLanding(now);
        if (watchCancels) cancels.OnLanding();
    }

    internal void OnCooldownReset(Tick now, float before) {
        if (WatchesRecovery) nail.OnCooldownReset(now, before);
    }

    internal bool OnDash(HeroController hero, in DashObservation dash) {
        bool claimed;
        if (contacts.Active) {
            if (watchCancels) cancels.Interrupt();
            bool canAttack = dash.Downward && contacts.CanStartCombo && GameBindings.AcceptsInput(hero) && hero.CanAttack();
            claimed = contacts.OnDash(dash, Protected(hero), canAttack);
        }
        else {
            contacts.CancelSlash();
            claimed = watchCancels && cancels.OnDash(dash);
        }
        if (WatchesRecovery) {
            if (claimed) nail.Reset();
            else nail.OnDash(dash);
        }
        if (watchAir) aerial.OnDash(dash, hero.cState.isBinding);
        spear.CancelOpener();
        return claimed;
    }

    internal void OnAttack(in AttackObservation attack) {
        if (PinCapacity) capacity.Attack(attack.Time);
        if (watchPogo || watchClawline) contacts.OnSwing(attack);
        if (Circlet) effects.OnSwing();
        if (WatchesRecovery) nail.OnSwing(attack);
        if (watchCancels) cancels.OnSwing(attack);
        if (watchOpening) spear.OnSwing(attack.Time);
        if (watchPogo) contacts.EndPogo();
    }

    internal void OnDownAttack(Tick now) {
        if (PinCapacity) capacity.Attack(now);
        if (WatchesRecovery) nail.Reset();
        if (watchCancels) cancels.Interrupt();
        if (Circlet) effects.DownAttack(now);
        if (watchOpening || watchClawline) contacts.OnDownAttack(now);
        if (watchOpening) spear.OnDownAttack(now);
    }

    private static bool Protected(HeroController hero) => hero.cState.downspikeInvulnerabilitySteps > 0;

    internal void OnBounce(HeroController hero, Tick now, bool harpoon) {
        if (contacts.IsClawlineRecoil(harpoon)) {
            spear.CancelOpener();
            if (watchClawline) contacts.OnRecoil(now, Protected(hero));
            return;
        }
        if (!watchOpening || hero.isDashStabBouncing || spear.SprintAttack) return;
        if (watchPogo) contacts.OnPogo(now, Protected(hero));
        spear.OnPogo(now);
    }

    internal bool NeedsState(Fsm fsm, HeroController hero, string state) => state switch {
        "Start Attack" => (watchOpening || watchCancels || watchClawline) && fsm == hero.sprintFSM?.Fsm,
        "Hit Enemy" or "Dash Stab Bounce" or "SF Dash Stab Bounce" => watchOpening && fsm == hero.sprintFSM?.Fsm,
        "Take Control" => (watchClawline || watchOpening || watchCancels || WatchesRecovery) && fsm == hero.harpoonDashFSM?.Fsm,
        "Dash" or "Dash To Enemy" or "Enemy Bounce" or "Crust Wall" or "Tink Bounce?" or "Hook Bounce" or "Idle" =>
            (watchClawline || watchOpening) && fsm == hero.harpoonDashFSM?.Fsm,
        "N Throw Start" => (watchSpear || watchCancels || watchPogo || watchClawline) && fsm == hero.silkSpecialFSM?.Fsm,
        "Start Throw" or "N Throw Recover" or "Special End" => watchSpear && fsm == hero.silkSpecialFSM?.Fsm,
        "Cancel All" => watchSpear && fsm == hero.silkSpecialFSM?.Fsm
            || (watchClawline || watchOpening) && fsm == hero.harpoonDashFSM?.Fsm,
        "Flea Brew Start" or "Flea Brew Burst" => aerial.Brew.Enabled && fsm == hero.toolsFSM?.Fsm,
        _ => Circlet && CircletEffects.NeedsState(fsm, state)
    };

    internal void OnState(HeroController hero, Fsm fsm, FsmState state, Tick now) {
        switch (state.Name) {
            case "Start Attack":
                contacts.Reset();
                if (watchOpening) spear.OnSprintAttack(now, false);
                if (watchCancels) {
                    cancels.OnSprintAttack(now);
                    if (inputs[Control.Dash].Released) cancels.OnRelease();
                }
                break;
            case "Hit Enemy": case "Dash Stab Bounce": case "SF Dash Stab Bounce":
                contacts.EndPogo();
                spear.OnSprintAttack(now, true);
                break;
            case "Take Control":
                spear.CancelOpener();
                contacts.Reset();
                if (watchCancels) cancels.Interrupt();
                if (WatchesRecovery) nail.Reset();
                break;
            case "Dash": case "Dash To Enemy": contacts.OnClawline(now, state.Name == "Dash To Enemy"); break;
            case "Enemy Bounce": contacts.OnEnemyBounce(Protected(hero)); break;
            case "Crust Wall": case "Tink Bounce?": case "Hook Bounce": contacts.OnObstacle(); break;
            case "Idle": contacts.OnIdle(); break;
            case "N Throw Start":
                contacts.CancelSlash();
                if (watchCancels) cancels.Interrupt();
                if (watchSpear) {
                    spear.Start(now, hero.animCtrl.IsPlayingTurn());
                    if (spear.WatchesWall) spearProbe.WatchHits(hero);
                }
                else spear.CancelOpener();
                break;
            case "Start Throw": spear.OnRelease(); break;
            case "N Throw Recover": case "Special End": spear.Recover(); break;
            case "Cancel All":
                if (fsm == hero.silkSpecialFSM?.Fsm) spear.CancelThrow();
                else contacts.EndClawline();
                break;
            case "Flea Brew Start": aerial.OnBrew(now, !hero.cState.onGround); break;
            case "Flea Brew Burst": aerial.Burst(now, !hero.cState.onGround); break;
            default: effects.Enter(hero, fsm, state.Name, now); break;
        }
    }

    internal void BeforeSkill(HeroController hero, Tick now) =>
        spearProbe.Sample(hero, now, inputs[Control.QuickCast].Pressed);

    internal void BeforeThrow(HeroController hero, Tick now) {
        if (watchCancels) cancels.Interrupt();
        if (!spear.HasOpener) return;
        if (watchSpear && SpearProbe.IsSpear(hero.willThrowTool)) spearProbe.Capture(hero, now);
        else spear.CancelOpener();
    }

    internal void DirectionalCast(HeroController hero, Tick now) {
        if (GameBindings.LogicalPressed(hero, Control.QuickCast) && GameBindings.Vertical(hero))
            spear.DirectionalInput(now);
    }

    internal int BeforeSpend(HeroController hero) {
        capacity.Spends.Reset();
        var data = hero.playerData;
        if (!FullSpool(data) || !hero.willThrowTool || hero.willThrowTool.Type != ToolItemType.Skill) return 0;
        return data.silk;
    }

    internal void SpentSilk(Tick now) => capacity.Spend(now);

    private static bool FullSpool(PlayerData data) => data.silk >= data.CurrentSilkMax && data.silk >= data.SilkSkillCost;

    internal void OnSilkGain(PlayerData data, HitInstance hit) {
        bool generates = hit.SilkGeneration == HitSilkGeneration.Full
            || hit.SilkGeneration == HitSilkGeneration.FirstHit && hit.IsFirstHit;
        if (!generates || !FullSpool(data)) return;
        if (Skill(AttackToolBinding.Neutral) || Skill(AttackToolBinding.Up) || Skill(AttackToolBinding.Down))
            capacity.Waste();
    }

    private static bool Skill(AttackToolBinding binding) {
        var tool = ToolItemManager.GetBoundAttackTool(binding, ToolEquippedReadSource.Active, out _);
        return tool && tool!.Type == ToolItemType.Skill;
    }

    internal void Reset() {
        sprinting = false;
        capacity.Spends.Reset();
        nail.Reset();
        cancels.Reset();
        contacts.Reset();
        aerial.Reset();
        spear.Reset();
        spearProbe.Unsubscribe();
        effects.Reset();
    }
}
