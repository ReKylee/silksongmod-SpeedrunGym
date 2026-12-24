# Speedrun Gym Plus

Practice movement and combat in Hollow Knight: Silksong. Plus shows which input was early or late and charts your attempts for each technique.

**For now, use only one version at a time.** Before installing Plus, disable SpeedrunGym in your mod manager or remove `SpeedrunGym.dll` if you installed it manually.

## Install

1. Install [BepInExPack for Silksong 1.0.3](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/) and [AssetHelper 1.3.2](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/AssetHelper/).
2. Download the **ReKylee-SpeedrunGymPlus** ZIP from the [latest GitHub release](https://github.com/ReKylee/silksongmod-SpeedrunGym/releases/latest).
3. Extract `SpeedrunGymPlus.dll` into `BepInEx/plugins`.

Press **F8** or choose **Speedrun Gym Plus** in the pause menu. Change the key under **Shortcuts**.

## Practice

Pogo Dashing starts enabled. Open **Movement**, **Combat** or **Input timing** and check the techniques you want to track. Choose **Enabled** to see your selection. Use **Tracking** to pause all checks and keep your selection.

Select a technique to see your bindings and last result in **Practice**. Open the **Silksong Megathread** entry or play a clip below it. Links to **Taiga and CYV's Any% Guide** start at the demonstration. Each link has a copy button.

Select the star in the **Pin** column to keep a sequence on screen. Use **Track** to record attempts. For a specific variation, select the star beside its name in **Practice**. Select the gold star again to unpin it.

Read the pinned inputs from left to right. Each key shows its action underneath. Gold text tells you when to hold, release or tap. Press buttons joined by **+** together. A key turns green when the game confirms that part of the move. You can practice with the strip alone. Turn on **Track** for results and charts.

Change the position and background opacity under **Feedback**. In **Shortcuts**, bind **Toggle inputs** to hide or show the strip and **Next sequence** to cycle through enabled techniques and their variations.

**Wall cling** shows one card after the climb with your cling time, Jump repress delay and rise when available. You can leave **Jump repress** off unless you also want to time other presses, such as opening the cloak or using the wings.

For **Nail dash resets**, air dash between swings. Jump before the first swing or make a short hop just after it.

For **Dash slash into slash**, start with a sprint attack, release Sprint, then tap it again and swing sideways. Swing early to stay in place or a little later to lunge forward.

For **Triple hit**, tap Jump just before the second slash. Air dash forward while you're still low and slash sideways again. The timer measures each swing from the first chance to attack after its dash, even if you miss the target. Open **Performance** to compare the middle and final slashes.

After loading a save, open **Practice tools** and choose **Spawn dummy** for a stationary target. You can bind shortcuts to spawn and remove dummies. Turn on **Tint unhittable enemies** to [see when attacks can't land](https://github.com/ReKylee/silksongmod-SpeedrunGym/blob/main/docs/unhittable-tint.png).

By default, the top right shows your last three results, newest first. Pause the game to read them. The timer resumes when you do.

Under **Feedback**, choose **Latest only** for a single card. **In world** leaves a short cue where each move happened. **Both** shows the cue and the detailed card together. Show milliseconds, frames or both. The optional speedometer shows current and top speed.

## Read a result

| Result | Meaning |
| --- | --- |
| Good | You met the target for the measured part of the technique. |
| Almost | The card shows which input to adjust. |
| Missed | A required action failed or never started. |
| Observed | The move registered without a grade. |

**Practice** shows your last 20 attempts. Only attempts with all required timings count toward the percentage and median. Every input must meet its target for the attempt to count as within margin. For combos, the median uses the largest error from each attempt.

Select the strip or open **Performance** above the entry. The charts line up by attempt, with the latest on the right. A gap marks a missing measurement. The bars on the right show which values came up most often. Green marks inputs within your current margin. Blue marks observations such as walljump height.

The totals cover up to 128 attempts per technique this session. The charts show the latest 40. **Clear** clears only the selected technique. Switch techniques to compare them without leaving **Performance**.

**0 ms** means the move fired at the first opportunity. Each input has its own clock. A late pogo followed by a buffered dash can show **Pogo +200 ms** and **Dash 0 ms**. For a nail dash reset, the clock starts when Hornet can swing again.

Most inputs start with a 60 ms margin. Stepjumps, Jump repress and Wall cling allow 80 ms. Neutral pogos allow 40 ms on either side of landing and 60 ms for the next inputs. Both tabs share the same sliders. Changing a margin updates the charts and leaves past verdicts intact. The reset arrow restores the starting values.

## Jump height

Open **Feedback** and turn on the guides you want under **Jump height**. Keep **Tracking** on. The targets are ready on your first jump.

The solid white line tracks Hornet’s feet. The split lilac line tracks the top of her terrain collider. Turn on **Always show lines** to see both between jumps. You can hide the **Head line** separately.

**Behind Hornet** and **Facing side** choose a side at takeoff. The ruler stays on that side through turns and chained walljumps unless it runs out of room at the screen edge. Choose **Left** or **Right** for a fixed preference.

The green band marks your target. **Last attempt** adds a gold line for comparison. Attacks and dashes interrupt the measurement, but the lines stay visible until you land. During a downspike the ruler stays in place while the foot line follows your height.

With **Cloak repress** on, a blue tick replaces the gold line when you open the cloak. It marks the height where you pressed Jump again. It has no effect on your grade.

- **Regular jumps** show your peak against a full jump.
- **Neutral pogos** mark the height where the downward thrust should start. The target depends on the crest’s speed and duration. On level ground, aim to finish the thrust as you land. *Higher* or *Lower* tells you where to start next time.
- **Sprint jumps** use the full jump target on level ground. The sprint guide skips coyote jumps.
- **Walljumps** show your rise as a percentage of a full jump. **Last attempt** keeps the previous percentage visible in gold through the next jump. The Wall cling card keeps the rise in units. Height never affects your timing grade. Choose **Every walljump**, **Timed jumps**, **Lines only** or **Off**.
- **Stepjump gain** compares a jump buffered at the end of a dash with a normal jump. Regular jumps stay silent.

Changing rooms clears the gold comparison mark. Your results stay in the journal.

## Adding a technique

Add a declaration to the matching folder in [Source/Techniques](Source/Techniques). Give it a stable ID, journal prompts, timing and a `compose` function. The journal, settings and pinned strip pick it up automatically. Each practice session calls `compose` once, so keep attempt state inside it.

[TripleHit.cs](Source/Techniques/Combat/TripleHit.cs) shows how to extend a sprint attack cancel. Attach accepted actions and their timing measurements to the prompts with `.On(...)`. Pass `move.Chain(400)` to `AfterCancel` to allow 400 ms between steps. Actions grouped in one step can arrive in either order.

[PogoDash.cs](Source/Techniques/Movement/PogoDash.cs) uses the sprint jump and two action windows. Each window measures from the first opportunity to act. Use `Watch` for the controls that need sampling. Add a shared observation in [Source/Game](Source/Game) only when the game event you need is missing.

Use `move.Complete` to finish the pin and grade an attempt. If a chain already confirmed the final step, use `move.RecordOutcome`. A pinned technique can show progress with tracking off. Only tracked attempts enter history.

## Build

Use the .NET 10 SDK. The locked packages include the game references.

```sh
dotnet restore Tests/Coaching.Tests/Coaching.Tests.csproj --locked-mode
dotnet test Tests/Coaching.Tests/Coaching.Tests.csproj -c Release --no-restore -p:SkipModPackaging=true
dotnet build SpeedrunGym.csproj -c Release --no-restore
```

The DLL goes to `bin/Release/netstandard2.1` and the Thunderstore package to `thunderstore/dist`.

Fork of [Jakob Hellermann's SpeedrunGym](https://github.com/jakobhellermann/silksongmod-SpeedrunGym). See the [MIT license](https://github.com/ReKylee/silksongmod-SpeedrunGym/blob/main/LICENSE) and [artwork credits](https://github.com/ReKylee/silksongmod-SpeedrunGym/blob/main/Assets/UI/NOTICES.txt).
