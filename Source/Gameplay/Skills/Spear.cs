using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Gameplay;

internal sealed class Spear {
    private Tick? landing;
    private ActionWindow queue;
    private CastOrigin origin;
    private Pending<CastOrigin> rejected;
    private CastInput? input;
    private Tick? castStart;
    private Interval? landingOffset;
    private bool buffered, dropped, turning, released, hit, wall;

    internal Signal<CastOrigin> CastOpening { get; } = new();
    internal Signal<CastOrigin> OpeningCancelled { get; } = new();
    internal Signal<CastOrigin> CastBufferExpired { get; } = new();
    internal Signal<CastOrigin> DirectionRejected { get; } = new();
    internal Signal<SpearCast> CastStarted { get; } = new();
    internal Signal<SpearCast> Released { get; } = new();
    internal Signal<SpearCast> Contact { get; } = new();
    internal Signal<SpearCast> CastEnded { get; } = new();

    internal bool Observed => CastStarted.Observed || Released.Observed || CastEnded.Observed ||
        Contact.Observed || CastOpening.Observed || OpeningCancelled.Observed ||
        CastBufferExpired.Observed || DirectionRejected.Observed;
    internal bool WaitingForCast => queue.Active;

    internal Spear(PracticeInputs input, Signal<Tick> landed) {
        input.Pogo.Observe(swing => OpenCast(swing.Time, CastOrigin.Pogo));
        input.Needle.Observe(swing => {
            if (origin != CastOrigin.SprintAttack || queue.Start?.Frame != swing.Time.Frame) CancelOpening();
        });
        input.SprintAttack.Observe(now => OpenCast(now, CastOrigin.SprintAttack));
        input.Dash.Performed.Observe(_ => CancelOpening());
        input.Harpoon.Performed.Observe(_ => CancelOpening());
        input.Jump.Performed.Observe(_ => landing = null);
        landed.Observe(Land);
    }

    private void Land(Tick now) {
        if (!Observed) return;
        landing = now;
        if (!released && castStart.HasValue) landingOffset = castStart - now;
    }

    internal void Reset() {
        ClearCast();
        landing = null;
        rejected.Clear();
    }

    private void OpenCast(Tick now, CastOrigin source) {
        // A new attack can interrupt recovery before the throw FSM reaches its end state.
        EndCast();
        if (!CastOpening.Observed) return;
        CancelOpening();
        origin = source;
        queue.Begin(now);
        CastOpening.Emit(source);
    }

    internal void CancelOpening() {
        if (!queue.Active) return;
        OpeningCancelled.Emit(origin);
        ClearCast();
    }

    private void ClearCast() {
        queue = default;
        castStart = null;
        origin = CastOrigin.None;
        buffered = dropped = false;
        input = null;
    }

    internal void SampleCast(Tick now, ActionSample sample, bool clear, bool pastLimit) {
        queue.Sample(now, sample);
        if (sample.Pressed) dropped = false;
        else if (buffered && clear && pastLimit) dropped = true;
        buffered = clear && sample.Queued && !sample.Available;
    }

    internal void RequestCast(Tick now, ActionSample sample, bool neutral, bool clear) {
        queue.Sample(now, sample);
        input = new CastInput(neutral, clear, sample.Queued, queue.Delay(now));
    }

    internal void RejectDirection(Tick now) {
        if (queue.Active) rejected.Set(now, origin);
    }

    internal void BeforeUpdate(Tick now) {
        if (!queue.Active && !rejected.Active) return;
        // A successful cast later in the same update supersedes the failed selection.
        if (rejected.Active && now.Frame > rejected.At.Frame) {
            DirectionRejected.Emit(rejected.Value);
            rejected.Clear();
        }
        if (!queue.Expired(now)) return;
        if (dropped && !input.HasValue && queue.Delay(now).HasValue) CastBufferExpired.Emit(origin);
        CancelOpening();
    }

    internal void BeginCast(Tick now, bool inTurn) {
        EndCast();
        queue = default;
        castStart = now;
        if (input is not { Clear: false }) rejected.Clear();
        turning = inTurn;
        released = hit = wall = false;
        landingOffset = now - landing;
        CastStarted.Emit(CurrentCast);
    }

    private SpearCast CurrentCast => new(origin, input, turning, landingOffset, released, hit, wall);

    internal void Release() {
        if (!castStart.HasValue || released) return;
        released = true;
        Released.Emit(CurrentCast);
    }

    internal void HitTarget() {
        if (!castStart.HasValue || !released || hit) return;
        hit = true;
        Contact.Emit(CurrentCast);
    }

    internal void HitWall() {
        if (!castStart.HasValue || !released || wall) return;
        wall = true;
        Contact.Emit(CurrentCast);
    }

    internal void EndCast() {
        if (!castStart.HasValue) return;
        CastEnded.Emit(CurrentCast);
        ClearCast();
    }
}
