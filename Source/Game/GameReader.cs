using System;
using System.Linq;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using UnityEngine;

namespace SpeedrunGym.Game;

internal sealed class GameReader : IDisposable {
    private bool inPlay;
    private bool? sideEntry;

    internal PracticeSession Session { get; }
    internal PracticeInputs Inputs { get; }
    internal PlayerInputReader InputReader { get; }
    internal JumpHeightReader Height { get; }
    internal WallReader Walls { get; }
    internal ThrustReader Thrusts { get; }
    internal VaultReader Vaults { get; }
    internal JumpReader Jumps { get; }
    internal ContactReader Contacts { get; }
    internal SpearReader Spear { get; }
    internal CircletReader Circlet { get; }
    internal bool Running { get; private set; }

    internal GameReader(PracticeSession session, Settings settings, Action<float> heightNotice) {
        Session = session;
        Inputs = session.Inputs;
        InputReader = new PlayerInputReader(Inputs);
        Height = new(settings, session.Walls, session.Sprints, heightNotice);
        Walls = new(session.Walls, session.Presses, InputReader);
        Thrusts = new(session.Thrusts, InputReader);
        Vaults = new(session.Vaults);
        Jumps = new(session, Height, Thrusts, InputReader);
        Contacts = new(session);
        Spear = new(session.Spear, InputReader);
        Circlet = new(session.Circlet, Inputs.Jump);
        Session.Landed.Observe(_ => Contacts.Reset());
        Inputs.Dash.Performed.Observe(dash => {
            if (dash.Grounded && Height.WatchDip) session.Sprints.BeginDash(dash.Time);
            Contacts.Reset();
        });
        InputReader.Connect();
    }

    internal void Configure() {
        ResetAttempts();
        var controls = Session.Connect();
        Height.Configure(Session.Abilities);
        InputReader.Configure(controls.Concat(Height.Controls(Inputs)));
        Running = Session.Enabled && (Height.Enabled || Session.Techniques.Any(t => t.Tracked)
            || Session.Pin is { Missing: Ability.None });
    }

    internal void Reset() {
        InputReader.Reset();
        ResetAttempts();
    }

    private void ResetAttempts() {
        inPlay = false;
        sideEntry = null;
        Jumps.Reset();
        Contacts.Reset();
        Spear.Reset();
        Circlet.Reset();
        Vaults.Reset();
        Height.Reset();
        Session.Reset();
    }

    internal void Enter(HeroController hero) {
        if (Session.Entered.Observed) sideEntry = hero.exitedSprinting;
    }

    internal bool BeginFrame(HeroController hero, Tick now) {
        if (Runtime.Context!.Paused || Time.timeScale <= 0 || hero.cState.isPaused) return false;
        if (!Runtime.Playable(hero)) {
            if (inPlay) {
                Session.Spear.EndCast();
                Reset();
            }
            return false;
        }
        inPlay = true;
        Session.BeginFrame(now);
        InputReader.Publish(now);
        if (sideEntry is { } sprint) {
            sideEntry = null;
            Session.Entered.Emit(sprint);
        }
        return true;
    }

    public void Dispose() => InputReader.Dispose();
}
