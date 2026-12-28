using System.Collections;
using R3;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

internal static class SpearHook {
    internal static readonly Hook<VerticalToolInput> ToolSelected = new(CancelSelection);

    private static readonly Hook<SpearContact> WallContact = new();

    private static VerticalToolInput? pending;
    private static ulong? selectedTick;
    private static int windupFrame = -1;
    private static readonly Observable<FsmState> states =
        HeroEvents.ForHero(hero => HeroEvents.States(hero, h => h.silkSpecialFSM));

    // ThrowTool can turn Hornet and take over animation before the Turn clip starts.
    // Ignore wall launches and the automatic flip inside the skill's own setup.
    private static readonly Observable<int> turnFrames = HeroEvents.ForHero(hero =>
        Observable.FromEvent(
                handler => hero.FlippedSprite += handler,
                handler => hero.FlippedSprite -= handler)
            .Select(_ => hero.cState.wallSliding || FsmExecutionStack.ExecutingFsm == hero.silkSpecialFSM?.Fsm
                ? -1 : Time.frameCount)
            .Prepend(-1));

    internal static Observable<SpearWindup> Started() => states
        .Where(state => state.Name == "N Throw Start")
        .WithLatestFrom(turnFrames, (_, turnFrame) => {
            windupFrame = Time.frameCount;
            var hero = HeroController.UnsafeInstance;
            var input = GameManager.UnsafeInstance.inputHandler.inputActions;
            float horizontal = Control.Move.Read(input);
            bool turnedIntoCast = turnFrame == windupFrame && (hero.cState.facingRight ? horizontal > 0 : horizontal < 0);
            return new SpearWindup(Time.timeAsDouble, turnedIntoCast || hero.AnimCtrl.IsPlayingTurn(),
                horizontal != 0, VerticalHeld(input)) { Grounded = hero.cState.onGround };
        });

    internal static void CancelSelection() {
        pending = null;
        selectedTick = null;
    }

    private static bool VerticalHeld(HeroActions input) => Control.Up.IsHeld(input) || Control.Down.IsHeld(input);

    internal static Observable<SpearEnd> Ended() => states
        .Where(state => state.Name is "N Throw Recover" or "Special End" or "Cancel All")
        .Select(_ => new SpearEnd(Time.timeAsDouble))
        .Share();

    // One projectile can damage multiple enemies. Only its first hit and first wall cancel matter.
    internal static Observable<SpearContact> ObserveContact(Observable<SpearWindup> windups, Observable<SpearEnd> ends) =>
        HeroEvents.ForHero(hero => windups
            .Select(_ => Contacts(hero.silkSpecialFSM.Fsm).TakeUntil(ends))
            .Switch());

    private static Observable<SpearContact> Contacts(Fsm fsm) {
        var needle = fsm.Variables.FindFsmGameObject("Needle Damage")?.Value;
        if (!needle || !needle!.TryGetComponent<DamageEnemies>(out var damager))
            return Observable.Empty<SpearContact>();

        var enemies = Observable.FromEvent(
                handler => damager.DamagedEnemy += handler,
                handler => damager.DamagedEnemy -= handler)
            .Take(1)
            .Select(_ => new SpearContact(Time.timeAsDouble, SpearTarget.Enemy));
        return enemies.Merge(WallContact.Events.Take(1));
    }

    [HarmonyPatch]
    private static class Patches {
        // GetWillThrowTool checks the selected slot even when it is empty. Ignore passive eligibility checks.
        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.GetWillThrowTool))]
        private static void AfterToolSelection(HeroController __instance, InputHandler ___inputHandler,
            bool ___toolThrowQueueing, bool reportFailure, bool __runOriginal) {
            if (!__runOriginal || !reportFailure || !ToolSelected.HasObservers) return;
            var actions = ___inputHandler.inputActions;
            // LookForQueueInput retries a held press after recovery, including on empty slots.
            // The button's update tick stays the same across retries of that press.
            var skill = Control.Skill.Resolve(actions);
            if (!skill.WasPressed && !(___toolThrowQueueing && skill.IsPressed)) return;
            if (!VerticalHeld(actions) || selectedTick == skill.UpdateTick || windupFrame == Time.frameCount) return;

            selectedTick = skill.UpdateTick;
            pending = new VerticalToolInput(Time.timeAsDouble);
            __instance.StartCoroutine(ConfirmSelection(pending));
        }

        private static IEnumerator ConfirmSelection(VerticalToolInput selection) {
            // A successful throw later in this frame supersedes the tool check.
            yield return new WaitForEndOfFrame();
            if (!ReferenceEquals(selection, pending)) yield break;
            pending = null;
            if (selection.Frame != windupFrame) ToolSelected.Raise(selection);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(AnimatorPlay), nameof(AnimatorPlay.OnEnter))]
        private static void AfterAnimation(AnimatorPlay __instance, bool __runOriginal) {
            // The state can exit without a wall cancel. Only playing Thunk confirms one.
            if (!__runOriginal || !WallContact.HasObservers || __instance.State.Name != "Needle Thunk Cancel?" ||
                __instance.stateName.Value != "Thunk") return;
            if (__instance.Fsm == HeroController.UnsafeInstance?.silkSpecialFSM?.Fsm)
                WallContact.Raise(new SpearContact(Time.timeAsDouble, SpearTarget.Wall));
        }
    }
}
