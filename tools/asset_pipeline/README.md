# ASSET2 asset pipeline

Reusable tooling that curates downloaded third-party assets, converts them, and qualifies them for
Roguelancer's existing MonoGame content pipeline. MGCB stays the only content builder; these
scripts only prepare its inputs and check its outputs.

Full write-up: `docs/ASSET2_ASSET_CURATION_AND_INTEGRATION.md`.

## Requirements

- Python 3.12 with Pillow and numpy (`python -m pip install pillow numpy`)
- Blender 5.1 (`blender` on PATH or `BLENDER` env var). It always runs with
  `--background --factory-startup --disable-autoexec`, and `.blend` files open with `use_scripts=False`.
- 7-Zip (for `.rar`/`.7z` listing and extraction)
- `dotnet tool restore` (provides `mgcb` from `.config/dotnet-tools.json`)

Run every script with `python -I` so nothing from the source collection can be imported.

## Locations

| What | Default |
|---|---|
| Read-only source collection | `D:\dev\roguelancer\NEWASSETS` (`$NEW` in specs, git-ignored) |
| Artifact root (renders, library, runtime XNB, catalog, logs) | `E:\CodexArtifacts\Roguelancer\ASSET2` |
| Licence-verified game content | `Content/ASSET2/...` + `Content/Content.mgcb` |
| Registry used by the showcase | `Configuration/asset_library/asset_registry.json` |

## Steps

1. `asset_inventory.py` writes hashes, roles, archive members and duplicates to `inventory/`.
2. `batch_inspect.py`, then `summarize_inspections.py`: Blender import, texture repair and six-view renders of every candidate.
3. `batch_convert.py [--only a,b] [--force] [--jobs N]`: runs `blender_convert.py` once for each entry in `asset_specs.json`.
   - It filters and joins parts, then orients and scales the result to metres.
   - It decimates and triangulates, cleans degenerate faces and normalises normals.
   - It bakes one diffuse PNG per material and exports an FBX for MGCB.
   - Output goes to `library/<category>/<id>/`.
4. `convert_skybox.py` turns 16:9 panoramas into seam-free 2:1 equirect skybox textures.
5. `build_runtime_content.py` does the following:
   - Stages assets whose licence class is `verified` into `Content/ASSET2` (`content_root: game`).
   - Stages everything else into the local evaluation root (`runtime/src` and `LocalAssets.mgcb`).
   - Writes the registry, applying `runtime_scales.json`.
   - Runs `mgcb` and then **qualifies every model XNB** with `xnb_model_probe.py`.
   - Exits non-zero on any build or validation failure.
6. In-game check with the real renderer:
   `Roguelancer.exe --asset-showcase [--asset-showcase-filter=text] [--asset-showcase-capture=DIR]`
   Capture mode renders five views per asset, writes `showcase_results.json` and exits.
7. `build_catalog.py` generates the HTML catalog from inventory, inspections, conversions, showcase
   results, `licensing.json` and `curation.json`.

## Data files

- `asset_specs.json`: one entry per runtime asset. It records the source, include/exclude filters, rotation, target size, triangle budget, texture size, render profile, licence status and roles.
- `licensing.json`: licence class per source collection (verified / attribution / pending / unsuitable) with evidence.
- `curation.json`: editorial tier and verdict per asset, plus the rejected sources.
- `runtime_scales.json`: runtime scale per render profile (ship 0.245, station 0.0245, interior 0.01).

## Adding an asset

1. Add an entry to `asset_specs.json`.
2. Classify its collection in `licensing.json`.
3. Run `batch_convert.py --only <id>`, then `build_runtime_content.py`, then the showcase with `--asset-showcase-filter=<id>`.

Do not set `content_root: game` unless the licence is verified for a public repository.
