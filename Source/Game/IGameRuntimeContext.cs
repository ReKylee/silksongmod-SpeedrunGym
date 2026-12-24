using BepInEx.Logging;
using SpeedrunGym.Tools;

namespace SpeedrunGym.Game;

internal interface IGameRuntimeContext {
    Settings Settings { get; }
    GameReader Game { get; }
    PracticeTools Tools { get; }
    ManualLogSource Output { get; }
    int PausedFrames { get; }
    bool Paused { get; }
    void AbilitiesChanged();
    void ApplyAbilities();
    void LeaveScene();
    bool ProcessMenu();
}
