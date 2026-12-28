using System;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using Text = UnityEngine.UI.Text;

namespace SpeedrunGym.Journal;

/// <summary>
/// Captures a keyboard chord after the player selects a binding. Both the opening
/// and committing frames belong to the editor so the new shortcut cannot fire immediately.
/// </summary>
internal sealed class ShortcutEditor {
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
        caption.text = "Press keys now (Esc to cancel)";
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
            var chord = new KeyboardShortcut(key, Array.FindAll(Modifiers, Input.GetKey));
            foreach (var (definition, entry) in target.ConfigFile) {
                if (entry == target || entry is not ConfigEntry<KeyboardShortcut> other) continue;
                if (!other.Value.Equals(chord)) continue;
                caption!.text = $"In use by {definition.Key}";
                return;
            }
            target.Value = chord;
            Cancel();
            return;
        }
    }

    internal void Cancel() {
        if (target == null) return;
        changedFrame = Time.frameCount;
        caption!.text = Describe(target.Value);
        caption = null;
        target = null;
    }

    /// <summary>
    /// Match the modifiers captured by the editor exactly, so F8 and Ctrl+F8 can
    /// trigger different actions. Other gameplay keys can stay held.
    /// </summary>
    internal static bool Pressed(KeyboardShortcut binding) {
        if (binding.MainKey == KeyCode.None || !Input.GetKeyDown(binding.MainKey)) return false;
        var required = binding.Modifiers;
        foreach (var key in required)
            if (!Input.GetKey(key)) return false;
        foreach (var key in Modifiers)
            if (key != binding.MainKey && Input.GetKey(key) && !required.Contains(key)) return false;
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
