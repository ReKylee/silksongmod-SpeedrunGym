using BepInEx;
using SpeedrunGym.Game;

namespace SpeedrunGym;

[BepInAutoPlugin("io.github.rekylee.speedrungymplus")]
[BepInDependency("org.silksong-modding.assethelper")]
public partial class SpeedrunGymPlusPlugin : BaseUnityPlugin {
    private PluginRuntime? runtime;

    private void Awake() {
        runtime = new PluginRuntime(this, Config, Logger);
        runtime.Initialize();
    }

    private void Start() => runtime?.Start();

    private void FixedUpdate() => runtime?.FixedUpdate();

    private void LateUpdate() => runtime?.LateUpdate();

    internal void ApplyAbilities() => runtime?.ApplyAbilities();

    private void OnDestroy() => runtime?.Dispose();
}
