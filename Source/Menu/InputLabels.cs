using System;
using System.Text;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Source.Menu;

internal static class InputLabels {
    internal static string FormatSequence(string template) {
        var input = InputHandler.UnsafeInstance;
        var text = new StringBuilder(template.Length + 80);
        int start = 0;
        while (start < template.Length) {
            int open = template.IndexOf('{', start);
            if (open < 0) { text.Append(template, start, template.Length - start); break; }
            text.Append(template, start, open - start);
            int close = template.IndexOf('}', open + 1);
            if (close < 0) { text.Append(template, open, template.Length - open); break; }
            string token = template.Substring(open + 1, close - open - 1);
            if (token == "Move") {
                text.Append("Move [").Append(Binding(input, "Left")).Append(" / ")
                    .Append(Binding(input, "Right")).Append(']');
            } else {
                text.Append(ActionName(token)).Append(" [").Append(Binding(input, token)).Append(']');
            }
            start = close + 1;
        }
        return text.ToString();
    }

    internal static bool TryGetGlyph(string token, out Sprite? sprite, out string symbol) {
        sprite = null;
        symbol = "";
        var input = InputHandler.UnsafeInstance;
        var ui = UIManager._instance;
        var action = input ? Action(input!.inputActions, token) : null;
        if (!ui || !ui!.uiButtonSkins || action == null) return false;
        var skin = ui.uiButtonSkins.GetButtonSkinFor(action);
        if (skin == null) return false;
        sprite = skin.sprite;
        symbol = skin.symbol ?? "";
        return sprite || symbol.Length > 0;
    }

    private static string Binding(InputHandler? input, string token) {
        if (!input || input!.inputActions == null) return "not loaded";
        var action = Action(input.inputActions, token);
        if (action == null) return "unbound";
        bool controller = input.lastActiveController is BindingSourceType.DeviceBindingSource
            or BindingSourceType.UnknownDeviceBindingSource;
        foreach (var binding in action.Bindings) {
            bool device = binding.BindingSourceType is BindingSourceType.DeviceBindingSource
                or BindingSourceType.UnknownDeviceBindingSource;
            if (controller != device) continue;
            if (binding is DeviceBindingSource pad) return ControllerName(pad.Control, input.lastInputDeviceStyle);
            return binding.Name;
        }
        return "unbound";
    }

    private static PlayerAction? Action(HeroActions? actions, string token) => token switch {
        "Jump" => actions?.Jump,
        "Dash" => actions?.Dash,
        "Attack" => actions?.Attack,
        "Left" => actions?.Left,
        "Right" => actions?.Right,
        "Up" => actions?.Up,
        "Down" => actions?.Down,
        "Cast" => actions?.Cast,
        "QuickCast" => actions?.QuickCast,
        "Harpoon" => actions?.SuperDash,
        _ => null,
    };

    internal static string ActionName(string token) => token switch {
        "Dash" => "Sprint",
        "Cast" => "Bind",
        "QuickCast" => "Skill",
        "Harpoon" => "Clawline",
        _ => token,
    };

    private static string ControllerName(InputControlType control, InputDeviceStyle style) {
        bool sony = style is InputDeviceStyle.PlayStation2 or InputDeviceStyle.PlayStation3
            or InputDeviceStyle.PlayStation4 or InputDeviceStyle.PlayStation5 or InputDeviceStyle.PlayStationVita;
        bool nintendo = style is InputDeviceStyle.NintendoSwitch or InputDeviceStyle.NintendoWiiU;
        return control switch {
            InputControlType.Action1 => sony ? "Cross" : nintendo ? "B" : "A",
            InputControlType.Action2 => sony ? "Circle" : nintendo ? "A" : "B",
            InputControlType.Action3 => sony ? "Square" : nintendo ? "Y" : "X",
            InputControlType.Action4 => sony ? "Triangle" : nintendo ? "X" : "Y",
            InputControlType.LeftBumper => sony ? "L1" : nintendo ? "L" : "LB",
            InputControlType.RightBumper => sony ? "R1" : nintendo ? "R" : "RB",
            InputControlType.LeftTrigger => sony ? "L2" : nintendo ? "ZL" : "LT",
            InputControlType.RightTrigger => sony ? "R2" : nintendo ? "ZR" : "RT",
            _ => control.ToString(),
        };
    }
}
