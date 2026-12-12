# STORY1 asset inventory — Liberty Navy detention facility

Source collection: `D:\dev\roguelancer\NEWASSETS` (owner-assembled, 1.0 GB, untracked in the main checkout).
The collection was **read only**. Nothing in it was moved, renamed, re-saved or deleted. Only derived copies were written into the repository.

## 1. Collection inventory and evaluation

| Asset (path under NEWASSETS) | Format | Size | Contents | Licence / provenance information supplied | STORY1 decision |
|---|---|---:|---|---|---|
| `Sci-Fi_07_Free/*.jpg` (Metal_Grey_D_02, Metal_Grey_D_03, Metal_blue_D_01, Metal_Red_D_01, Metal_Sand_D_01, Rust_D_01) | JPEG, 4096² (Rust 2048²) | 1.6–8.3 MB each | Seamless painted-metal and rust diffuse maps | None in the folder or zip (pack name "Sci-Fi_07_Free"; 3ds Max exporter header dated 2023-07-11) | **Imported** (6 textures, downsampled; see §2) |
| `Sci-Fi_07_Free/Dirt_01.jpg` | JPEG 4096² | 11.4 MB | Black/white grime mask, not an albedo | as above | Rejected: a mask needs a shader that blends it; the existing BasicEffect path cannot use it |
| `Sci-Fi_07_Free/Sci-Fi_07_Free.{fbx,obj,max,blend}` | FBX 12 MB / OBJ 19 MB | — | Ceiling utility rig: ducts, pipes, cable trays, strip lights (preview `PV/*.jpg`) | as above | Deferred: good maintenance-ceiling dressing, but a 12 MB single-mesh FBX needs per-room splitting and placement tooling. Candidate for STORY2 polish |
| `Free_SciFi_Corridor_Starter_FBX/SciFi_Corridor_Starter.fbx` (+ `T_SF_Palette_Cyan.png`, `T_SF_Emissive_Cyan.png`, README) | FBX 154 KB, 128² palette | — | 4 modular 4 m corridor pieces (straight, corner, door, dead end), flat-shaded cyan neon | README: "free to use in personal and commercial projects" | Deferred: the flat cyan low-poly look clashes with the textured Liberty Navy look; the door piece is a candidate prop later |
| `free-sci-fi-corridor-starter-kit-...webp` | WebP | 95 KB | Store preview for the paid full station | — | Reference only |
| `scifi+garage.{fbx,glb}` + `Textures/01_Scifigarage_*.png` (+ `Textures.rar`) | FBX 195 KB / GLB 25 MB, 4096² PBR atlas | — | Single sci-fi garage room with a UV-unique texture atlas | None supplied (embedded path "Objects for sale\Sci fi garage") | Deferred: strongest hangar candidate, but the atlas is UV-specific (cannot tile on facility geometry) and the model needs scale/axis qualification. Hangar is box-built for STORY1 |
| `chair+-+model+sci-fi+2.fbx` | FBX 1.4 MB | — | One sci-fi chair | None supplied | Deferred: furniture is bolted-down institutional boxes in STORY1; chair is a candidate for the administration office |
| `cyberpunk+iso2.fbx` | FBX 291 KB | — | Isometric cyberpunk diorama | None supplied | Rejected: not military/institutional |
| `2115_lexus_is_police_car.glb` | GLB 5.3 MB | — | Ground police car (real-world vehicle brand) | None supplied | Rejected: ground vehicle; real-world trademark |
| `TATOOINE+-+LITE+PACK+.fbx`, `TEXTURE/` (+ zip) | FBX 63 MB, PNG PBR sets | — | Desert adobe buildings/props named after a third-party film setting | None supplied | Rejected: desert exterior; name refers to third-party IP |
| `Free+Demo+of+Low+Poly+Space+Alien+Worlds+3D+Asset+Pack/` (+ zip) | 3ds/c4d/fbx/obj zips | 30 MB | Low-poly alien planet props | Read_Me.docx: author Syoma Pozdeev, CGTrader free demo; no explicit licence terms | Rejected: exterior/planetary content |
| `SciFi_Lite_Pack/` (+ 246 MB zip) | Unreal Engine project (`.uasset`/`.umap`) | ~250 MB | Benches, carts, doors, door frames, fences, pipes, walls, workstation (SM_* meshes) | None found in the project | Rejected for STORY1: `.uasset` files cannot be read by MonoGame. Export to FBX from Unreal is needed; good future source for doors/benches/workstations |

**Character models:** the collection contains **no human or Liberty Navy character models**. Section 4 covers how the character gap was handled.

## 2. Imported assets (Gate B)

Prepared reproducibly by `tools/story/Prepare-Story1Textures.ps1`. It uses high-quality bicubic resampling to 1024², JPEG quality 92, and edge wrap so the textures stay tileable.
The script prints source and output SHA-256 values. Run log: `D:\dev\STORY1_ARTIFACTS\texture_prep.log`.

| Repository file (`Content/STORY/Detention/Textures/`) | Source (`NEWASSETS/`) | Source SHA-256 | Output SHA-256 | Bytes | Role |
|---|---|---|---|---:|---|
| `detention_wall_grey.jpg` | `Sci-Fi_07_Free/Metal_Grey_D_02.jpg` | `6C877609863EED9C395335416C82ABB1D34E0B04C251082D0243DAC6C37AF7BB` | `291CF74092DDF34893DD1C2E3D1A900DFB3CB03DA14269A359A4F9F93076145E` | 203,762 | Cell, corridor, admin walls; bars and steel |
| `detention_floor_dark.jpg` | `Sci-Fi_07_Free/Metal_Grey_D_03.jpg` | `0FC70A1CF2DED4574C047EF19F34EBEA35F7D7B30F8B97515BD3CF9F0AB4A4C6` | `D98E889DD778011102AB31C9FE7FACD948C9A825EAA42B7DF7977ABAD09636E2` | 145,592 | Floors, ceilings, dark steel |
| `detention_navy_blue.jpg` | `Sci-Fi_07_Free/Metal_blue_D_01.jpg` | `09BDF65F7B66A68341B54FD733480F491C371D968E01CD3F525E71CEA93DEFA8` | `B264F97083696DD9883361ABC424A208CA852F02F74D57AF2D3DCD568E084E38` | 104,238 | Liberty Navy livery bands, lockers, stools, bedding |
| `detention_security_red.jpg` | `Sci-Fi_07_Free/Metal_Red_D_01.jpg` | `AD489270F4662D742811014DFB4D1C271942FE4E0C1E97883CC8D451A893DE2E` | `3233EF903CFA17FC670D0C24C24793E543306D3166331BCA11D1ED31AA2CADA7` | 103,056 | Security gate wall, restricted doors, weapons locker |
| `detention_sand_panel.jpg` | `Sci-Fi_07_Free/Metal_Sand_D_01.jpg` | `7D645EA230198B402F9718A2FA9131594D8A6BBF234E18851F70F0D9DDD656A6` | `2034BB633A8E98F37823832F0242237257DE47132A1D1D64B313E1022D5531A0` | 149,412 | Mess hall walls |
| `detention_rust.jpg` | `Sci-Fi_07_Free/Rust_D_01.jpg` | `66AD1C692EE53C745E34AFCED66E693C16DA8CC5545D1374FA65B69647C0D563` | `7D24F90D7868C52CE13366D59A4F8DA7B35260094DEA09BD1CF153149974C523` | 253,445 | Maintenance walls, ceiling, crates |

Pipeline registration is in `Content/Content.mgcb`: six `TextureImporter`/`TextureProcessor` entries with mipmaps on and `TextureFormat=Compressed` (DXT). Each builds to a 699,189-byte XNB.
An isolated `dotnet mgcb` build of the whole manifest succeeded (58/58 entries: 52 existing + 6 new), and so did the normal `dotnet build`. At runtime the game loaded all six through `ContentManager` (logged as `[STORY1] material … loaded STORY/Detention/Textures/…`).

**Procedural textures (generated at runtime, not assets):** a 64² hazard-stripe texture and a 64² floor-grate texture.

**Total repository weight added by assets:** 959,505 bytes of JPEG source. No file comes near GitHub's limits, so Git LFS is not needed. The repository does not use LFS (`git lfs ls-files` is empty; there is no `.gitattributes`).

**Licensing note.** The Sci-Fi_07 textures were supplied by the owner with no licence text. The owner's STORY1 brief explicitly permits suitable replacement assets. Before any public release, confirm the Sci-Fi_07 pack's licence on its original store page. Until then, keep it recorded here as owner-supplied with licence unverified.

## 3. Existing Roguelancer assets reused

| Asset | How it is used |
|---|---|
| `Fonts/HudFont` | HUD panel, prompts, world signage |
| Player ship model (`SHIPS/scimitar/Scimitar2` at default startup) | Drawn on Hangar 2 Pad 1 as a labelled **placeholder** for the future stolen craft, through the existing `Ship.CreateModelWorldMatrix`/`Ship.ConfigureModelEffect` path |
| `CharacterSkinning` effect, Prototype Adam loader | Used automatically if the Adam GLBs return (see §4) |

## 4. Missing or unusable assets (documented blockers)

| Missing asset | Evidence | Effect on STORY1 | Handling |
|---|---|---|---|
| Prototype Adam character GLBs (`Content/Characters/Prototype/Models/GuyWalking2.glb` and animations `GuyIdle`, `GuyRunning`, `GuyWalkingBackwards`, `GuyStrafeLeft/Right`, `GuyJumping`) | Absent from the main checkout, the clone, the build output and RECOVERY1's recovered sources. A drive-wide search of `C:\Users`, `D:` and `E:` for `*.glb` found only the two NEWASSETS GLBs (garage, police car) | **Pre-existing** (RECOVERY1 listed "seven prototype character GLBs missing"). The existing station on-foot mode (F10) cannot start at all without them | The facility uses the shared `PlayerCharacter` controller in a body-less mode and a **clearly labelled TEMPORARY placeholder body** (orange-jumpsuit mannequin, third-person view only). If the GLBs are restored to `Content/Characters/Prototype`, the facility uses the real Prototype Adam automatically. No code change is needed |
| Liberty Navy guard, officer, armoured response, maintenance, medical and prisoner models | Not in NEWASSETS | No NPCs rendered | 16 future NPC spawn markers (F6 shows them as coloured role posts) |
| Station bay textures (`Textures/Texturelabs_Metal_278S`, `hazard_stripes`, `glow_strip`, `door`) | Not in `Content.mgcb`; `StationTestScene` falls back to flat tints | Pre-existing; affects the station bay only | Not changed in STORY1 |
