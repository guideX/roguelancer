# STORY3: Whispers of Escape

Branch `STORY_MODE` · starting HEAD `8a4e007` · `.phase-story`: `last_completed=STORY3`, `next_expected=STORY4`.

After "Settling In", Adam can talk with Kell about leaving, now or later. If he agrees, he watches one guard's round and learns a detail a later escape can use. This is the start of planning only: there is no escape, ship theft, combat or recapture here.

## What the player does

1. **Talk to Kell** (cell B-2). A choice opens: *"I'm asking. How would it start?"* or *"Not now. Maybe later."* Deferring is saved, costs nothing and can be reversed at any time; Kell remembers that Adam put it off.
2. **Watch Sergeant Reyes's round** from the bars outside cell A-3. Press E at the marked spot, stay there, and keep Reyes in view while he is stopped at the north arch.
3. **Tell Kell.** The payoff: Reyes stands at the arch for **eight seconds with his back to the block**, so for that long only the gate post is watching it.

Choice keys: `1`/`2`, or Up/Down (W/S) and Enter. E is ignored so that a double press cannot choose. Esc steps away and changes nothing. Adam stands still while a choice is open; the prison keeps moving.

What does **not** complete the observation: standing there without watching, looking away, joining for the end of the stop, or leaving the spot. A missed stop can be made up on the next round (about 40 seconds). The F8 inspection override cancels the observation.

## Guards

Two existing SWAT guards walk fixed lines (`StoryGuardPatrol.cs`). Everyone else keeps their post.

| Guard | Route | Stops |
|---|---|---|
| Sergeant Reyes | Cell Block A, x = 1.1, z = 3.6 to 22.4 | 8 s at the arch, 3 s at the gate end |
| Mess guard | Mess hall west aisle | 7 s north, 5 s south |

* A guard never steps into Adam, another character or solid geometry. If Adam is in the way, the guard stops, waits 1.5 s and turns back to his other post, so he cannot pin Adam or push against him.
* Talking to a patrolling guard stops him for four seconds, facing Adam. His talk prompt, name tag and collision move with him.
* The walk uses the clip already inside `SwatWalking.glb`, slowed to match the patrol speed (measured stride: about 1.8 m/s).
* The dialogue's "eight seconds" and the patrol share one constant, `StoryGuardPatrolPlan.ArchPauseSeconds`, and a test ties them together.

## Code and saves

* `StoryEscapePlanning.cs`: the steps, Kell's lines, the choice, and the observation (`StoryRoundWatch`).
* Progress is stored as **flags and a completed objective id in the existing story save**. The schema stays at version 1. A STORY2 save loads unchanged and offers the talk if "Settling In" is complete. STORY2 builds already keep ids they do not know, so an older build should not lose STORY3 progress; this was read from the code, not run against an old build.
* `story3.knowledge.reyes_arch_pause` is the flag a later escape phase can test.
* The open choice and an observation in progress are not saved; leaving the facility drops them.
* The open-world save is untouched.

Development option: `--story3-smoke` (also part of `--all-smoke`).

## Verification

| Check | Baseline (`8a4e007`) | Final |
|---|---|---|
| Debug build | 0 errors, 141 warnings (solution) | 0 errors, 141 warnings (game project) |
| `--all-smoke` | 91/91 suites | **92/92 suites** |
| `--story1-smoke` | 128/0 | 128/0 |
| `--story2-smoke` | 151/0 | 151/0 |
| `--story2-objective-smoke` | 73/0 | 73/0 |
| `--story3-smoke` (new) | | **79/0** |
| `--story-detention-tour` (graphical, automated) | 147/0 (STORY2 report; not rerun) | **191/0** |

The STORY3 suite covers both choices, deferral and return, every way the observation must not complete, a STORY2-format save, a reload at each step, locked doors, and both patrol routes on the real collision.

The tour runs the real game window: Adam plays STORY2 into STORY3 with the real controller, defers, reloads, returns, accepts, misses one stop, watches the next, reports to Kell and reloads again. Replies go through the production key handler, but with simulated key presses. It is an automated run, **not a human playtest**: nobody has yet played STORY3 by hand.

`[SUN] Error loading sun effect` appears in the logs before and after this work.

## Limitations

* Kell and Vasko still wear the Adam stand-in; there are no prisoner models yet.
* Only Reyes and the mess guard move. There are no shifts, schedules or pathfinding, and guards do not react to Adam watching them.
* The gate guard stands at his post permanently. Kell's payoff says so, and a later phase has to deal with him.
* Without the SWAT files the guards fall back to a stand-in or mannequin, and a mannequin glides rather than walks.
* The facility is still a development entry (`--story-detention`).

## Recommended STORY4

Personal possessions, storage and small prisoner trades, as the roadmap says, aimed at one concrete purpose: Adam trades or does a favour to learn or obtain something that deals with the **gate post**, the one pair of eyes left during Reyes's eight seconds.
