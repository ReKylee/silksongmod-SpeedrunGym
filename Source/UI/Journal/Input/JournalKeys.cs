using InControl;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpeedrunGym.Journal;

/// <summary>
/// Feeds the journal's event system with the game's controller bindings and keyboard navigation.
/// Ignore the opening frame so the press that opened the journal cannot also activate a control.
/// </summary>
internal sealed class JournalKeys : BaseInput {
    internal ShortcutEditor Shortcuts { private get; set; } = null!;
    internal int OpenFrame { private get; set; }

    private bool Ready => Time.frameCount != OpenFrame;
    private bool Navigate => Ready && !Shortcuts.Busy;

    private static HeroActions? Actions => InputHandler.SilentInstance?.inputActions;

    internal static bool UsingController => InputHandler.SilentInstance?.lastActiveController
        is BindingSourceType.DeviceBindingSource or BindingSourceType.UnknownDeviceBindingSource;

    internal static bool OpenPressed => Pressed(Actions?.MenuExtra)
        && UIManager._instance && UIManager._instance.menuState == GlobalEnums.MainMenuState.PAUSE_MENU;

    internal static PlayerAction? Back => Actions?.MenuCancel;
    internal static bool BackPressed => Input.GetKeyDown(KeyCode.Escape) || Pressed(Back);

    internal static PlayerAction? PreviousChapter => Actions?.PaneLeft;
    internal static PlayerAction? NextChapter => Actions?.PaneRight;
    internal static int ChapterChange => Pressed(NextChapter) ? 1 : Pressed(PreviousChapter) ? -1 : 0;

    private static bool Pressed(PlayerAction? action) => action is { WasPressed: true, LastInputTypeIsDevice: true };

    private static int Held(KeyCode key, PlayerAction? direction) =>
        Input.GetKey(key) || direction is { IsPressed: true, LastInputTypeIsDevice: true } ? 1 : 0;

    public override bool GetMouseButton(int button) => Ready && base.GetMouseButton(button);
    public override bool GetMouseButtonUp(int button) => Ready && base.GetMouseButtonUp(button);
    public override bool GetMouseButtonDown(int button) => Ready && base.GetMouseButtonDown(button);
    public override Vector2 mouseScrollDelta => Ready ? base.mouseScrollDelta : Vector2.zero;

    public override float GetAxisRaw(string axisName) {
        if (!Navigate) return 0;
        var actions = Actions;
        return axisName switch {
            "Horizontal" => Held(KeyCode.RightArrow, actions?.Right) - Held(KeyCode.LeftArrow, actions?.Left),
            "Vertical" => Held(KeyCode.UpArrow, actions?.Up) - Held(KeyCode.DownArrow, actions?.Down),
            _ => 0
        };
    }

    public override bool GetButtonDown(string buttonName) =>
        Navigate && buttonName == "Submit"
        && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
            || Input.GetKeyDown(KeyCode.Space) || Pressed(Actions?.MenuSubmit));
}
