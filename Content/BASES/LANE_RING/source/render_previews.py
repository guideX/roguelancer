"""Render review previews of the trade-lane ring.

    blender -b lane_ring.blend -P render_previews.py -- [view ...] [--fast]
Views: front threequarter side approach distance inlane  (default: all)
Writes PNGs to source/previews/.
Preview-only scene dressing (star field, sun, ship stand-in, corridor ribbons,
speed streaks) is created at render time and never saved into lane_ring.blend.
"""
import math
import os
import sys

import bpy
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "previews")
PROJECT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FAST = "--fast" in argv
VIEWS = [a for a in argv if not a.startswith("--")] or ["front", "threequarter", "side", "approach", "distance", "inlane"]
RING_SPACING = 1200.0   # matches the shipped lane configs
SHIP_LENGTH = 9.0       # in-game player ship length (world units)
CYAN = (0.28, 0.78, 1.0)

scene = bpy.context.scene
os.makedirs(OUT, exist_ok=True)


def setup_render():
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 24 if FAST else 96
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Punchy"
    scene.view_settings.exposure = 0.0
    # glare (bloom) in the compositor so emitters read like the in-game halos
    scene.render.use_compositing = True


def setup_world():
    w = scene.world or bpy.data.worlds.new("World")
    scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    coord = nt.nodes.new("ShaderNodeTexCoord")
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = 260.0
    vor.feature = "F1"
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (1, 1, 1, 1)
    ramp.color_ramp.elements[1].position = 0.035
    ramp.color_ramp.elements[1].color = (0, 0, 0, 1)
    # faint blue-violet nebula wash
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 1.6
    noise.inputs["Detail"].default_value = 6
    neb = nt.nodes.new("ShaderNodeValToRGB")
    neb.color_ramp.elements[0].position = 0.45
    neb.color_ramp.elements[0].color = (0.002, 0.003, 0.006, 1)
    neb.color_ramp.elements[1].position = 0.8
    neb.color_ramp.elements[1].color = (0.018, 0.022, 0.05, 1)
    add = nt.nodes.new("ShaderNodeMix")
    add.data_type = "RGBA"
    add.blend_type = "ADD"
    add.inputs["Factor"].default_value = 1.0
    nt.links.new(coord.outputs["Generated"], vor.inputs["Vector"])
    nt.links.new(vor.outputs["Distance"], ramp.inputs["Fac"])
    nt.links.new(coord.outputs["Generated"], noise.inputs["Vector"])
    nt.links.new(noise.outputs["Fac"], neb.inputs["Fac"])
    nt.links.new(neb.outputs["Color"], add.inputs[6])
    nt.links.new(ramp.outputs["Color"], add.inputs[7])
    nt.links.new(add.outputs[2], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 1.0
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])


def setup_lights():
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 4.5
    sun.color = (1.0, 0.95, 0.88)
    sun.angle = math.radians(0.6)
    o = bpy.data.objects.new("Sun", sun)
    scene.collection.objects.link(o)
    # key light from upper-right-front of the ring's front face (+Y side)
    o.rotation_euler = Vector((-0.75, -0.85, -0.55)).to_track_quat("-Z", "Y").to_euler()
    fill = bpy.data.lights.new("Fill", "SUN")
    fill.energy = 0.6
    fill.color = (0.45, 0.6, 1.0)
    f = bpy.data.objects.new("Fill", fill)
    scene.collection.objects.link(f)
    f.rotation_euler = Vector((0.8, 0.5, 0.4)).to_track_quat("-Z", "Y").to_euler()


def setup_glare():
    try:
        tree = bpy.data.node_groups.new("PreviewComp", "CompositorNodeTree")
        scene.compositing_node_group = tree
    except Exception:
        scene.use_nodes = True
        tree = scene.node_tree
        tree.nodes.clear()
    rl = tree.nodes.new("CompositorNodeRLayers")
    glare = tree.nodes.new("CompositorNodeGlare")
    for name, val in (("Type", "Bloom"), ("Quality", "High")):
        if name in glare.inputs:
            glare.inputs[name].default_value = val
    for name, val in (("Threshold", 1.0), ("Strength", 0.35), ("Size", 0.55)):
        if name in glare.inputs:
            glare.inputs[name].default_value = val
    try:
        out = tree.nodes.new("NodeGroupOutput")
        tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
        tree.links.new(rl.outputs["Image"], glare.inputs["Image"])
        tree.links.new(glare.outputs["Image"], out.inputs[0])
    except Exception:
        comp = tree.nodes.new("CompositorNodeComposite")
        tree.links.new(rl.outputs["Image"], glare.inputs["Image"])
        tree.links.new(glare.outputs["Image"], comp.inputs["Image"])


def preview_materials():
    """The game shades the hull with a Blinn-Phong model, not mirror metal, so
    previews use a low metallic value; otherwise black space renders the hull black."""
    for name in ("Hull", "HullDark", "Trim"):
        m = bpy.data.materials.get(name)
        if m and m.node_tree:
            b = m.node_tree.nodes.get("Principled BSDF")
            b.inputs["Metallic"].default_value = 0.25
            b.inputs["Roughness"].default_value = 0.45


def lod0_objects():
    return [o for o in bpy.data.collections["LOD0"].objects]


def show_only_lod0():
    for coll in bpy.data.collections:
        for o in coll.objects:
            vis = coll.name == "LOD0"
            o.hide_render = not vis


def instance_rings(count):
    """Linked duplicates of the LOD0 ring along the lane (-Y = away from camera)."""
    src = bpy.data.collections["LOD0"]
    made = []
    for i in range(1, count):
        inst = bpy.data.objects.new(f"RingInst{i}", None)
        inst.instance_type = "COLLECTION"
        inst.instance_collection = src
        inst.location = (0, -RING_SPACING * i, 0)
        scene.collection.objects.link(inst)
        made.append(inst)
    return made


def emissive_material(name, color, strength, texture=None, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*color, 1)
    em.inputs["Strength"].default_value = strength
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    add = nt.nodes.new("ShaderNodeAddShader")
    nt.links.new(em.outputs[0], add.inputs[0])
    nt.links.new(tr.outputs[0], add.inputs[1])
    if texture:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(texture, check_existing=True)
        mul = nt.nodes.new("ShaderNodeMath")
        mul.operation = "MULTIPLY"
        mul.inputs[1].default_value = strength * alpha
        nt.links.new(tex.outputs["Color"], mul.inputs[0])
        nt.links.new(mul.outputs[0], em.inputs["Strength"])
    nt.links.new(add.outputs[0], out.inputs["Surface"])
    m.blend_method = "BLEND" if hasattr(m, "blend_method") else None
    return m


def corridor(count, energy=1.0):
    """Two thin energy ribbons per lane leg (crossed quads), like the in-game effect."""
    tex = os.path.join(HERE, "..", "lane_streak.png")
    mat = emissive_material("CorridorRibbon", CYAN, 1.4 * energy, os.path.abspath(tex))
    for i in range(count - 1):
        for rot in (0.0, math.pi / 2):
            bpy.ops.mesh.primitive_plane_add(size=1)
            p = bpy.context.active_object
            p.name = f"Ribbon{i}_{rot}"
            p.scale = (14, RING_SPACING, 1)
            p.location = (0, -RING_SPACING * (i + 0.5), 0)
            p.rotation_euler = (0, rot, 0)
            p.data.materials.append(mat)
            # stretch the streak texture along the leg
            for loop in p.data.uv_layers.active.data:
                loop.uv = (loop.uv[1] * 3.0, loop.uv[0])


def speed_streaks(center_y, n=70, length=160.0, radius=(32.0, 110.0), energy=1.0):
    import random
    r = random.Random(4)
    mat = emissive_material("Streak", (0.55, 0.85, 1.0), 1.1 * energy)
    for i in range(n):
        a = r.uniform(0, 2 * math.pi)
        rad = r.uniform(*radius)
        y = center_y - r.uniform(-120, 600)
        bpy.ops.mesh.primitive_cylinder_add(vertices=4, radius=r.uniform(0.04, 0.1), depth=length * r.uniform(0.4, 1.0))
        c = bpy.context.active_object
        c.rotation_euler = (math.pi / 2, 0, 0)
        c.location = (rad * math.cos(a), y, rad * math.sin(a))
        c.data.materials.append(mat)


def add_ship(location, scale_to=SHIP_LENGTH, yaw=0.0):
    """Import the project's Eagle hull as a scale reference."""
    path = os.path.join(PROJECT, "Content", "SHIPS", "Eagle.fbx")
    try:  # the importer trips over a light in this file; skip lights
        import io_scene_fbx.import_fbx as imp
        if not getattr(imp, "_rl_patched", False):
            orig = imp.blen_read_light
            def safe(*a, **k):
                try:
                    return orig(*a, **k)
                except Exception:
                    return bpy.data.lights.new("L", "POINT")
            imp.blen_read_light = safe
            imp._rl_patched = True
    except Exception:
        pass
    before = set(bpy.data.objects)
    try:
        bpy.ops.import_scene.fbx(filepath=path)
    except Exception as e:
        print("ship import warning:", e)
    new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    if not new:
        bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=2.2, depth=scale_to)
        o = bpy.context.active_object
        o.rotation_euler = (math.pi / 2, 0, 0)
        o.location = location
        return o
    bpy.context.view_layer.update()
    mn = Vector((1e9,) * 3)
    mx = Vector((-1e9,) * 3)
    for o in new:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            mn = Vector(map(min, mn, w))
            mx = Vector(map(max, mx, w))
    k = scale_to / max(mx - mn)
    centre = (mn + mx) / 2
    tops = [o for o in bpy.data.objects if o not in before and o.parent is None]
    for o in tops:
        o.matrix_world = (Matrix.Translation(Vector(location)) @ Matrix.Rotation(yaw, 4, "Z")
                          @ Matrix.Scale(k, 4) @ Matrix.Translation(-centre) @ o.matrix_world)
    root = tops[0] if tops else new[0]
    # give it an engine glow so it reads in the dark
    mat = emissive_material("Engine", (1.0, 0.6, 0.3), 30.0)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.35, location=(location[0], location[1] + scale_to * 0.5, location[2]))
    bpy.context.active_object.data.materials.append(mat)
    return root


def camera(name, loc, look_at, lens=35.0):
    cam = bpy.data.cameras.new(name)
    cam.lens = lens
    cam.clip_start = 0.5
    cam.clip_end = 60000
    o = bpy.data.objects.new(name, cam)
    scene.collection.objects.link(o)
    o.location = loc
    d = Vector(look_at) - Vector(loc)
    o.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    scene.camera = o
    return o


def render(name):
    scene.render.filepath = os.path.join(OUT, f"{name}.png")
    bpy.ops.render.render(write_still=True)
    print("[preview] wrote", scene.render.filepath)


def reset_dressing(keep):
    for o in list(bpy.data.objects):
        if o.name not in keep:
            bpy.data.objects.remove(o, do_unlink=True)


def main():
    setup_render()
    setup_world()
    setup_lights()
    setup_glare()
    show_only_lod0()
    preview_materials()
    base = {o.name for o in bpy.data.objects}

    for v in VIEWS:
        reset_dressing(base)
        if v == "front":
            camera("Cam", (0, 760, 0), (0, 0, 0), lens=40)
        elif v == "threequarter":
            camera("Cam", (470, 520, 210), (0, 0, 0), lens=38)
        elif v == "side":
            camera("Cam", (760, 0, 70), (0, 0, 0), lens=40)
        elif v == "approach":
            add_ship((6, 318, -4))
            camera("Cam", (16, 350, 4), (0, 0, -4), lens=30)
        elif v == "distance":
            instance_rings(7)
            corridor(7, energy=0.6)
            camera("Cam", (330, 900, 170), (0, -2600, 0), lens=42)
        elif v == "inlane":
            instance_rings(8)
            corridor(8, energy=1.0)
            speed_streaks(-150)
            add_ship((0, -170, -2))
            camera("Cam", (0, -150, 4), (0, -2000, -6), lens=24)
        render(v)


main()
