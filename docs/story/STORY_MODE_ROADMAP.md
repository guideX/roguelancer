# Story Mode roadmap and architecture

Branch: `STORY_MODE` · Phase marker: `.phase-story` (separate from the main gameplay `.phase`, which stays at phase 88/89)

## Campaign outline (owner intent)

1. **Captivity.** Adam wakes in cell A-3 of Liberty Navy Detention Facility LNDF-04. The cell is his first dwelling.
2. **Prison life.** He meets prisoners and guards, gathers possessions, trades, does favours, and learns the facility.
3. **Escape.** He finds a route out of the detention area: the maintenance vent, a bribed guard, or the security checkpoint.
4. **Hangar.** He reaches Hangar 2 and steals a craft.
5. **Flight.** He flees Liberty security in space as a fugitive.
6. **Buffalo Base.** He reaches the Liberty Rogues.
7. **Open world.** The campaign hands off to Roguelancer's existing open-world play.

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
| NPCs on foot | `StationNpc`, `CharacterAsset`/`CharacterAssetCache`, `CharacterRenderer` (GPU skinning) | The STORY1 markers (`DetentionNpcMarker`) carry ids, roles and poses ready for `StationNpc` instances once models exist |
| Dialogue | `StationDialogue`, `StationBarSocial` roles | Single-line dialogue only. **Gap:** branching dialogue trees and conditions |
| Missions and objectives | `MissionManager`, `Mission`, `MissionGuidanceHUD`, `MissionWaypointSystem` | Space-oriented today. **Gap:** on-foot objective types (talk to, take item, reach area id) keyed to the stable area ids STORY1 defines |
| Inventory | `CargoHold` (ship), `CombatConsumableInventory` | **Gap:** no personal (on-foot) inventory. Prison possessions need a small personal inventory persisted in `SaveGameData` |
| Reputation and law | `ReputationManager`, `FactionManager`, `PoliceFugitiveManager`, `PoliceFugitiveSurrenderService` | The escape should set the existing fugitive state; pursuit then reuses police enforcement |
| Save/load | `SaveGameManager`, `SaveGameData` (single JSON, `%LOCALAPPDATA%\Roguelancer\Saves\player_save.json`) | **Gap:** one save slot and no campaign section. Add a versioned `StoryProgress` block (campaign id, checkpoint id, flags, dwelling ownership) and a separate story slot, so open-world saves stay compatible |
| Ship continuity | `ShipLoadout`, `ShipDealer`, `Ship` | The stolen craft becomes the player ship through the same path a ship purchase uses |
| Entry and startup | `RoguelancerGame` constructor arguments; there is no main menu in code (startup goes straight into spaceflight; `Content/Textures/menu.jpg` exists but nothing references it) | **Gap:** a main menu with New Story / Continue Story. STORY1 adds only a development entry (`--story-detention`) |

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
* **Checkpoints** are named states, for example `story1.wake_in_cell`, `story2.first_trade`, `story3.escape_maintenance`, `story4.hangar_reached`. Each is a save point.

## Phase plan

| Phase | Scope | Status |
|---|---|---|
| STORY1 | Detention facility environment, Adam's cell and spawn, development entry, stable ids, future NPC markers, runtime tour | This phase (see `STORY1_DETENTION_FACILITY.md`) |
| **STORY2 (proposed)** | Prison life foundation: restore or replace the Adam character model; render placeholder prisoners and guards at the STORY1 markers through `StationNpc`; personal inventory MVP (locker storage) persisted in a new `StoryProgress` save block; first on-foot objective type (reach area / talk to NPC); one scripted guard and two prisoner single-line dialogues; New Story entry behind a development flag | Proposed |
| STORY3 | Trading and favours between prisoners; guard bribery reusing `FactionBribeService` patterns; schedules (meal, lights-out) | — |
| STORY4 | Escape routes (maintenance vent, checkpoint), detection and alarm state | — |
| STORY5 | Hangar: steal the craft, launch handoff into spaceflight with fugitive status | — |
| STORY6 | Pursuit and arrival at Buffalo Base; handoff to open world; Story Mode menu entry | — |
