# Speedrun Gym

Speedrun Gym adds technique coaching and practice tools to Hollow Knight: Silksong. Feedback identifies the part of an attempt that worked, gives a correction, and shows early or late timing when the game exposes a reliable reference.

This fork extends [Jakob Hellermann's SpeedrunGym](https://github.com/jakobhellermann/silksongmod-SpeedrunGym). The original project and this fork use the [MIT license](LICENSE).

## Installation

Install [BepInEx for Silksong](https://thunderstore.io/c/hollow-knight-silksong/p/BepInEx/BepInExPack_Silksong/) and [AssetHelper](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/AssetHelper/), then place `SpeedrunGym.dll` in a folder under `BepInEx/plugins`.

Replace an existing SpeedrunGym DLL when upgrading. Keep only one copy installed: the fork retains the original plugin ID.

[DebugMod](https://thunderstore.io/c/hollow-knight-silksong/p/hk_speedrunning/DebugMod/) is optional. Its command palette provides the grouped **Speedrun Gym** menu. Without DebugMod, use the BepInEx configuration file or [ConfigurationManager](https://thunderstore.io/c/hollow-knight-silksong/p/jakobhellermann/BepInExConfigurationManager/).

To summon a dummy without DebugMod, open **Practice - Dummy** in ConfigurationManager and assign **Spawn dummy shortcut**. **Clear dummies shortcut** removes spawned dummies. Both shortcuts start unbound.

Settings have moved into coaching, practice and feedback sections. After upgrading, select the drills you want in the new sections.

## Practice setup

Pogo dash coaching starts enabled. Other drills are opt-in so ordinary movement does not fill the screen with unrelated feedback.

| Menu | Controls |
| --- | --- |
| Coaching | Enable coaching, select Movement, Combat or Input timing drills, enable or disable all techniques, reset the current attempt |
| Practice | Spawn or remove training dummies, set Craw timing, skip the current wait, tint unhittable enemies |
| Feedback | Show successful or observed attempts, show timing and frame counts, choose position, display time and timing tolerance, clear feedback |

Feedback can appear at the top right or beside Hornet. The card names the technique, displays a verdict and gives one correction. Further attempts at the same technique replace the previous card.

Choose a drill, repeat it against the same obstacle or dummy, and use the correction before adjusting your timing. For Circlet practice, enable **Coaching > Combat > Sawtooth Circlet** and equip the tool.

## Reading the feedback

| Verdict | Meaning |
| --- | --- |
| Good | The measured timing or required outcome succeeded. This applies to the part of the technique named in the card. |
| Almost | The sequence happened, but a measured delay or missing outcome needs work. |
| Missed | An observed attempt failed a requirement the detector can check. |
| Observed | The game confirmed the sequence, but the detector cannot establish its optimum or whether it saved time. |

Timing grades use a configurable practice tolerance, initially 35 ms after the first observed opportunity. This is coaching strictness, not a claim about the game's exact input window. Accepted input buffers do not count their native queue wait as player delay.

Milliseconds use game time, including practice slowdown. Optional frame counts describe observed rendered frames, not fixed 60 Hz frames. Timing is omitted or marked as an observation when the first opportunity was not witnessed.

Pending attempts are discarded on scene changes, damage, death, pauses, disabled coaching and relevant configuration changes. Loading a DebugMod savestate also resets practice state.

Restart the game after hot-reloading either mod. DebugMod does not remove old command-palette registrations; retired entries are disabled.

## Technique coverage

| Drill | Feedback |
| --- | --- |
| Pogo dashes | Tracks sprint jump, Sprint release, down attack and Sprint restart. Identifies held Sprint and measures executed follow-ups with accepted buffers. |
| Jump dashes | Measures jump into air dash, including both actions executing in the same update. |
| Stepjumps and lazyman jumps | Observes the native sprint-jump anticipation, buffered Jump and release, repress and hold sequence. Reports actual height without inventing a universal height target. |
| Coyote jumps | Confirms a ground jump after leaving a ledge. Route-dependent jump distance is not graded. |
| Neutral pogo landings | Checks neutral input at landing and the subsequent direction repress and jump. |
| Queued walljumps | Reports timing, direction and wall-range problems around an observed walljump opportunity. |
| Dash vaults | Checks the native vault lift, ledge clearance and the geometry behind near misses. |
| Dash-bind stalls | Observes an airborne bind after an air dash and reports the spacing. Preserved speed is not graded. |
| Down-dash glides | Requires a confirmed pogo hit followed by an actual downward dash. Reports the sequence; glide distance and speed are not graded. |
| Clawline chains | Coaches Clawline into dash and Clawline into down dash and needle attack. Distinguishes confirmed hit protection. |
| Brew movement | Recognizes Flea Brew completed in the air. Room-transition time savings are not measured. |
| Needle dash resets | Requires the native attack cooldown reset before coaching the next executed needle attack. Uses the current attack availability. |
| Pogo dash follow-ups | Checks whether the dash began during confirmed pogo protection and coaches a turnaround needle after the dash. |
| Dash attack dashing | Measures the next executed dash after a dash attack. |
| Spear cancels | Observes landing, turnaround, pogo and dash-attack spear sequences. Confirms shortened wall returns and whether the spear damaged a target. |
| Sawtooth Circlet | Checks float and double-jump activations, pogo combinations, repeated activations and version-dependent turnaround hits. See below. |
| Air jump repress | Measures the release and repress used for air movement. |
| Sprint jump height | Identifies releases while rising or after the observed peak, for full-height practice. |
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

Craw timing can remain normal, force the first possible dive, or delay it by one or two flap cycles. Unhittable tint provides a configurable enemy color. The skip shortcut advances supported cutscenes, dialogue and waits; holding it continues skipping, while a roar requires a fresh press.

## Compatibility and limits

The dependency lock targets Silksong 1.1.33339 through the [Silksong modding package feed](https://git.silksong-modding.org/api/packages/silksong-modding/nuget/index.json). Reference APIs and native hook targets have been checked against 1.0.28714, 1.0.30000 and 1.1.33339. The optional dummy contact-toggle hook is skipped on early versions that do not contain it.

Live game behavior has not been tested. These checks establish reference compatibility; they do not validate animation, physics or rendering during gameplay. Native state names and behavior can change in later versions.

Historical bind dash refresh and tool or Voltvessel pogo exploits are not graded. The movement guide records fixes in 1.0.28891 and 1.0.29242 respectively. A confirmed action sequence also does not establish that a route was faster, a glide had maximum speed or a hitbox crossed an enemy safely.

Technique descriptions and version boundaries follow the [movement guide](https://github.com/Noslepivy/The-Silksong-Speedrunning-Mega-Thread/blob/main/content/tech/movement.md) and [combat guide](https://github.com/Noslepivy/The-Silksong-Speedrunning-Mega-Thread/blob/main/content/tech/combat.md) in The Silksong Speedrunning Mega Thread. Native state checks use the game API and [Jakob Hellermann's versioned FSM data](https://github.com/jakobhellermann/hk-fsms/tree/main/static/data), including 1.1.33339. The repository's text pseudocode export corresponds to 1.0.30000.

## Building

Use the .NET 10 SDK. A game installation is not required for compilation with the locked reference packages.

```sh
dotnet restore SpeedrunGym.csproj --locked-mode
dotnet build SpeedrunGym.csproj --no-restore -c Release -p:SkipModPackaging=true
dotnet restore Tests/Coaching.Tests/Coaching.Tests.csproj --locked-mode
dotnet test Tests/Coaching.Tests/Coaching.Tests.csproj --no-restore
```

The DLL is written to `bin/Release/netstandard2.1/SpeedrunGym.dll`. The test project covers timing, input sequences and Circlet evidence without a parallel game simulation.

Omit `SkipModPackaging` to build the Thunderstore package with the repository's local .NET tools. An optional `SilksongPath.props` can supply local game references and the plugin install directory.
