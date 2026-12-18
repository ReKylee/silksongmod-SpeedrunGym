# Coaching targets

The [community movement guide](https://silksong-megathread.fyi/tech/movement/) and [combat guide](https://silksong-megathread.fyi/tech/combat/) specify action order, buffering and observable results. Most drills have no published universal millisecond target. The coach measures against native action availability or a confirmed outcome.

The **target** and **practice margin** are separate. A zero-delay target means the first observed opportunity, including an accepted buffer. The margin allows a small additional delay for practice. It does not change the game or its input queues.

## Timed drills

| Technique | Target | Starting practice margin |
| --- | --- | --- |
| Neutral pogo | Full pogo finishes at landing; direction and Jump resume when allowed | 16.7 ms |
| Jump dash | Jump and Dash together, or the first available dash update | 16.7 ms |
| Pogo dash | Buffered down attack and next dash, without added delay | 33.3 ms |
| Stepjump | Repress after the anticipation release on the next input update | 16.7 ms |
| Queued walljump | First native walljump opportunity, excluding queue wait | 16.7 ms |
| Needle dash reset | First allowed attack after a confirmed cooldown reset | 33.3 ms |
| Clawline dash | First allowed dash after Clawline | 33.3 ms |
| Clawline combo | First allowed needle attack after the down dash | 33.3 ms |
| Pogo dash slash | First allowed turnaround needle attack after the dash | 33.3 ms |
| Dash attack dashing | First allowed dash after the attack | 33.3 ms |
| Air jump repress | Next input update after release | 16.7 ms |

These initial margins correspond to roughly one or two frames at 60 Hz. They are coaching allowances chosen for practice, not numbers attributed to the community. Each is independently configurable. Actual frame readouts count rendered updates at the running frame rate.

Native availability handles crest differences, equipment, recovery and accepted queues. The combat guide's rough needle cooldown table is useful context, but is not a reset timing target: dash deliberately shortens that cooldown. A fixed 420 ms Hunter interval would grade the wrong event.

Needle resets follow both community sequences: Jump > Needle > Dash > Needle, and Needle > Short Jump > Dash > repeat. A measured native cooldown reduction starts the attempt even when a separate dash callback is unavailable. Landing does not discard the pending follow-up. The next executed needle attack completes that cycle and can begin another.

**Dash to swing** measures game time from the dash or its native reset callback to the second swing. It includes the dash itself. **Follow-up input** measures lateness only when the game exposed an attack opportunity. A slash can consume that opportunity within one frame. The coach keeps that frame’s positive sample and never carries it across a closed window. Only input lateness uses the practice margin.

## Outcomes without a fixed timing target

Coyote jumps require a native ground-jump launch after leaving a ledge. The useful launch position depends on the route; the coach confirms the airborne launch without treating every ledge as the same distance test.

Vaults use measured clearance. Pogo protection and down-dash glides use confirmed native states. Spear sequences use casts, native return events and damage; observing a landing or turn does not establish animation time saved. Circlet variants require their actual effects and damage, with legacy turnaround behavior limited by game version.

When the earliest opportunity was not seen, a duration can be shown as context but is not plotted as an error from an optimum. Unknown timing never becomes a zero-delay sample.

## Height references

The movement guide's [Ox neutral-pogo video](https://github.com/Noslepivy/The-Silksong-Speedrunning-Mega-Thread/blob/main/content/media/gifs/movement-tech/ox-pogo-examples.mp4) demonstrates the target: complete the pogo as Hornet reaches the floor. It does not specify one universal world-unit height.

The guide therefore measures an uninterrupted native pogo above a flat stationary floor. Its vertical travel becomes the reference for active-pogo start height. Landing alignment is measured separately. A floor collision, early cancel, enemy bounce, changed elevation or movement-context change cannot establish a full-pogo reference.

Sprint-jump height uses a separate full-hold reference. The community's approximate 0.3-unit lazyman and 0.6-unit stepjump gains are contextual comparisons, with execution and frame-rate variation. They are not used as universal pass thresholds.

Native state interpretation also follows [the original SpeedrunGym](https://github.com/jakobhellermann/silksongmod-SpeedrunGym) and the [versioned FSM exports](https://github.com/jakobhellermann/hk-fsms/tree/main/static/data). Reference/API checks do not substitute for testing physics and rendering in a running game.
