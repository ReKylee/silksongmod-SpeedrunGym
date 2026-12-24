using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Gameplay.Skills;

internal sealed class Circlet {
	private Tick? cloakEnded, blockedAt;
	private Tick? landing, lastPogo, lastSwing;
	private bool released;

	internal Circlet(PracticeInputs input, Signal<Tick> landed) {
		input.Pogo.Observe(swing => {
			if (StrikePogo.Observed) lastPogo = swing.Time;
		});
		input.Needle.Observe(swing => {
			if (StrikeTurn.Observed) lastSwing = swing.Time;
		});
		landed.Observe(now => {
			if (!Observed) return;
			Reset();
			// A slash can outlive a landing, even into the next jump.
			landing = now;
		});
	}

	internal Signal<CircletStrike> StrikeStarted { get; } = new();
	internal Signal<CircletStrike> StrikeRejected { get; } = new();
	internal Signal<CircletStrike> StrikeEnded { get; } = new();
	internal Signal<CircletStrike> StrikePogo { get; } = new();
	internal Signal<CircletStrike> StrikeTurn { get; } = new();
	internal Signal<Interval?> ReopenBlocked { get; } = new();
	internal Signal<Tick> CloakReleased { get; } = new();
	internal Signal<Tick> CloakReady { get; } = new();

	internal bool Observed => StrikeStarted.Observed || StrikeRejected.Observed || StrikeEnded.Observed
							  || StrikePogo.Observed || StrikeTurn.Observed || ReopenBlocked.Observed ||
							  CloakReleased.Observed || CloakReady.Observed;

	internal void Reset() {
		landing = lastPogo = lastSwing = null;
		cloakEnded = blockedAt = null;
		released = false;
	}

	internal void BeginStrike(CircletWindow strike, Tick now, bool doubleJump, bool facingRight) {
		strike.Time = now;
		strike.DoubleJump = doubleJump;
		strike.FacingRight = facingRight;
		strike.Turned = strike.Swung = false;
		strike.Reopen = doubleJump ? null : now - cloakEnded;
		strike.PogoDelay = null;
		strike.Hits.Clear();
		cloakEnded = null;
		released = false;
		StrikeStarted.Emit(new CircletStrike(strike));
	}

	internal void UpdateStrike(CircletWindow strike, bool facingRight) {
		if (StrikePogo.Observed && !strike.PogoDelay.HasValue && lastPogo is { } pogo &&
			pogo.Frame >= strike.Time.Frame) {
			strike.PogoDelay = (pogo - strike.Time).NonNegative;
			StrikePogo.Emit(new CircletStrike(strike));
		}

		if (!StrikeTurn.Observed || strike is { Turned: true, Swung: true }) return;
		strike.Turned |= strike.FacingRight != facingRight;
		strike.Swung |= lastSwing is { } swing && swing.Frame >= strike.Time.Frame;
		if (strike is { Turned: true, Swung: true }) StrikeTurn.Emit(new CircletStrike(strike));
	}

	private bool CanReopen(CircletWindow? strike) =>
		strike is { DoubleJump: false } && (!landing.HasValue || strike.Time.Frame > landing.Value.Frame);

	internal void ReleaseCloak(Tick now, CircletWindow? active, CircletWindow? pending) {
		if (!cloakEnded.HasValue && !CanReopen(active) && !CanReopen(pending)) return;
		if (released) return;
		released = true;
		CloakReleased.Emit(now);
		if (cloakEnded.HasValue) CloakReady.Emit(now);
	}

	internal void EndStrike(CircletWindow strike, Tick now, bool finished) {
		if (finished && CloakReady.Observed && CanReopen(strike)) {
			cloakEnded = now;
			if (released) CloakReady.Emit(now);
		}

		StrikeEnded.Emit(new CircletStrike(strike));
	}

	internal void RejectStrike(CircletWindow strike, bool blocked) {
		if (blocked && ReopenBlocked.Observed && CanReopen(strike)) blockedAt = strike.Time;
		if (strike.Hits.CircletDamage > 0 || strike.Hits.PogoDamage) StrikeEnded.Emit(new CircletStrike(strike));
		else StrikeRejected.Emit(new CircletStrike(strike));
	}

	internal void Unblocked(Tick? now) {
		if (blockedAt is not { } start) return;
		blockedAt = null;
		ReopenBlocked.Emit(start - now);
	}
}
