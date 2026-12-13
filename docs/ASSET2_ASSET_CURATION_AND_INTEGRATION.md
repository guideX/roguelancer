# ASSET2: new asset curation, conversion and game integration

Branch `ASSET_INTEGRATION` (git worktree `D:\dev\roguelancer_ASSET_INTEGRATION`, based on `main`
6d19235). This is an asset workstream. It does not advance the primary phase marker: `.phase` stays at
`last_completed=88, next_expected=89`. It does not change campaign, walking, combat or simulation code.

**Outcome B: `NEW_ASSETS_CONVERTED_PARTIAL_INTEGRATION`.**

- 82 assets were converted. 80 of them load and render in Roguelancer's own renderer, as do 5 skyboxes.
- Only the licence-verified corridor kit (4 modular pieces) is committed as game content. The GitHub repository is public, and every other collection has no licence file and no store page that could be found.
- The remaining assets are built into a local evaluation content root. The opt-in showcase loads them from there.

## 1. Existing pipeline (what the conversion targets)

| Topic | Finding |
|---|---|
| Content build | MGCB only. Builder `dotnet-mgcb` 3.8.4.1 (local tool), runtime MonoGame.Framework.WindowsDX 3.8.6.1, **Reach** profile. Formats: FBX through `FbxImporter`/`ModelProcessor`/`BasicEffect`. No GLB or OBJ route is in use; the repo's `PI_TRANSPORT.fbx` is ASCII FBX. |
| Textures | `BasicEffect` diffuse only: no normal, specular or emissive maps, so DirectX versus OpenGL normal-map conventions do not apply. Reach DXT needs power-of-two sizes. |
| Ships | `Ship.CreateModelWorldMatrix`: raw scale 0.1, built-in correction `RotX(-90°)·RotY(180°)`, optional per-model `ModelCorrectionRotation`; lit by `Ship.ConfigureModelEffect`. |
| Stations | `Station.Draw` with `Config.Scale` (default 10) and `ConfigureStationEffect`. |
| Interiors | `StationTestScene` works in metres. |
| Collision | Radius from MGCB's per-mesh `BoundingSphere` (`Ship.cs`, `StationTestScene.cs`). No collision meshes exist, so none were generated. |
| Hardpoints | `MountedEquipmentRenderer` metadata in display space. Converted ships carry none; the owner assigns them when a ship gets a gameplay role. |
| Backgrounds | No skybox existed, only the procedural `Starfield.cs`. |
| Viewer | No asset viewer existed. ASSET2 adds an opt-in showcase (section 4). |

**Calibration.** The Scimitar was round-tripped through the Blender exporter with both axis settings. In game it matched the original: radius 18.37 vs 19.14, same orientation. Results:

- One exported metre equals 100 raw units.
- Runtime scales (`tools/asset_pipeline/runtime_scales.json`):
  - ship 0.245: 1 m = 2.45 game units, so a 15 m fighter is about Scimitar size;
  - station 0.0245;
  - interior 0.01 (metres).
- Converted ships use the same axis convention as the Scimitar, so no per-model rotation is needed.

## 2. Tooling (`tools/asset_pipeline/`, see its README)

All Blender runs use `--background --factory-startup --disable-autoexec`, and `.blend` files open with `use_scripts=False`. No script from a download was executed.

| Script | Purpose |
|---|---|
| `asset_inventory.py` | Hashes (cached), roles, archive member listing (zip/7z/rar), duplicate groups |
| `batch_inspect.py`, `blender_inspect.py`, `summarize_inspections.py` | Import, texture relink, stats, six-view Workbench renders, contact sheets |
| `asset2_common.py` | Shared import, texture index, relink, material reconstruction. Includes an in-memory patch for Blender 5.1's FBX light import crash (`CyclesLightSettings.cast_shadow`). |
| `batch_convert.py`, `blender_convert.py` | Spec-driven conversion (see below) with `ASSET2_STEP` logging; incremental by spec + source SHA-256 |
| `convert_skybox.py` | 16:9 panoramas to 4096x2048 equirect with seam cross-fade |
| `build_runtime_content.py` | Stages content, writes `LocalAssets.mgcb` and the registry, runs MGCB, then **qualifies every model XNB** and quarantines failures |
| `xnb_model_probe.py` | Structural XNB validator: readers, model, shared vertex/index buffers, effects, stride, Normal element, trailing bytes |
| `build_catalog.py` | HTML catalog |
| `asset_specs.json`, `licensing.json`, `curation.json`, `runtime_scales.json` | Inputs |

**Conversion steps in `blender_convert.py`:**

1. Import.
2. Texture relink, material reconstruction and texture overrides.
3. Realize modifiers and geometry nodes. This runs before filtering, because node trees reference deleted objects and crashed Blender on spacestation7.
4. Freeze world transforms and unparent.
5. Per-object source fixes (`object_translate`).
6. Include/exclude filter.
7. Merge parts through bmesh, with one `UVMap` per part.
8. Clean, orient, scale to metres, set pivot.
9. Decimate to the triangle budget and triangulate.
10. Post-triangulate cleanup, with optional sliver merge.
11. Prune materials.
12. Write one diffuse PNG per material, with emissive composited and a flat-colour fallback. Procedural materials are optionally baked with Cycles.
13. Clear custom normals and smooth by angle (35°).
14. Export FBX, metres, smoothing type FACE.
15. Save the `_source.blend` and `_converted.blend` intermediates.
16. Six preview renders and `convert.json` with all hashes and steps.

**Pipeline defects found and fixed during qualification** (each one made Roguelancer fail to load an XNB that MGCB had built successfully):

| Symptom | Cause | Fix |
|---|---|---|
| `Incorrect type reader index`, `EndOfStream` in `VertexDeclarationReader` | One sub-mesh's imported custom normals were dropped by Assimp, so it lost its NORMAL channel and the shared vertex buffer grew by 12 bytes | Clear custom split normals and smooth by angle before export |
| `missing texture coordinates for channel 0` | Parts with differently named UV layers | One `UVMap` layer on every part |
| `elementCount * sizeof(T) is 256, but data size is 512` | Non-square texture with a DXT mip chain (Reach) | Staging resamples model textures to a square power of two |
| Corridor door leaf floating 12 m away | Source defect: `SM_SF_Corridor_Door_DoorL` is authored at the origin | `object_translate` spec fix (+12 X), recorded in `convert.json` |

Two assets still fail the probe and are **quarantined**: they are left out of the registry and recorded under `quarantined`.

- `highdetail_gunship`: Assimp drops the normals of one 13.5k-vertex sub-mesh.
- `cyberpunk_block`: the importer returns the whole mesh without normals.

**Adding new downloads:**

1. Add a spec entry and a licence entry.
2. Run `batch_convert.py --only <id>`, then `build_runtime_content.py`.
3. Run `--asset-showcase-filter=<id>`, then `build_catalog.py`.

Earlier conversions are skipped when their spec and source hash are unchanged.

## 3. Code changes in the game

- `SpaceSkybox.cs` (new): a reusable equirect skybox. Inside-out 64x32 sphere with a duplicated seam column, unlit `BasicEffect`. The view translation is removed, so it stays fixed while the camera moves. Depth off, `Yaw`/`Brightness` properties. Not wired into any star system: available as an alternative to `Starfield`.
- `AssetLibrary/AssetLibraryRegistry.cs`, `AssetLibrary/AssetShowcase.cs` (new): the registry model and the opt-in showcase.
- `RoguelancerGame.cs`: `--asset-showcase` flag. When the flag is absent, every code path is unchanged.
- `Station.cs`: the station light constants and `ConfigureStationEffect` changed from `private` to `internal`, so the showcase lights stations exactly like the game does.
- `Content/Content.mgcb` + `Content/ASSET2/INTERIORS/ARCHITECTURE/corridor_*`: the four licence-verified corridor pieces, with source FBX, 128 px point-sampled textures and built XNBs.
- `Configuration/asset_library/asset_registry.json`: generated. It is not read by gameplay, because `ConfigurationManager` does not scan this folder.
- `.gitignore`: `/NEWASSETS/`, so the 8.89 GB source collection cannot be committed by accident.

No asset was added to NPC spawning, saves, missions, station or ship definitions.

## 4. Inspecting assets in the game

```
Roguelancer.exe --asset-showcase [--asset-showcase-filter=corridor] [--asset-showcase-root=DIR] [--asset-showcase-capture=DIR]
```

- Left/Right: next asset. Up/Down: change category.
- Drag or WASD: orbit. Wheel: zoom.
- B: background. G: axis gizmo (red +X, green +Y, blue -Z). Esc: quit.

Each entry shows triangle, part and texture counts, the bounding radius and the licence class. Ships render through `Ship.CreateModelWorldMatrix`/`ConfigureModelEffect`, and stations and interiors through `Station.ConfigureStationEffect`.

Local-only assets load from `local_content_root`, or from `ROGUELANCER_ASSET_ROOT`. If that root is missing, only the committed corridor kit and the reference models appear.

Capture mode renders five views per entry, writes `showcase_results.json` and exits. That is how the runtime qualification below was produced.

## 5. Results

### Inventory

- 908 files, 8,893,655,245 bytes, 875 unique hashes.
- 9 duplicate groups, 7.38 MB redundant. Examples: `Sci-Fi+Crate (1).7z` = `Sci-Fi+Crate.7z`; `Ship_Tug_Embedded` has the same mesh as `Ship_Tug`; the EndlessJourney USD is an alternate format of the FBX.
- 43 archives with 915 members; 5 nested archives were extracted to the artifact root.
- Blender inspection: 76 model candidates found, 75 imported and rendered. The failure is `asteroid+42`, an ASCII FBX.

### Conversion and runtime qualification

- **82 assets converted:**
  - 13 ships, 2 stations;
  - 64 interior pieces and props (35 architecture, 14 furniture, 14 industrial including the robot and storage, 1 lighting);
  - 3 future-planetary;
  - 2 calibration round-trips (excluded from the counts above).
- **5 skyboxes** converted. Seam error after the cross-fade is 0 for all five.
- **Runtime:** MGCB built 85 of 85 items.
  - The XNB probe passed 78 of 80 local models and 4 of 4 committed corridor models.
  - In-game capture loaded and rendered all **89 registry entries** with no exception: 2 reference models, 82 qualified assets and 5 skyboxes. The 4 corridor pieces load from the repository's content.

### Size

- Unique source models referenced: 723 MB.
- Runtime XNB package (local root): about 394 MB, mostly 2048 px textures on 13 ships and the station.
- The corridor kit committed to the repository is under 1 MB.

### Licensing (`tools/asset_pipeline/licensing.json`)

| Class | Collections |
|---|---|
| Verified | `Free_SciFi_Corridor_Starter_FBX` (README: free for personal and commercial use) |
| Attribution | Low Poly Space Alien Worlds demo (credit the author, Syoma Pozdeev) |
| Unsuitable (franchise or brand, not converted) | The Expanse corvette, Tatooine Lite Pack, Dead Space chamber, Lexus IS police car |
| Pending | 39 collections with no licence file, including all ship packs, SCIFI_ASSET_PACK, wall, door and panel packs, spacestation-7, the HDRIs and the tripo AI chairs. `dss-harbinger` shares its name with a Unity Asset Store cruiser. |

### Recommendations

The owner decides; full cards are in the catalog.

- **Escape ship:**
  1. `light_fighter`: 14 m, Scimitar-class.
  2. `t42_shuttle`: 12 m civilian shuttle; the most believable theft.
  3. `raptor_fighter`.
  4. Alternatives: `ship1_runabout`, `class3_fighter`.
- **Pirate transport:**
  1. `transport_35x`: 38 m, readable cargo spine.
  2. `storage_freighter`: 45 m.
  3. Alternatives: `heavy_hauler`, `salvage_tug`, `zvezda_corvette` (70 m).
- **Stations and interiors:**
  - `spacestation7`;
  - corridor kit (committed);
  - `doorkit_g07_01/02`, `wallpack_walldoor/wallwindow`;
  - `garage_bay` (hangar), `interrogation_chair`;
  - props: bed, desks, door, robot, storage, tube.
- **Skyboxes:** `sky_milky_way` (closest to the current starfield), `sky_nebula_blue`, `sky_nebula_red`.

### Recovery proposals

These are recorded only as `proposed_replacement_for` in the registry. No game reference was changed.

| Missing | Proposed alternative |
|---|---|
| `STATIONS/STATION1/STATION1` (stations 01, 04, 07, 09, 10, 13, 15, 19) | `spacestation7` |
| `SHIPS/WARTHOG/warthog` | `raptor_fighter` |
| `MODELS/wreck` (DerelictSite) | `heavy_hauler` hulk |

All three are licence-pending, so none can ship until the licence is verified.

### Deferred or rejected

- Licence or content reasons: the four franchise/brand items above; LiamShip STL (156-tri blockout); `asd.fbx` (empty plane scene); `our_milky_way_galaxy.glb` (point cloud, 0 triangles); `lowpoly-spaceships` (untextured style mismatch); `SC-01` (61 textures missing); EndlessJourney USD (duplicate of the FBX).
- Tooling limits: `asteroid+42` (ASCII FBX, needs an Assimp-based converter); `SciFi_Lite_Pack` (Unreal 5 `.uasset`, and Unreal is not installed).
- Quarantined: the 2 XNBs above.

### Known visual limitations

- Several ships and spacestation7 render dark under the game's default lighting. Their textures are dark, and `BasicEffect` has no emissive or specular maps.
- `wallpack_wall` and `wallpack_pillar` have no linked source texture, so they render in flat colour.
- No LODs were generated. The game has no LOD system, and triangle budgets of 12k to 200k per asset kept runtime cost reasonable.

## 6. Locations

- Artifact root: `E:\CodexArtifacts\Roguelancer\ASSET2\` (manifest: `MANIFEST.md`).
- `catalog\index.html` is the visual catalog.
- `library\<Category>\<id>\` is the prepared library. Each folder holds the FBX, textures, `_source.blend`, `_converted.blend`, previews and `convert.json`.
- `runtime\` holds the local MGCB project and the XNB root.
- Other folders:
  - `showcase\`: in-game captures and `showcase_results.json`;
  - `renders\`: inspections;
  - `inventory\`;
  - `extract\`: nested archives;
  - `logs\`.
- `D:\dev\roguelancer\NEWASSETS` (the source) is untouched and read-only.

## 7. Regression

- `dotnet build Roguelancer.sln -c Debug --no-incremental`: 0 errors, 137 warnings. That equals the baseline before ASSET2.
- `--all-smoke`: 88 suites passed, 0 failed. That also equals the baseline.
- Normal launch for 25 s: only the errors already known from RECOVERY1 (planet models and textures, wreck model, tradelane JSON, SunEffect, missing STATION1).

## 8. Next steps

1. The owner confirms licences for the shortlisted collections, starting with the light fighter, T42 shuttle, transport 35X, spacestation-7, the door, wall and garage packs, and one HDRI. Each verified collection is then flipped to `content_root: game` in its spec and rebuilt.
2. Assign escape and pirate ship roles. Add `ModelConfig` and ship definitions only at that point, with hardpoints.
3. Wire `SpaceSkybox` into a star system as an opt-in background setting.
4. Repair the quarantined gunship by splitting its `Material.001` sub-mesh. Convert `asteroid+42` with an Assimp-based ASCII FBX converter. Export `SciFi_Lite_Pack` when an Unreal install is available.
