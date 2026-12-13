"""Roguelancer ASSET2 - convert one source model into a MonoGame-ready FBX + textures.

Run with embedded-script execution disabled:
  blender --background --factory-startup --disable-autoexec --python blender_convert.py -- --spec <spec.json>

spec.json fields (see asset_specs.json):
  id, source, out, search[]        identity / paths
  include, exclude                 optional regex on object names (component extraction)
  pick_index                       keep only the Nth (name-sorted) remaining mesh object
  rotate_deg [x,y,z]               rotation applied before normalisation so that, in
                                   Blender space, nose/front = +Y and up = +Z
  target_size, size_axis           rescale so the bbox along size_axis ("max","x","y","z") equals target_size (metres)
  pivot                            "center" (ships, stations) or "floor" (interior props / modular pieces)
  max_tris                         decimate (collapse) when the joined mesh exceeds this
  tex_size                         max texture edge in the runtime package
  emissive_to_diffuse              composite emissive maps onto the diffuse texture (BasicEffect has no emissive map)
  axis                             "yup" (default, FBX forward -Z / up Y) or "zup" (Blender axes written unchanged)
  texture_override                 {material: {"base": file, "emission": file}} files relative to search[0]
  bake                             "none" | "diffuse": Cycles-bake procedural/unsupported materials to one texture
  flat_color                       fallback RGB when a material has no image texture

Writes into <out>:
  <id>.fbx, textures/*.png         runtime package (MonoGame FbxImporter/ModelProcessor input)
  <id>_source.blend                full-quality intermediate after repair, before decimation
  <id>_converted.blend             converted scene
  convert.json                     stats, options, tool version, output hashes
  view_*.png                       previews of the converted result
"""
import bpy
import bmesh
import hashlib
import json
import math
import os
import re
import sys
import traceback

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector, Matrix, Euler  # noqa: E402
import asset2_common  # noqa: E402
from asset2_common import clear_scene, import_model, build_texture_index, repair_images, reconstruct_materials  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SPEC = json.load(open(argv[argv.index("--spec") + 1]))
OUT = SPEC["out"]
os.makedirs(os.path.join(OUT, "textures"), exist_ok=True)
rep = {"id": SPEC["id"], "spec": SPEC, "blender": bpy.app.version_string, "ok": False, "warnings": [], "steps": []}
asset2_common.report = rep


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for c in iter(lambda: f.read(1 << 22), b""):
            h.update(c)
    return h.hexdigest()


def mesh_objects():
    return [o for o in bpy.context.scene.objects if o.type == "MESH" and not o.get("asset2_source_part")]


def select_only(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    if objs:
        bpy.context.view_layer.objects.active = objs[0]


def apply_texture_overrides():
    """spec texture_override: {material: {"base": file, "emission": file}} relative to the first search dir."""
    ov = SPEC.get("texture_override") or {}
    root = (SPEC.get("search") or [os.path.dirname(SPEC["source"])])[0]
    for mname, maps in ov.items():
        m = bpy.data.materials.get(mname)
        if m is None:
            rep["warnings"].append(f"texture_override: material {mname} not found")
            continue
        m.use_nodes = True
        nt = m.node_tree
        bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is None:
            continue
        for key, sock in (("base", "Base Color"), ("emission", "Emission Color")):
            if key in maps:
                n = nt.nodes.new("ShaderNodeTexImage")
                n.image = bpy.data.images.load(os.path.join(root, maps[key]), check_existing=True)
                for l in list(bsdf.inputs[sock].links):
                    nt.links.remove(l)
                nt.links.new(n.outputs["Color"], bsdf.inputs[sock])
        rep["steps"].append(f"texture override {mname}: {maps}")


def filter_objects():
    inc = SPEC.get("include")
    exc = SPEC.get("exclude")
    removed = 0
    # freeze world transforms first: removing a parent would otherwise drop its transform from
    # every child (the corridor kit's door leaf jumped out of its frame this way)
    bpy.context.view_layer.update()
    worlds = {o.name: o.matrix_world.copy() for o in bpy.context.scene.objects}
    unparented = 0
    for o in bpy.context.scene.objects:
        if o.parent is not None:
            o.parent = None
            o.matrix_world = worlds[o.name]
            unparented += 1
    # source-data fixes: {"object name": [dx, dy, dz]} in source units, recorded in the report
    moved = []
    for name, delta in (SPEC.get("object_translate") or {}).items():
        o = bpy.context.scene.objects.get(name)
        if o is None:
            rep["warnings"].append(f"object_translate: '{name}' not found")
            continue
        o.animation_data_clear()
        o.location = (o.location[0] + delta[0], o.location[1] + delta[1], o.location[2] + delta[2])
        moved.append(f"{name} += {delta}")
    if moved:
        rep["steps"].append("object_translate: " + "; ".join(moved))
    bpy.context.view_layer.update()
    for o in list(bpy.context.scene.objects):
        if o.type != "MESH":
            continue
        keep = True
        if inc and not re.search(inc, o.name):
            keep = False
        if exc and re.search(exc, o.name):
            keep = False
        if not keep:
            bpy.data.objects.remove(o, do_unlink=True)
            removed += 1
    pick = SPEC.get("pick_index")
    if pick is not None:
        meshes = sorted((o for o in bpy.context.scene.objects if o.type == "MESH"), key=lambda o: o.name)
        for i, o in enumerate(meshes):
            if i != pick:
                bpy.data.objects.remove(o, do_unlink=True)
                removed += 1
    if not any(o.type == "MESH" for o in bpy.context.scene.objects):
        raise RuntimeError("no mesh objects left after include/exclude/pick filter")
    rep["steps"].append(f"object filter removed {removed} (unparented {unparented}, world transforms kept)")


def realize_all():
    """Bake modifiers / geometry nodes of every mesh into static data BEFORE any object is
    deleted: node trees (scatter, Object Info) may reference objects the filter removes."""
    objs = mesh_objects()
    # make instances/linked data real and apply modifiers (procedural geometry is baked into mesh here)
    for o in objs:
        o.hide_set(False)
        o.hide_viewport = False
    select_only(objs)
    try:
        bpy.ops.object.make_single_user(object=True, obdata=True, material=False)
    except Exception:
        pass
    deps = bpy.context.evaluated_depsgraph_get()
    for o in objs:
        ev = o.evaluated_get(deps)
        me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=deps)
        o.modifiers.clear()
        old = o.data
        o.data = me
        if old.users == 0:
            bpy.data.meshes.remove(old)
    rep["steps"].append(f"realized {len(objs)} mesh objects")


def join_all():
    """Merge every remaining mesh (world transforms applied) into ONE new object in a clean
    scene using bmesh only. Avoids bpy.ops join/remove, which crash on some node-heavy files."""
    objs = mesh_objects()
    mats, mat_index = [], {}
    bm = bmesh.new()
    for o in objs:
        me = o.data
        remap = []
        for slot_mat in (s.material for s in o.material_slots) if o.material_slots else [None]:
            key = slot_mat.name if slot_mat else "__none__"
            if key not in mat_index:
                mat_index[key] = len(mats)
                mats.append(slot_mat)
            remap.append(mat_index[key])
        tmp = me.copy()
        # one UV channel named UVMap on every part: BasicEffect needs TEXCOORD0 on all geometry
        # that shares a textured material, and bmesh keeps differently named layers apart
        active = tmp.uv_layers.active
        for l in list(tmp.uv_layers):
            if l != active:
                tmp.uv_layers.remove(l)
        if not tmp.uv_layers:
            tmp.uv_layers.new(name="UVMap")
        tmp.uv_layers[0].name = "UVMap"
        tmp.transform(o.matrix_world)
        if o.matrix_world.is_negative:
            tmp.flip_normals()
        for p in tmp.polygons:
            p.material_index = remap[p.material_index] if p.material_index < len(remap) else remap[0]
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    mesh = bpy.data.meshes.new(SPEC["id"])
    bm.to_mesh(mesh)
    bm.free()
    for m in mats:
        mesh.materials.append(m)
    # keep the originals (deleting them is what crashes) but take them out of render/export
    for o in objs:
        o.hide_render = True
        o.hide_set(True)
        o["asset2_source_part"] = True
    obj = bpy.data.objects.new(SPEC["id"], mesh)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    rep["steps"].append(f"joined {len(objs)} mesh objects (bmesh) into clean scene, {len(mats)} materials")
    return obj


def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def clean_geometry(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    before = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    degenerate = [f for f in bm.faces if f.calc_area() <= 1e-12]
    bmesh.ops.delete(bm, geom=degenerate, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    rep["steps"].append(f"clean: verts {before}->{len(obj.data.vertices)}, removed {len(degenerate)} degenerate faces, {len(loose)} loose verts")


def orient_and_scale(obj):
    rot = SPEC.get("rotate_deg", [0, 0, 0])
    if any(rot):
        obj.matrix_world = Euler([math.radians(a) for a in rot], "XYZ").to_matrix().to_4x4() @ obj.matrix_world
        select_only([obj])
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    co = [v.co for v in obj.data.vertices]
    mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
    mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
    dims = mx - mn
    rep["source_dimensions_after_rotation"] = list(dims)
    axis = SPEC.get("size_axis", "max")
    cur = max(dims) if axis == "max" else dims["xyz".index(axis)]
    target = SPEC.get("target_size")
    s = (target / cur) if (target and cur > 0) else 1.0
    pivot = SPEC.get("pivot", "center")
    c = (mn + mx) / 2
    if pivot == "floor":
        c.z = mn.z
    obj.data.transform(Matrix.Translation(-c))
    obj.data.transform(Matrix.Scale(s, 4))
    obj.data.update()
    rep["applied_scale"] = s
    rep["dimensions_m"] = list(dims * s)
    rep["steps"].append(f"oriented {rot}, scaled x{s:.5f} ({axis} -> {target}), pivot {pivot}")


def decimate(obj):
    mx = SPEC.get("max_tris")
    t = tri_count(obj)
    rep["source_triangles"] = t
    if mx and t > mx:
        mod = obj.modifiers.new("dec", "DECIMATE")
        mod.ratio = max(mx / t, 0.002)
        mod.use_collapse_triangulate = True
        select_only([obj])
        bpy.ops.object.modifier_apply(modifier=mod.name)
        rep["steps"].append(f"decimated {t} -> {tri_count(obj)} tris")
    mod = obj.modifiers.new("tri", "TRIANGULATE")
    select_only([obj])
    bpy.ops.object.modifier_apply(modifier=mod.name)
    # final pass: zero-area triangles and orphan vertices survive as unmatched positions in the
    # FbxImporter output, which shifts MonoGame's vertex buffer by 12 bytes and corrupts the XNB
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    # Assimp's FindDegenerates/JoinIdenticalVertices work with an epsilon relative to the model
    # extent; triangles with an edge below it collapse into line primitives that carry no normals,
    # and MonoGame then writes a vertex buffer whose size disagrees with its declaration.
    # Opt-in per spec ("sliver_clean": true); off by default so existing conversions reproduce.
    extent = max(obj.dimensions) or 1.0
    eps = max(extent * 1e-4, 1e-6) if SPEC.get("sliver_clean") else 0.0
    merged = len(bm.verts)
    if eps:
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=eps * 0.1)
    merged -= len(bm.verts)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-7, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    zero = [f for f in bm.faces if f.calc_area() <= 1e-14 or (eps and min(e.calc_length() for e in f.edges) < eps)]
    bmesh.ops.delete(bm, geom=zero, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    loose_e = [e for e in bm.edges if not e.link_faces]
    bmesh.ops.delete(bm, geom=loose_e, context="EDGES")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    rep["steps"].append(f"post-triangulate clean: merged {merged} verts within {eps * 0.1:.2g} m, {len(zero)} degenerate/sliver faces (edge < {eps:.2g} m), {len(loose)} orphan verts, {len(loose_e)} wire edges removed")
    rep["triangles"] = len(obj.data.polygons)
    rep["vertices"] = len(obj.data.vertices)


def prune_materials(obj):
    """Drop material slots that no face uses (unused source slots, or parts emptied by decimation).
    An empty slot becomes an empty ModelMeshPart, which MonoGame writes but cannot read back."""
    me = obj.data
    used = sorted({p.material_index for p in me.polygons})
    if len(used) == len(me.materials):
        return
    keep = [me.materials[i] for i in used if i < len(me.materials)]
    remap = {old: new for new, old in enumerate(used)}
    idx = [remap.get(p.material_index, 0) for p in me.polygons]
    me.materials.clear()
    for m in keep:
        me.materials.append(m)
    me.polygons.foreach_set("material_index", idx)
    me.update()
    rep["steps"].append(f"pruned unused material slots -> {len(keep)} materials")


def upstream_image(socket, depth=0):
    """Find the first image texture feeding a socket, walking through mix/separate/normal nodes."""
    if depth > 8 or not socket.is_linked:
        return None
    node = socket.links[0].from_node
    if node.type == "TEX_IMAGE" and node.image:
        return node.image
    for inp in node.inputs:
        if inp.is_linked:
            img = upstream_image(inp, depth + 1)
            if img:
                return img
    return None


def image_pixels(img, size):
    """Return a resized float RGBA copy of an image as a new datablock (source left untouched)."""
    cp = img.copy()
    cp.name = img.name + "_asset2"
    try:
        if cp.size[0] == 0:
            cp.reload()
        w, h = cp.size
        if w == 0 or h == 0:
            return None
        if max(w, h) > size:
            f = size / max(w, h)
            cp.scale(max(1, int(w * f)), max(1, int(h * f)))
        return cp
    except Exception as exc:
        rep["warnings"].append(f"image {img.name}: {exc}")
        return None


def composite_emission(base, emis):
    import numpy as np
    if emis.size[:] != base.size[:]:
        emis.scale(base.size[0], base.size[1])
    b = np.empty(base.size[0] * base.size[1] * 4, dtype=np.float32)
    e = np.empty_like(b)
    base.pixels.foreach_get(b)
    emis.pixels.foreach_get(e)
    b = np.maximum(b, e)
    b[3::4] = 1.0
    base.pixels.foreach_set(b)


def bake_diffuse(obj, size):
    """Cycles-bake the diffuse colour of every material into one atlas (for procedural materials)."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 1
    scene.cycles.device = "CPU"
    me = obj.data
    if not me.uv_layers:
        select_only([obj])
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.003)
        bpy.ops.object.mode_set(mode="OBJECT")
    else:
        # one atlas over all materials needs non-overlapping UVs
        uv = me.uv_layers.new(name="bake")
        me.uv_layers.active = uv
        select_only([obj])
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.003)
        bpy.ops.object.mode_set(mode="OBJECT")
    img = bpy.data.images.new(SPEC["id"] + "_bake", size, size)
    for slot in obj.material_slots:
        m = slot.material
        if not m:
            continue
        m.use_nodes = True
        n = m.node_tree.nodes.new("ShaderNodeTexImage")
        n.image = img
        m.node_tree.nodes.active = n
    select_only([obj])
    bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, margin=4, use_clear=True)
    # keep only the bake UV layer so the exporter writes the atlas UVs
    for l in list(me.uv_layers):
        if l != me.uv_layers.active:
            me.uv_layers.remove(l)
    mat = bpy.data.materials.new(SPEC["id"] + "_baked")
    mat.use_nodes = True
    me.materials.clear()
    me.materials.append(mat)
    for p in me.polygons:
        p.material_index = 0
    rep["steps"].append(f"baked diffuse atlas {size}x{size}")
    return {mat.name: img}


def build_runtime_materials(obj):
    size = SPEC.get("tex_size", 1024)
    out_tex = {}
    if SPEC.get("bake") == "diffuse":
        out_tex = bake_diffuse(obj, size)
    else:
        for slot in obj.material_slots:
            m = slot.material
            if not m or m.name in out_tex:
                continue
            img = None
            emis = None
            if m.use_nodes:
                bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if bsdf:
                    img = upstream_image(bsdf.inputs["Base Color"])
                    if SPEC.get("emissive_to_diffuse", True):
                        emis = upstream_image(bsdf.inputs["Emission Color"])
                if img is None:
                    img = next((n.image for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image and "normal" not in n.image.name.lower()), None)
            rt = image_pixels(img, size) if img else None
            if rt is not None and emis is not None:
                e = image_pixels(emis, size)
                if e is not None:
                    composite_emission(rt, e)
                    rep["steps"].append(f"emissive composited into {m.name}")
            out_tex[m.name] = rt
    tex_files = {}
    for mname, img in out_tex.items():
        m = bpy.data.materials.get(mname)
        color = None
        if m and m.use_nodes:
            bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf:
                color = list(bsdf.inputs["Base Color"].default_value)[:3]
        if color is None and m:
            color = list(m.diffuse_color)[:3]
        if SPEC.get("flat_color") and img is None:
            color = SPEC["flat_color"]
        # rebuild a minimal material: one diffuse texture (or a flat colour) for BasicEffect
        safe = re.sub(r"[^A-Za-z0-9_]+", "_", mname)[:48] or "mat"
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        outn = nt.nodes.new("ShaderNodeOutputMaterial")
        nt.links.new(bsdf.outputs[0], outn.inputs[0])
        if img is not None:
            fn = f"{SPEC['id']}_{safe}.png"
            path = os.path.join(OUT, "textures", fn)
            img.filepath_raw = path
            img.file_format = "PNG"
            img.save()
            tn = nt.nodes.new("ShaderNodeTexImage")
            tn.image = img
            nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
            tex_files[mname] = {"file": "textures/" + fn, "size": list(img.size)}
        else:
            c = color or [0.6, 0.6, 0.62]
            bsdf.inputs["Base Color"].default_value = (c[0], c[1], c[2], 1.0)
            m.diffuse_color = (c[0], c[1], c[2], 1.0)
            tex_files[mname] = {"file": None, "flat_color": c}
    rep["materials"] = tex_files
    rep["material_completeness"] = (sum(1 for v in tex_files.values() if v["file"]) / len(tex_files)) if tex_files else 0


def bounds(obj):
    co = [v.co for v in obj.data.vertices]
    mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
    mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
    center = (mn + mx) / 2
    radius = max((c - center).length for c in co)
    return {"min": list(mn), "max": list(mx), "sphere_center": list(center), "sphere_radius": radius}


def normalize_normals(obj):
    """Replace imported custom split normals with angle-based smoothing.
    Source custom normals can contain zero-length vectors; Assimp then drops the normal channel
    for that sub-mesh and MonoGame writes a misaligned vertex buffer (unreadable XNB)."""
    me = obj.data
    had = me.has_custom_normals
    if had:
        select_only([obj])
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    angle = math.radians(SPEC.get("smooth_angle", 35))
    try:
        select_only([obj])
        bpy.ops.object.shade_auto_smooth(angle=angle)
        mod = obj.modifiers[-1] if obj.modifiers else None
        if mod is not None:
            bpy.ops.object.modifier_apply(modifier=mod.name)
    except Exception as exc:
        rep["warnings"].append(f"auto smooth: {exc}")
        for p in me.polygons:
            p.use_smooth = False
    rep["steps"].append(f"normals: custom cleared={had}, smooth by angle {math.degrees(angle):.0f} deg")


def export(obj):
    select_only([obj])
    fbx = os.path.join(OUT, SPEC["id"] + ".fbx")
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", global_scale=1.0,
                             axis_forward=("Y" if SPEC.get("axis") == "zup" else "-Z"), axis_up=("Z" if SPEC.get("axis") == "zup" else "Y"),
                             bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="RELATIVE", embed_textures=False)
    return fbx


def render_previews(obj):
    sys.argv = [sys.argv[0]]
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    sh = scene.display.shading
    sh.light = "STUDIO"
    sh.color_type = "TEXTURE"
    sh.show_cavity = True
    scene.render.resolution_x = scene.render.resolution_y = 512
    if scene.world is None:
        scene.world = bpy.data.worlds.new("w")
    scene.world.color = (0.16, 0.17, 0.19)
    b = bounds(obj)
    center = Vector(b["sphere_center"])
    r = b["sphere_radius"]
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.clip_start = r * 0.01
    cam.data.clip_end = r * 100
    dist = r / math.sin(math.atan(18 / cam.data.lens)) * 1.05
    # named in game terms: nose = +Y, up = +Z
    views = {"three_quarter": Vector((1.0, 1.2, 0.7)), "front": Vector((0, 1, 0.05)), "side": Vector((1, 0, 0.05)),
             "rear": Vector((0, -1, 0.05)), "three_quarter_rear": Vector((-1.0, -1.2, 0.6))}
    files = []
    for name, d in views.items():
        cam.location = center + d.normalized() * dist
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(OUT, f"view_{name}.png")
        bpy.ops.render.render(write_still=True)
        files.append(f"view_{name}.png")
    # top view with image-up = +Y (nose up)
    cam.location = center + Vector((0, 0, dist))
    cam.rotation_euler = (0, 0, 0)
    scene.render.filepath = os.path.join(OUT, "view_top.png")
    bpy.ops.render.render(write_still=True)
    files.append("view_top.png")
    bpy.data.objects.remove(cam, do_unlink=True)
    rep["renders"] = files


try:
    print("ASSET2_STEP", 'clear_scene()', flush=True)
    clear_scene()
    print("ASSET2_STEP", 'import_model(SPEC["source"])', flush=True)
    import_model(SPEC["source"])
    print("ASSET2_STEP", 'index = build_texture_index(SPEC.get("se', flush=True)
    index = build_texture_index(SPEC.get("search", []) + [os.path.dirname(SPEC["source"])])
    rep["repaired_images"], rep["missing_images"] = repair_images(index)
    if SPEC.get("reconstruct", True):
        rep["reconstructed_materials"] = reconstruct_materials(index)
    print("ASSET2_STEP", 'apply_texture_overrides()', flush=True)
    apply_texture_overrides()
    print("ASSET2_STEP", 'realize_all()', flush=True)
    realize_all()
    print("ASSET2_STEP", 'filter_objects()', flush=True)
    filter_objects()
    print("ASSET2_STEP", 'obj = join_all()', flush=True)
    obj = join_all()
    print("ASSET2_STEP", 'clean_geometry(obj)', flush=True)
    clean_geometry(obj)
    print("ASSET2_STEP", 'orient_and_scale(obj)', flush=True)
    orient_and_scale(obj)
    print("ASSET2_STEP", 'bpy.ops.wm.save_as_mainfile(filepath=os.', flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, SPEC["id"] + "_source.blend"), compress=True)
    print("ASSET2_STEP", 'decimate(obj)', flush=True)
    decimate(obj)
    print("ASSET2_STEP", 'prune_materials(obj)', flush=True)
    prune_materials(obj)
    print("ASSET2_STEP", 'build_runtime_materials(obj)', flush=True)
    build_runtime_materials(obj)
    rep["bounds"] = bounds(obj)
    print("ASSET2_STEP", 'normalize_normals(obj)', flush=True)
    normalize_normals(obj)
    print("ASSET2_STEP", 'fbx = export(obj)', flush=True)
    fbx = export(obj)
    print("ASSET2_STEP", 'bpy.ops.wm.save_as_mainfile(filepath=os.', flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, SPEC["id"] + "_converted.blend"), compress=True)
    print("ASSET2_STEP", 'render_previews(obj)', flush=True)
    render_previews(obj)
    print("ASSET2_STEP", 'outputs = {}', flush=True)
    outputs = {}
    for root, _d, files in os.walk(OUT):
        for f in files:
            if f.endswith((".fbx", ".png")) and not f.startswith("view_"):
                p = os.path.join(root, f)
                outputs[os.path.relpath(p, OUT).replace("\\", "/")] = {"bytes": os.path.getsize(p), "sha256": sha256(p)}
    rep["outputs"] = outputs
    rep["runtime_bytes"] = sum(v["bytes"] for v in outputs.values())
    rep["source_sha256"] = sha256(SPEC["source"])
    rep["source_bytes"] = os.path.getsize(SPEC["source"])
    rep["ok"] = True
except Exception as exc:
    rep["error"] = str(exc)
    rep["traceback"] = traceback.format_exc()

json.dump(rep, open(os.path.join(OUT, "convert.json"), "w"), indent=2, default=str)
print("ASSET2_CONVERT_DONE", rep["ok"], rep.get("triangles"), rep.get("error", ""))
