using SpeedrunGym.Attempts;
using SpeedrunGym.Events;

namespace SpeedrunGym.Gameplay;

internal enum WallBlock { OutOfReach, NoDirection, NonSlider, DownDash }

internal readonly struct WallLaunch(Interval? queue, Interval? wait, Interval? touch, Interval? cling, Interval? repress) {
    internal Interval? Queue { get; } = queue;
    internal Interval? Wait { get; } = wait;
    internal Interval? Touch { get; } = touch;
    internal Interval? Cling { get; } = cling;
    internal Interval? Repress { get; } = repress;
    private const int ApproachMs = 150;
    internal bool ShortQueue => Queue is { Milliseconds: < ApproachMs };
    internal bool NearWall => Wait.HasValue || ShortQueue || Touch is { Milliseconds: < ApproachMs };
}

internal sealed class WallJumps {
    internal WallJumps(Signal<Tick> landed) => landed.Observe(LeaveWall);

    internal Signal<Tick> ReachStarted { get; } = new();
    internal Signal<Tick> ReachLost { get; } = new();
    internal Signal<Tick> WallContact { get; } = new();
    internal Signal<Tick> ClingStarted { get; } = new();
    internal Signal<Tick> WallLost { get; } = new();
    internal Signal<WallLaunch> Launched { get; } = new();
    internal Signal<(WallLaunch Launch, float? Rise)> WallPeak { get; } = new();
    internal Signal<(WallBlock Reason, bool DirectionBlocked)> WallBlocked { get; } = new();
    internal Signal<Interval> OutsideReach { get; } = new();

    private struct Wall {
        internal ContactSpan Reach, Touch, Cling;
        internal bool Facing, Approaching;
        internal Tick? LastReach, Miss;
        internal Pending<Interval?> Queue;
        internal Interval? Press;
    }

    private Wall wall;
    private WallLaunch? climbing;
    internal bool WatchesReach => ReachStarted.Observed || ReachLost.Observed || OutsideReach.Observed || WallBlocked.Observed;
    internal bool Observed => WatchesReach || Launched.Observed || WallPeak.Observed ||
        WallContact.Observed || WallLost.Observed || ClingStarted.Observed;
    internal bool MeasuringWall => climbing.HasValue;

    internal bool TrackingCling => wall.Press.HasValue && ClingStarted.Tracked;
    internal bool InputPending => wall.Queue.Active || wall.Press.HasValue || wall.Miss.HasValue;
    internal int? QueuePress { get; set; }

    internal void Contact(Tick now, bool touching, bool clinging, bool toward) {
        if (!touching && wall.Touch.Since.HasValue && !wall.Press.HasValue) WallLost.Emit(now);
        if (touching && toward && !wall.Facing) WallContact.Emit(now);
        if (clinging && !wall.Cling.Since.HasValue) ClingStarted.Emit(now);
        wall.Facing = touching && toward;
        wall.Touch.Observe(now, touching);
        wall.Cling.Observe(now, clinging);
    }

    internal void Reach(Tick now, bool inRange, bool toward) {
        if (inRange) {
            if (toward && !wall.Approaching) ReachStarted.Emit(now);
            wall.LastReach = now;
        }
        else if (wall.Reach.Since.HasValue && !wall.Queue.Active) ReachLost.Emit(now);

        wall.Approaching = toward && inRange;
        wall.Reach.Observe(now, inRange);
    }

    internal void QueueWallJump(Tick now) {
        wall.Queue.Set(now, wall.Reach.Duration(now));
        wall.Miss = null;
    }

    internal void Press(Tick now) => wall.Press = wall.Cling.Duration(now);

    internal void FinishWallInput(Tick now, bool queued, bool buffered) {
        if (queued) {
            wall.Miss = null;
            return;
        }
        if (wall.Queue.Active && !wall.Reach.Since.HasValue) ReachLost.Emit(now);
        wall.Queue.Clear();
        if (!buffered && wall.Press.HasValue) {
            wall.Press = null;
            if (!wall.Touch.Since.HasValue) WallLost.Emit(now);
        }
        if (wall.Miss is not { } missed) return;
        if (now.Within(missed, 200)) {
            if (wall.Reach.Since is not { } open) return;
            OutsideReach.Emit(missed - open);
        }
        wall.Miss = null;
    }

    internal void RejectedWallInput(Tick now, WallBlock reason, bool directionBlocked) {
        bool near = wall.Reach.Since.HasValue || wall.Touch.Since.HasValue;
        Reach(now, false, false);
        wall.Miss = null;
        if (reason != WallBlock.OutOfReach) {
            if (near || reason == WallBlock.NonSlider) WallBlocked.Emit((reason, directionBlocked));
        }
        else if (wall.LastReach is { } last && now.Within(last, 200)) OutsideReach.Emit(now - last);
        else wall.Miss = now;
    }

    internal bool LaunchWall(Tick now, bool fromQueue, JumpPresses presses) {
        bool queued = fromQueue && wall.Queue.Active;
        var launch = new WallLaunch(queued ? wall.Queue.Value : wall.Reach.Duration(now),
            queued ? now - wall.Queue.At : null, wall.Touch.Duration(now), wall.Press, presses.Delay);
        // A second wall can be in reach before the previous jump reaches its peak.
        bool timed = ClingStarted.Tracked && launch.Cling.HasValue || ReachStarted.Tracked && launch.NearWall;
        if (timed && WallPeak.Observed) climbing = launch;
        Launched.Emit(launch);
        presses.Clear(now, TrackingCling);
        LeaveWall(now);
        return timed || launch.Repress.HasValue && presses.Repressed.Tracked;
    }

    internal void WallTop(float? height) {
        if (climbing is not { } launch) return;
        climbing = null;
        WallPeak.Emit((launch, height));
    }

    private void LeaveWall(Tick now) {
        QueuePress = null;
        if (wall.Touch.Since.HasValue || wall.Press.HasValue) WallLost.Emit(now);
        if (wall.Reach.Since.HasValue || wall.Queue.Active) ReachLost.Emit(now);
        wall = default;
    }

    internal void Reset() {
        QueuePress = null;
        climbing = null;
        wall = default;
    }
}
