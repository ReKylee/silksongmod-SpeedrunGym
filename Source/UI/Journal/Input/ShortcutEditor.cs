using System;
using BepInEx.Configuration;
using UnityEngine;
using Text = UnityEngine.UI.Text;

namespace SpeedrunGym.Journal;

/// <summary>
/// Captures a keyboard chord after the player selects a binding. Both the opening
/// and committing frames belong to the editor so the new shortcut cannot fire immediately.
/// </summary>
internal sealed class ShortcutEditor(Text footer) {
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

    internal void Edit(ConfigEntry<KeyboardShortcut> shortcut, Text button) {
        Cancel();
        changedFrame = Time.frameCount;
        target = shortcut;
        caption = button;
        caption.text = "Press a shortcut";
        footer.text = "Press a key or chord        Esc   Cancel";
    }

    internal void Capture() {
        if (target == null || changedFrame == Time.frameCount) return;
        if (JournalKeys.BackPressed) {
            Cancel();
            return;
        }
        if (!Input.anyKeyDown) return;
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
        footer.text = JournalKeys.UsingController
            ? "D-pad   Move        Bumpers   Change chapter        Confirm   Select        Back   Close"
            : "Tab   Next control        Space   Select        Esc   Close";
    }

    internal static bool Pressed(KeyboardShortcut binding) {
        if (binding.MainKey == KeyCode.None || !Input.GetKeyDown(binding.MainKey)) return false;
        foreach (var modifier in binding.Modifiers)
            if (!Input.GetKey(modifier)) return false;
        return true;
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
