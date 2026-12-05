# Roguelancer RECOVERY1 — Repository and Asset Recovery

**Outcome: `RECOVERY1_ASSET_BLOCKER`**
**Assessment: normal gameplay development must not resume.** The repository and build path are recoverable, but several startup assets are missing or incompatible, and the bounded runtime launch showed those failures.

## Executive summary

The active repository is `D:\dev\roguelancer` on `LEON2_RDT`. GitHub `main` and the primary checkout agree at `c82f27cf680a41daddccbb3568a2098123afae2d`, phase 88. The historical `e76fde61d2d8fa8e4b531c487b1f207be0b8aae2` checkpoint is in its ancestry. The surviving GitLab history is older and is also an ancestor; it contributes no commits missing from the primary checkout.

I restored 517 ignored Content source files (791,185,536 bytes) from `E:\devgitlab\Roguelancer\Content` into the empty primary Content directory. Every restored file matched its source SHA-256. The existing 52-entry Content pipeline and one-entry character pipeline build independently and deterministically. The Debug solution build and all existing smoke suites pass.

The game still cannot be considered content complete. Its startup scene cannot load the configured planet assets or STATION1 model, and `SunEffect` fails at runtime despite compiling. The Warthog and wreck models and seven prototype character GLBs are also unavailable. Two tracked tradelane JSON files are malformed. No placeholders, manifest remaps, or gameplay changes were made.

## Summary table

| Recovery area | Status | Remaining issues |
|---|---|---|
| Git history | VERIFIED | GitHub/primary at phase-88 commit; GitLab is an older ancestor. Normal push outcome is recorded in `E:\CodexArtifacts\Roguelancer\RECOVERY1\push_result.json`. |
| Source code | VERIFIED | All 422 starting tracked paths were present; no tracked source repair was needed. |
| Phase synchronization | VERIFIED | `.phase` remains `last_completed=88`, `next_expected=89`; no phase advance. |
| Ship models | PARTIAL | Scimitar and transport outputs build; configured Warthog output is missing despite a raw FBX candidate. |
| Environmental models | BLOCKED | Planet models and wreck model are missing; STATION1 source is not in the manifest and its FBX dependency is absent. |
| Textures | BLOCKED | Nine planet texture paths are absent; one STATION1 FBX texture dependency is absent. |
| Effects and shaders | PARTIAL | Pipeline effects compile; `SunEffect` fails runtime loading with `E_INVALIDARG`; fallback is missing. |
| Fonts and UI | PARTIAL PASS | HUD/font rendered at startup; broader menu/UI flow was not qualified. |
| Audio | UNQUALIFIED | No audio qualification was performed. |
| Compiled content | PARTIAL PASS | All 53 current pipeline entries match independent builds; 70 active runtime XNBs have valid headers. Required content is still absent. |
| Editable content | PARTIAL | 517 GitLab Content files restored and hash-verified; missing source assets remain. |
| Downloaded content | UNAVAILABLE | Original archive, `hotfix2`, Gizmo ELITE collection, and AIDA_LPT were not accessible in scoped healthy sources. |
| Build environment | PASS WITH LIMITS | Restore/build and MGCB work. Installed SDK is 10.0.404 rolling forward to target `net9.0-windows`; SDK 9 is not installed. |
| Regression tests | PASS | All-smoke 88/88 suites; phase 88 66/66; phase 87 52/52. |
| Runtime qualification | PARTIAL / BLOCKED | Live space scene and HUD rendered; planets and station model failed; menu, audio, docking, combat effects, and full transitions remain unqualified. |

## Repository, history, and phase

- Host: `LEON2_RDT`; active Git repository: `D:\dev\roguelancer`. Available healthy roots were `C:`, `D:`, and `E:` (with `Temp` mapped under `C:`). The repository has one worktree at the active path.
- Solution and primary game project: `Roguelancer.sln`, `Roguelancer.csproj`; server project: `RoguelancerServer\RoguelancerServer.csproj`.
- Starting branch/HEAD: `main` / `c82f27cf680a41daddccbb3568a2098123afae2d`; upstream: `origin/main`. Configured remote: `origin` at `git@github.com:guideX/roguelancer.git` for fetch and push. `git lfs ls-files` returned no tracked LFS objects.
- Starting worktree was clean: 422 tracked files, no modified or untracked files, no ignored files reported by Git at capture.
- Starting `.phase`: `project=Roguelancer`, `last_completed=88`, `next_expected=89`.
- `e76fde61d2d8fa8e4b531c487b1f207be0b8aae2` exists and is a direct ancestor. Phase 87/88 documentation is present.
- GitHub's current `main` reported by the connected GitHub/API source matches the primary HEAD. Live GitLab `main` is `8b9c9d686a1b8335c9d7068573e56f4a550971d7`, an ancestor of primary; all 85 GitLab commits checked are present in primary history. The offline GitLab branch/remote refs are ancestors too. The GitLab tree has 217 tracked paths and none are missing from the primary tracked tree.
- No pre-existing local-only commits or unresolved history divergence were found. GitHub SSH fetch failed with `git@github.com: Permission denied (publickey). fatal: Could not read from remote repository.` The recovery report is committed separately; ending HEAD, worktree, upstream divergence, and the post-commit push result are captured in the external evidence directory. No force operation was used.
- `.phase` was not changed.

## Recovery sources and inventories

Healthy, scoped sources inspected:

| Source | Inventory |
|---|---:|
| `E:\devgitlab\Roguelancer\Content` | 855 files, 2,226,270,158 bytes |
| `E:\devgitlab\Roguelancer\Configuration` | 71 files, 71,477 bytes |
| `E:\devgitlab\Roguelancer\bin` | 323 XNB files, 3,185,399,841 bytes |
| `D:\dev\bkup\roguelancer\Content` | 102 files, 875,751,886 bytes |
| `D:\dev\bkup\roguelancer\Configuration` | 18 files, 24,771 bytes |
| Historical `D:\dev\Roguelancer\Roguelancer` | 9 files, 54,023 bytes; no Git repository |
| Primary `Configuration` | 89 files, 108,944 bytes |
| Primary restored `Content` | 517 files, 791,185,536 bytes |
| Primary content pipeline definitions | 2 files, 2,924 bytes |
| Primary runtime Content output | 70 XNBs, 828,260,067 bytes |

`C:\websites\team-nexgen.com\roguelancer.zip` and `D:\dev\Roguelancer\RoguelancerDownloadedContent` were not present. The `hotfix2` and `Gizmo ELITE` collections were not found in scoped sources. No AIDA_LPT source was accessible. The failed NVMe was not accessed. Detailed per-file source, size, timestamp, SHA-256, type, and integrity information is in `E:\CodexArtifacts\Roguelancer\RECOVERY1\asset_inventory.csv` and `recovery_source_inventory.csv`.

GitLab Content contained 517 editable/source files (791,185,536 bytes) and generated/build material excluded from restoration. Primary `Content` had been absent. I restored only those 517 files from the GitLab Content candidate; 517/517 source and destination hashes match, with zero missing, mismatched, or extra files. The GitLab source was preserved. The restored Content remains Git-ignored and no asset binaries were staged or committed. No tracked source file was restored or changed.

## Asset reference, integrity, and pipeline findings

The reference audit covers static `Content.Load` references, dynamic catalogs/configuration paths, startup system assets, stations, tradelanes, fallback effects, character models, and FBX texture dependencies. Before restoration, 119 reference rows were unresolved. After restoration/build, 89 unresolved or runtime-failing reference rows remain across 29 unique paths:

- **Required startup:** 13 absent planet model/texture paths (61 references), the uncompiled STATION1 model (8 references), and a `SunEffect` runtime load failure (1 reference).
- **Required gameplay:** configured `SHIPS/WARTHOG/warthog` has no mapped/compiled output (1 path/reference). A raw Warthog FBX candidate exists but is not in the pipeline.
- **Required feature:** `MODELS/wreck` is missing (2 references) and seven `Content/Characters/Prototype/Models/*.glb` files are missing (7 references).
- **Optional:** four missing fallback texture paths (8 references) and one absent `effects/SunEffect` fallback (1 reference); flat/default fallbacks exist for optional visual decoration.

The nine missing planet texture paths are the diffuse, cloud, and atmosphere textures for planet IDs 1, 2, and 3. Startup system 1 uses common planet models and planet 1 textures; load failures leave planets invisible. The `SunEffect.fx` source builds to a valid 5,093-byte XNB, but runtime loading returns HRESULT `0x80070057` (`E_INVALIDARG`).

`STATIONS/STATION1/STATION1.fbx` is present in the restored source and referenced by eight station configurations, including the four New York startup stations. It is omitted from `Content.mgcb`. An isolated import attempt failed because `CorrugatedSteel001_2K_Roughness.jpg` is missing; the dependency was absent from the inspected primary, GitLab, backup, and historical nested sources. No pipeline entry was added.

Both tracked files below contain duplicate opening braces and fail JSON parsing; the loader logs and skips them. The older GitLab copies are also invalid, and no valid recovery version was found:

- `Configuration/tradelanes/tradelane_01_manhattan_to_rotor_nexus.json`
- `Configuration/tradelanes/tradelane_02_station_to_p887.json`

Five zero-byte `jumphole.xnb` copies were found across the extracted backup, GitLab Content/bin, and GitLab distribution outputs. No code or manifest references this filename; jump holes are rendered procedurally. It is classified `UNREFERENCED_ARCHIVE`, not a successful recovery. No corrupt editable source files were found. There are zero same-path, different-hash Content conflicts across the inspected content trees; 562 same-path equal-hash groups and 625 duplicate-hash groups were recorded. The 26 differing configuration blobs are older versions from the ancestor GitLab history, not unresolved content collisions.

No additional case-only path mismatch was isolated; the remaining missing references are absent from the inspected sources or omitted from the content manifest, rather than resolvable by changing case. The existing `Content.mgcb` (52 entries) and `CharacterContent.mgcb` (1 entry) have all source files present. Independent MGCB builds produced 53/53 outputs with valid XNB headers and identical hashes to active outputs. The application output contains 70 nonzero, header-valid XNB files. The successful pipeline check does not resolve the missing runtime dependencies listed above.

## Build and regression results

- `dotnet restore Roguelancer.sln --verbosity minimal`: passed.
- `dotnet build Roguelancer.sln -c Debug --no-restore`: passed, 0 errors, 137 warnings. This matches the recorded phase-88 warning count. No framework or graphics migration was performed.
- `dotnet run --no-build --project Roguelancer.csproj -- --all-smoke`: 88 suites passed, 0 failed.
- `--phase88-smoke`: 66 passed, 0 failed.
- `--phase87-smoke`: 52 passed, 0 failed.

The toolchain is .NET SDK 10.0.404 with project roll-forward to target `net9.0-windows`; SDK 9 is not installed. The project uses MonoGame. The installed MGCB tool reports 3.8.4.1 while the project task package is 3.8.1.303; both established build paths succeeded and produced matching XNB hashes. The build did not migrate or upgrade the project.

## Runtime qualification

A bounded launch entered the live space scene. The Scimitar ship and HUD/font rendered over the starfield; no planets were visible. Startup logs record missing planet and STATION1 model content. The main menu was not observed. Audio, NPC rendering, docking/undocking, weapon/engine effects, and representative interactive transitions were not qualified. No existing save was loaded or modified; the observed save file remained 17,774 bytes with its original last-write timestamp. The game was closed after the startup observation and no game process remained.

## Closeout, blockers, and next action

The recovery adds this report as the only intended tracked recovery change. Restored game assets, generated XNBs, logs, and inventories remain outside Git or under ignored paths. Starting and ending branch/HEAD, worktree, `.phase`, and upstream divergence are recorded in `E:\CodexArtifacts\Roguelancer\RECOVERY1\repository_inventory_start.json` and `repository_inventory_end.json`. The post-commit push command and exact result are recorded in `push_result.json` there.

The next recovery action is to locate and validate the original planet model/texture collection and the missing STATION1 texture dependency, then recover compatible Warthog, wreck, and SunEffect assets from an independently verified source. Obtain the unavailable archive/download collection if possible. Resolve the two malformed tracked JSON files from a valid historical source or a separately reviewed correction. Keep phase 88 unchanged until required startup assets and runtime content are verified.

**Normal Roguelancer gameplay development cannot safely resume.** The repository history, source tree, build, and existing logic smoke suites are in good shape, but missing/incompatible required runtime assets make `RECOVERY1_ASSET_BLOCKER` the correct result.

External machine-readable evidence directory: `E:\CodexArtifacts\Roguelancer\RECOVERY1` (build, test, runtime, blocker, repository/source inventory, and per-file audit records).
