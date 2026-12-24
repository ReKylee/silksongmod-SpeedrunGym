using HutongGames.PlayMaker;
using UnityEngine;
using SpeedrunGym.Attempts;
using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game;

internal sealed class SpearProbe(Silkspear spear) {
    private FsmFloat? cooldown;
    private PlayMakerFSM? owner;
    private DamageEnemies? damager;

    internal static bool IsSpear(ToolItem? tool) => tool && tool!.Usage.FsmEventName == "NEEDLE THROW";

    private bool Ready(HeroController hero, Tick now) {
        if (!ReferenceEquals(owner, hero.silkSpecialFSM)) {
            owner = hero.silkSpecialFSM;
            cooldown = owner?.FsmVariables.FindFsmFloat("Needle Throw Cooldown");
        }
        return now.Seconds >= hero.canThrowTime && (cooldown == null || Time.time >= cooldown.Value)
            && hero.playerData.silk >= hero.playerData.SilkSkillCost;
    }

    internal void Sample(HeroController hero, Tick now, bool pressed) {
        bool ready = Ready(hero, now);
        // The parameterless overload selects a tool and can show failure feedback.
        bool available = ready && GameBindings.AcceptsInput(hero) && hero.CanThrowTool(false);
        var action = GameBindings.Resolve(hero.inputHandler.inputActions, Control.QuickCast);
        bool selected = !GameBindings.Vertical(hero);
        bool expired = selected && ready && action.IsPressed && hero.toolThrowQueueing
            && hero.toolThrowQueueSteps > hero.TOOLTHROW_QUEUE_STEPS
            && IsSpear(ToolItemManager.GetBoundAttackTool(AttackToolBinding.Neutral, ToolEquippedReadSource.Active, out _));
        spear.Observe(now, new ActionSample(available, GameBindings.Queued(hero, QueuedAction.QuickCast), pressed || action.WasPressed),
            selected, expired);
    }

    internal void Capture(HeroController hero, Tick now) {
        bool clear = !GameBindings.Vertical(hero);
        var input = spear.Waiting == Watch.None ? default
            : new ActionSample(Ready(hero, now), GameBindings.Queued(hero, QueuedAction.QuickCast));
        spear.Capture(now, input, GameBindings.Horizontal(hero) == 0, clear);
    }

    internal void WatchHits(HeroController hero) {
        var damage = hero.silkSpecialFSM?.FsmVariables.FindFsmGameObject("Needle Damage")?.Value;
        if (damager != null && damager.gameObject == damage) return;
        Unsubscribe();
        if (damage == null || !damage.TryGetComponent<DamageEnemies>(out var source)) return;
        damager = source;
        source.DamagedEnemy += spear.OnHit;
    }

    internal void Unsubscribe() {
        if (damager != null) damager.DamagedEnemy -= spear.OnHit;
        damager = null;
        owner = null;
        cooldown = null;
    }
}
