using System;
using InControl;
using UnityEngine;
using SpeedrunGym.Game;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Display;

/// <summary>
/// All strips on a page share a listener. Dispose it when the page closes.
/// </summary>
internal sealed class PromptDevice : IDisposable {
    private InputHandler? handler;
    private HeroActions? actions;
    private bool dirty = true;

    // InControl still updates the action set while the journal blocks InputHandler.Update.
    internal static bool UsingController => IsPad(InputHandler.SilentInstance?.inputActions?.LastInputType ?? default);

    internal static UIButtonSkins? Skins {
        get {
            var ui = GameManager.UnsafeInstance?.ui;
            return ui ? ui!.uiButtonSkins : null;
        }
    }

    /// <summary>
    /// Returns true once on opening and after a binding or controller changes.
    /// A new save can replace the input handler or its action set.
    /// </summary>
    internal bool Changed() {
        var input = InputHandler.SilentInstance;
        var current = input ? input.inputActions : null;
        if (!ReferenceEquals(input, handler) || !ReferenceEquals(current, actions)) {
            Dispose();
            handler = input;
            actions = current;
            if (input) input.RefreshActiveControllerEvent += Invalidate;
            if (actions != null) {
                actions.OnLastInputTypeChanged += DeviceChanged;
                foreach (var action in actions.Actions) action.OnBindingsChanged += Invalidate;
            }
        }
        bool refresh = dirty;
        dirty = false;
        return refresh;
    }

    private void Invalidate() => dirty = true;
    private void DeviceChanged(BindingSourceType _) => Invalidate();

    public void Dispose() {
        if (handler != null) handler.RefreshActiveControllerEvent -= Invalidate;
        if (actions != null) {
            actions.OnLastInputTypeChanged -= DeviceChanged;
            foreach (var action in actions.Actions) action.OnBindingsChanged -= Invalidate;
        }
        handler = null;
        actions = null;
        dirty = true;
    }

    internal readonly record struct KeyGlyph(Sprite? Sprite, string Text);

    internal static KeyGlyph Binding(Control.Key key) {
        var input = InputHandler.SilentInstance;
        if (!input || input.inputActions == null) return new(null, "?");
        var action = key.Resolve(input.inputActions);
        var skins = Skins;
        bool controller = IsPad(input.inputActions.LastInputType);
        var skin = !skins ? null : controller ? skins!.GetControllerButtonSkinFor(action) : skins!.GetKeyboardSkinFor(action);
        string text = skin?.symbol ?? "";
        // The game returns a blank key for unmapped controller buttons and unsupported icons.
        if (skin != null && skin.sprite && skin.sprite != skins!.blankKey) return new(skin.sprite, text);
        if (text is "" or nameof(Key.None)) {
            text = "Unbound";
            foreach (var item in action.Bindings) {
                if (controller != IsPad(item.BindingSourceType) || string.IsNullOrEmpty(item.Name)) continue;
                text = item.Name;
                break;
            }
        }
        var sprite = skins ? (text.Length == 1 ? skins!.blankKey : skins!.rectangleKey) : null;
        return new(sprite, text);
    }

    internal static bool IsPad(BindingSourceType source) =>
        source is BindingSourceType.DeviceBindingSource or BindingSourceType.UnknownDeviceBindingSource;
}
