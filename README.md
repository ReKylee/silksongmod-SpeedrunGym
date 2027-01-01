# Speedrun Gym Plus

Practice *Hollow Knight: Silksong* speedrun techniques and see how early or late your inputs were.
Press **F8** or choose **Speedrun Gym Plus** in the pause menu to open the journal.

## Installation

Disable the original SpeedrunGym before installing Speedrun Gym Plus.
If you installed the original by hand, remove `SpeedrunGym.dll`.

For a local install, make sure your profile has
[BepInExPack for Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/) (1.0.3 or later)
and [AssetHelper](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/AssetHelper/) (1.3.2 or later)
with its dependencies. Download `ReKylee-SpeedrunGymPlus-<version>.zip` under **Assets** on
[GitHub Releases](https://github.com/ReKylee/silksongmod-SpeedrunGym/releases).

- **Cogfly** — Open your profile, choose **Install Manually** and select the whole ZIP.
- **r2modman or Thunderstore Mod Manager** — Use **Import local mod** and select the whole ZIP.
- **By hand** — Extract the entire ZIP into `BepInEx/plugins/ReKylee-SpeedrunGymPlus/`. You should see
  `manifest.json`, `SpeedrunGymPlus.dll` and `lib/` together in that folder. Replace the old mod folder when updating.

## Practicing a technique

Pick a technique in **Movement**, **Combat** or **Input timing**. The **Practice** tab shows the inputs and any
crest or game version requirements. Some entries also have clips and guides.

Click the star to pin the inputs on screen. Each input turns green as you perform it. For moves with several
variations, like Triple hit, you can star the one you want in **Practice**.

Tick the checkbox beside a technique to get feedback and record attempts. You can track several techniques at once.
Leave the checkbox empty if you only want the pinned inputs. Click **Tracking on** at the top to pause recording
and feedback. Your pin stays visible.

Press **P** to filter the current tab to your pin, or **T** to see the techniques you're tracking. If the pin is
hidden, turn on **Show inputs** under **Feedback**. In **Shortcuts**, you can rebind F8 and set keys for
**Toggle inputs** and **Next sequence**.

### Pogo Dashing

You'll need Swift Step and a crest with a downspike. Jump out of a sprint, release Sprint and press Down + Attack.
Press Sprint again as the pogo ends.

If you see **Pogo delay +200 ms** and **Dash delay 0 ms**, start the pogo sooner. Your dash already came out on the
first frame it could.

### Jumps

Jump Dash works whether you press Jump and Sprint together or dash just after takeoff.

For a Lazyman jump, release Sprint near the end of a ground dash, then press and hold Jump before the dash ends. To
turn it into a Stepjump, release Jump as Hornet dips, press it again on the next frame and hold through the peak.

Release Jump before you reach a wall so you can press it again on contact. **Wall cling** shows how long you
spent on the wall. Track **Jump repress** separately to practice opening the cloak.

### Needle combos

To reset your nail cooldown, air dash between swings. Jump before the first swing or hop just after it.

For **Dash slash into slash**, cancel a sprint attack with a forward dash, then swing sideways. Dash before the sprint
attack connects to stay in place or afterwards to lunge forward.

**Triple hit** starts with the same sprint attack and dash. Tap Jump as you slash sideways. Either input can come
first, or you can press both together. Air dash while you're still low and slash sideways again.

## Feedback and timing

Pause to read the last three results in the top right. In **Feedback**, set **Corner history** to
**Latest only** for a single card. Choose **In world** for a cue where you performed the move or **Both** for
cards and cues. Hidden results still count in the journal. You can also turn on frame counts and the speedometer.

| Result | Meaning |
| --- | --- |
| Good | You met the target. |
| Almost | You finished the move. The card tells you what to adjust. |
| Missed | A required action failed or never happened. |
| Observed | The move was recorded without a grade. |

Most timing targets allow 60 ms. Stepjumps, Jump repress and Wall cling allow 80 ms. For Neutral Pogos, aim to land
within 40 ms of the end of the thrust. A negative **Landing alignment** means you landed early. Try starting the
pogo higher. For Landing Spears, start casting up to 60 ms before or after touching down.

### Reading the charts

**Practice** shows your last 20 attempts. The timing percentage and median use completed attempts with timing
targets. For combos, the median uses the largest timing error in each attempt.

In **Performance**, read down a column to compare inputs on the same attempt. The newest attempt is on the right.
Green means you're within the margin, amber means you're outside it, and blue marks measurements without a timing
target. Variations share a chart, so a gap can mean you missed an input or used a variation that skips it.

Charts show up to 40 attempts. Totals cover the last 128 for that technique this session. Change a margin in
either tab to see how often you'd meet a different target. Your original grades stay the same.
**Clear** affects only the selected technique.

## Practice tools

Choose **Spawn dummy** in **Practice tools** to place a target. Set **Contact damage** to **Hit effects** to
practice recoil without losing health, rosaries or a fragile delivery. Older patches that lack this option use
**Off** instead. **Normal damage** carries the same risks as an enemy hit. Under **Enemy visibility**, turn on
**Tint unhittable enemies** to see when to wait before swinging again.

### Jump height

With tracking on, open **Feedback** and choose a guide under **Jump height**. The white line follows Hornet's feet.
The lilac line marks the top of her collision box. **Always show lines** keeps both visible between jumps.

Aim for the green band. **Last attempt** marks your previous jump in gold until you change rooms.
With **Cloak repress** on, opening the cloak replaces the gold line with a blue mark where you pressed Jump again.

The regular and sprint guides compare your peak with a full jump. The **Neutral pogos** guide shows where to start
the thrust on level ground. Turn it off to see the regular jump target on a crest with a thrusting downspike.

The walljump meter shows your rise as a percentage of a full jump. Height doesn't affect your Wall cling grade. To
see **Stepjump gain** on its own, turn on **Show ungraded attempts** in **Feedback**.

## Building from source

```sh
dotnet build SpeedrunGym.csproj -c Release
```

The installable ZIP is in `thunderstore/dist/`. Add `-p:SkipModPackaging=true` for a DLL-only build.
