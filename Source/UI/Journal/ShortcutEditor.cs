using System;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedrunGym.UI.Journal;

internal sealed class ShortcutEditor(Text footer) {
    private const string Help = "Tab   Next control        Space   Select        Esc   Close";
    private static readonly KeyCode[] Modifiers = [
        KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.LeftControl, KeyCode.RightControl,
        KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftCommand, KeyCode.RightCommand
    ];
    private static readonly KeyCode[] Keys = Array.FindAll((KeyCode[])Enum.GetValues(typeof(KeyCode)),
        key => key > KeyCode.None && key < KeyCode.Mouse0 && Array.IndexOf(Modifiers, key) < 0);

    private ConfigEntry<KeyboardShortcut>? target;
    private Text? caption;
    private int changedFrame = -1;
    internal bool Busy => target != null || changedFrame == Time.frameCount;

    internal static bool Pressed(KeyboardShortcut binding) {
        if (binding.MainKey == KeyCode.None || !Input.GetKeyDown(binding.MainKey)) return false;
        foreach (var key in binding.Modifiers)
            if (!Input.GetKey(key)) return false;
        foreach (var key in Modifiers)
            if (key != binding.MainKey && Input.GetKey(key) && !binding.Modifiers.Contains(key)) return false;
        return true;
    }

    internal void Edit(ConfigEntry<KeyboardShortcut> shortcut, Text button) {
        Cancel();
        changedFrame = Time.frameCount;
        target = shortcut;
        caption = button;
        caption.text = "Press a shortcut";
        footer.text = "Press a key or chord        Esc   Cancel";
    }

    internal void Capture() {
        if (target == null || changedFrame == Time.frameCount || !Input.anyKeyDown) return;
        if (Input.GetKeyDown(KeyCode.Escape)) {
            Cancel();
            return;
        }
        foreach (var key in Keys) {
            if (!Input.GetKeyDown(key)) continue;
            target.Value = new KeyboardShortcut(key, Array.FindAll(Modifiers, Input.GetKey));
            Cancel();
            return;
        }
    }

    internal void Cancel() {
        if (target != null) {
            changedFrame = Time.frameCount;
            caption!.text = Describe(target.Value);
            caption = null;
            target = null;
        }
        footer.text = Help;
    }

    internal static string Describe(KeyboardShortcut shortcut) {
        if (shortcut.MainKey == KeyCode.None) return "Unbound";
        string name = "";
        foreach (var key in shortcut.Modifiers) name += KeyName(key) + " + ";
        return name + KeyName(shortcut.MainKey);
    }

    private static string KeyName(KeyCode key) => key switch {
        KeyCode.LeftControl => "Left Ctrl",
        KeyCode.RightControl => "Right Ctrl",
        KeyCode.LeftCommand => "Left Cmd",
        KeyCode.RightCommand => "Right Cmd",
        KeyCode.BackQuote => "Backtick",
        KeyCode.Return => "Enter",
        >= KeyCode.Alpha0 and <= KeyCode.Alpha9 => ((int)key - (int)KeyCode.Alpha0).ToString(),
        _ => key.ToString()
    };
}
