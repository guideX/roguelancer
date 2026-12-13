"""Roguelancer ASSET2 - stage converted assets for the game and build them with MGCB.

* Entries whose spec says content_root == "game" (licence cleared for this public
  repository) are copied into <repo>/Content/ASSET2/... and added to Content/Content.mgcb.
* Every other successful conversion (licence pending) is staged under
  <runtime>/src, listed in <runtime>/LocalAssets.mgcb and built to <runtime>/xnb.
  Nothing from this set is ever written into the repository.
* <repo>/Configuration/asset_library/asset_registry.json (metadata only) is regenerated
  for the opt-in --asset-showcase mode.

Usage: python -I build_runtime_content.py [--repo DIR] [--library DIR] [--runtime DIR] [--no-build]
"""
import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO_DEFAULT = os.path.abspath(os.path.join(HERE, "..", ".."))

# reference entries already shipped by the game, for side-by-side comparison in the showcase
REFERENCE = [
    {"id": "ref_scimitar", "display_name": "Existing: Scimitar (player fighter)", "category": "Reference", "render_profile": "ship",
     "content_root": "game", "asset": "SHIPS/scimitar/Scimitar2", "license_status": "project_owned", "roles": ["reference"]},
    {"id": "ref_rotor_nexus", "display_name": "Existing: Rotor Nexus station", "category": "Reference", "render_profile": "station",
     "content_root": "game", "asset": "STATIONS/ROTATOR_NEXUS/source/SpaceStation_RotorNexus", "license_status": "project_owned", "roles": ["reference"]},
]


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for c in iter(lambda: f.read(1 << 22), b""):
            h.update(c)
    return h.hexdigest()


def asset_path(spec):
    return "ASSET2/" + spec["category"].upper().replace(" ", "_") + "/" + spec["id"] + "/" + spec["id"]


def model_block(rel_fbx, palette):
    lines = [f"#begin {rel_fbx}", "/importer:FbxImporter", "/processor:ModelProcessor",
             "/processorParam:ColorKeyEnabled=False", "/processorParam:GenerateTangentFrames=False",
             "/processorParam:PremultiplyTextureAlpha=True", "/processorParam:ResizeTexturesToPowerOfTwo=True",
             "/processorParam:SwapWindingOrder=False"]
    if palette:
        lines += ["/processorParam:GenerateMipmaps=False", "/processorParam:TextureFormat=Color"]
    else:
        lines += ["/processorParam:GenerateMipmaps=True", "/processorParam:TextureFormat=Compressed"]
    lines += [f"/build:{rel_fbx}", ""]
    return "\n".join(lines)


def texture_block(rel_png):
    return "\n".join([f"#begin {rel_png}", "/importer:TextureImporter", "/processor:TextureProcessor",
                      "/processorParam:ColorKeyEnabled=False", "/processorParam:GenerateMipmaps=True",
                      "/processorParam:PremultiplyAlpha=False", "/processorParam:ResizeToPowerOfTwo=False",
                      "/processorParam:MakeSquare=False", "/processorParam:TextureFormat=Compressed",
                      f"/build:{rel_png}", ""])


def stage_texture(src, dst):
    """Copy a model texture, resampling it to a square power of two when it is not one already.

    MonoGame's Reach-profile DXT path builds a wrong mip chain for non-square textures
    (load fails with 'elementCount * sizeof(T) is 256, but data size is 512'); UVs are
    normalised, so a square resample is visually equivalent.
    """
    is_image = src.lower().endswith((".png", ".jpg", ".jpeg", ".tga", ".bmp"))
    if os.path.exists(dst) and os.path.getmtime(dst) >= os.path.getmtime(src):
        if not is_image:
            return
        from PIL import Image
        with Image.open(dst) as done:
            w, h = done.size
        if w == h and w & (w - 1) == 0:
            return
    if is_image:
        from PIL import Image
        with Image.open(src) as im:
            w, h = im.size
            side = 1
            while side < max(w, h) and side < 2048:
                side *= 2
            if (w, h) != (side, side):
                im.convert("RGBA" if "A" in im.mode else "RGB").resize((side, side), Image.LANCZOS).save(dst)
                return
    shutil.copy2(src, dst)


def stage(conv_dir, spec, dest_root):
    """Copy <id>.fbx and its textures/ to dest_root/<asset dir>; return the FBX path relative to dest_root."""
    rel_dir = os.path.dirname(asset_path(spec))
    dst = os.path.join(dest_root, rel_dir)
    os.makedirs(os.path.join(dst, "textures"), exist_ok=True)
    shutil.copy2(os.path.join(conv_dir, spec["id"] + ".fbx"), dst)
    tdir = os.path.join(conv_dir, "textures")
    if os.path.isdir(tdir):
        for f in os.listdir(tdir):
            stage_texture(os.path.join(tdir, f), os.path.join(dst, "textures", f))
    return (rel_dir + "/" + spec["id"] + ".fbx")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=REPO_DEFAULT)
    ap.add_argument("--library", default=r"E:\CodexArtifacts\Roguelancer\ASSET2\library")
    ap.add_argument("--runtime", default=r"E:\CodexArtifacts\Roguelancer\ASSET2\runtime")
    ap.add_argument("--specs", default=os.path.join(HERE, "asset_specs.json"))
    ap.add_argument("--scales", default=os.path.join(HERE, "runtime_scales.json"))
    ap.add_argument("--no-build", action="store_true")
    a = ap.parse_args()
    specs = json.load(open(a.specs))["assets"]
    scales = json.load(open(a.scales)) if os.path.exists(a.scales) else {}
    src_root = os.path.join(a.runtime, "src")
    os.makedirs(src_root, exist_ok=True)

    local_blocks, game_blocks, assets, skies, skipped = [], [], [], [], []
    for spec in specs:
        conv = os.path.join(a.library, spec["category"], spec["id"])
        cj = os.path.join(conv, "convert.json")
        if not os.path.exists(cj) or not json.load(open(cj)).get("ok"):
            skipped.append(spec["id"])
            continue
        r = json.load(open(cj))
        palette = spec.get("sampler") == "point"
        if spec.get("content_root") == "game":
            rel = stage(conv, spec, os.path.join(a.repo, "Content"))
            game_blocks.append((rel, model_block(rel, palette)))
            root = "game"
        else:
            rel = stage(conv, spec, src_root)
            local_blocks.append(model_block(rel, palette))
            root = "local"
        profile = spec.get("render_profile", "ship")
        scale = scales.get(spec["id"], scales.get("_profile_" + profile, 1.0))
        assets.append({"id": spec["id"], "display_name": spec.get("display_name", spec["id"]), "category": spec["category"],
                       "render_profile": profile, "content_root": root, "asset": asset_path(spec), "scale": scale,
                       "sampler": spec.get("sampler", "linear"), "license_status": spec.get("license_status", "pending_verification"),
                       "source": spec["source"].replace("$NEW\\", "NEWASSETS\\").replace("$EXTRACT\\", "ASSET2_EXTRACT\\"),
                       "source_sha256": r.get("source_sha256", ""), "dimensions_m": [round(x, 3) for x in r.get("dimensions_m", [])],
                       "roles": spec.get("roles", []), "proposed_replacement_for": spec.get("proposed_replacement_for", ""),
                       "notes": f"tris {r.get('source_triangles')} -> {r.get('triangles')}; textures {round(r.get('material_completeness', 0) * 100)}%"})

    sky_dir = os.path.join(a.library, "Environments", "Skyboxes")
    if os.path.isdir(sky_dir):
        for sid in sorted(os.listdir(sky_dir)):
            cj = os.path.join(sky_dir, sid, "convert.json")
            if not os.path.exists(cj):
                continue
            r = json.load(open(cj))
            rel = f"ASSET2/ENVIRONMENTS/SKYBOXES/{sid}.png"
            os.makedirs(os.path.dirname(os.path.join(src_root, rel)), exist_ok=True)
            shutil.copy2(os.path.join(sky_dir, sid, r["output"]), os.path.join(src_root, rel))
            local_blocks.append(texture_block(rel))
            skies.append({"id": sid, "display_name": "Skybox: " + sid.replace("sky_", "").replace("_", " "), "category": "Environments/Skyboxes",
                          "render_profile": "skybox", "content_root": "local", "asset": rel[:-4], "license_status": "pending_verification",
                          "source": r["source"].replace("D:/dev/roguelancer/NEWASSETS/", "NEWASSETS\\"), "source_sha256": r["source_sha256"],
                          "notes": f"{r['source_size'][0]}x{r['source_size'][1]} -> {r['output_size'][0]}x{r['output_size'][1]} equirect, seam cross-faded"})

    header = "\n".join(["#----------------------------- Global Properties ----------------------------#", "",
                        "/outputDir:xnb", "/intermediateDir:obj", "/platform:Windows", "/config:", "/profile:Reach", "/compress:False", "",
                        "#---------------------------------- Content ---------------------------------#", ""])
    mgcb = os.path.join(a.runtime, "LocalAssets.mgcb")
    with open(mgcb, "w", newline="\n") as f:
        f.write(header + "\n" + "\n".join(local_blocks).replace("#begin ", "#begin src/").replace("/build:", "/build:src/"))
    # src/ prefix keeps xnb paths identical to asset paths: map with ;link
    text = open(mgcb).read()
    text = re.sub(r"/build:src/(.+)", lambda m: f"/build:src/{m.group(1)};{m.group(1)}", text)
    open(mgcb, "w", newline="\n").write(text)

    # game content: append missing blocks to Content.mgcb
    cm = os.path.join(a.repo, "Content", "Content.mgcb")
    raw = open(cm, encoding="utf-8", newline="").read()
    crlf = "\r\n" in raw
    content = raw.replace("\r\n", "\n")
    added = 0
    for rel, block in game_blocks:
        if f"/build:{rel}" not in content:
            content = content.rstrip("\n") + "\n\n" + block
            added += 1
    if added:
        open(cm, "w", encoding="utf-8", newline="").write(content.replace("\n", "\r\n") if crlf else content)

    reg_dir = os.path.join(a.repo, "Configuration", "asset_library")
    os.makedirs(reg_dir, exist_ok=True)
    registry = {"schema": 1,
                "comment": "ASSET2 development registry for --asset-showcase only. 'local' entries are licence-pending and are built outside the repository by tools/asset_pipeline/build_runtime_content.py.",
                "local_content_root": os.path.join(a.runtime, "xnb"),
                "assets": REFERENCE + sorted(assets, key=lambda e: (e["category"], e["id"])), "skyboxes": skies}
    json.dump(registry, open(os.path.join(reg_dir, "asset_registry.json"), "w", newline="\n"), indent=2)
    print(f"registry: {len(assets)} assets ({sum(1 for x in assets if x['content_root']=='game')} game), {len(skies)} skyboxes; skipped {len(skipped)}: {skipped}")
    print(f"Content.mgcb: {added} entries added")

    if not a.no_build:
        p = subprocess.run(["mgcb", "/@:LocalAssets.mgcb"], cwd=a.runtime, capture_output=True, text=True, errors="replace")
        open(os.path.join(a.runtime, "mgcb_local.log"), "w", encoding="utf-8").write(p.stdout + "\n" + p.stderr)
        tail = [l for l in p.stdout.splitlines() if "error" in l.lower() or "Build " in l][-15:]
        print("\n".join(tail))
        print("mgcb exit", p.returncode)
        sys.path.insert(0, HERE)
        import xnb_model_probe
        n, bad = xnb_model_probe.validate_tree(os.path.join(a.runtime, "xnb"))
        print(f"XNB qualification: {n} model XNBs probed, {len(bad)} invalid")
        for q, why in bad:
            print("  INVALID", q, "-", why)
        # quarantine: a model that fails qualification is removed from the registry so the game
        # never tries to load it; the reason is kept for the catalog and the report
        if bad:
            reg_path = os.path.join(reg_dir, "asset_registry.json")
            reg = json.load(open(reg_path))
            xnb_root = os.path.normcase(os.path.join(a.runtime, "xnb"))
            bad_assets = {os.path.normcase(os.path.splitext(os.path.relpath(os.path.normcase(q), xnb_root))[0]).replace("\\", "/"): why for q, why in bad}
            keep, quarantined = [], []
            for e in reg["assets"]:
                key = os.path.normcase(e["asset"]).replace("\\", "/")
                if e.get("content_root") == "local" and key in bad_assets:
                    quarantined.append({"id": e["id"], "asset": e["asset"], "reason": bad_assets[key]})
                else:
                    keep.append(e)
            reg["assets"], reg["quarantined"] = keep, quarantined
            json.dump(reg, open(reg_path, "w", newline="\n"), indent=2)
            print(f"quarantined {len(quarantined)}: {[q['id'] for q in quarantined]}")
        if p.returncode:
            return 1


if __name__ == "__main__":
    sys.exit(main())
