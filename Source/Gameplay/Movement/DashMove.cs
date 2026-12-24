using SpeedrunGym.Attempts;

namespace SpeedrunGym.Gameplay;

internal readonly struct DashMove(Tick time, bool airborne, bool grounded, bool downward, bool facingRight,
    bool binding, bool protection, float cooldown, bool reset) {
    internal Tick Time => time;
    internal bool Airborne => airborne;
    internal bool Grounded => grounded;
    internal bool Downward => downward;
    internal bool FacingRight => facingRight;
    internal bool Binding => binding;
    internal bool Protected => protection;
    internal float Cooldown => cooldown;
    internal bool CooldownReset => reset;
}
