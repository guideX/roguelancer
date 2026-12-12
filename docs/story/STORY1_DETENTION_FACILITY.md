# STORY1 — Liberty Navy Detention Facility LNDF-04 (foundation)

Story Mode phase 1. Adam begins the campaign as a prisoner of the Liberty Navy. His cell is his first
dwelling. This phase delivers the playable facility, its stable ids, spawn, access policy, future NPC
placements and a development entry point. It does **not** implement the escape, guards' AI, dialogue or
campaign progression; those are scoped in [STORY_MODE_ROADMAP.md](STORY_MODE_ROADMAP.md).

Companion documents: [STORY1_ASSET_INVENTORY.md](STORY1_ASSET_INVENTORY.md) (NEWASSETS survey and
imports), [STORY_MODE_ROADMAP.md](STORY_MODE_ROADMAP.md) (architecture proposal and phase plan).

## 1. Baseline

| Item | Value |
|---|---|
| Working repository | `D:\dev\roguelancer`, branch `main`, HEAD `6d19235670c6027bb67835ab688eaf313531dee4` |
| Remote | `origin = git@github.com:guideX/roguelancer.git`; public API showed `origin/main = 6d19235`, only `main` exists remotely |
| Story checkout | `D:\dev\Roguelancer_STORY_MODE` (independent `git clone --no-hardlinks`), branch `STORY_MODE` from `6d19235` |
| Main phase marker | `.phase` untouched (last_completed=88, next_expected=89) |
| Story phase marker | `.phase-story` (new, independent track) |
| Baseline build (clone) | 0 errors, 137 warnings |
| Baseline `--all-smoke` | 88/88 suites passed |

The main checkout's 11 untracked content sources (STATION2 textures, two `MergedBake_Bake1_PBR_Normal.png`,
`cloud1-3.png`, `stone4.png`, `debris/debris.fbx`) are referenced by `Content.mgcb` but are not in git.
They were copied (no overwrite) into the clone so it builds, and are deliberately **left untracked**: they
pre-date this work and belong to whoever owns them on `main`.

## 2. Architecture reuse

No second controller, renderer, inventory, save or station system was introduced.

| Need | Reused authority | Change made |
|---|---|---|
| On-foot capsule movement | `PlayerCharacter` (r 0.28, h 1.8, walk/run/jump/gravity) | Depends on new `IInteriorEnvironment` instead of the concrete `StationTestScene`; body-less constructor + `Teleport` |
| Camera | `CharacterCamera` | Accepts `IInteriorEnvironment`; adds a first-person mode (eye 1.62 m, 70° FOV) and `SetOrientation` |
| Doors | `StationDoorController` | Wrapped by `InteriorGeometry.AddDoor` |
| Interaction prompts | `StationInteraction` / `StationInteractionResolver` | Used as is |
| Collision approach | `StationTestScene` AABB resolver | Factored into the shared `InteriorGeometry` kit; `StationTestScene` now implements `IInteriorEnvironment` and is otherwise unchanged |
| Mode switching | F10 station-mode enter/exit pattern in `RoguelancerGame` | Mirrored for story mode (`RoguelancerGame.Story.cs`, a partial class) |
| Adam presentation | `EnsureStationCharacterLoaded` Prototype Adam loader | Extracted to `GetOrLoadPrototypeAdamAsset`; story mode uses it when the GLB exists |
| Hangar craft | `Ship.CreateModelWorldMatrix` / `ConfigureModelEffect` | Draws the player ship model on the pad as a labelled placeholder |
| Smoke harness | `--all-smoke` / `RunAllSmokeSuite` | New suite `story 1 detention facility smoke` registered |

New files: `IInteriorEnvironment.cs`, `InteriorGeometry.cs`, `DetentionFacilityScene.cs`,
`RoguelancerGame.Story.cs`, `StoryLaunchOptions.cs`, `Story1DetentionSmokeTest.cs`,
`tools/story/Prepare-Story1Textures.ps1`.

## 3. Layout

Units are metres, +Z north, floor at y = 0.

```
                          N (+Z)
   z=40 +-----------+-------------------+-----------------+
        | MAINT.    |  COMMON &         |   MESS HALL     |
        | (restr.)  |  RECREATION       |                 |
        |       [M]=|                   |=  arch  =       |
        | x-22..-10 |  x-10..10  h5.0   | x10..26  h4.2   |
   z=24 +-----------+-------[arch]------+-----------------+
                    |  A1 |         | B1|
                    |  A2 |  CORR-  | B2 (open)
                    |  A3*|  IDOR   | B3|      * Adam's cell (spawn)
                    |  A4 | x-2.5.. | B4 (open)
                    |  A5 | 2.5     | B5|
                    |   CELL BLOCK A    |  x-6.5..6.5  h4.2
    z=0 +-----------+------[G]----------+
        | ADMIN  [D]=  SECURITY         |
        | x-14..    |  CHECKPOINT       |  scanner arch, guard desk,
        |  -6.5     |  x-6.5..6.5 h3.6  |  weapons locker, response staging
  z=-10 +-----------+------[H]----------+
                          | CONNECTOR |  x-2..2
  z=-22 +-----------------[B]-----------------+
        |              HANGAR 2  (h 11)       |
        |          [ pad + escape craft ]     |  x-16..16
  z=-46 +-------------------------------------+
                          S (-Z)

 [G] door.cellblock_south_gate   [D] door.security_admin   [H] door.hangar_access_gate
 [B] door.hangar_blast_door      [M] door.maintenance_service
```

Connectivity (doors in brackets; R = restricted, opens only with the dev override):

```
cell A3 --[door.cell_a3]--> CELL BLOCK A --(arch)--> COMMON --(arch)--> MESS HALL
                                 |                     |
                    other cells [door.cell_*] R    [door.maintenance_service] R --> MAINTENANCE
                    (B2, B4 open)
                                 |
                       [door.cellblock_south_gate] R
                                 |
                      SECURITY CHECKPOINT --[door.security_admin] R--> ADMINISTRATION
                                 |
                       [door.hangar_access_gate] R
                                 |
                          HANGAR CONNECTOR --[door.hangar_blast_door] R--> HANGAR 2
```

Each cell is 4 m deep with a bunk, locker, steel toilet, sink and steel mirror. Adam's cell (A-3) also has
a desk and stool. The common area has tables, stools, pillars, a news screen, a guard booth and a medical
cabinet. The mess hall has a serving counter, kitchen wall, dining tables and benches. Maintenance has pipes,
life support, a pump, a workbench, a grated vent shaft and crates. Security has a scanner arch, guard desk,
weapons locker and a response staging bay; admin has desks, terminals and filing cabinets. The hangar has a
landing pad, gantry, fuel tank, crates and the reserved escape craft (solid collider). Totals: 699 surfaces,
187 colliders, 47 baked point lights, about 50.9k vertices.

## 4. Stable ids

| Kind | Id |
|---|---|
| Facility | `story1.detention.lndf04` ("Liberty Navy Detention Facility LNDF-04") |
| Adam's dwelling | `story.dwelling.adam.cell_a3` |
| Adam's cell area | `lndf04.cellblock_a.cell_a3` |
| Adam's cell door | `door.cell_a3` |
| Spawn | `spawn.adam.cell_a3` at (-4.35, 0, 11.6), yaw 90°, pitch -6° |
| Areas | `lndf04.cellblock_a`, `lndf04.common`, `lndf04.mess_hall`, `lndf04.maintenance`, `lndf04.security_checkpoint`, `lndf04.administration`, `lndf04.hangar_connector`, `lndf04.hangar`, plus one `lndf04.cellblock_a.cell_{a1..a5,b1..b5}` per cell (18 total) |
| Doors | `door.cellblock_south_gate`, `door.security_admin`, `door.hangar_access_gate`, `door.hangar_blast_door`, `door.maintenance_service`, `door.cell_a1..a5`, `door.cell_b1..b5` |

## 5. Access policy (not the escape)

* Unrestricted: Adam's cell door A-3, and cells B-2 and B-4 (open at start, occupied by future prisoner NPCs).
* Restricted (refuse the prisoner with an in-world message): every other cell, the cell block security gate,
  security/admin, hangar access, hangar blast door and the maintenance service door.
* **Dev inspection override** (`F8`, `DetentionFacilityScene.InspectionOverride`) lets a developer open
  restricted doors to inspect the whole facility. It is shown on the HUD as
  `DEV INSPECTION OVERRIDE ACTIVE (not campaign escape)`, is only available from the dev entry point, resets
  with the session, and is **not** the escape system. The escape is future campaign logic (STORY2+).

## 6. Future NPC markers

16 markers, all verified reachable (`F6` draws them in game). None are spawned as actors in STORY1.

| Role | Ids |
|---|---|
| security-guard | `npc.guard.cellblock_gate`, `npc.guard.cellblock_patrol`, `npc.guard.observation`, `npc.guard.mess`, `npc.guard.checkpoint_desk`, `npc.guard.hangar_deck` |
| armored-response | `npc.armored.response_staging` |
| navy-officer | `npc.officer.administration` |
| maintenance | `npc.maintenance.technician`, `npc.maintenance.hangar_tech` |
| medical | `npc.medical.orderly` |
| prisoner | `npc.prisoner.common_table_1`, `npc.prisoner.common_table_2`, `npc.prisoner.mess_line`, `npc.prisoner.cell_b2`, `npc.prisoner.cell_b4` |

## 7. Implementation decisions

* **Procedural interior kit, not imported architecture.** NEWASSETS has no usable detention or prison
  architecture (see the asset inventory). The facility is built from textured boxes in `InteriorGeometry`,
  the same approach as the existing `StationTestScene`, so collision is exact and authoring is code-reviewable.
* **Imported textures.** Six Sci-Fi_07 surface textures were down-sampled to 1024² JPEG by
  `tools/story/Prepare-Story1Textures.ps1` (reproducible, prints SHA-256; NEWASSETS untouched) and built by
  MGCB as DXT1 with mipmaps under `Content/STORY/Detention/Textures`.
* **Lighting.** Baked per-vertex point lights (faces subdivided at 1 m) plus an additive emissive pass: works
  on the Reach profile with `BasicEffect` and costs nothing at runtime.
* **Adam presentation.** The Prototype Adam GLBs are missing on this machine (also recorded in RECOVERY1).
  Story mode uses the real Adam model automatically if `GuyWalking2.glb` is present, otherwise a labelled
  orange-jumpsuit placeholder body. First person is the default view; `V` toggles third person.
* **Default startup unchanged.** Story mode is only reached with `--story-detention` (or the tour/smoke
  flags). Without flags the game boots exactly as before; `F9` does nothing unless the dev flag was given.

## 8. Test results

| Check | Result |
|---|---|
| Build (Debug) | 0 errors; 140 warnings (137 baseline + 3 nullable annotations in `PlayerCharacter`) |
| MGCB isolated build of `Content.mgcb` | 58/58 entries |
| `--story1-smoke` | **128 passed, 0 failed** |
| `--story-detention-tour` (real window, synthetic input) | **73 passed, 0 failed** |
| `--all-smoke` | **89/89 suites passed** (baseline 88/88 + the new story suite) — no regressions |

The story smoke checks launch-option parsing, stable ids, spawn clearance and placement, area
classification, the door access policy, interactions, reset and determinism, and flood-fill reachability
(0.3 m grid) for three states: closed cell (Adam confined to A-3, 69 cells), general population (cell,
block, common, mess, B-2, B-4 only; 5,643 cells) and full override (all 18 areas, 15,683 cells). All three
states report 0 positions leaking outside the facility.

The tour walks the capsule controller through 36 waypoints in every room, proves each restricted door
refuses the prisoner and opens only with the override, probes 9 walls/doors for leaks, exits and re-enters
story mode, then captures the screenshots below from the back buffer.

Pre-existing, not caused by this work: the `[SUN] Error loading sun effect from 'SunEffect'` log line
appears identically in the baseline run.

## 9. Runtime evidence

Captured from the running game (Intel UHD 630, 1920×1080), converted to JPEG. Full log:
[screenshots/story1_tour_report.md](screenshots/story1_tour_report.md).

| | |
|---|---|
| ![01](screenshots/01_adam_cell_initial.jpg) 01 Adam's first view in cell A-3 | ![02](screenshots/02_cell_from_corridor.jpg) 02 Cell A-3 from the corridor |
| ![03](screenshots/03_cell_block.jpg) 03 Cell Block A toward the security gate | ![04](screenshots/04_common_recreation.jpg) 04 Common and recreation |
| ![05](screenshots/05_mess_hall.jpg) 05 Mess hall | ![06](screenshots/06_maintenance.jpg) 06 Maintenance (override) |
| ![07](screenshots/07_security_checkpoint.jpg) 07 Security checkpoint (override) | ![08](screenshots/08_hangar.jpg) 08 Hangar 2 and craft pad (override) |
| ![09](screenshots/09_adam_presentation_third_person.jpg) 09 Third-person presentation (placeholder body) | |

## 10. Launching (owner instructions)

```powershell
cd D:\dev\Roguelancer_STORY_MODE
dotnet build Roguelancer.sln -c Debug
dotnet run --no-build --project Roguelancer.csproj -- --story-detention
```

Other flags: `--story-third-person` (start in third person), `--story1-smoke` (headless checks, exits),
`--story-detention-tour --story-screenshot-dir=D:/path` (automated walk + screenshots, exits),
`--all-smoke` (full regression including the story suite).

Controls in the facility: `WASD` move, `Shift` run, `Space` jump, mouse look, `E` interact, `V` first/third
person, `F8` dev inspection override, `F6` future NPC markers, `R` back to cell, `F12` capsule debug, `H` hide
help, `Esc`/`F9` leave the facility (`F9` re-enters from flight while the dev flag is active).

## 11. Known limitations

* Prototype Adam GLBs are missing machine-wide, so Adam is a placeholder body (the real model is used
  automatically once restored). The existing F10 station mode cannot start for the same reason.
* Geometry is box-based; no imported props or architecture. Some rooms (mess hall, maintenance) read darker
  than the cell block.
* No NPC actors, no audio, no save integration and no campaign state: markers and ids only.
* Sci-Fi_07 licence could not be verified from the files on disk (see the asset inventory).
* The tour requires a desktop session with a GPU; it is not part of `--all-smoke`.

## 12. Deferred work and STORY2 scope

Deferred: escape sequence, guard NPCs and patrols, detection, dialogue, inventory/contraband, story save
block, campaign director and a main-menu Story Mode entry.

Proposed STORY2 ("prison life foundation", detailed in [STORY_MODE_ROADMAP.md](STORY_MODE_ROADMAP.md)):
restore or replace the Adam model; render placeholder prisoners and guards at the STORY1 markers; a locker
inventory MVP persisted in a new `StoryProgress` save block; the first on-foot objective type; one guard and
two prisoner single-line dialogues; a New Story entry behind a development flag.
