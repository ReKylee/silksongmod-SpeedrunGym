using InControl;

namespace SpeedrunGym.Coaching;

internal static class PhysicalInput {
    // Native action resets consume a press; binding state still describes the held button.
    // Read only while coaching owns an active gameplay observation, never from a menu.
    internal static bool? Read(PlayerAction? action) {
        if (action == null) return null;
        var bindings = action.Bindings;
        var device = action.Device ?? InputManager.ActiveDevice;
        bool readable = false;
        bool unknown = false;
        for (int i = 0; i < bindings.Count; i++) {
            var binding = bindings[i];
            switch (binding.BindingSourceType) {
                case BindingSourceType.KeyBindingSource:
                case BindingSourceType.MouseBindingSource:
                    readable = true;
                    if (binding.GetState(device)) return true;
                    break;
                case BindingSourceType.DeviceBindingSource when device != null:
                    readable = true;
                    if (binding.GetState(device)) return true;
                    break;
                default:
                    unknown = true;
                    break;
            }
        }
        return readable && !unknown ? false : null;
    }
}
