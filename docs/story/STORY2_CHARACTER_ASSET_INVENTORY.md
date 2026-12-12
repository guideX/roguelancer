# STORY2 character and animation asset inventory

STORY2 surveyed every place character assets could be on this machine, recorded what exists, and states exactly what the owner still needs to supply. No source asset was modified, moved, or deleted. Converted files were written only to scratch folders or to the git-ignored `Content/Characters/` tree.

## 1. Where we looked

| Location | Method | Character content found |
|---|---|---|
| `D:\dev\roguelancer\NEWASSETS` (the owner's asset drop) | Full listing; compared against the STORY1 inventory | **Unchanged since STORY1.** The same 13 items (Sci-Fi_07, corridor kit, garage, chair, police car, Tatooine pack, alien worlds demo, SciFi_Lite_Pack). **No characters, no animations.** |
| Repository `Content/` (both checkouts) | Listing | No `Content/Characters` folder. Prototype Adam's GLBs are still absent, as RECOVERY1 and STORY1 recorded. |
| `D:\dev\ErikasLab` | Read `docs/ERIKA_ASSET_AUDIT.md` and the folder | The audit describes 37 Mixamo "Erika Archer" FBX files in `erika/`. That folder is git-ignored and **no longer on disk**, so the Erika fallback is unavailable. |
| `D:`, `C:\Users`, `E:` (one bounded search for `*.fbx`, `*.glb`, `*.gltf`, `*.dae`, `*.vrm`; skipped `.git`, `node_modules`, `obj`, `bin/Debug` and temp folders) | `find` | STORY1 searched only for `*.glb`. The new FBX search found **four Mixamo files on the Desktop** (section 2). Everything else was ship, station, environment or unrelated content (dinosaur, Stargate scenes, phone mock-ups). |
| `%USERPROFILE%\Downloads` | Listing | No character or animation downloads. This includes no punch, kick or other combat clips. |

**Conclusion:** the Liberty Navy security, armoured, officer, technician, medical and prisoner models the owner intends to acquire have **not been downloaded yet**. No combat animations exist on this machine.

## 2. Character files found (Desktop, dated June 2026)

All four are binary FBX 7700 Mixamo exports (`mixamo-mini` temp paths and `mixamo.com` takes). Each holds a full skinned mesh, a `mixamorig:` skeleton and one clip. They were read in place and never modified.

| File (`%USERPROFILE%\Desktop\Desktop\`) | Bytes | Character (mesh root) | Skeleton | Clip | Duration | Notes |
|---|---:|---|---|---|---:|---|
| `Walking.fbx` | 5,767,232 | `MocapGuy_HiRes_Meshes` (Mixamo "Passive Marker Man", mocap suit) | 65 joints, 73 nodes | Walk cycle | 1.067 s | Largest primitive uses 53 joints, above the 48-joint GPU palette, so the renderer falls back to CPU skinning |
| `passive_marker_man.fbx` | 5,677,696 | Same character | Same node table as `Walking.fbx` | 2-frame static pose | 0.067 s | Usable as a model or bind source; not an idle |
| `ty_walking.fbx` | 5,356,752 | `Boy_01_Meshes` (Mixamo "Ty": cartoon boy with a scarf) | 69 joints (adds 4 `Scart` scarf bones), 78 nodes | Walk cycle | 1.067 s | 7 embedded textures; largest primitive uses 34 joints, so GPU skinning works |
| `ty_running.fbx` | 5,311,024 | Same character | Same node table as `ty_walking.fbx` | Run cycle | 0.733 s | |

Facts the conversion established (Blender 5.1.2, `tools/story/blender_fbx_to_glb.py`):

* **Scale:** Y-up, metres after conversion. MocapGuy's bind mesh is 1.80 m tall. Ty's bounds are 2.12 m, including the hair volume.
* **Orientation:** local +Z forward, matching `CharacterModelConfiguration.AdamMixamo`. In-game screenshots confirm the logical yaw matches the rendered facing.
* **Root motion:** the clips carry Hips translation. The existing `CharacterGltfAnimationClip.SampleLocal` already strips horizontal root translation, so animation never moves a character: the capsule controller stays authoritative.
* **Skeleton compatibility:** files from the same character keep an identical node table, so their clips bind. Ty and MocapGuy are **not** interchangeable, because their node tables differ.

**Is either of these Adam?** This is unproven. Prototype Adam was `GuyWalking2.glb` ("Mixamo", according to `CharacterModelConfiguration`). The MocapGuy mesh name contains "Guy", and these files pre-date the on-foot commit (`679a7dd`, Aug 2026). However, the code records that Adam's largest primitive used **47** joints after remapping, and MocapGuy's uses **53**. STORY2 therefore does **not** treat either character as Adam (see the decision in section 5).

## 3. What STORY2 integrated

| Asset | Status | How |
|---|---|---|
| Ty (walk, run) | **Qualified in game as a DEV PREVIEW, not a story character.** Two GPU-skinned instances share one asset and run independent clips in the common area. | `--story-character-preview=<folder of GLBs>` (screenshots `s2_11`/`s2_12` and `s2_13`) |
| Passive Marker Man (walk, static pose) | **Qualified in game as a DEV PREVIEW** (CPU skinning fallback) | same |
| Liberty Navy and prisoner models | **Missing:** 23 NPCs use labelled role placeholder bodies | `StoryCharacterCatalog` resolves each look to `Missing` and names the missing files |
| Prototype Adam | **Missing:** Adam keeps the STORY1 placeholder body | as above |
| Combat animations | **None exist** on this machine | see section 6 |

The converted GLBs were **not committed**. Section 7 explains why.

## 4. Exactly what the owner needs to supply

Each look is one folder. Drop the converted GLBs at these paths, relative to the repository; `Content/Characters/` is git-ignored. On the next facility entry, the game uses each look automatically: F7 shows `GENUINE MODEL` and the log shows `GENUINE`. No code changes are needed.

| Look (definition id) | Used by | Model file | Required clip files (same skeleton) |
|---|---|---|---|
| Adam (`story.character.adam`) | Player, plus F10 station mode | `Content/Characters/Prototype/Models/GuyWalking2.glb` (embedded clip = **walk**) | `Prototype/Animations/GuyIdle.glb`, `GuyRunning.glb`, `GuyJumping.glb`; optional `GuyWalkingBackwards.glb`, `GuyStrafeLeft.glb`, `GuyStrafeRight.glb` |
| Security guard (`story.character.lnn_security_guard`) | 6 NPCs | `Story/LibertyNavySecurityGuard/Models/SecurityGuard.glb` | `Story/LibertyNavySecurityGuard/Animations/Idle.glb` (standing-guard idle) |
| Armoured response (`..._armored_response`) | 1 | `Story/LibertyNavyArmoredResponse/Models/ArmoredResponse.glb` | `.../Animations/Idle.glb` |
| Navy officer (`..._officer`) | 1 | `Story/LibertyNavyOfficer/Models/NavyOfficer.glb` | `.../Animations/Idle.glb` |
| Technician (`..._maintenance`) | 2 | `Story/LibertyNavyTechnician/Models/Technician.glb` | `.../Animations/Idle.glb` |
| Medical orderly (`..._medical`) | 1 | `Story/LibertyNavyMedical/Models/MedicalOrderly.glb` | `.../Animations/Idle.glb` |
| Prisoner A (`story.character.prisoner_a`) | 6 | `Story/PrisonerA/Models/PrisonerA.glb` | `.../Animations/Idle.glb` |
| Prisoner B (`story.character.prisoner_b`) | 6 | `Story/PrisonerB/Models/PrisonerB.glb` | `.../Animations/Idle.glb` |

Recommended downloads from Mixamo, choosing the "With Skin" FBX option for each:

1. **Guard:** a uniformed soldier or police-style character, with "Standing Idle" or "Rifle Idle"/"Guard Idle" (no rifle mesh required).
2. **Armoured:** an armoured soldier character, with an idle.
3. **Officer, technician, medical:** any suitable uniformed, coverall or scrubs character, with an idle each.
4. **Two prisoner bodies:** for jumpsuit looks, recolour the textures if needed. Download "Idle", "Bored" or "Leaning Idle"-type clips.
5. **Adam:** confirm whether he is Passive Marker Man, Ty, or another character, then add Idle, Running and Jump on that character.
6. **Combat (for STORY5):** punch left/right, cross, hook, front kick, block, dodge, hit reaction, knockdown, getting up, and a fighting-stance idle, **all on the same character as the fighter who uses them**.

Convert each set with:

```powershell
./tools/story/Convert-MixamoFbxToGlb.ps1 -ModelFbx C:\dl\guard_idle.fbx -Folder Story/LibertyNavySecurityGuard `
    -ModelName SecurityGuard.glb -Clips @{ 'Idle.glb' = 'C:\dl\guard_idle.fbx' }
```

The script rejects a clip whose node table differs from the model's. At load time the game also checks every clip against the model's bone names (`CharacterAnimationCompatibility`). A mismatched clip is reported as `Incompatible`, and the NPC stays a labelled placeholder instead of rendering a broken pose.

## 5. Decisions taken in STORY2

* **Adam is not redefined.** Ty is a cartoon boy and Marker Man is a mocap-suit mannequin. Neither has been confirmed by the owner as Adam, and neither has an idle or jump clip. Adam keeps the explicit STORY1 placeholder until the owner confirms an asset.
* **The Erika fallback is unavailable.** Her FBXs are not on disk.
* **No asset was presented as a Liberty Navy guard or prisoner** unless it was one. The preview is labelled `DEV CHARACTER PREVIEW ... (not Adam, not a story NPC)` on screen and in the log.

## 6. Combat animation inventory

| Category | Available clips | Compatible skeleton | Import status |
|---|---|---|---|
| Combat idle / stance, punches, kicks, blocks, dodges, combat locomotion, hit reactions, knockdown, recovery, defeated poses, armed combat | **None on this machine** | n/a | Not imported |

Related clips seen only in documentation: the ErikasLab audit lists `melee_kick` and `inverted_double_kick_to_kip_up` (Erika rig), but those files are no longer on disk.

**Preview mechanism ready:** `--story-character-preview=DIR` loads any rigged GLB plus up to seven clips through the production `CharacterAsset`/`CharacterAnimationController`/`CharacterRenderer` path. It validates each clip against the skeleton and plays two instances independently. F5 cycles clips. It is a development viewer, **not** a combat system: there is no damage, no hitboxes, no timing authority and no AI.

## 7. Licensing and why converted GLBs are not committed

* **Mixamo** content (Ty, Passive Marker Man, and any future Mixamo downloads) may be used royalty-free inside the owner's game. Adobe's terms do not allow redistributing the characters or animations as stand-alone assets, and `origin` (`guideX/roguelancer`) is a public GitHub repository. Converted GLBs therefore live under the git-ignored `Content/Characters/`. The conversion is reproducible from the owner's original FBX downloads with the two committed scripts.
* No licence text accompanies any of the four Desktop FBXs. Their Mixamo origin is established from the embedded `mixamo.com` takes and `mixamo-mini` paths.
* **The Sci-Fi_07 textures** (STORY1) are still unverified. A web search found no store page matching `Sci-Fi_07` / `Metal_Grey_D_02`; the closest listing is a paid CGTrader "PBR Seamless Sci-Fi Texture 07" pack, which is not confirmed to be the same pack. This is recorded as a blocker for public redistribution in `STORY2_CONTENT_REPRODUCIBILITY.md`.
