namespace SpeedrunGym.Source.Menu;

// Keeps input ownership through the frame that closes the menu.
internal struct MenuInputState {
    private enum Phase { Closed, Open, Closing }

    private Phase phase;
    private int openingFrame;
    private int closingFrame;

    internal bool IsOpen => phase == Phase.Open;
    internal bool BlocksGameInput => phase != Phase.Closed;

    internal void Open(int frame) {
        phase = Phase.Open;
        openingFrame = frame;
    }

    internal bool AllowsMenuInput(int frame) => phase == Phase.Open && openingFrame != frame;

    internal void Close(int frame) {
        if (phase != Phase.Open) return;
        phase = Phase.Closing;
        closingFrame = frame;
    }

    internal bool ShouldRelease(int frame) => phase == Phase.Closing && closingFrame != frame;
    internal void Release() => phase = Phase.Closed;
}
