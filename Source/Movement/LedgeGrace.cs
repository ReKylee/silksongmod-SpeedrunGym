using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Movement;

internal sealed class LedgeGrace {
    private ContactSpan ground;
    private Tick? departure, lastGrace, press;
    private bool preparing, groundedBuffer;

    internal bool Enabled { get; set; }
    internal event Action? Dashed, Buffered, Cancelled;
    internal event Action<Interval>? Launched;
    internal event Action<bool, Interval?>? Missed;

    internal void GroundDash() {
        preparing = true;
        Dashed?.Invoke();
    }

    internal void ObserveFloor(Tick now, bool grounded, bool jumping, bool jumpRequested = false) {
        if (grounded) {
            if (!ground.Since.HasValue) Reset();
            ground.Observe(now, true);
            return;
        }
        if (jumpRequested && departure.HasValue) return;
        if (jumpRequested || jumping) {
            Reset();
            return;
        }
        if (!ground.Since.HasValue) return;
        ground.Observe(now, false);
        departure = now;
        groundedBuffer = press.HasValue;
    }

    internal void ObserveInput(Tick now, Edge jump, bool dashing, int grace) {
        if (ground.Since.HasValue) {
            if (dashing && jump == Edge.Pressed) {
                press = now;
                Buffered?.Invoke();
            }
            else if ((preparing || press.HasValue) && (!dashing || jump == Edge.Released)) {
                Cancelled?.Invoke();
                preparing = false;
                press = null;
            }
            return;
        }
        if (!departure.HasValue) return;
        if (jump == Edge.Pressed) press ??= now;
        if (grace > 0) lastGrace = now;
    }

    internal void Launch(Tick now) {
        if (departure is { } left && now.Within(left, 400)) {
            Launched?.Invoke(now - left);
        }
        Reset();
    }

    internal void Settle(Tick now, bool interrupted, bool cloakOrWings, bool grace, bool pending) {
        if (!departure.HasValue) return;
        if (interrupted || !groundedBuffer && cloakOrWings || !now.Within(departure, 400)) {
            Reset();
            return;
        }
        if (grace || pending || press is not { } pressed) return;
        Interval? late = lastGrace is { } end && pressed.Frame > end.Frame ? pressed - end : null;
        Missed?.Invoke(groundedBuffer, late);
        Reset();
    }

    internal void Reset() {
        if (preparing || press.HasValue) Cancelled?.Invoke();
        ground = default;
        departure = lastGrace = press = null;
        preparing = groundedBuffer = false;
    }
}
