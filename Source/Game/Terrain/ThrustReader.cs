using GlobalEnums;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using UnityEngine;

namespace SpeedrunGym.Game;

internal sealed class ThrustReader(ThrustLandings landing, PlayerInputs inputs) {
    internal static ThrustProfile Profile(HeroController hero) =>
        new(hero.Config.DownspikeSpeed, hero.Config.DownSpikeTime, Time.fixedDeltaTime);

    internal void DownAttack(HeroController hero, bool fromSprint) =>
        landing.Armed = landing.Observed && !fromSprint && (hero.cState.downSpikeAntic || hero.cState.downSpiking);

    internal void Thrust(HeroController hero, Tick now) {
        if (!landing.Armed) return;
        landing.StartThrust(now, Profile(hero), hero.downSpikeTimer, inputs.Horizontal == 0);
    }

    internal void EndThrust(HeroController hero, Tick now) {
        landing.Armed = false;
        landing.EndThrust(now, hero.downSpikeTimer);
    }

    internal void Land(HeroController hero, Tick now) {
        landing.Armed = false;
        if (!landing.Active) return;
        bool? idle = hero.hero_state switch {
            ActorStates.idle => true,
            ActorStates.running => false,
            _ => null
        };
        landing.LandThrust(now, hero.downSpikeTimer, inputs.JumpBuffered(hero), idle);
        CheckJump(hero, now);
    }

    internal void BeforeHero(HeroController hero, Tick now) {
        landing.SampleThrust(now, hero.downSpikeTimer, inputs.Horizontal == 0, inputs.JumpBuffered(hero));
        CheckJump(hero, now);
    }

    private void CheckJump(HeroController hero, Tick now) {
        // The CanJump hook captures the result. Calling it in the air can consume ledge grace.
        if (landing.NeedsJumpEligibility(now) && hero.cState.onGround) hero.CanJump();
    }
}
