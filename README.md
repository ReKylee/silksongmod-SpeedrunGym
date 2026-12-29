# Speedrun Gym Plus

Speedrun Gym Plus is a practice mod for Hollow Knight: Silksong. Pin a technique to see the inputs while you play.
After each attempt, a card shows which part of the move to work on.

## Install

Disable the original SpeedrunGym in your mod manager, or remove `SpeedrunGym.dll` if you installed it manually.

Cogfly and Thunderstore Mod Manager create the mod folder for you. For a manual install, follow these steps.

1. Install [BepInExPack for Silksong 1.0.3](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/)
   and [AssetHelper 1.3.2](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/AssetHelper/).
2. Choose a build on [GitHub Releases](https://github.com/ReKylee/silksongmod-SpeedrunGym/releases).
   Under **Assets**, download the ZIP whose name starts with `ReKylee-SpeedrunGymPlus-`.
3. Copy the contents of the ZIP's `plugins` folder into `BepInEx/plugins/ReKylee-SpeedrunGymPlus/`.
   Keep the `lib` folder next to `SpeedrunGymPlus.dll`. When updating, replace the mod folder so old DLLs don't remain.

Load a save and press **F8** or choose **Speedrun Gym Plus** in the pause menu to open the journal.

## Practice a pogo dash

You'll need Swift Step and a crest with a downspike. Open **Movement** and click the star beside **Pogo Dashing**.
The mod tracks this technique by default.

Jump out of a sprint. Release Sprint, press Down + Attack together, then press Sprint again as the pogo ends.
The pinned inputs turn green as the game registers each step.

If the card says **Pogo delay +200 ms** and **Dash delay 0 ms**, start the pogo sooner. Your dash already came out on the first
frame the game allowed it. Each action has its own timer.

## Choose a technique

Browse **Movement**, **Combat** or **Input timing**. Select a technique to see its inputs in **Practice**. Some entries
also link to clips or guides that open in your browser.

| Control | Use it to |
| --- | --- |
| Pin | Keep one sequence on screen. To pin a specific sequence, click its star in Practice. Click it again to unpin. |
| Track | Record attempts for that technique. Leave it off to follow the pinned inputs without recording results. |
| Pinned (P) | Show the technique with the pinned sequence. |
| Tracked (T) | Show only the techniques you're tracking in the current tab. |
| Tracking | Pause recording and feedback for all techniques. Your pinned inputs stay visible. |

If the pinned inputs don't appear, check **Show inputs** under **Feedback**. In **Shortcuts**, bind **Toggle inputs**
to hide the strip and **Next sequence** to cycle through enabled sequences. You can also rebind F8 there.

**Practice** warns you if your crest lacks a downspike or your game version limits queued walljumps or Circlet turnarounds.

### Practice tips

- For **Jump Dash**, press Jump and Sprint together or dash just after takeoff.
- For a **Lazyman jump**, release Sprint near the end of a ground dash, then press and hold Jump before the dash ends.
  For a **Stepjump**, release Jump as Hornet dips and press it again on the next frame. Hold through the peak.
- For **Nail dash resets**, air dash between swings. Jump before the first swing or make a short hop just after it.
- For **Dash slash into slash**, cancel a sprint attack with a forward dash, then swing sideways. Dash before the
  sprint attack connects to stay in place or afterwards to lunge forward.
- Start **Triple hit** with the same sprint attack and dash. Tap Jump just before or after the second slash, air dash forward
  while you're still low and slash sideways again. Compare the middle and final slashes in **Performance**.
- **Wall cling** times the gap between touching the wall and pressing Jump. The card also shows your Jump repress
  and height gain when available. Turn on **Jump repress** separately to time other presses, such as opening the cloak.

For a stationary target, open **Practice tools** and choose **Spawn dummy**. **Hit effects** lets you practice
recoil without losing health, rosaries or a fragile delivery. On older patches that lack this protection, the
dummy uses **Off** instead. **Normal damage** carries the same risks as an enemy hit. You can also
[tint enemies while they can't be hit](https://github.com/ReKylee/silksongmod-SpeedrunGym/blob/main/docs/unhittable-tint.png).

## Read a result

The last three cards appear in the top right. Pause to read them. In **Feedback**, choose **Latest only** for a
single card or **In world** for a short cue where you performed the move. **Both** shows the cards and the cue.
You can also show frame counts, move the pinned inputs or turn on the speedometer.

| Result | Meaning |
| --- | --- |
| Good | You met the target. |
| Almost | The card suggests an adjustment for the next attempt. |
| Missed | A required action failed or never happened. |
| Observed | The mod recorded the move without grading it. |

**Practice** shows your last 20 attempts. The percentage and median use completed attempts with timing targets.
For combos, the median uses the largest timing error from each attempt. If you miss a follow-up, earlier
measurements still appear in **Performance**.

Open **Performance** to compare inputs on the same attempt. The newest attempt is on the right. A gap means the mod
couldn't measure that input. Green marks timings within your margin. Blue marks measurements such as walljump height.
The charts show up to 40 attempts. The totals cover the last 128 per technique in this session. **Clear** only
affects the selected technique.

Most inputs allow 60 ms. Stepjumps, Jump repress and Wall cling allow 80 ms. For a neutral pogo, aim to land within
40 ms of the end of the thrust. A negative **Landing alignment** means you landed early. Try starting the pogo higher.
For **Landing Spears**, aim to start the cast as you touch down. The default margin is 60 ms on either side of landing.
Adjust the margins in either tab to see how your past attempts compare. The original grades stay the same.

## Jump height

Under **Feedback**, choose a guide in **Jump height**. Keep **Tracking** on. The white line follows Hornet's feet.
The split lilac line marks the top of her collision box. **Always show lines** keeps both visible between jumps.

The green band marks the target. **Last attempt** adds a gold line for comparison. With **Cloak repress** on, opening
the cloak replaces that line with a blue mark at the height where you pressed Jump again.

- **Regular jumps** and **Sprint jumps** compare your peak with a full jump. The sprint guide skips coyote jumps.
- The **Neutral pogos** guide marks where to start the thrust so it ends as you land on level ground. If your crest
  has a thrusting downspike, turn this guide off to see the **Regular jumps** target.
- The **Walljumps** meter shows your rise as a percentage of a full jump. Height doesn't affect your Wall cling grade.
- **Stepjump gain** shows how much higher or lower you jumped than on a regular jump.

Changing rooms clears the gold mark. Your results stay in the journal.

## Building from source

With the .NET 10 SDK installed, run this from the repository root to build the mod without installing or packaging it.

```sh
dotnet build SpeedrunGym.csproj -c Release -p:SkipModPackaging=true
```

Omit `-p:SkipModPackaging=true` to build the Thunderstore ZIP in `thunderstore/dist`. If you've set
`SilksongPluginsFolder`, this also copies the mod into your game.
