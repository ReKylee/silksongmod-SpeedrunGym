# Changelog

## 0.11.3

- Browse techniques by illustrated group. The highlighted name opens the instructions and the check controls coaching.
- Switch between All and Enabled. Both counts follow the search, and the clear button appears inside the field as you type.
- Let longer names wrap at the same text size. Keep keyboard focus on a nearby check when removing drills from Enabled.

## 0.11.2

- Keep the last attack opening when a slash consumes it in the same frame. Show dash to swing time separately from input delay.
- Show ability unlock artwork from the game. Align technique names, bound inputs, action buttons and coaching switches. Place larger cursors on both sides of the selection.
- Show the last attempt under each technique and in Performance. Use a short cue beside Hornet and a detailed card in the corner. Preview both in Feedback.
- Match the installer dependency to AssetHelper 1.3.2.

## 0.11.1

- Use the game's menu ornaments, font, cursor and slider handle when available.
- Show inventory and tool artwork above technique instructions.
- Replace selection underlines with side markers. A separate check shows which drills are being coached.
- Add icons to search, clear, guide and video controls. Frame the menu, feedback cards and speedometer.
- Include control artwork and fallbacks in the DLL so the menu works before loading a save.

## 0.11.0

- Switch coaching directly in the list. Each drill shows its bound inputs in order, with separate rows for variations and an inline timing margin.
- Open the practice journal with F8 or from the upper left while paused. Clear the shortcut to use pause alone.
- Review the last attempt above the graphs. Open guide clips from supported drills.
- Track Nail dash resets across hit stop and show which actions registered.


- Add an optional compact speedometer with current speed and a resettable session top speed.
- Support horizontal and total speed with separate records and a choice of bottom corner.
- Hide the speed readout during menus and interrupted gameplay while retaining its records.

## 0.10.0

- Recognize needle dash resets directly from native cooldown changes and retain follow-ups across landing.
- Explain unsuccessful reset attempts with specific jump, dash or attack corrections.
- Group and search techniques, add direct practice and results actions, and keep coaching status visible.
- Reorganize practice tools, feedback and shortcuts with labeled dropdowns and optional detail sections.
- Clarify performance charts with named outcomes, timing targets and useful empty states.
- Open live technique references through the registered browser without blocking the game, with a copy-link fallback.

## 0.9.1

- Fix pogo execution on Silksong 1.1.33404 by removing a reference to the missing `Downspike.heroCtrl` field.

## 0.9.0

- Separate movement, combat and input-timing drills into technique menus with current bindings and game button glyphs.
- Replace the shared timing cutoff with independent practice margins and sourced targets.
- Add recent-attempt and timing graphs, with separate measurements for each input phase.
- Add measured neutral-pogo and sprint-jump height guides for flat stationary ground.
- Keep feedback beside Hornet compact and retain complete results in Performance.
- Recognize buffered sprint coyote jumps and needle cooldown resets across native callback order.
- Keep physical button releases separate from consumed game input.

## 0.8.0

- Add a built-in practice menu with coaching, dummy controls, feedback settings and shortcut editing.
- Remove the DebugMod dependency and command-palette integration.
- Pause through the game's time controls while the menu is open.

## 0.7.1

- Fix game startup when DebugMod is not installed.
- Prevent feedback cleanup from accessing objects already destroyed during shutdown.

## Unreleased

- Add "Skip Wait" keybind for skipping cutscenes, dialogue and any wait time (best effort)
- Reintroduce spawn/despawn training dummy keybinds in config

# 0.6.1

- Fix certain enemies (like whispering vaults conductor) always being treated as unhittable

## 0.6.0

- Add option to tint enemies while they can't be hit
- Add visualization toggles to speedrungym command palette
- Move spawn/despawn training dummy keybinds to command palette

## 0.5.0

- Add option for silk waste toasts
- Add option for walljump timings

## 0.4.1

- Fix training dummies sometimes re-gaining contact damage on harpoon

## 0.4.0

- Add shortcut to spawn a neutralized grand reed as a training dummy

## 0.3.0

- Jump timing popups: sprintjump release velocity and jump repress timing.
- Feedback popups stay on screen when the camera doesn't follow Hornet.

## 0.2.0

- Pogo endlag popup also shows jump timing (relative to the earliest possible jump).

## 0.1.3

- Pogo endlag detection.
- Craw pogo RNG normalization.
