# LANE_RING — RogueLancer trade-lane ring

An original RogueLancer asset: a 16-segment faceted industrial hoop with four
diagonal pylon housings, a top control module with antenna mast, a keel strut,
layered face plating, and a recessed cyan emitter channel on the inner face.
It is built to read as a heavy piece of space infrastructure from any angle,
not as a glowing torus.

## Files

| Path | What |
|---|---|
| `source/build_lane_ring.py` | Builds the whole asset in Blender: geometry for 3 LODs, collision hull, materials, UVs, AO bake to vertex colours, FBX export |
| `source/gen_textures.py` | Procedural textures (numpy + Pillow, fixed seeds) |
| `source/render_previews.py` | Review renders: front, three-quarter, side, ship approach, rings into the distance, in-lane |
| `source/lane_ring.blend` | Editable source: collections `LOD0`, `LOD1`, `LOD2`, `Collision` |
| `source/lane_ring_collision.fbx` | 176-triangle collision hull (not loaded: lane collision stays sphere-based in code) |
| `source/previews/*.png` | Blender review renders |
| `source/previews/ingame/*.png` | Frames captured from the running game |
| `lane_ring_lod0/1/2.fbx` | Game exports (≈32.7k / 14.8k / 2.1k triangles) |
| `lane_ring_panels.png` | 1024² tiling hull albedo (RGB) + gloss (A) |
| `lane_streak.png`, `lane_glow.png` | Corridor streak strip and soft glow sprite |
| `../../SHADERS/TradeLaneRing.fx` | Hull + emissive shading |

## Rebuild

```powershell
python Content/BASES/LANE_RING/source/gen_textures.py
& "C:\Program Files\Blender Foundation\Blender 5.1\blender.exe" -b --factory-startup -P Content/BASES/LANE_RING/source/build_lane_ring.py
& "C:\Program Files\Blender Foundation\Blender 5.1\blender.exe" -b Content/BASES/LANE_RING/source/lane_ring.blend -P Content/BASES/LANE_RING/source/render_previews.py
```

`build_lane_ring.py -- --no-bake` skips the AO bake for fast iteration;
`render_previews.py -- front side --fast` renders a subset at low samples.

## Conventions

* **Units / scale.** Authored in world units for the shipped `ring_scale: 5`:
  1 Blender unit = 1 world unit. Opening radius 96, hoop outer radius 126,
  pylon tips at 186, depth ±34 (±42 at the pylons). MonoGame's FbxImporter
  reads raw vertex units, so FBX is exported 1:1 and `TradeLaneRenderer`
  scales by `ring_scale / 5`.
* **Orientation.** The lane axis is Blender +Y, which is model +Z after export
  (`axis_up=Y`, `axis_forward=-Z`). The ring plane is model XY, so
  `TradeLaneRenderer.CreateOrientation` points +Z down the lane.
* **Mesh names** (shared by every LOD; the renderer picks shading by name):
  * `LaneRing_Structure`: opaque hull, materials `Hull`, `HullDark`, `Trim`.
    The vertex colour holds baked AO.
  * `LaneRing_EmitStatic`: steady emitters (pylon slots, field nozzles, control module strip).
  * `LaneRing_EmitChase`: inner channel and face light strips. `UV.x = angle/360`
    drives the chase light.
  * `LaneRing_Beacon`: warm nav beacons (blink).
* **Material colour** comes from the FBX diffuse colour. The panel texture is
  bound in code, so the FBX carries no texture references.

## In-game presentation (`TradeLaneRenderer.cs`)

* One structure per ring index, centred between the forward and reverse rails
  (both pass through the same opening). LOD by distance (2.4k / 7.5k world
  units at ring_scale 5), with frustum culling.
* Emitters use the lane's configured `ring_color`. A lane-wide light sequence
  runs ring to ring in both directions. Each ring has its own chase light, and
  a ship passing through gives a brighter pulse and fills the opening with light.
  Disrupted rings dim and flicker. Destroyed rings are not drawn.
* Additive effects: crossed corridor ribbons with scrolling streaks between
  operational rings (fading near the camera and with distance), nozzle halos
  that grow with distance so far rings still read, and in-lane speed streaks.
  On entry there is a brief flash, a 1.4 s acceleration ramp, and the camera
  FOV widens from 60° to 74°. All of it eases out on exit.
* Lanes whose `model_path` is not `BASES/LANE_RING/lane_ring` keep the legacy
  `TradelaneRing` drawing, which is also the fallback if the asset fails to load.

## Visual review in the game

```powershell
bin\Debug\net9.0-windows\Roguelancer.exe --lane-review approach   # parked 900u before the first lane entry
bin\Debug\net9.0-windows\Roguelancer.exe --lane-review enter      # parks 300u out, then enters the lane
bin\Debug\net9.0-windows\Roguelancer.exe --lane-review overview   # off to the side, looking down the lane
```

Each run switches to system 1 if needed, hides the debug reference markers,
saves six frames to `bin/.../lane-review/`, and exits.
