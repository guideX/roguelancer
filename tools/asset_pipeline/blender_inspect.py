"""Roguelancer ASSET2 - Blender headless import, texture repair, inspection and preview render.

Run with automatic script execution DISABLED, so code embedded in downloaded
.blend files never runs:

  blender --background --factory-startup --disable-autoexec --python blender_inspect.py -- \
      --source <model file> --out <dir> [--search <dir> ...] [--views 5] [--size 512]

Writes <out>/inspect.json and <out>/view_<name>.png.
Texture repair: any image whose file is missing is relinked by case-insensitive
basename inside the --search folders; materials without an image texture get a
base-color image matched by name tokens (Sketchfab-style "<mat>_BaseColor.png").
"""
import bpy
import json
import math
import os
import sys
import traceback
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None, multi=False):
    vals = [argv[i + 1] for i, a in enumerate(argv) if a == name and i + 1 < len(argv)]
    if multi:
        return vals
    return vals[0] if vals else default


SOURCE = arg("--source")
OUT = arg("--out")
SEARCH = arg("--search", multi=True)
VIEWS = int(arg("--views", "5"))
SIZE = int(arg("--size", "512"))
os.makedirs(OUT, exist_ok=True)
report = {"source": SOURCE, "blender": bpy.app.version_string, "import_ok": False, "warnings": []}


from asset2_common import clear_scene, import_model, build_texture_index, image_ok, repair_images, reconstruct_materials
import asset2_common
asset2_common.report = report


def mesh_stats():
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    deps = bpy.context.evaluated_depsgraph_get()
    tris = verts = 0
    mn = Vector((1e30, 1e30, 1e30))
    mx = Vector((-1e30, -1e30, -1e30))
    no_uv = 0
    for o in meshes:
        ev = o.evaluated_get(deps)
        me = ev.to_mesh()
        me.calc_loop_triangles()
        tris += len(me.loop_triangles)
        verts += len(me.vertices)
        if not me.uv_layers:
            no_uv += 1
        for v in me.vertices:
            w = o.matrix_world @ v.co
            mn = Vector(map(min, mn, w))
            mx = Vector(map(max, mx, w))
        ev.to_mesh_clear()
    mats = set()
    for o in meshes:
        for s in o.material_slots:
            if s.material:
                mats.add(s.material.name)
    return meshes, {"mesh_objects": len(meshes), "materials": len(mats), "triangles": tris, "vertices": verts,
                    "meshes_without_uv": no_uv,
                    "bbox_min": list(mn) if meshes else None, "bbox_max": list(mx) if meshes else None,
                    "dimensions": list(mx - mn) if meshes else None}


def material_report():
    out = []
    for mat in bpy.data.materials:
        if mat.users == 0:
            continue
        entry = {"name": mat.name, "textures": [], "has_basecolor_tex": False, "emissive": False, "alpha": False}
        if mat.use_nodes:
            for n in mat.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image:
                    linked_to = [l.to_socket.name for l in n.outputs["Color"].links] if n.outputs["Color"].links else []
                    entry["textures"].append({"image": n.image.name, "file": bpy.path.abspath(n.image.filepath),
                                              "size": list(n.image.size), "ok": image_ok(n.image), "to": linked_to})
                    if "Base Color" in linked_to:
                        entry["has_basecolor_tex"] = True
                    if any("Emission" in t for t in linked_to):
                        entry["emissive"] = True
                if n.type == "BSDF_PRINCIPLED":
                    em = n.inputs.get("Emission Strength")
                    if em is not None and em.default_value > 0 and tuple(n.inputs["Emission Color"].default_value)[:3] != (0, 0, 0):
                        entry["emissive"] = entry["emissive"] or bool(n.inputs["Emission Color"].is_linked)
                    if n.inputs["Alpha"].is_linked or n.inputs["Alpha"].default_value < 0.999:
                        entry["alpha"] = True
        out.append(entry)
    return out


def setup_render(meshes, stats):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    shading = scene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "TEXTURE"
    shading.show_cavity = True
    shading.cavity_type = "WORLD"
    shading.show_specular_highlight = True
    shading.background_type = "VIEWPORT" if hasattr(shading, "background_type") else shading.background_type
    scene.render.resolution_x = SIZE
    scene.render.resolution_y = SIZE
    scene.render.film_transparent = False
    try:
        scene.display.shading.background_type = "WORLD"
    except Exception:
        pass
    if scene.world is None:
        scene.world = bpy.data.worlds.new("w")
    scene.world.color = (0.16, 0.17, 0.19)
    scene.render.image_settings.file_format = "PNG"
    mn = Vector(stats["bbox_min"])
    mx = Vector(stats["bbox_max"])
    center = (mn + mx) / 2
    radius = max((mx - mn).length / 2, 1e-4)
    cam_data = bpy.data.cameras.new("cam")
    cam_data.lens = 50
    cam_data.clip_start = radius * 0.01
    cam_data.clip_end = radius * 100
    cam = bpy.data.objects.new("cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    return cam, center, radius


def look_at(cam, target, direction, radius):
    fov = 2 * math.atan(18 / cam.data.lens)
    dist = radius / math.sin(fov / 2) * 1.05
    cam.location = target + direction.normalized() * dist
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()


# Blender scene space is Z-up; for ship-like assets imported from Y-up FBX the
# authored "forward" is usually -Y (Blender) after conversion. Views below are
# named in Blender axes; the inspect.json records which is longest axis.
VIEW_DIRS = [
    ("three_quarter", Vector((1.0, -1.2, 0.7))),
    ("front", Vector((0.0, -1.0, 0.05))),
    ("side", Vector((1.0, 0.0, 0.05))),
    ("rear", Vector((0.0, 1.0, 0.05))),
    ("top", Vector((0.001, -0.001, 1.0))),
    ("three_quarter_rear", Vector((-1.0, 1.2, 0.6))),
]

try:
    clear_scene()
    import_model(SOURCE)
    report["import_ok"] = True
    search = list(SEARCH) + [os.path.dirname(SOURCE)]
    index = build_texture_index(search)
    report["texture_index_size"] = len(index)
    report["repaired_images"], report["missing_images"] = repair_images(index)
    report["reconstructed_materials"] = reconstruct_materials(index)
    meshes, stats = mesh_stats()
    report.update(stats)
    report["material_detail"] = material_report()
    mats = report["material_detail"]
    report["material_completeness"] = (sum(1 for m in mats if m["has_basecolor_tex"]) / len(mats)) if mats else 0.0
    report["texture_sizes"] = sorted({f"{t['size'][0]}x{t['size'][1]}" for m in mats for t in m["textures"]})
    report["objects"] = [o.name for o in meshes][:200]
    if meshes:
        cam, center, radius = setup_render(meshes, stats)
        renders = []
        for name, d in VIEW_DIRS[:VIEWS]:
            look_at(cam, center, d, radius)
            p = os.path.join(OUT, f"view_{name}.png")
            bpy.context.scene.render.filepath = p
            bpy.ops.render.render(write_still=True)
            renders.append(os.path.basename(p))
        report["renders"] = renders
    else:
        report["warnings"].append("no mesh objects")
except Exception as exc:
    report["error"] = f"{exc}"
    report["traceback"] = traceback.format_exc()

with open(os.path.join(OUT, "inspect.json"), "w") as f:
    json.dump(report, f, indent=2, default=str)
print("ASSET2_INSPECT_DONE", report.get("import_ok"), report.get("triangles"), report.get("error", ""))
