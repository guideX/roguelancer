# Story Mode roadmap and architecture

Branch: `STORY_MODE` · Phase marker: `.phase-story` (separate from the main gameplay `.phase`, which stays at phase 88/89)

## Campaign outline (owner intent)

1. **Captivity.** Adam, a captured criminal in Liberty Navy custody, wakes in cell A-3 of Liberty Navy Detention Facility LNDF-04. The cell is his first personal dwelling.
2. **Prison life.** He lives in the facility, builds relationships with prisoners and guards, gathers possessions, trades and does favours.
3. **Escape.** He breaks out by one or more approaches (see the decisions below).
4. **Hangar.** He steals an inferior civilian craft and launches.
5. **Flight.** He flees Liberty security in space as a fugitive. If he is captured, he returns to the same prison.
6. **Buffalo Base.** He reaches the Liberty Rogues and earns standing with them.
7. **His own ship.** He recovers his impounded pirate transport.
8. **Open world.** The campaign hands off to Roguelancer's existing open-world play.

## Owner campaign decisions (recorded in STORY2; preserve them)

* **First dwelling.** Adam's prison cell is his first personal dwelling. The facility will eventually support prison life, relationships, possessions, trading, combat and escape attempts.
* **Multiple escape approaches.** The escape must support any of these, or a combination of them:
  * cooperation with other prisoners;
  * trading possessions or doing favours;
  * dialogue-based solutions;
  * stealth;
  * physical combat.
* **Reusable character combat.**
  * The owner will acquire punch, kick and other combat animations. Adam must be able to fight his way out, and Liberty Navy personnel must be able to fight, subdue and arrest him.
  * Character combat is a **reusable Roguelancer system**, not prison-specific code.
  * STORY2's per-instance controllers and the clip compatibility check are the base for it.
* **Escape craft.** Adam first escapes in an **inferior civilian spacecraft**: a light civilian fighter, a small personal transport, or another low-capability civilian ship. It is **not** his original ship, and the model is still to be chosen.
* **Adam's original ship.**
  * Adam owned a **pirate transport**, which the Liberty Navy impounded when he was captured.
  * Recovering it is a later story mission, after the escape and the arrival at Buffalo Base.
  * It should be a substantial step up in criminal logistics, cargo capacity and piracy capability.
  * **Do not substitute a dedicated heavy fighter for it without owner approval.**
* **Recapture.**
  * A failed escape, whether by defeat inside the facility or capture during the spacecraft escape, can return Adam to the **same** detention facility. The prison is not a disposable tutorial map.
  * Later phases must separate **persistent** prison and campaign state (possessions, relationships, dwelling, campaign progress) from **temporary** escape-attempt state (alarm level, stolen keys, the current attempt's position).
  * Fatal defeat versus non-lethal capture is a later design decision.

## Principle: Story Mode sets initial conditions, it does not fork the game

Story Mode must not grow a second simulation. Every campaign beat should be expressible as:

* **initial conditions**: where the player is, what they own, their reputation and law status;
* **objectives** tracked by the existing mission and objective authorities;
* **scripted gates** that unlock existing systems (on foot, docking, flight).

## Existing authorities to reuse

| Campaign need | Existing authority | Notes for future phases |
|---|---|---|
| On-foot movement, collision, camera | `PlayerCharacter`, `CharacterCamera`, `IInteriorEnvironment` (new in STORY1) | STORY1 made the controller and camera interior-agnostic. `StationTestScene` and `DetentionFacilityScene` both implement the interface |
| Interior geometry | `InteriorGeometry` (STORY1), `StationTestScene` | **Gap:** the station bay still has its own copy of the box/collider code. Migrating it onto `InteriorGeometry` is a contained refactor for a later phase; it was not done in STORY1 to avoid regressing the station bay while its character assets are missing |
| Doors and interactions | `StationDoorController`, `StationInteraction`, `StationInteractionResolver` | Reused unchanged. Locks are a scene-level policy (`DetentionDoor.Restricted`) |
| NPCs on foot | `CharacterAsset`/`CharacterAssetCache`, `CharacterAnimationController`, `CharacterRenderer` (GPU skinning); STORY2 `StoryCharacterCatalog`, `OnFootCharacter`, `DetentionPopulation` | STORY2 populates all 16 STORY1 markers plus 7 prisoners and a warden on rounds (24 NPCs; SWAT and Alex are genuine) with stable ids, roles and story factions. Shared immutable assets, per-instance animation. Genuine models are picked up from `Content/Characters/` automatically |
| Combat on foot | STORY5 `MeleeFighter`, `MeleeEngagement`, `MeleeBrain`, `MeleeEncounter`, `MeleeClipLibrary` | No prison code in them; any `OnFootCharacter` in any `IInteriorEnvironment` can fight. **Gap:** weapons, several opponents at once, guard subdue and arrest |
| Defeat and recapture | STORY5 `DefeatRecovery` | Down, fade, move, wake. The caller supplies the place, so a failed escape can reuse it |
| Dialogue | `StationDialogue`, `StationBarSocial` roles; STORY3 `StoryChoicePrompt` | Single lines, plus one line with a small set of replies (STORY3). Longer dialogue trees remain a gap, to be filled only if a phase needs them |
| Missions and objectives | `MissionManager`, `Mission`, `MissionGuidanceHUD`, `MissionWaypointSystem` | Space-oriented today. **Gap:** on-foot objective types (talk to, take item, reach area id) keyed to the stable area ids STORY1 defines |
| Inventory | `CargoHold` (ship), `CombatConsumableInventory` | STORY4 `StoryBarter`: a few personal items, carried or in locker A-3, kept in the story save's `possessions`. **Remaining gap:** anything larger than this prison loop |
| Reputation and law | `ReputationManager`, `FactionManager`, `PoliceFugitiveManager`, `PoliceFugitiveSurrenderService` | The escape should set the existing fugitive state; pursuit then reuses police enforcement |
| Save/load | `SaveGameManager`, `SaveGameData` (single JSON, `%LOCALAPPDATA%\Roguelancer\Saves\player_save.json`); STORY2 `StoryProgressStore` (`story_save.json`, versioned, separate slot) | STORY2 added the separate, versioned story slot (objective step, flags, granted rewards, possessions); open-world saves are unchanged. STORY6 added named checkpoints (`StoryCheckpoints`), `Inspect`/`TryReplace` on the store, and the split between the campaign and `StoryEscapeAttempt`. **Remaining gap:** dwelling ownership |
| Ship continuity | `ShipLoadout`, `ShipDealer`, `Ship` | The stolen craft becomes the player ship through the same path a ship purchase uses |
| Entry and startup | `RoguelancerGame` constructor arguments; there is no main menu in code (startup goes straight into spaceflight; `Content/Textures/menu.jpg` exists but nothing references it) | STORY6 added the Story Mode menu (`StoryMenu`, F11 in flight or `--story-menu`); the development entry `--story-detention` remains. **Gap:** a main menu for the whole game |

## Proposed architecture (not implemented in STORY1)

```
StoryCampaign (data: campaign id, ordered chapters, checkpoints)
  └─ StoryProgress (persisted in SaveGameData.Story; flags, checkpoint, dwelling id)
        └─ StoryDirector (runtime; listens to area-entered / interaction / mission events)
              ├─ sets initial conditions through existing authorities (player position/interior, reputation, fugitive state, ship)
              ├─ issues objectives through MissionManager (new on-foot objective kinds)
              └─ unlocks scene gates (e.g. DetentionDoor.Restricted → false for a bribed guard's door)
```

* **Interiors** are `IInteriorEnvironment` scenes selected by a stable facility id (`story1.detention.lndf04`).
* **Dwellings**: `AdamDwellingId = story.dwelling.adam.cell_a3` is the first entry of a future dwelling registry, with ownership and stored items.
* **Checkpoints** are named states. STORY6 implemented them; the ids and the rules for adding one are in `STORY6_CAMPAIGN_AND_CHECKPOINTS.md`.

## Phase plan

This is the current development direction (owner's STORY2 brief), not a prohibition against later refinement.

| Phase | Scope | Status |
|---|---|---|
| STORY1 | Detention facility and Adam's first dwelling | **Accepted** (`STORY1_DETENTION_FACILITY.md`) |
| STORY2 | Adam, a living prison and the first objective | **Complete** (`STORY2_OPENING_OBJECTIVE.md`). Genuine Adam; 24 NPCs with genuine SWAT (guards, armoured response) and Alex (officer, warden) models, the rest Adam stand-ins; four talkable characters; objective "Settling In" with a separate versioned story save slot (`STORY2_CHARACTER_POPULATION.md` covers the population) |
| STORY2R1 | Remaining genuine NPC models: prisoners, technician, medical orderly (guards and officers are done with SWAT and Alex) | Proposed; waits for owner assets |
| STORY3 | Whispers of Escape: the first conversation about leaving (explore or defer), one observation objective, two patrolling guards | **Complete** (`STORY3_WHISPERS_OF_ESCAPE.md`). Schedules, shift changes and pathfinding were deliberately left out; take them up only when a later phase needs them |
| STORY4 | Everything Has a Price: personal items with a carry limit, locker A-3 as storage, three one-time trades with Kell and Vasko | **Complete** (`STORY4_EVERYTHING_HAS_A_PRICE.md`). The escape phase must honour its knowledge, favour and shim ids |
| STORY5 | Prison Brawl and Non-Lethal Defeat: a reusable unarmed melee system (punch, kick, block, hit reaction, stagger, knockdown), one fight Adam can win or lose, and recovery in his own cell | **Complete** (`STORY5_PRISON_BRAWL.md`). Subdue and arrest by guards were not part of its brief; they belong with recapture in STORY7 |
| STORY6 | Story Mode menu, campaign state and persistence: New and Continue, named checkpoints, lasting campaign state versus a temporary escape attempt | **Complete** (`STORY6_CAMPAIGN_AND_CHECKPOINTS.md`). STORY7 starts from `story.checkpoint.ready_for_escape` and recovers through `RecoverStoryAttempt` |
| STORY7 | Prison escape and recapture: the escape approaches, alarm state, return to the same cell on defeat | — |
| STORY8 | Civilian spacecraft theft and launch: an inferior civilian craft from the hangar, handoff to flight with fugitive status | — |
| STORY9 | Spaceflight pursuit and return to prison on capture | — |
| STORY10 | Arrival at Buffalo Base | — |
| STORY11 | Establishing reputation with the Liberty Rogues | — |
| STORY12 | Recovery of Adam's impounded pirate transport | — |
| STORY13 | Complete opening campaign qualification | — |

## Deferred work

| Item | Origin | Status |
|---|---|---|
| Guard shift changes (the checkpoint rotation Vasko mentions) | Recommended for STORY3; missing from its brief | **Not implemented.** STORY3 added fixed patrols only, and STORY4 to STORY6 did not need shifts. Assign it to a phase before the escape (STORY7) relies on it |
| Guards who subdue and arrest Adam | STORY5's original roadmap line | **Not implemented.** STORY5 built the melee system and the recovery they need; assign them to STORY7 |
