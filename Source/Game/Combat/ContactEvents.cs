using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Game;

internal sealed class ContactEvents(PracticeSession session) {
    private bool clawline, blocked;

    internal void Reset() => clawline = blocked = false;

    internal void ClawlineState(string name, Tick now) {
        switch (name) {
            case "Take Control":
                session.Interrupted.Emit(now);
                break;
            case "Dash":
            case "Dash To Enemy":
                blocked = false;
                clawline = true;
                session.Inputs.Harpoon.Performed.Emit(now);
                break;
            case "Crust Wall":
            case "Tink Bounce?":
            case "Hook Bounce":
                blocked = true;
                break;
            case "Idle":
            case "Cancel All":
                clawline = false;
                break;
        }
    }

    internal static bool Protection(HeroController hero) => hero.cState.downspikeInvulnerabilitySteps > 0;

    internal void Bounce(HeroController hero, bool harpoonRecoil) {
        if (harpoonRecoil || clawline) {
            if (!blocked) session.ClawlineHit.Emit(Protection(hero));
        }
        else if (!hero.isDashStabBouncing) session.PogoHit.Emit(Protection(hero));
    }
}
