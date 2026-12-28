using System;
using InControl;
using UnityEngine;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Display;

/// <summary>
/// All strips on a page share a listener. Dispose it when the page closes.
/// </summary>
internal sealed class PromptDevice : IDisposable {
    private InputHandler? handler;
    private HeroActions? actions;
    private bool dirty = true;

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
                foreach (var action in actions.Actions) action.OnBindingsChanged += Invalidate;
            }
        }
        bool refresh = dirty;
        dirty = false;
        return refresh;
    }

    private void Invalidate() => dirty = true;

    public void Dispose() {
        if (handler != null) handler.RefreshActiveControllerEvent -= Invalidate;
        if (actions != null) {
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
        var ui = UIManager._instance;
        var skins = ui ? ui.uiButtonSkins : null;
        var skin = skins ? skins!.GetButtonSkinFor(action) : null;
        string text = skin?.symbol ?? "";
        if (skin != null && skin.sprite) return new(skin.sprite, text);
        if (text.Length == 0) {
            bool controller = IsPad(input.lastActiveController);
            foreach (var item in action.Bindings) {
                if (controller != IsPad(item.BindingSourceType)) continue;
                text = item.Name;
                break;
            }
        }
        if (text.Length == 0) text = "Unbound";
        var sprite = skins ? (text.Length == 1 ? skins!.blankKey : skins!.rectangleKey) : null;
        return new(sprite, text);
    }

    private static bool IsPad(BindingSourceType source) =>
        source is BindingSourceType.DeviceBindingSource or BindingSourceType.UnknownDeviceBindingSource;
}
