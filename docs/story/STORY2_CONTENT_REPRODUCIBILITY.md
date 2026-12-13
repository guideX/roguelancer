# STORY2 content dependency reproducibility

STORY1 reported 11 content files that existed in the owner's working checkout but were never committed. STORY2 investigated each one. No file was deleted, moved or modified. Every file was compared by SHA-256 against both checkouts and against committed archives.

## 1. Summary

| # | File | Bytes | In `Content.mgcb`? | Finding | Treatment in STORY2 |
|---|---|---:|---|---|---|
| 1 | `Content/debris/debris.fbx` | — | **Yes** (`debris/debris.fbx`) | Byte-identical to the committed `Content/Débris.fbx`. Git stores one blob for both, so committing it adds no data. | **Committed** |
| 2 | `Content/Textures/stone4.png` | 6,937,087 | **Yes** (`TEXTURES/stone4.png`) | Planet surface texture. Its siblings `stone*.png` are committed, but this file's source is not recorded. | **External, required.** Listed in the manifest; licence unknown |
| 3 | `Content/STATIONS/spaceStation/textures/MergedBake_Bake1_PBR_Normal.png` | 72,139,271 | **Yes** | Normal map of the committed `p_887` station model. | **External, required.** 72 MB is above GitHub's 50 MB warning size, and the repository has no Git LFS (`.gitattributes` is absent) |
| 4 | `Content/STATIONS/spaceStation/source/textures/MergedBake_Bake1_PBR_Normal.png` | 72,139,271 | No | Byte-identical duplicate of #3 | External, optional |
| 5–7 | `Content/STATIONS/STATION2/textures/station_1_{albedo,metallic,roughness}.jpeg` | 6.1 / 7.8 / 7.2 MB | No | Byte-identical to members of the committed `STATION2/source/p_79_spaceStation_sf.zip` | **Recoverable from committed content.** The restore script extracts them from the zip |
| 8 | `Content/STATIONS/STATION2/textures/station_1_normal.png` | 21,684,808 | No | Re-encoded copy of the zip's normal map, so it is not byte-identical | External, optional (the zip holds an equivalent) |
| 9–11 | `Content/Textures/cloud{1,2,3}.png` | 13.8 / 16.3 / 23.7 MB | No | Not referenced by the content build or the code | External, optional |

**Result:** of the 11 files, **3 are needed by the content build**. One of them (`debris.fbx`) is now committed. The other two (`stone4.png` and the 72 MB station normal map) remain **documented external dependencies**: their licence is unknown, and one is too large for plain Git. The other 8 are not needed to build or run the game.

## 2. The four reproducibility properties

| Property | Status |
|---|---|
| **Local build** (owner's checkout) | Works. The owner's checkouts have all 11 files. |
| **Committed reproducibility** (fresh clone alone) | **Not achieved.** A fresh clone of STORY_MODE is missing the two required files above, so `Content.mgcb` cannot build `TEXTURES/stone4.png` or the spaceStation normal map. The cause is that these files were never committed, on main or on STORY_MODE. |
| **External dependency** (documented and verifiable) | **Achieved.** `tools/content/content-dependencies.json` records path, size, SHA-256, `mgcb` entry, provenance, licence and treatment for every file. `tools/content/Restore-ContentDependencies.ps1` verifies or restores them. `ContentDependencyManifest` (runtime and `--story2-smoke`) checks that the manifest parses, that every required entry is a real `Content.mgcb` build entry, and that the local files match their hashes. |
| **Redistribution** (allowed to publish) | **Unknown** for `stone4.png`, the `p_887` station normal map, the `p_79` station textures and the cloud textures: no store page or licence text is recorded. **Not allowed** for Mixamo characters and animations (section 4). |

## 3. Restoring a fresh clone

```powershell
cd <clone>
./tools/content/Restore-ContentDependencies.ps1 -VerifyOnly                      # reports what is missing
./tools/content/Restore-ContentDependencies.ps1 -Source D:\dev\roguelancer       # copies required files whose source hash matches
./tools/content/Restore-ContentDependencies.ps1 -Source D:\dev\roguelancer -IncludeOptional   # also optional files and zip extraction
dotnet build Roguelancer.sln -c Debug
```

The script never overwrites an existing file. It copies a file only when the source's SHA-256 matches the manifest, and it exits non-zero while a required file is still missing.

**Clean-clone qualification (commit `c113332`):**
1. `-VerifyOnly` reported exactly the 2 required files missing.
2. Restoring them from `D:\dev\roguelancer` passed hash verification.
3. The clone then built with 0 errors (`stone4.xnb` and the station normal map were produced).
4. `--story2-smoke` passed 141/0.

Details are in `STORY2_CHARACTER_POPULATION.md` §8.

**Tracked build cache.** `Content/obj/**/*.mgcontent` (MonoGame's incremental cache) is committed, and it records absolute paths in `D:/dev/roguelancer`. A clone's first content build tries to clean those stale paths. That is harmless in this qualification, because none of those files exist, but generated output should not be tracked. Untracking `Content/obj` is recommended as a separate, owner-approved change.

## 4. Licensing restrictions

* **Mixamo characters and animations** (Ty, Passive Marker Man, and future guard, prisoner or combat downloads) may be used inside the game. Adobe's terms do not permit redistributing them as stand-alone assets. `origin` is a public GitHub repository, so converted GLBs live under the git-ignored `Content/Characters/`. They are reproduced from the owner's FBX downloads with `tools/story/Convert-MixamoFbxToGlb.ps1`.
* **Sci-Fi_07 textures (committed in STORY1 as `Content/STORY/Detention/Textures/detention_*.jpg`).**
  * The licence is still unverified. A web search found no matching store page; the nearest listing, a paid CGTrader "PBR Seamless Sci-Fi Texture 07" pack, is not confirmed to be the same pack.
  * The six downsampled derivatives are already in local commit `7fbe53c`. STORY_MODE has never been pushed.
  * **Pushing STORY_MODE to the public `origin` would publish these files.** The owner must confirm the pack's licence before any push, or replace them with textures whose licence is known (for example CC0 from ambientCG or Poly Haven).
* **Owner-supplied textures without recorded sources** (`stone4.png`, `p_887`, `p_79`, clouds): keep them out of Git until the owner confirms where they came from.

## 4a. Adam's character assets (external, by design)

Prototype Adam (`GuyWalking2.glb` plus clips, about 92 MB each and 1 GB in total) is resolved at runtime and never committed. It is Mixamo-derived content, and the repository is public. Resolution order (`ResolveStationCharacterAssetRoot`):
1. `ROGUELANCER_WALKING_ANIMATION_ASSETS`;
2. `Content/Characters/Prototype` beside the executable, then in the working directory;
3. a sibling `WalkingAnimationLab/Monogame/Content` or `WalkingLabAnimation/Monogame/Content` up to 7 folders above the executable.

On this machine it resolves to the git-ignored copy in `Content/Characters/Prototype`, made from `D:\dev\WalkingLabAnimation\Monogame\Content` on 2026-12-13. The copy is hash-identical: model plus `GuyIdle`, `GuyWalkingBackwards`, `GuyRunning`, `GuyStrafeLeft`, `GuyStrafeRight` and `GuyJumping`. Without it, Adam falls back to the labelled placeholder body, and the game and tests still run: the runtime tour passed 92/0 both ways.

## 5. Owner decisions needed

1. **`stone4.png`:** confirm its source and licence. If it may be redistributed, commit it like its `stone*.png` siblings.
2. **`MergedBake_Bake1_PBR_Normal.png` (72 MB):** choose one of these:
   * enable Git LFS for `*.png` above a size threshold;
   * commit a 4096² down-sample, which would be about 15–25 MB;
   * keep it external, as now.
3. **Sci-Fi_07:** confirm the licence before STORY_MODE is pushed to the public remote.
4. **`Content/obj`:** approve untracking the generated MonoGame build cache.
