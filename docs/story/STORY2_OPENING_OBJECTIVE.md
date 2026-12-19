# STORY2: A living prison and Adam's first objective

Branch `STORY_MODE` · starting HEAD `ab24b32` · `.phase-story` advanced to `last_completed=STORY2`, `next_expected=STORY3`.

This round builds on the earlier STORY2 work (`c113332`…`ab24b32`), which delivered Adam, the 23-NPC population, the character catalog and the Adam stand-ins. It completes the phase under the owner's STORY2 brief: the prison is populated with genuine guard models, a few characters can be talked to, and Adam has one small objective with saved progress. Roguelancer stays open-ended: the facility is still a development entry, and nothing changes in default startup, docking, station or spaceflight play.

## What was already there

| Area | State before this round |
|---|---|
| Facility | STORY1 LNDF-04: cell block, common area, mess hall, maintenance, checkpoint, administration, hangar; restricted doors; F8 dev inspection override |
| Adam | Genuine Prototype Adam (idle, walk, back, run, strafe, jump) |
| Population | 23 NPCs on stable ids (16 STORY1 markers + 7 prisoners). Every role model was missing, so all 23 wore the Adam stand-in |
| Interaction | Doors and fixtures through `StationInteraction` (bunk, locker "Empty", sink, screen, counter, vent, terminal, craft). No NPC could be talked to |
| Objective / save | None. No story persistence; the open-world save has no story section |

## What this round added

### Characters

* **SWAT** wears the six security guards and the armoured responder. **Alex** wears the administration officer and a new **warden on rounds** in the common area (`npc.officer.warden_rounds`), so the prisoner can actually see the Alex model. Population: **24 NPCs, 9 genuine (7 SWAT, 2 Alex), 15 Adam stand-ins** (prisoners, technicians, medical: no models exist for these yet).
* Both models are a single 65-joint primitive, above the 48-joint GPU palette. `main`'s uncommitted palette-chunking renderer change was applied byte-identically, so they render GPU-skinned (SWAT in 3 draws, Alex in 2) instead of falling back to the CPU.
* Two roles share the SWAT files through one asset key (`story.asset.swat`): parsed once, shared by all 7 instances.
* Assets, hashes and licensing are covered in `STORY2_CHARACTER_ASSET_INVENTORY.md`, section 8.

### Interaction and dialogue

* Four **interactive** characters: Kell (prisoner, open cell B-2), Sergeant Reyes (block guard, SWAT), Warden Hollis (Alex), and Vasko (prisoner, common area). Each gets the station convention's **"Press E to talk"** prompt and a cyan **name tag**. The other 20 are **background**: no tag, no prompt, no dialogue.
* Dialogue is short, single-line and keyed by NPC id and objective step; repeated presses cycle lines. Lines appear in the existing story message box, which now word-wraps.
* **Look targeting** (`StoryInteractionTargeting`): Kell stands right beside his open cell door, so the station's nearest-target rule always picked the door. In the facility, a target inside a ~37° look cone wins, ranked by angle and then distance. Outside the cone, the nearest target applies as before. Station mode is unchanged.

### Objective: "Settling In" (3 steps)

1. **Talk to Kell**, the neighbour in cell B-2. Intake bagged Adam's things, and what was not confiscated is in his locker under a block seal.
2. **Ask Sergeant Reyes to release the locker.** He removes the seal; nothing else opens.
3. **Collect your personal effects from locker A-3.** The one permitted item, a *faded holo-photo*, moves from the locker to Adam.

The objective panel (top right) shows the title, step `n/3`, the step text, `Carrying: Faded holo-photo` and the save status. A gold **OBJECTIVE** marker floats over the current target. Before step 3 the locker says it is sealed; afterwards it reports that it is empty. When the objective ends, Kell's and Vasko's lines point toward escape planning (*"When you're ready to talk about leaving, find me"*; checkpoint shift changes). Nothing beyond that is implemented.

The objective never touches doors or the dev override. Restricted doors stay locked after completion, and F8 cannot unseal the locker.

### Story save slot

* `%LOCALAPPDATA%\Roguelancer\Saves\story_save.json` (`StoryProgressStore`), beside the open-world `player_save.json` and separate from it, as the roadmap specified. `SaveGameData` is unchanged.
* It holds a versioned (`schema_version` 1) snake_case JSON with: objective step, flags (`story2.flag.locker_a3_released`), completed objectives, **granted rewards**, and possessions (`item_id` → `location`).
* **Autosave at each checkpoint** (the roadmap's "each checkpoint is a save point"), loaded on the first facility entry of a game session. The write is atomic: temp file, then replace.
* **No duplicate or lost items.** An item is in exactly one location; it moves, it is never copied. A reward id is granted once. On load, inconsistent data is repaired conservatively: duplicates collapse to one copy (Adam's copy wins), a granted item missing from the save returns to Adam, and completed progress never regresses. Unknown future items are kept.
* A **newer-version** save is not loaded and never overwritten: the session's progress is not saved, and the HUD says so. A **corrupt** save is copied to `story_save.corrupt-<utc>.json` before a fresh start.

### Entry and exit

Entry is still the development entry: `--story-detention`, F9 to leave or re-enter. Exit clears NPCs, interactions and collision. Re-entry rebuilds them without duplicates, resets transient state (doors, override, dialogue cycling), and keeps persistent progress.

New development options:

* `--story-save-path=PATH` uses a different story save file.
* `--story-reset-progress` renames the existing story save to `.reset-<utc>.json` (it is not deleted) and starts fresh.
* `--story2-objective-smoke` runs the headless suite.

The tour writes its own `story_save_tour.json` beside its report and never touches the real slot.

## Verification

| Check | Result |
|---|---|
| Baseline before changes (`ab24b32`) | Solution build 0 errors / 134 warnings; `--all-smoke` 90/90; `--story2-smoke` 150/0; `--story1-smoke` 128/0 |
| Final clean solution build (`--no-incremental`) | 0 errors / 141 warnings. The +7 are CS8632 nullable-context warnings inside `main`'s chunking code in `CharacterAsset.cs`, kept byte-identical for a clean merge; no new warnings in STORY2 code |
| `--story2-objective-smoke` (new) | **73 passed, 0 failed**: transitions, background vs interactive, restrictions and override, round trip at every step, atomic write, duplicate prevention, repair cases, newer/corrupt saves, look targeting, the objective played through interaction actions on the real layout, lifecycle, catalog mapping |
| `--story2-smoke` | 151/0 (one more marker-population check from the warden placement) |
| `--story1-smoke` | 128/0 |
| `--all-smoke` | 91/91 suites (adds the objective suite) |
| Graphical runtime tour `--story-detention-tour` (automated, real window and GPU) | **147 passed, 0 failed**. Adam walks the objective with the real controller and collision and presses E through the production targeting. The run covers: sealed locker → own cell door → Kell → Reyes (gate still refuses) → locker completes → second press grants nothing → reload from disk → exit → fresh-session re-entry restores completion → warden → Vasko → a nearby background NPC offers nothing. Screenshots `s2_15`…`s2_21` |

The tour is an automated graphical walkthrough, **not a human playtest**. Nobody has played the objective by hand with mouse and keyboard.

## Limitations and next step

* Prisoners, technicians and the medical orderly still wear the Adam stand-in, so Kell and Vasko look like Adam. STORY2R1's remaining scope is prisoner (and technician/medical) models.
* NPCs do not turn to face Adam and have no talk animation; idle only.
* Alex was labelled "prison warden" on `main`, but in game Alex reads as a masked, tactical-vest figure. The owner may prefer Alex in a different role.
* There is no personal inventory screen; the item shows only as `Carrying:` in the objective panel. STORY4 owns possessions, storage and trading, and the `possessions` list is its starting point.
* There is no main-menu Story entry yet (STORY6).
* ALEX/SWAT licensing is unverified (see the inventory).

**Recommended next step: STORY3**, prison life. Kell's escape conversation becomes the first branching dialogue, and the guards get patrols and shift changes (the checkpoint rotation Vasko mentions). That sets up the escape approaches for STORY7 without starting the escape yet.
