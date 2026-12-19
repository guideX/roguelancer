# STORY2: character restoration and detention facility population

> **Update (STORY2 opening, 2026-12-18):** the population is now 24 NPCs. A warden on rounds (`npc.officer.warden_rounds`) was added to the common area. Guards and the armoured responder wear the genuine SWAT model, officers the genuine Alex model; the rest remain Adam stand-ins. The counts below describe the earlier 23-NPC state. See `STORY2_OPENING_OBJECTIVE.md`.

Branch `STORY_MODE` · built on STORY1 `7fbe53c` (main baseline `6d19235`) · phase marker `.phase-story` **not advanced** (outcome B, PARTIAL)

STORY2 adds the infrastructure that populates LNDF-04 with Liberty Navy personnel and prisoners, and places 23 identified NPCs at stable posts. It also adds a reusable on-foot character layer, a content dependency manifest, and a development character preview.

**Adam is restored.** The owner pointed to the WalkingAnimationLab project (`D:\dev\WalkingLabAnimation`). Its `Monogame/Content` folder holds the original Prototype Adam: `GuyWalking2.glb` plus `GuyIdle`, run, jump, backwards-walk and strafe clips. The folder appeared on 2026-12-12, after the first STORY2 search. The existing Prototype Adam resolver looked only for the `WalkingAnimationLab` spelling, so it now also accepts `WalkingLabAnimation`. Adam now renders as the genuine skinned, textured, animated model in the facility, and in the F10 station mode too.

**No guard or prisoner model exists on this machine.**
* At the owner's request (2026-12-13), every NPC whose own role model is missing now wears **Adam as a temporary stand-in**: the shared Prototype Adam asset, idling on its own clock. Each NPC keeps its own id, role, faction and look, and F7 labels it `STAND-IN: Adam model (<role> missing)`. `--story-no-adam-standins` brings back the labelled role mannequins.
* The real models appear automatically, with no code change, once the owner drops the converted GLBs at the paths in `STORY2_CHARACTER_ASSET_INVENTORY.md` §4.
* The genuine NPC path was qualified in the running game with two Mixamo characters found on the Desktop. They are shown only as a **dev preview**, not as story NPCs.

## 1. Starting state

| Item | Value |
|---|---|
| Checkout | `D:\dev\Roguelancer_STORY_MODE`, branch `STORY_MODE`, HEAD `7fbe53c` (STORY1) |
| `.phase-story` | `last_completed=STORY1`, `next_expected=STORY2` |
| `.phase` (main track) | `last_completed=88`, `next_expected=89`, untouched |
| Owner changes since STORY1 | None in either checkout. `NEWASSETS` is unchanged. Four Mixamo FBX files dated June 2026 were found on the Desktop |
| Untracked files | The 11 content files from STORY1, plus build outputs (`Content/bin`, `obj`) |
| Build | 0 errors, 140 warnings |

## 2. Architecture discovered and reused

The on-foot character stack already existed (RECOVERY1 and the F10 station mode). STORY2 reuses all of it and does not duplicate any part:

| Existing piece | Role | Reused how |
|---|---|---|
| `CharacterGltfAsset` / `CharacterAsset` | Immutable GLB model, skin, clips (shared) | One asset per look, cached in a `CharacterAssetCache` and shared by every NPC wearing it |
| `CharacterAnimationController` | Per-instance clip state, blending, time | One per NPC, so animation clocks are independent |
| `CharacterRenderer` + `CharacterSkinning.fx` | GPU skinning (48-bone palette) with CPU fallback | One per NPC, drawn with the shared station character effect |
| `CharacterGltfAnimationClip.SampleLocal` | Strips horizontal Hips translation | Animation never moves a character: placement and the capsule stay authoritative |
| `IInteriorEnvironment`, `InteriorGeometry`, `DetentionFacilityScene` | Interior collision, areas, doors | NPC obstacles are added on top of solid geometry |
| `DetentionNpcMarker` (STORY1) | 16 ids, roles, poses | All 16 are used as NPC ids and posts |

### New in STORY2

* **`StoryCharacterCatalog`** (`StoryCharacterCatalog.cs`): eight looks, each with a definition id, display name, folder, model file and clip files.
  * Roles: `SecurityGuard`, `ArmoredResponse`, `NavyOfficer`, `Maintenance`, `Medical`, `Prisoner`.
  * Story factions: `story.faction.liberty_navy_detention` and `story.faction.lndf04_inmates`. These are deliberately separate from the spaceflight faction and reputation ids, and a smoke test proves that populating the facility changes no reputation.
* **`StoryCharacterAssetLibrary`**: resolves each look to `Genuine`, `Missing` (listing the exact missing paths) or `Incompatible`.
  * Search roots, in order:
    1. `ROGUELANCER_STORY_CHARACTER_ASSETS`;
    2. `<cwd>/Content/Characters`;
    3. `<exe>/Content/Characters`.
  * **`CharacterAnimationCompatibility`** checks every clip against the model's bone names, so a clip from another skeleton is rejected instead of drawing a broken pose. The `mixamorig:` and `mixamorig_` spellings are treated as the same name.
* **`OnFootCharacter`**: one NPC.
  * Stable id, role, faction, definition and placement.
  * A genuine model gets its own controller and renderer over the shared asset.
  * A missing model gets a recoloured placeholder mannequin with a per-instance procedural idle (breathing and a look-around), offset so NPCs never move in step.
  * Collision radius 0.32 m, height 1.8 m.
* **`DetentionPopulation`** / **`DetentionPopulationPlan`**:
  * Deterministic placement (`story2.population.lndf04.general`).
  * `Populate` is idempotent; `Update`, `Find`, `Clear` and `Dispose`.
  * A placement validator checks area, bounds, grounding, solids, door clearance, duplicates and spacing.
* **NPC collision** (`DetentionFacilityScene.SetCharacterObstacles`): the player capsule cannot walk through NPCs.
  * The check is height-aware, so jumping over an NPC is still blocked only where the bodies overlap.
  * A capsule that already overlaps can always move out.
* **`StoryCharacterPreview`**: development viewer (`--story-character-preview=DIR`). It is described in `STORY2_CHARACTER_ASSET_INVENTORY.md` §6.
* **`ContentDependencyManifest`** plus `tools/content/`: see `STORY2_CONTENT_REPRODUCIBILITY.md`.
* **`tools/story/`**: Mixamo FBX → GLB conversion with headless Blender, including a skeleton check.

### Prepared for later phases (not implemented)

* **Dialogue:** a `StoryNpcPlacement.NpcId` is the key.
* **Combat:** NPCs already have a per-instance controller, and the preview validates combat clips.
* **Schedules and patrols:** a placement can be moved; markers keep their ids.
* **Recapture:** the population is rebuilt from data on every entry.

## 3. Adam restoration status: RESTORED

| Item | Value |
|---|---|
| Source | `D:\dev\WalkingLabAnimation\Monogame\Content` (the owner's WalkingAnimationLab MonoGame project). Its `README.md` records that the clips are the lab's working Mixamo set; `GuyIdle*.glb` were converted there from the Mixamo FBX sources |
| Model | `Models/GuyWalking2.glb` (92 MB, embedded walk clip) |
| Clips used | `GuyIdle` 8.37 s, `GuyWalkingBackwards` 1.53 s, `GuyRunning` 0.67 s, `GuyStrafeLeft` 1.07 s, `GuyStrafeRight` 1.57 s, `GuyJumping` 0.90 s; all 65 channels on Adam's own skeleton |
| Copy in the repository | The model and the six clips Roguelancer uses were copied (hash-identical) into `Content/Characters/Prototype/Models` and `Animations` (git-ignored, about 650 MB). The game now loads Adam from there first; the lab folder stays a fallback |
| How it is found | `ResolveStationCharacterAssetRoot()` (the existing RECOVERY1 resolver) now also checks the `WalkingLabAnimation` spelling beside the long-standing `WalkingAnimationLab` one. `ROGUELANCER_WALKING_ANIMATION_ASSETS` and `Content/Characters/Prototype` still work. The STORY2 catalog resolves Adam from **the same directory** (a per-definition directory in `StoryCharacterAssetLibrary`), so the player body and the `[STORY2] Adam presentation` diagnostics cannot disagree |
| Runtime log | `[STORY1] Adam uses the shared Prototype Adam character model.` and `[STORY2] Adam presentation: GENUINE Prototype Adam (GENUINE (Adam))` |
| HUD | `Adam (Prototype Adam model)` |
| Evidence | `s2_01`, `s2_02`, `s2_09` and `s2_14` show the textured, skinned Adam in his white tracksuit, in his cell and in the cell block, beside placeholder guards and prisoners |

Not wired up in STORY2 (they belong to later phases): the lab also has `GuyStandToCroutch`, `GuyCroutchToStand`, `GuyPunching`, `GuyMultiPunch`, `GuyIdleFidgetty` and `GuyIdleObservant`, all on Adam's skeleton. `CharacterAnimationState` has no crouch or punch states, and combat is excluded from STORY2.

**Adam was not redefined.** Ty and Passive Marker Man stay dev-preview characters only. The Erika fallback was never needed.

## 4. Population

There are 23 NPCs: all 16 STORY1 markers plus 7 extra prisoners.

| Role | Count | Look | Faction |
|---|---:|---|---|
| Security guard | 6 | `story.character.lnn_security_guard` | Liberty Navy detention |
| Armoured response | 1 | `story.character.lnn_armored_response` | Liberty Navy detention |
| Navy officer | 1 | `story.character.lnn_officer` | Liberty Navy detention |
| Maintenance technician | 2 | `story.character.lnn_maintenance` | Liberty Navy detention |
| Medical orderly | 1 | `story.character.lnn_medical` | Liberty Navy detention |
| Prisoner | 12 | `story.character.prisoner_a` ×6, `story.character.prisoner_b` ×6 (alternating) | LNDF-04 inmates |

| NPC id | Role | Where |
|---|---|---|
| `npc.guard.cellblock_gate` | Guard | Cell block gate, west side (moved from STORY1's east walkway) |
| `npc.guard.cellblock_patrol` | Guard | Mid cell block, clear of cell A-3's door (moved; patrols deferred) |
| `npc.guard.observation` | Guard | Beside the common-area observation booth (moved off the walkway) |
| `npc.guard.mess` | Guard | Mess hall watch |
| `npc.guard.checkpoint_desk` | Guard | Behind the security checkpoint desk |
| `npc.guard.hangar_deck` | Guard | Hangar flight deck, inside the blast door |
| `npc.armored.response_staging` | Armoured | Response staging square |
| `npc.officer.administration` | Officer | Between the admin desks |
| `npc.maintenance.technician` | Technician | Maintenance workbench |
| `npc.maintenance.hangar_tech` | Technician | Hangar service gantry |
| `npc.medical.orderly` | Medical | Common-area medical cabinet |
| `npc.prisoner.cell_b2`, `cell_b4` | Prisoner | Open cells B-2 (Adam's neighbour) and B-4 |
| `npc.prisoner.cell_a1`, `cell_a5`, `cell_b5` | Prisoner | Behind the bars of locked cells |
| `npc.prisoner.common_table_1/2/3`, `common_screen` | Prisoner | Recreation tables and news screen |
| `npc.prisoner.mess_line`, `mess_table_1/2` | Prisoner | Serving line and dining tables |

### Validation

* Every placement passes the validator.
* A navigation flood fill with all 23 obstacles reaches 5454 of the 5643 open cells. No area is cut off, Adam's cell exit is clear, and every door keeps 1 m of clearance.

### Placeholder looks

Each role has a distinct, readable placeholder:

| Role | Colour | Cues |
|---|---|---|
| Guard | Navy uniform | Cap, belt, red armband |
| Armoured | Grey armour | Helmet visor |
| Officer | Dark uniform | White cap, gold shoulder boards |
| Technician | Yellow coverall | Tool belt |
| Medical | White | Red cross |
| Prisoner A | Orange jumpsuit | Number patch |
| Prisoner B | Lighter jumpsuit | Number patch |

Adam's own placeholder is unchanged from STORY1. F7 labels each NPC `PLACEHOLDER (genuine model missing)` or `GENUINE MODEL`.

## 4a. Adam stand-in for missing role models (owner request)

| Rule | Behaviour |
|---|---|
| When | A role's own model is `Missing` or `Incompatible`, and Adam's genuine model loaded for the player |
| Asset | The **same** `CharacterAsset` instance the player uses (`GetOrLoadPrototypeAdamAsset`), so nothing is parsed twice. Each NPC has its own animation controller and renderer, and its idle offset keeps the 23 idles out of step |
| Identity | Unchanged: NPC id, role, faction, definition id, placement and collision are as before |
| Diagnostics | F7: `STAND-IN: Adam model (Liberty Navy Security Guard missing)` in yellow. HUD: `NPCs: 23 - 0 genuine, 23 ADAM STAND-INS, 0 placeholders (role models missing)`. Log: `adamStandIns=23` |
| Precedence | A genuine role model always wins. As soon as `SecurityGuard.glb` plus `Idle.glb` exist, the 6 guards switch to it and the rest stay Adam |
| Off switch | `--story-no-adam-standins` restores the coloured role mannequins |

This is a reversible presentation substitution. It does **not** count as genuine guard or prisoner integration, so gate E stays partial.

## 5. Animation compatibility and clips

| Clip set | Status |
|---|---|
| Adam (idle, walk, run, jump, back, strafe) | **Genuine and qualified in game** (lab assets, 65-channel clips on Adam's skeleton) |
| Each NPC look: `Animations/Idle.glb` | Wired; files missing |
| Ty walk and run (Desktop, Mixamo) | **Qualified in game** (dev preview): GPU skinning, palette 34 bones, clips compatible, two instances with independent clocks |
| Passive Marker Man walk and static pose | **Qualified in game** (dev preview): CPU fallback, because the palette is 53 bones, above 48 |
| Combat clips | **Adam only:** `GuyPunching`, `GuyMultiPunch` (plus crouch transitions) in the lab, on Adam's skeleton. Not wired up (STORY5). No guard combat clips. See inventory §6 |

## 6. Controls and entry points

The STORY1 controls are unchanged: WASD, mouse, Shift, Space, E, V, F8, F6, R, F9 and Esc. STORY2 adds:

| Key or flag | Effect |
|---|---|
| **F7** | NPC diagnostics: floating label with id, role, faction, look, animation and genuine/placeholder status, plus an NPC count line |
| **F5** | Cycle the dev preview clip (only with `--story-character-preview`) |
| `--story2-smoke` | STORY2 focused smoke suite (141 checks) |
| `--story-no-adam-standins` | Show NPCs without their own model as labelled role mannequins instead of Adam stand-ins |
| `--story-character-preview=DIR` | Load a folder of rigged GLBs as a labelled dev preview in the common area |

Normal startup (without `--story-*` flags) is unchanged.

## 7. Qualification results

| Check | Result |
|---|---|
| Build `Roguelancer.sln -c Debug` (re-run after Adam restoration) | 0 errors. 134 warnings, down from 140; STORY2 adds none, and `#nullable enable annotations` in `PlayerCharacter.cs` removes the 3 STORY1 CS8632 warnings plus 3 older ones |
| `--story2-smoke` | **150 passed, 0 failed** (141, plus 2 for the per-definition directory and 7 for the Adam stand-in) |
| `--story1-smoke` | 128 passed, 0 failed (unchanged) |
| `--all-smoke` | **90 suites passed, 0 failed** (89 baseline + STORY2) |
| Runtime tour `--story-detention-tour --story-screenshot-dir=…`, **genuine Adam, 23 Adam stand-ins** | **94 passed, 0 failed**. Stand-in checks: missing role models use the stand-in exactly when Adam is available, and every stand-in shares the player's single Adam asset. The checks that were already there are 73 STORY1 checks + 19 STORY2 checks (population present, ids unique, obstacles registered, spawn clear, clocks independent, exit clears the population and collision, re-entry repopulates 23 → 23 without duplicates) |
| Runtime tour with the Ty preview | 97 passed, 0 failed (GPU skinning) |
| Runtime tour with the Marker Man preview | 97 passed, 0 failed (CPU fallback) |

### Smoke suite sections

* catalog;
* missing and unreadable assets;
* skeleton compatibility (synthetic Mixamo-named skeletons);
* shared asset with independent animation (two NPCs on one injected asset);
* placement plan and validator negatives;
* NPC collision;
* navigation flood fill;
* populate/clear/repopulate lifecycle;
* reputation isolation;
* gameplay preservation;
* content manifest.

The pre-existing `SunEffect` load error still appears in every run and was not touched.

### Runtime evidence

Screenshots are in `docs/story/screenshots/story2/`:

| Shot | Shows |
|---|---|
| `s2_01` | Genuine Adam in cell A-3, third person |
| `s2_02` | Adam in the cell block |
| `s2_03` | Guards in the cell block |
| `s2_04` | Prisoners in the common area |
| `s2_05` | Prisoners in the mess hall |
| `s2_06` | Security checkpoint |
| `s2_07` | F7 NPC diagnostics |
| `s2_08` | First person, B-2 prisoner through the open cell door |
| `s2_09` | Third person beside a guard |
| `s2_10` | Officer in administration |
| `s2_11`, `s2_12` | Ty dev preview: GPU-skinned pair, and with the population |
| `s2_13` | Marker Man dev preview (CPU skinning) |
| `s2_14` | Genuine Adam walking down cell block A, third person |

Tour reports: `story2_tour_report*.md`.

## 8. Clean-clone content qualification

Performed on commit `c113332`, with `git clone --no-hardlinks --branch STORY_MODE` into a scratch folder:

| Step | Result |
|---|---|
| Fresh clone, `Restore-ContentDependencies.ps1 -VerifyOnly` | Exit 1: exactly the 2 required files are missing (`Content/Textures/stone4.png` and `Content/STATIONS/spaceStation/textures/MergedBake_Bake1_PBR_Normal.png`). The 8 optional files are skipped |
| `Restore-ContentDependencies.ps1 -Source D:\dev\roguelancer` | Both restored after SHA-256 matched; re-verify exits 0 |
| `dotnet tool restore; dotnet build Roguelancer.sln -c Debug` in the clone | **Build succeeded: 0 errors, 134 warnings.** `stone4.xnb` and `MergedBake_Bake1_PBR_Normal.xnb` were produced |
| `--story2-smoke` run from the clone | **141 passed, 0 failed**, including the manifest checks |

**Conclusion:** the branch is reproducible **from committed content plus two documented, hash-verified external files**. It is **not** reproducible from Git alone. `STORY2_CONTENT_REPRODUCIBILITY.md` gives the details and the owner decisions that would close the gap.

**Side finding: the tracked build cache.**
* `Content/obj/**/*.mgcontent` is tracked in Git and stores absolute output paths under `D:/dev/roguelancer/Content/…`.
* The clone's first content build therefore printed 52 "Cleaning D:/dev/roguelancer/Content/….xnb" lines. These are stale output paths outside the clone.
* None of those files existed, and nothing in either checkout was deleted or changed: main's tracked files are unmodified, and none of the 52 paths exists or ever existed in history.
* It is still a hazard. Untracking `Content/obj` (it is generated output) is recommended as a separate, small change approved by the owner.

## 9. Owner playtest

```powershell
cd D:\dev\Roguelancer_STORY_MODE; dotnet build Roguelancer.sln -c Debug; dotnet run --no-build --project Roguelancer.csproj -- --story-detention
```

1. Adam (the genuine Prototype model, found automatically in `D:\dev\WalkingLabAnimation\Monogame\Content`) wakes in cell A-3. Press **V** to see him in third person. Step out (WASD) and look across the corridor: the B-2 prisoner, in an orange jumpsuit, stands in the open cell.
2. Press **F7** to label every NPC. Walk into a guard: you are blocked and cannot pass through.
3. Visit the common area, the mess hall, maintenance, the security checkpoint (F8 opens restricted doors for inspection), administration and the hangar. Each has staff or prisoners.
4. Press **V** for third person. Press **F9** or Esc to leave, and F9 to return: the population is rebuilt once and not duplicated.
5. Optional, to see a real skinned character:
   1. Convert `Desktop\Desktop\ty_walking.fbx` and `ty_running.fbx` with `tools/story/Convert-MixamoFbxToGlb.ps1`.
   2. Run with `-- --story-detention --story-character-preview=<folder of the GLBs>`.
   3. Two animated Ty figures stand in the common area. **F5** cycles their clips.
6. To test with real assets, put the GLBs at the paths in `STORY2_CHARACTER_ASSET_INVENTORY.md` §4 and re-enter. F7 then reads `GENUINE MODEL`.

## 10. Known limitations

* No genuine guard or prisoner models: gate E is partial. Genuine NPC rendering is qualified only through the dev preview.
* Adam's assets live outside the repository (`D:\dev\WalkingLabAnimation`, about 1 GB of 92 MB GLBs; Mixamo content may not be redistributed). A fresh machine needs that folder, `ROGUELANCER_WALKING_ANIMATION_ASSETS`, or a copy in `Content/Characters/Prototype`.
* NPCs are stationary: they have an idle, but no schedules, patrols, pathfinding or dialogue (STORY3).
* NPCs are not interactive (E does nothing on them), not damageable, and hold no inventory.
* Placeholder mannequins have no articulated limbs; their idle is procedural.
* Two content build inputs are still external dependencies, and the Sci-Fi_07 licence is unverified. See `STORY2_CONTENT_REPRODUCIBILITY.md`.
* The tour report file is still named `story1_tour_report.md` in the tour output folder. The committed copies are renamed.

## 11. Recommended next scope

**STORY2R1: genuine character remediation.** This is a small phase, triggered when the owner supplies assets.

1. The owner downloads the guard, armoured, officer, technician, medical and two prisoner models with idles (inventory §4). Adam is already done.
2. Convert them with `Convert-MixamoFbxToGlb.ps1`. No code change should be needed.
3. Re-run `--story2-smoke`, `--all-smoke` and the tour. Capture genuine-model screenshots for every role. If all of that passes, accept STORY2 (`last_completed=STORY2`).

**STORY3: NPC behaviour, prison life and dialogue** (after STORY2R1):

* Schedules: meals, yard and lights-out.
* Guard patrols along cell-block waypoints.
* Simple pathfinding on the existing grid.
* NPC interaction through `StationInteraction` (E), with branching dialogue keyed by `NpcId`.
* An on-foot "talk to" objective.
