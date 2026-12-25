# STORY2 character and animation asset inventory

STORY2 surveyed every place character assets could be on this machine, recorded what exists, and states exactly what the owner still needs to supply. No source asset was modified, moved, or deleted. Converted files were written only to scratch folders or to the git-ignored `Content/Characters/` tree.

## 1. Where we looked

| Location | Method | Character content found |
|---|---|---|
| `D:\dev\roguelancer\NEWASSETS` (the owner's asset drop) | Full listing; compared against the STORY1 inventory | **Unchanged since STORY1.** The same 13 items (Sci-Fi_07, corridor kit, garage, chair, police car, Tatooine pack, alien worlds demo, SciFi_Lite_Pack). **No characters, no animations.** |
| Repository `Content/` (both checkouts) | Listing | No `Content/Characters` folder. Prototype Adam's GLBs are not in either repository checkout. |
| `D:\dev\WalkingLabAnimation` (**pointed out by the owner after the first STORY2 pass**) | Listing; read `Monogame/README.md` and `Monogame/Game1.cs` | **The original Prototype Adam.** `Monogame/Content/Models/GuyWalking2.glb` and `Monogame/Content/Animations/` (`GuyIdle`, `GuyIdleFidgetty`, `GuyIdleObservant`, `GuyWalkingBackwards`, `GuyRunning`, `GuyStrafeLeft/Right`, `GuyJumping`, `GuyStandToCroutch`, `GuyCroutchToStand`, `GuyPunching`, `GuyMultiPunch`), each about 92 MB. `Assets/` holds the working copies, intermediate repair variants (`GuyWalking2.original/_normalized/_repaired/_scaledmesh.glb`) and the source FBXs. The folder was placed on disk on 2026-12-12, after the first STORY2 drive search, which is why that search found no Adam. Its name, `WalkingLabAnimation`, differs from the `WalkingAnimationLab` spelling the RECOVERY1 resolver searched, so the resolver now accepts both. |
| `D:\dev\ErikasLab` | Read `docs/ERIKA_ASSET_AUDIT.md` and the folder | The audit describes 37 Mixamo "Erika Archer" FBX files in `erika/`. That folder is git-ignored and **no longer on disk**, so the Erika fallback is unavailable. |
| `D:`, `C:\Users`, `E:` (one bounded search for `*.fbx`, `*.glb`, `*.gltf`, `*.dae`, `*.vrm`; skipped `.git`, `node_modules`, `obj`, `bin/Debug` and temp folders) | `find` | STORY1 searched only for `*.glb`. The new FBX search found **four Mixamo files on the Desktop** (section 2). Everything else was ship, station, environment or unrelated content (dinosaur, Stargate scenes, phone mock-ups). |
| `%USERPROFILE%\Downloads` | Listing | No character or animation downloads. This includes no punch, kick or other combat clips. |

**Conclusion:** Prototype Adam exists in the owner's lab (above) and is now used. The Liberty Navy security, armoured, officer, technician, medical and prisoner models the owner intends to acquire have **not been downloaded yet**. The only combat animations are Adam's two punch clips in the lab.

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

**Is either of these Adam?** No. The genuine Adam was later found in the lab (section 1). Before that, this was unproven: Prototype Adam was `GuyWalking2.glb` ("Mixamo", according to `CharacterModelConfiguration`). The MocapGuy mesh name contains "Guy", and these files pre-date the on-foot commit (`679a7dd`, Aug 2026). However, the code records that Adam's largest primitive used **47** joints after remapping, and MocapGuy's uses **53**. STORY2 therefore does **not** treat either character as Adam (see the decision in section 5).

## 3. What STORY2 integrated

| Asset | Status | How |
|---|---|---|
| Ty (walk, run) | **Qualified in game as a DEV PREVIEW, not a story character.** Two GPU-skinned instances share one asset and run independent clips in the common area. | `--story-character-preview=<folder of GLBs>` (screenshots `s2_11`/`s2_12` and `s2_13`) |
| Passive Marker Man (walk, static pose) | **Qualified in game as a DEV PREVIEW** (CPU skinning fallback) | same |
| Liberty Navy and prisoner models | **Missing:** 23 NPCs use labelled role placeholder bodies | `StoryCharacterCatalog` resolves each look to `Missing` and names the missing files |
| Prototype Adam | **Genuine, restored.** Model plus idle, walk, backwards, run, strafe and jump; skinned and textured in game | Found by the existing resolver (now accepting the `WalkingLabAnimation` folder spelling). The STORY2 catalog resolves Adam from the same directory |
| Combat animations | **None exist** on this machine | see section 6 |

The converted GLBs were **not committed**. Section 7 explains why.

## 4. Exactly what the owner needs to supply

Each look is one folder. Drop the converted GLBs at these paths, relative to the repository; `Content/Characters/` is git-ignored. On the next facility entry, the game uses each look automatically: F7 shows `GENUINE MODEL` and the log shows `GENUINE`. No code changes are needed.

| Look (definition id) | Used by | Model file | Required clip files (same skeleton) |
|---|---|---|---|
| Adam (`story.character.adam`), **already present via the lab; nothing needed** | Player, plus F10 station mode | `Content/Characters/Prototype/Models/GuyWalking2.glb` (embedded clip = **walk**), or the lab's `Monogame/Content/Models/GuyWalking2.glb` | `Prototype/Animations/GuyIdle.glb`, `GuyRunning.glb`, `GuyJumping.glb`; optional `GuyWalkingBackwards.glb`, `GuyStrafeLeft.glb`, `GuyStrafeRight.glb` |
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
5. **Adam:** nothing needed; he is restored from the lab.
6. **Combat (for STORY5):** punch left/right, cross, hook, front kick, block, dodge, hit reaction, knockdown, getting up, and a fighting-stance idle, **all on the same character as the fighter who uses them**.

Convert each set with:

```powershell
./tools/story/Convert-MixamoFbxToGlb.ps1 -ModelFbx C:\dl\guard_idle.fbx -Folder Story/LibertyNavySecurityGuard `
    -ModelName SecurityGuard.glb -Clips @{ 'Idle.glb' = 'C:\dl\guard_idle.fbx' }
```

The script rejects a clip whose node table differs from the model's. At load time the game also checks every clip against the model's bone names (`CharacterAnimationCompatibility`). A mismatched clip is reported as `Incompatible`, and the NPC stays a labelled placeholder instead of rendering a broken pose.

## 5. Decisions taken in STORY2

* **Adam is not redefined.** Ty and Marker Man were never treated as Adam. Once the owner pointed to the lab, the original Prototype Adam was used unchanged: no file was copied, converted or modified.
* **The Erika fallback is unavailable.** Her FBXs are not on disk.
* **No asset was presented as a Liberty Navy guard or prisoner** unless it was one. The preview is labelled `DEV CHARACTER PREVIEW ... (not Adam, not a story NPC)` on screen and in the log.

## 6. Combat animation inventory

| Category | Available clips | Compatible skeleton | Import status |
|---|---|---|---|
| Punches: `GuyPunching.glb`, `GuyMultiPunch.glb` (lab) | 2 | **Adam's skeleton** (same 65-channel rig; the lab validated them in its own renderer, `validation-GuyPunching-frame60.png`) | Not imported. `CharacterAnimationState` has no punch state, and combat is STORY5 |
| Crouch transitions: `GuyStandToCroutch.glb`, `GuyCroutchToStand.glb` (lab) | 2 | Adam's skeleton | Not imported (useful for stealth in STORY7) |
| Combat stance, kicks, blocks, dodges, combat locomotion, hit reactions, knockdown, recovery, defeated poses, armed combat; any guard combat clip | **None on this machine** | n/a | Not imported |

Related clips seen only in documentation: the ErikasLab audit lists `melee_kick` and `inverted_double_kick_to_kip_up` (Erika rig), but those files are no longer on disk.

**Preview mechanism ready:** `--story-character-preview=DIR` loads any rigged GLB plus up to seven clips through the production `CharacterAsset`/`CharacterAnimationController`/`CharacterRenderer` path. It validates each clip against the skeleton and plays two instances independently. F5 cycles clips. It is a development viewer, **not** a combat system: there is no damage, no hitboxes, no timing authority and no AI.

## 7. Licensing and why converted GLBs are not committed

* **Mixamo** content (Ty, Passive Marker Man, and any future Mixamo downloads) may be used royalty-free inside the owner's game. Adobe's terms do not allow redistributing the characters or animations as stand-alone assets, and `origin` (`guideX/roguelancer`) is a public GitHub repository. Converted GLBs therefore live under the git-ignored `Content/Characters/`. The conversion is reproducible from the owner's original FBX downloads with the two committed scripts.
* No licence text accompanies any of the four Desktop FBXs. Their Mixamo origin is established from the embedded `mixamo.com` takes and `mixamo-mini` paths.
* **The Sci-Fi_07 textures** (STORY1) are still unverified. A web search found no store page matching `Sci-Fi_07` / `Metal_Grey_D_02`; the closest listing is a paid CGTrader "PBR Seamless Sci-Fi Texture 07" pack, which is not confirmed to be the same pack. This is recorded as a blocker for public redistribution in `STORY2_CONTENT_REPRODUCIBILITY.md`.

## 8. STORY2 opening: ALEX and SWAT (added after this inventory)

The owner imported two more Mixamo characters on `main` (uncommitted work in `D:\dev\roguelancer`, last modified 2026-12-13): source FBX folders `ALEX\` (37 clips) and `SWAT\` (8 clips), converted to GLB under `D:\dev\roguelancer\Content\Characters\Alex` and `...\Swat`. That checkout was only read; nothing in it was changed.

| Look | Used for in LNDF-04 | Files copied (hash-identical) into this checkout's git-ignored `Content/Characters/` | Clips used |
|---|---|---|---|
| SWAT | Security guard (6 NPCs) and armoured response (1): one shared parsed asset (`story.asset.swat`) | `Swat/Models/SwatWalking.glb` (sha256 `02af8760…a6d8bc`), `Swat/Animations/SwatIdle.glb` (`44a2afc0…024851`) | Idle (walk embedded in the model, unused by stationary NPCs) |
| Alex | Navy officer: the administration duty officer and the new warden on rounds in the common area (`story.asset.alex`) | `Alex/Models/AlexWalking.glb` (`35d32694…157107`), `Alex/Animations/AlexIdle.glb` (`ebe69580…01c7a`) | Idle |

Full hashes: `D:\dev\STORY2_ARTIFACTS\character_copy_hashes.txt`. `main` also converted SWAT run/strafe and Alex run/back/strafe clips; stationary NPCs do not need them, so they were not copied. The remaining ALEX FBX clips (punches, kicks, rifle, salute, typing, crawling…) are unconverted and are the obvious source for STORY5 combat.

**Both models are a single 65-joint primitive**, above the 48-joint GPU palette (Adam's mesh is split into 7 primitives that each fit). Without help they would fall back to CPU skinning. `main`'s uncommitted renderer change splits such primitives into palette-sized chunks; it was applied here **byte-identically** (`CharacterAsset.cs`, `CharacterRenderer.cs`, and the `AlexMixamo`/`SwatMixamo` entries in `CharacterModelConfiguration.cs`), so a later merge of `main`'s work is conflict-free.

Still Adam stand-ins: prisoners (both variants), technicians and the medical orderly. No prisoner model exists yet.

**Licensing: not verified.** Neither `ALEX\` nor `SWAT\` contains a licence or readme. The clip names and `mixamorig` skeletons indicate Adobe Mixamo exports, but the terms they were obtained under are not recorded anywhere in the repository. Like Adam, the GLBs stay git-ignored and are not redistributed. The owner should confirm the source and terms before any public build.

## 9. STORY5 combat clips

Section 6 describes STORY2. Combat now exists: eight skeleton-only GLBs in the git-ignored `Content/Characters/Combat/Animations/`, built by `tools/story/Build-CombatClips.ps1` from `ALEX\` and `SWAT\`. They are retargeted by bone name at load time, so one set fits Adam, SWAT and Alex, and future clips no longer have to be downloaded on the character that uses them. Sources, substitutes and the clips still missing (getting up, fighting idle, footwork, subdue and arrest) are listed in `STORY5_PRISON_BRAWL.md`.

| File | sha256 (prefix) | File | sha256 (prefix) |
|---|---|---|---|
| `CombatJab.glb` | `b60277c2` | `CombatHit.glb` | `a388c6eb` |
| `CombatCross.glb` | `e62f4079` | `CombatStagger.glb` | `6a8ec068` |
| `CombatHook.glb` | `d1ac2335` | `CombatFall.glb` | `dd24eff1` |
| `CombatKick.glb` | `44d9edfe` | `CombatBlock.glb` | `1646385e` |

The licence position is the one in section 8: not verified, not redistributed.
