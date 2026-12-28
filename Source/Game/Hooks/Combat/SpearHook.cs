using System.Collections;
using R3;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game.Hooks;

internal static class SpearHook {
    private static VerticalToolInput? pending;
    private static int windupFrame = -1;
    private static readonly Observable<FsmState> states =
        HeroEvents.ForHero(hero => HeroEvents.States(hero, h => h.silkSpecialFSM));

    // ThrowTool can turn Hornet and take over animation before the Turn clip starts.
    // Ignore wall launches and the automatic flip inside the skill's own setup.
    private static readonly Observable<int> turnFrames = HeroEvents.ForHero(hero =>
        Observable.FromEvent(
                handler => hero.FlippedSprite += handler,
                handler => hero.FlippedSprite -= handler)
            .Select(_ => hero.cState.wallSliding || hero.cState.isUsingSilkSkill ? -1 : Time.frameCount)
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
                horizontal != 0, VerticalHeld(input));
        });

    internal static void CancelSelection() => pending = null;

    private static bool VerticalHeld(HeroActions input) => Control.Up.IsHeld(input) || Control.Down.IsHeld(input);

    internal static Observable<SpearEnd> Ended() => states
        .Where(state => state.Name is "N Throw Recover" or "Special End" or "Cancel All")
        .Select(_ => new SpearEnd(Time.timeAsDouble))
        .Share();

    // One projectile can damage multiple enemies. Only its first hit and first wall cancel matter.
    internal static Observable<SpearContact> ObserveContact(Observable<SpearContact> walls) =>
        HeroEvents.ForHero(hero => Moves.SpearWindup.Events
            .Select(_ => Contacts(hero.silkSpecialFSM.Fsm, walls).TakeUntil(Moves.SpearEnd.Events))
            .Switch());

    private static Observable<SpearContact> Contacts(Fsm fsm, Observable<SpearContact> walls) {
        var needle = fsm.Variables.FindFsmGameObject("Needle Damage")?.Value;
        if (!needle || !needle!.TryGetComponent<DamageEnemies>(out var damager))
            return Observable.Empty<SpearContact>();

        var enemies = Observable.FromEvent(
                handler => damager.DamagedEnemy += handler,
                handler => damager.DamagedEnemy -= handler)
            .Take(1)
            .Select(_ => new SpearContact(Time.timeAsDouble, SpearTarget.Enemy));
        return enemies.Merge(walls.Take(1));
    }

    [HarmonyPatch]
    private static class Patches {
        // GetWillThrowTool checks the selected slot even when it is empty. Ignore passive eligibility checks.
        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.GetWillThrowTool))]
        private static void AfterToolSelection(HeroController __instance, InputHandler ___inputHandler,
            bool reportFailure, bool __runOriginal) {
            if (!__runOriginal || !reportFailure || !Moves.ToolSelected.HasObservers) return;
            var actions = ___inputHandler.inputActions;
            if (!Control.Skill.Resolve(actions).WasPressed || !VerticalHeld(actions)) return;
            if (pending?.Frame == Time.frameCount || windupFrame == Time.frameCount) return;

            pending = new VerticalToolInput(Time.timeAsDouble);
            __instance.StartCoroutine(ConfirmSelection(pending));
        }

        private static IEnumerator ConfirmSelection(VerticalToolInput selection) {
            // A successful throw later in this frame supersedes the tool check.
            yield return new WaitForEndOfFrame();
            if (!ReferenceEquals(selection, pending)) yield break;
            pending = null;
            if (selection.Frame != windupFrame) Moves.ToolSelected.Raise(selection);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(AnimatorPlay), nameof(AnimatorPlay.OnEnter))]
        private static void AfterAnimation(AnimatorPlay __instance, bool __runOriginal) {
            // The state can exit without a wall cancel. Only playing Thunk confirms one.
            if (!__runOriginal || !Moves.SpearContact.HasObservers || __instance.State.Name != "Needle Thunk Cancel?" ||
                __instance.stateName.Value != "Thunk") return;
            if (__instance.Fsm == HeroController.UnsafeInstance?.silkSpecialFSM?.Fsm)
                Moves.SpearContact.Raise(new SpearContact(Time.timeAsDouble, SpearTarget.Wall));
        }
    }
}
