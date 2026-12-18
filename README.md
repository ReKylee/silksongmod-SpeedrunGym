# Speedrun Gym

Speedrun Gym adds technique coaching and practice tools to Hollow Knight: Silksong. Feedback identifies the part of an attempt that worked, gives a correction, and shows early or late timing when the game exposes a reliable reference.

This fork extends [Jakob Hellermann's SpeedrunGym](https://github.com/jakobhellermann/silksongmod-SpeedrunGym). The original project and this fork use the [MIT license](LICENSE).

## Installation

Install [BepInEx for Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/BepInEx/BepInExPack_Silksong/) and [AssetHelper 1.3.2](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/AssetHelper/), then place `SpeedrunGym.dll` in a folder under `BepInEx/plugins`.

Keep one copy of `SpeedrunGym.dll` installed. The fork uses the original plugin ID, so replace the previous DLL when upgrading.

The journal uses Silksong's menu decorations, bound inputs and ability unlock illustrations. Tool drills use their corresponding tool artwork. Controls and fallback artwork are included in the DLL. See [artwork credits](https://github.com/ReKylee/silksongmod-SpeedrunGym/blob/main/Assets/UI/NOTICES.txt) for sources and licenses.

Press **F8** or choose **Speedrun Gym** in the upper left while paused. Change or clear the binding in **Shortcuts**. Upgrading replaces the old Left Ctrl + G binding with F8. Other custom bindings stay intact.

To summon a dummy, load a save, open **Practice tools** and choose **Spawn dummy**. The menu closes and the dummy appears beside Hornet. **Remove all** clears them. You can assign shortcuts for these actions in **Shortcuts**; both start unbound.

## Practice setup

Pogo dash coaching starts enabled. Other drills are opt-in so ordinary movement does not fill the screen with unrelated feedback.

| Tab | Controls |
| --- | --- |
| Movement | Select a movement technique, review its inputs and last result, enable coaching and adjust its timing margin |
| Combat | Select individual needle, spear and Circlet drills |
| Input timing | Practice releases, represses, sprint height and Silkspear direction |
| Practice tools | Set up training dummies, height guides, encounter timing and enemy tint |
| Performance | Review recent outcomes, timing trends, the current margin and complete feedback |
| Feedback | Choose visible verdicts, feedback placement, the speedometer and timing details |
| Shortcuts | Rebind the menu, dummy and wait-skipping actions |

Select a technique name to see its inputs. The framed row shows which drill you are reading. Check the **Coach** circle to track a drill without changing the open page.

Choose **Enabled** to see just the drills you track. **All** restores the full list. Search works in either view and updates both counts. The header pauses all coaching while keeping your selections. Open **Performance** from a drill to review its latest attempt and history.

Read each variation left to right. A plus means simultaneous inputs. Each step shows the current binding and action. **Guide** opens the source and **Watch** opens the demonstration in a browser when available. **Copy link** copies the guide address.

Timed drills have a margin slider above the reference links. **Default** restores that drill's original allowance.

Open **Feedback** to preview both layouts. Beside Hornet, each attempt replaces the previous verdict and short cue. Corner cards show the technique, advice and optional timing. Select the technique or open **Performance** to review the full result.

In **Combat**, enable **Nail dash resets**. **Dash to swing** measures the time from the dash or reset event to the next attack. **Follow-up input** measures how late the attack was relative to the first observed opening. If the swing bypasses the normal attack check, the coach still shows the elapsed time. Only the input delay uses your practice margin.

Choose a drill, repeat it against the same obstacle or dummy, and use the correction before adjusting your timing. Circlet variants have separate entries in **Combat** and require Sawtooth Circlet to be equipped. Technique toggles are independent; enable the drills you want to practice.

## Reading the feedback

| Verdict | Meaning |
| --- | --- |
| Good | The measured timing or required outcome succeeded. This applies to the part of the technique named in the card. |
| Almost | The sequence happened, but a measured delay or missing outcome needs work. |
| Missed | An observed attempt failed a requirement the detector can check. |
| Observed | The game confirmed the sequence, but the detector cannot establish its optimum or whether it saved time. |

Each timed technique has its own practice margin. The target follows the community sequence and the game's observed action availability. The starting allowance is 16.7 or 33.3 ms depending on the drill; these allowances are training settings, not published community timing windows. Accepted buffers do not count their native queue wait as player delay. [Targets and source limits](https://github.com/ReKylee/silksongmod-SpeedrunGym/blob/main/docs/coaching-targets.md) explain the distinction.

Milliseconds use game time, including practice slowdown. Optional frame counts describe observed rendered frames, not fixed 60 Hz frames. Timing is omitted or marked as an observation when the first opportunity was not witnessed.

Pending attempts are discarded on scene changes, damage, death, pauses, disabled coaching and relevant configuration changes.

## Performance

Performance keeps the latest 128 attempts per technique for the current session. Hiding good or observed toasts does not stop recording. **Clear results** removes only the selected technique's history.

Named Good, Almost, Missed and Observed counts describe the retained session history. The outcome strip shows the latest 40 attempts, labeled from earlier attempts to latest. The timing graph shows measured offsets from the target, with early inputs below the center and late inputs above it. The shaded band is the selected technique's current practice margin. Choose an input phase to avoid mixing jump timing with attack or direction timing.

Changing the margin updates the timing comparison without rewriting the recorded verdicts. Unknown timing is excluded from the graph and timing score. A confirmed sequence without a reliable optimum remains an observation. Complete feedback for the latest attempt appears below the graphs.

## Speedometer

Open **Feedback**, find **Speedometer**, and enable **Show speedometer**. It starts off. The compact readout shows current speed and the highest observed speed in game units per second, with a choice of bottom corner.

**Horizontal** measures left and right movement. **Total** also includes jumps and falls. Each measurement keeps its own top speed. **Reset top speed** clears both records so the next movement starts a new comparison.

The readout hides during menus, pauses, transitions, cutscene movement and damage reactions. Records survive those interruptions and room changes for the current game session. Speed records only while the speedometer is enabled, independently of technique coaching.

Sampling reads Hornet's native velocity on physics ticks and at the end of rendered frames. The display refreshes at most ten times per second; that display rate does not discard earlier peak samples.

## Jump height guide

Open **Practice tools**, enable **Show height guide**, and select **Neutral pogo** or **Sprint jump**. The ruler follows Hornet and shows current height, the previous attempt and the measured target band.

For neutral pogos, first make a high jump and let a complete pogo finish above flat stationary ground. The guide measures the native pogo's vertical travel. Later attempts compare their active-pogo start height with that travel and their finish time with landing. Reaching the floor too soon shortens the pogo; finishing high leaves a fall before the next jump.

For sprint jumps, hold Jump through an uninterrupted full jump to record a reference. Later jumps compare their peak with that reference. A release while rising is not automatically called a mistake.

References account for the gap between physics samples. Changing the crest, relevant movement settings, physics settings or scene clears them. Slopes, moving floors and interrupted movements do not create a target. **Clear height references** starts calibration again.

## Technique coverage

| Drill | Feedback |
| --- | --- |
| Pogo dashes | Tracks sprint jump, Sprint release, down attack and Sprint restart. Identifies held Sprint and measures executed follow-ups with accepted buffers. |
| Jump dashes | Measures jump into air dash, including both actions executing in the same update. |
| Stepjumps and lazyman jumps | Observes the native sprint-jump anticipation, buffered Jump and release, repress and hold sequence. Reports actual height without inventing a universal height target. |
| Coyote jumps | Confirms a ground jump after leaving a ledge. Route-dependent jump distance is not graded. |
| Neutral pogo landings | Checks full-pogo landing alignment, neutral input, direction repress and the next jump. |
| Queued walljumps | Reports timing, direction and wall-range problems around an observed walljump opportunity. |
| Dash vaults | Checks the native vault lift, ledge clearance and the geometry behind near misses. |
| Dash-bind stalls | Observes an airborne bind after an air dash and reports the spacing. Preserved speed is not graded. |
| Down-dash glides | Requires a confirmed pogo hit followed by an actual downward dash. Reports the sequence; glide distance and speed are not graded. |
| Clawline chains | Coaches Clawline into dash and Clawline into down dash and needle attack. Distinguishes confirmed hit protection. |
| Brew movement | Recognizes Flea Brew completed in the air. Room-transition time savings are not measured. |
| Nail dash resets | Tracks both air and short jump chains. The drill shows the latest sequence and distinguishes a shorter timer from a swing before expected recovery. |
| Pogo dash follow-ups | Checks whether the dash began during confirmed pogo protection and coaches a turnaround needle after the dash. |
| Dash attack dashing | Measures the next executed dash after a dash attack. |
| Spear cancels | Observes landing, turnaround, pogo and dash-attack spear sequences. Confirms shortened wall returns and whether the spear damaged a target. |
| Sawtooth Circlet | Checks float and double-jump activations, pogo combinations, repeated activations and version-dependent turnaround hits. See below. |
| Air jump repress | Measures the release and repress used for air movement. |
| Sprint jump height | Compares the measured peak with a matching uninterrupted full-hold reference. |
| Silk capacity | Identifies silk that could not be collected because the spool was full. |

Landing and turnaround spears are observations because proximity to a landing or turn does not prove animation time was saved. Pogo and dash-attack spear cards show the actual spacing between actions. Their full skill cooldown and resource checks are not reduced to a guessed timing window. Holding Up or Down during the corresponding quick-cast input produces a tool-input correction.

Wall-cancel spears are checked against the native shortened-return action. A wall collision by itself does not count as a cancel. A good result also requires target damage.

### Sawtooth Circlet

Circlet coaching uses the game's spawned slash and actual damage events. It supports both Drifter's Cloak float and Faydown Cloak double jump.

- An ordinary activation succeeds when its Circlet slash damages a target.
- A pogo combination succeeds when the Circlet slash and pogo both damage the same target. Damage from only one attack, or hits on different targets, receives a specific correction.
- A repeated activation is checked against the native overlap rejection. When an active slash blocks a new one, feedback measures how early the rejected activation was relative to that slash ending. Accepted repeats show the gap after the previous slash ended.
- Contact without damage is an observation. Enemy immunity is not diagnosed as an input mistake.
- The legacy turnaround combination requires both Circlet sides and the needle to damage the same target. It is graded only on versions before 1.0.28891. Later or unidentified versions receive an observation explaining the limit.

These checks follow damage and native actions across crests. They do not assume one ideal pogo height, a fixed slash cooldown or a fixed damage total.

## Practice utilities

Training dummies use a neutralized Grand Reed. Configure contact damage as off, contact effects without health loss, or normal damage. Knockback is optional. Spawn and removal actions are available in the menu and as configurable shortcuts.

Craw timing can remain normal, force the first possible dive, or delay it by one or two flap cycles. Unhittable tint has separate red, green, blue and strength controls with a color preview. The skip shortcut advances supported cutscenes, dialogue and waits; holding it continues skipping, while a roar requires a fresh press.

## Compatibility and limits

The dependency lock targets Silksong 1.1.33339 through the [Silksong modding package feed](https://git.silksong-modding.org/api/packages/silksong-modding/nuget/index.json). Reference APIs and native hook targets have been checked against 1.0.28714, 1.0.30000 and 1.1.33339. The optional dummy contact-toggle hook is skipped on early versions that do not contain it.

Live game behavior has not been tested. These checks establish reference compatibility; they do not validate animation, physics or rendering during gameplay. Native state names and behavior can change in later versions.

Historical bind dash refresh and tool or Voltvessel pogo exploits are not graded. The movement guide records fixes in 1.0.28891 and 1.0.29242 respectively. A confirmed action sequence also does not establish that a route was faster, a glide had maximum speed or a hitbox crossed an enemy safely.

Technique descriptions and version boundaries follow the [movement guide](https://silksong-megathread.fyi/tech/movement/) and [combat guide](https://silksong-megathread.fyi/tech/combat/) in The Silksong Speedrunning Mega Thread. Native state checks use the game API and [Jakob Hellermann's versioned FSM data](https://github.com/jakobhellermann/hk-fsms/tree/main/static/data), including 1.1.33339. The repository's text pseudocode export corresponds to 1.0.30000.

## Building

Use the .NET 10 SDK. A game installation is not required for compilation with the locked reference packages.

```sh
dotnet restore SpeedrunGym.csproj --locked-mode
dotnet build SpeedrunGym.csproj --no-restore -c Release -p:SkipModPackaging=true
dotnet restore Tests/Coaching.Tests/Coaching.Tests.csproj --locked-mode
dotnet test Tests/Coaching.Tests/Coaching.Tests.csproj --no-restore
```

The DLL is written to `bin/Release/netstandard2.1/SpeedrunGym.dll`. Tests cover timing, input resets, native event ordering, height-reference validity, performance history and Circlet evidence without a parallel game simulation.

Omit `SkipModPackaging` to build the Thunderstore package with the repository's local .NET tools. An optional `SilksongPath.props` can supply local game references and the plugin install directory.
