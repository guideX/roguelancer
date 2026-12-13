"""Shared Blender helpers for the Roguelancer ASSET2 pipeline (import, texture repair, material reconstruction)."""
import bpy
import os

TEX_EXT = (".png", ".jpg", ".jpeg", ".tga", ".tif", ".tiff", ".bmp", ".exr", ".hdr", ".webp")
report = {"warnings": []}


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # Blender 5.1's FBX importer writes lamp.cycles.* for files with lights;
    # that attribute only exists while the Cycles add-on is enabled.
    try:
        import addon_utils
        addon_utils.enable("cycles", default_set=True)
    except Exception as exc:
        report["warnings"].append(f"cycles enable failed: {exc}")
    # 5.1 Cycles dropped CyclesLightSettings.cast_shadow but the bundled FBX
    # importer still assigns it. Re-execute the importer module source in place
    # with that one assignment made tolerant (no file on disk is changed).
    try:
        import importlib
        mod = importlib.import_module("io_scene_fbx.import_fbx")
        if not getattr(mod, "_asset2_patched", False):
            src = open(mod.__file__, encoding="utf-8").read()
            bad = "lamp.cycles.cast_shadow = lamp.use_shadow"
            if bad in src:
                src = src.replace(bad, "pass  # asset2: cast_shadow removed in Cycles 5.1")
                exec(compile(src, mod.__file__, "exec"), mod.__dict__)
            mod._asset2_patched = True
    except Exception as exc:
        report["warnings"].append(f"cycles enable failed: {exc}")


def import_model(path):
    ext = os.path.splitext(path)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path, use_image_search=True)
    elif ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=path)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=path)
    elif ext == ".stl":
        bpy.ops.wm.stl_import(filepath=path)
    elif ext == ".dae":
        bpy.ops.wm.collada_import(filepath=path)
    elif ext in (".usd", ".usdc", ".usda"):
        bpy.ops.wm.usd_import(filepath=path)
    elif ext == ".blend":
        # load_ui=False and use_scripts=False: never run embedded Python.
        bpy.ops.wm.open_mainfile(filepath=path, load_ui=False, use_scripts=False)
    else:
        raise RuntimeError(f"unsupported format {ext}")


def build_texture_index(dirs):
    index = {}
    for d in dirs:
        for root, _ds, files in os.walk(d):
            for f in files:
                if f.lower().endswith(TEX_EXT):
                    index.setdefault(f.lower(), os.path.join(root, f))
    return index


def image_ok(img):
    if img.packed_file is not None:
        return True
    if img.source in ("GENERATED", "VIEWER"):
        return True
    p = bpy.path.abspath(img.filepath)
    return bool(p) and os.path.exists(p)


def repair_images(index):
    repaired, missing = [], []
    for img in bpy.data.images:
        if img.source in ("GENERATED", "VIEWER") or image_ok(img):
            continue
        base = os.path.basename(img.filepath.replace("\\", "/")).lower() or img.name.lower()
        cand = index.get(base)
        if not cand:
            stem = os.path.splitext(base)[0]
            for k, v in index.items():
                if os.path.splitext(k)[0] == stem:
                    cand = v
                    break
        if cand:
            img.filepath = cand
            img.reload()
            repaired.append({"image": img.name, "from": base, "to": cand})
        else:
            missing.append({"image": img.name, "path": img.filepath})
    return repaired, missing


def tokens(s):
    import re
    return [t for t in re.split(r"[^a-z0-9]+", s.lower()) if t and t not in ("material", "mat", "001", "002", "png", "jpg")]


def reconstruct_materials(index):
    """Attach a base-colour texture to materials that have none, by name-token match."""
    made = []
    basecolors = {k: v for k, v in index.items() if any(s in k for s in ("basecolor", "base_color", "albedo", "diffuse", "_color", "_col."))}
    for mat in bpy.data.materials:
        if not mat.use_nodes:
            mat.use_nodes = True
        nodes = mat.node_tree.nodes
        if any(n.type == "TEX_IMAGE" and n.image for n in nodes):
            continue
        mt = set(tokens(mat.name))
        best, score = None, 0
        for k, v in basecolors.items():
            s = len(mt & set(tokens(os.path.splitext(k)[0])))
            if s > score:
                best, score = v, s
        if best is None and len(basecolors) == 1:
            best = next(iter(basecolors.values()))
        if best:
            bsdf = next((n for n in nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf is None:
                continue
            tex = nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(best, check_existing=True)
            mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            made.append({"material": mat.name, "basecolor": best})
    return made


