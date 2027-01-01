# Changelog

## 0.16.2

- Fast combos now count actions the game confirms in the same input update. This includes jumping and slashing
  together in **Triple hit** and **Nail dash resets**.
- Import the whole ZIP in Cogfly or extract it into `BepInEx/plugins/ReKylee-SpeedrunGymPlus/`.
  The ZIP now opens directly to `manifest.json`, `SpeedrunGymPlus.dll` and `lib/`.
- **Jump Dash** accepts both inputs together or a dash just after takeoff. You can release Sprint and buffer Jump
  on the same frame for **Stepjumps** and **Lazyman jumps**.
- **Down Dash Glide** recognizes downward hits on breakable scenery and grass. Look for a burst of forward speed
  along the floor to confirm the glide.
- **Landing Spears** shows how early or late you cast. You can adjust the landing margin in **Practice**.
- Most drills now wait half a second for the next input. A pogo no longer counts as a short sprint jump,
  and a **Pogo Spear** no longer leaves a missed **Neutral Pogo** in your results.
- **Training dummy** hit effects now protect fragile deliveries and rosaries. On game versions that lack this
  protection, contact stays off unless you choose **Normal damage**.
- Pinning a technique no longer changes slash timing or hides your walljump height when you start tracking.
  Walljumps stay in takeoff order, and clearing the journal mid-jump keeps it clear.
- Late follow-ups in **Neutral pogo**, **Pogo Dashing**, **Jump dash** and **Triple hit** now show what you missed.
  Triple hit also catches extra swings. **Circlet retrigger** counts consecutive pairs.
- Sprint casts now measure how long you waited after the game first allowed the throw.
  Resuming play or loading a savestate clears unfinished inputs.
- Fixed controller focus, pin cycling, direction highlights and frame counts with milliseconds hidden.
  **Shortcuts** tells you when a key combination is already in use.

## 0.16.1

- **Triple hit** now registers when you tap Jump just before the second slash. The journal and pinned inputs show the
  two buttons together.

## 0.16.0

- Choose **Pin inputs** in Practice to keep a technique or sequence on screen. Move the strip in Feedback. Bind
  **Toggle inputs** and **Next sequence** in Shortcuts to hide it or cycle through enabled techniques.
- **Wall cling** now shows cling time, Jump repress and height gained on one card when the walljump ends. Jump repress
  still works on its own.
- **Transition dash** now catches buffered dashes as you enter a room.
- **Dash vault** is now **Mantle skip**. Both names work in search.
- **Dash slash into slash** explains how to stay in place or lunge forward. **Triple hit** shows when to jump for the
  last swing.

## 0.15.4

- Silkspear release no longer gives wall cancel advice when that drill is off.
- Tab now reaches Corner history after you switch from In world to Both or Top right.
- Changing downspike settings no longer clears your last walljump height.

## 0.15.3

- Plus now uses the BepInEx pack maintained by the Silksong modding team.
- A plus sign distinguishes the mod from SpeedrunGym in the mod manager.
- The download no longer includes debug symbols.

## 0.15.2

- Practice lists clips under their Megathread entry. Watch height comparisons for Stepjumps and neutral pogos or jump to
  a timestamp in the Any% guide.
- Regular jumps no longer trigger Stepjump gain. The result shows how much higher or lower you jumped than normal.
- Turn-around Spears and Silk capacity explain when to cast and why.

## 0.15.1

- Nail dash resets require an air dash. The first swing can still start on the ground.
- Clawline travel, enemy dash-throughs and downward combos now give separate feedback.
- The journal puts megathread guides and clips first. Silkspear release and direction each show their own inputs.

## 0.15.0

- Each technique now has **Practice** and **Performance** tabs. Select the recent results in Practice to open the
  charts.
- Compare inputs on the same attempts. The charts show median timing, how often you met your margin and where your
  inputs cluster.
- Review walljump height alongside cling and repress timing. Jump and spear entries also show height gain, time off the
  ledge or movement at cast when available.

## 0.14.0

- Practice Dash slash into slash and Triple hit under **Combat**. Check the middle and final slashes separately in
  **Performance**.
- Pogo Spears and Dash attack Spear show whether you held a direction when the cast started. Release movement to stay
  low.
- Try Transition dash under **Movement**. Release Sprint as you leave a room and press it again as control returns.
- The journal links to demonstrations in [Taiga and CYV's Any% guide](https://youtu.be/yaNtCv7AsT4?t=966). Search by the
  names used in the video, including "slash dash slash" and "dive dashing".

## 0.13.0

- The top right shows your last three results by default. Pause to read them. Choose **Latest only**, **In world** or
  **Both** under Feedback.
- Each input is timed from its first opportunity. A late pogo no longer adds time to the next dash.
- Timing margins now start at 60 ms for most inputs and 80 ms for Stepjumps, Jump repress and Wall cling. Neutral pogos
  have a separate 40 ms landing margin.
- Jump targets work on the first attempt. The ruler keeps the previous walljump percentage in gold and the Wall cling
  card keeps the rise in units.
- Stepjumps require a buffered launch and show height gain over a regular jump. The sprint guide skips coyote jumps.
- Missed coyote jumps now include expired dash buffers. Silk capacity warnings require an active Silk Skill.
- Guide and Watch use the system browser on Linux. Entries without a direct reference omit the link buttons.

After updating, check your timing margins, jump guides and Jump repress setting. The old settings for these have
changed.

## 0.12.2

- Read walljump height on the ruler. The meter fills as you climb and holds your peak as you descend.
- Track your feet with a solid white line and your head with a split lilac line.
- Keep the ruler on one side through turns and chained walljumps.
- Keep the lines visible through attacks, dashes and sprint jumps from ledges. Turn on **Always show lines** to see them
  between jumps.

## 0.12.1

- Compare your jump with the target on one ruler. The white line tracks your feet and the gold line marks your last
  attempt.
- Choose whether the ruler switches sides when Hornet turns. It stays in place during a downspike.
- See where you pressed Jump to open the cloak with a blue tick.
- Choose guides side by side in a smaller Feedback panel.

## 0.12.0

- Choose jump guides and height readouts under Feedback. Preview foot and head markers, compare jumps and set a
  reference for each drill.
- See walljump rise alongside cling or repress timing. Stepjump gain shares the timing card when available.
- Read a single cue beside Hornet. Jump markers and cards now follow the same camera position.

## 0.11.3

- Open the practice journal with F8 or from the pause menu.
- Choose movement, combat and input drills. Review the inputs, adjust timing margins and compare attempts.
- Use the height guide for neutral pogos and sprint jumps. Track current and top speed in either bottom corner.
- Spawn training dummies, set the first Greymoor craw dive and skip waits from the journal or a shortcut.

## Upstream releases

### 0.7.0

- Show extra stepjump height and whether Jump was pressed again.
- Stack overlapping feedback cards and clear active attempts when loading a savestate.
- Restore dummy shortcuts and temporarily disable Skip Wait.

### 0.6.1

- Fix certain enemies (like whispering vaults conductor) always being treated as unhittable

### 0.6.0

- Add option to tint enemies while they can't be hit
- Add visualization toggles to speedrungym command palette
- Move spawn/despawn training dummy keybinds to command palette

### 0.5.0

- Add option for silk waste toasts
- Add option for walljump timings

### 0.4.1

- Fix training dummies sometimes re-gaining contact damage on harpoon

### 0.4.0

- Add shortcut to spawn a neutralized grand reed as a training dummy

### 0.3.0

- Show sprint jump release velocity and the delay before pressing Jump again.
- Feedback popups stay on screen when the camera doesn't follow Hornet.

### 0.2.0

- Pogo endlag popup also shows jump timing (relative to the earliest possible jump).

### 0.1.3

- Pogo endlag detection.
- Craw pogo RNG normalization.
