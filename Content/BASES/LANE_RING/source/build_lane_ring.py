"""RogueLancer trade-lane ring - reproducible Blender build script.

Usage (headless):
    blender -b --factory-startup -P build_lane_ring.py
Produces:
    source/lane_ring.blend               editable source (one collection per LOD + collision)
    ../lane_ring_lod0.fbx / lod1 / lod2  game exports (MonoGame FbxImporter)
    source/lane_ring_collision.fbx       low-poly collision hull

Conventions
-----------
* Authored in game world units at the shipped ring_scale of 5 (1 Blender unit
  = 1 world unit). MonoGame's FbxImporter uses raw vertex units, so the FBX is
  written 1:1 and TradeLaneRenderer scales by ring_scale / 5.
* The lane axis is Blender +Y (ring stands upright, Blender +Z is "up").
  Exported with up=Y / forward=-Z, so the lane axis becomes model +Z, which is
  what TradelaneRing.CreateOrientationMatrix maps onto the lane direction.
* Objects (= ModelMesh names in game):
    LaneRing_Structure   opaque hull (materials Hull / HullDark / Trim)
    LaneRing_EmitStatic  steady cyan emitters (pylon slots, field nozzles)
    LaneRing_EmitChase   inner channel light dashes; UV.x = angle/360 for the
                         shader-driven chase sequence
    LaneRing_Beacon      warm nav beacons (blink in shader)
* Vertex colour (Col) carries baked ambient occlusion for the hull.

The design is original to RogueLancer: a 16-segment faceted hoop with four
diagonal pylon housings, a top control module, a keel strut, layered face
plating and a recessed emitter channel on the inner face.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
CONTENT_DIR = os.path.abspath(os.path.join(HERE, ".."))
EXPORT_SCALE = 1.0  # MonoGame reads raw vertex units; ring_scale/5 is applied in code
BAKE_AO = "--no-bake" not in sys.argv

# ---------------------------------------------------------------- dimensions
R_IN = 96.0        # clear opening radius (inner hull face)
R_OUT = 126.0      # outer hull face
DEPTH = 34.0       # hoop half-depth along the lane axis
SEGMENTS = 16
GAP_DEG = 1.4      # visible joint between segments
PYLON_ANGLES = [45, 135, 225, 315]
TOP_ANGLE = 90
KEEL_ANGLE = 270

UV_TILE = 72.0     # world units per texture repeat


# ---------------------------------------------------------------- helpers
def polar(r, y, a_deg):
    a = math.radians(a_deg)
    return Vector((r * math.cos(a), y, r * math.sin(a)))


class Builder:
    """Accumulates geometry into one bmesh with material indices."""

    def __init__(self, name, materials):
        self.name = name
        self.bm = bmesh.new()
        self.materials = materials

    def mat(self, name):
        return self.materials.index(name)

    def quad(self, vs, mi):
        f = self.bm.faces.new(vs)
        f.material_index = mi
        return f

    def arc_box(self, r0, r1, y0, y1, a0, a1, steps, mat, caps=True, faces=("in", "out", "front", "back")):
        """Curved box between radii r0..r1, axial y0..y1, angles a0..a1 (deg)."""
        mi = self.mat(mat)
        rings = []
        for i in range(steps + 1):
            a = a0 + (a1 - a0) * i / steps
            rings.append([self.bm.verts.new(polar(r, y, a)) for (r, y) in ((r0, y0), (r1, y0), (r1, y1), (r0, y1))])
        for i in range(steps):
            A, B = rings[i], rings[i + 1]
            if "back" in faces:
                self.quad([A[0], A[1], B[1], B[0]], mi)   # y0 face
            if "out" in faces:
                self.quad([A[1], A[2], B[2], B[1]], mi)   # outer
            if "front" in faces:
                self.quad([A[2], A[3], B[3], B[2]], mi)   # y1 face
            if "in" in faces:
                self.quad([A[3], A[0], B[0], B[3]], mi)   # inner
        if caps:
            self.quad(list(reversed(rings[0])), mi)
            self.quad(rings[-1], mi)

    def tapered_block(self, a_deg, r0, r1, half_w0, half_w1, half_d0, half_d1, mat, y_center=0.0):
        """Block in a radial frame at angle a: inner end (r0) is half_w0 x half_d0,
        outer end (r1) is half_w1 x half_d1 (w = tangential, d = axial)."""
        mi = self.mat(mat)
        a = math.radians(a_deg)
        u = Vector((math.cos(a), 0, math.sin(a)))
        t = Vector((-math.sin(a), 0, math.cos(a)))
        v = Vector((0, 1, 0))
        c = Vector((0, y_center, 0))
        def ring(r, hw, hd):
            return [self.bm.verts.new(c + u * r + t * sx * hw + v * sy * hd)
                    for (sx, sy) in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        A = ring(r0, half_w0, half_d0)
        B = ring(r1, half_w1, half_d1)
        for i in range(4):
            j = (i + 1) % 4
            self.quad([A[i], A[j], B[j], B[i]], mi)
        self.quad(list(reversed(A)), mi)
        self.quad(B, mi)

    def local_box(self, a_deg, r, y, dr, dy, dt, mat, tilt=0.0):
        """Axis-aligned box in the ring-local frame (radial, axial, tangential)."""
        mi = self.mat(mat)
        a = math.radians(a_deg)
        u = Vector((math.cos(a), 0, math.sin(a)))
        t = Vector((-math.sin(a), 0, math.cos(a)))
        v = Vector((0, 1, 0))
        c = u * r + v * y
        vs = []
        for sz in (-1, 1):
            for sy in (-1, 1):
                for sx in (-1, 1):
                    vs.append(self.bm.verts.new(c + u * sx * dr / 2 + v * sy * dy / 2 + t * sz * dt / 2))
        idx = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        for f in idx:
            self.quad([vs[i] for i in f], mi)

    def cylinder(self, start, end, radius, segs, mat, cap=True):
        mi = self.mat(mat)
        d = end - start
        L = d.length
        z = d.normalized()
        x = z.orthogonal().normalized()
        y = z.cross(x)
        rings = []
        for p in (start, end):
            rings.append([self.bm.verts.new(p + (x * math.cos(2 * math.pi * k / segs) + y * math.sin(2 * math.pi * k / segs)) * radius)
                          for k in range(segs)])
        for k in range(segs):
            k2 = (k + 1) % segs
            self.quad([rings[0][k], rings[0][k2], rings[1][k2], rings[1][k]], mi)
        if cap:
            self.quad(list(reversed(rings[0])), mi)
            self.quad(rings[1], mi)

    def torus_arc(self, R, y, minor, a0, a1, steps, segs, mat):
        """Pipe following the ring circumference."""
        mi = self.mat(mat)
        rings = []
        for i in range(steps + 1):
            a = math.radians(a0 + (a1 - a0) * i / steps)
            u = Vector((math.cos(a), 0, math.sin(a)))
            v = Vector((0, 1, 0))
            c = u * R + v * y
            rings.append([self.bm.verts.new(c + (u * math.cos(2 * math.pi * k / segs) + v * math.sin(2 * math.pi * k / segs)) * minor)
                          for k in range(segs)])
        for i in range(steps):
            for k in range(segs):
                k2 = (k + 1) % segs
                self.quad([rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]], mi)
        self.quad(list(reversed(rings[0])), mi)
        self.quad(rings[-1], mi)

    def finish(self, collection, uv_mode="ring"):
        bm = self.bm
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new(self.name)
        bm.to_mesh(me)
        bm.free()
        obj = bpy.data.objects.new(self.name, me)
        collection.objects.link(obj)
        for m in self.materials:
            me.materials.append(bpy.data.materials[m])
        apply_uvs(me, uv_mode)
        return obj


def apply_uvs(me, mode):
    """Ring-local box mapping so panels follow the curvature without stretching.
    mode 'angle' writes U = angle/360, V = axial (for the chase shader)."""
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        c = poly.center
        ang = math.atan2(c.z, c.x)
        radial = Vector((math.cos(ang), 0, math.sin(ang)))
        tangent = Vector((-math.sin(ang), 0, math.cos(ang)))
        n = poly.normal
        dr, dy, dt = abs(n.dot(radial)), abs(n.y), abs(n.dot(tangent))
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co
            a = math.atan2(p.z, p.x)
            r = math.hypot(p.x, p.z)
            if mode == "angle":
                u = ((math.degrees(a) % 360.0) / 360.0)
                v = (p.y + 5.0) / 10.0
            else:
                # unwrap angle relative to the face centre to avoid the seam jump
                da = (a - ang + math.pi) % (2 * math.pi) - math.pi
                s = (ang + da) * max(r, 1.0)
                if dr >= dy and dr >= dt:
                    u, v = s, p.y
                elif dy >= dt:
                    u, v = s, r
                else:
                    u, v = r, p.y
                u /= UV_TILE
                v /= UV_TILE
            uv.data[li].uv = (u, v)


# ---------------------------------------------------------------- materials
def make_materials():
    def principled(name, color, metallic, rough, emission=None, strength=0.0):
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        b = nt.nodes.get("Principled BSDF")
        b.inputs["Base Color"].default_value = (*color, 1)
        b.inputs["Metallic"].default_value = metallic
        b.inputs["Roughness"].default_value = rough
        if emission:
            b.inputs["Emission Color"].default_value = (*emission, 1)
            b.inputs["Emission Strength"].default_value = strength
        return m, nt, b

    tex_path = os.path.join(CONTENT_DIR, "lane_ring_panels.png")
    img = bpy.data.images.load(tex_path, check_existing=True)

    for name, col, met, rough in (("Hull", (0.56, 0.58, 0.62), 0.75, 0.42),
                                  ("HullDark", (0.20, 0.22, 0.25), 0.6, 0.55),
                                  ("Trim", (0.62, 0.45, 0.16), 0.35, 0.5)):
        m, nt, b = principled(name, col, met, rough)
        # Preview shading only: panel texture x base colour x baked AO.
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        attr = nt.nodes.new("ShaderNodeVertexColor")
        attr.layer_name = "Col"
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs[6].default_value = (*col, 1)
        nt.links.new(tex.outputs["Color"], mix.inputs[7])
        mix2 = nt.nodes.new("ShaderNodeMix")
        mix2.data_type = "RGBA"
        mix2.blend_type = "MULTIPLY"
        mix2.inputs["Factor"].default_value = 1.0
        nt.links.new(mix.outputs[2], mix2.inputs[6])
        nt.links.new(attr.outputs["Color"], mix2.inputs[7])
        tint = nt.nodes.new("ShaderNodeMix")
        tint.data_type = "RGBA"
        tint.inputs["Factor"].default_value = 0.0
        nt.links.new(mix2.outputs[2], b.inputs["Base Color"])
        m["rl_base_color"] = col
    principled("Emit", (0.05, 0.12, 0.16), 0.0, 0.3, (0.28, 0.78, 1.0), 9.0)
    principled("Beacon", (0.2, 0.1, 0.05), 0.0, 0.3, (1.0, 0.55, 0.25), 25.0)
    m, nt, b = principled("Collision", (1, 0, 1), 0, 1)


STRUCT_MATS = ["Hull", "HullDark", "Trim"]


# ---------------------------------------------------------------- the ring
def build_lod(level, coll):
    """level 0 = hero, 1 = mid, 2 = far."""
    rnd = random.Random(1337)
    steps = {0: 6, 1: 3, 2: 2}[level]
    S = Builder(f"LaneRing_Structure_LOD{level}", STRUCT_MATS)
    E = Builder(f"LaneRing_EmitStatic_LOD{level}", ["Emit"])
    C = Builder(f"LaneRing_EmitChase_LOD{level}", ["Emit"])
    B = Builder(f"LaneRing_Beacon_LOD{level}", ["Beacon"])

    seg_span = 360.0 / SEGMENTS
    special = set(PYLON_ANGLES + [TOP_ANGLE, KEEL_ANGLE])

    for i in range(SEGMENTS):
        a0 = i * seg_span + GAP_DEG / 2
        a1 = (i + 1) * seg_span - GAP_DEG / 2
        am = (a0 + a1) / 2
        # --- hoop body, built as a channel section: inner lips + channel floor + outer shell
        S.arc_box(R_IN, R_IN + 8, DEPTH - 12, DEPTH, a0, a1, steps, "Hull")          # front inner lip
        S.arc_box(R_IN, R_IN + 8, -DEPTH, -DEPTH + 12, a0, a1, steps, "Hull")        # back inner lip
        S.arc_box(R_IN + 6, R_IN + 9, -DEPTH + 12, DEPTH - 12, a0, a1, steps, "HullDark", faces=("in",))  # channel floor
        S.arc_box(R_IN + 8, R_OUT, -DEPTH, DEPTH, a0, a1, steps, "Hull")             # main shell
        if level <= 1:
            # layered face plating, front and back, inset from the segment ends
            pa0, pa1 = a0 + 1.6, a1 - 1.6
            for sgn in (1, -1):
                y0, y1 = (DEPTH, DEPTH + 2.2) if sgn > 0 else (-DEPTH - 2.2, -DEPTH)
                S.arc_box(R_IN + 11, R_OUT - 4, y0, y1, pa0, pa1, steps, "Hull")
                y0b, y1b = (DEPTH + 2.2, DEPTH + 3.6) if sgn > 0 else (-DEPTH - 3.6, -DEPTH - 2.2)
                S.arc_box(R_IN + 15, R_OUT - 12, y0b, y1b, pa0 + 2.5, pa1 - 2.5, max(1, steps - 2), "Hull")
            # outer spine with recessed side bands
            S.arc_box(R_OUT, R_OUT + 4, -10, 10, a0 + 0.8, a1 - 0.8, steps, "Hull")
            S.arc_box(R_OUT - 0.5, R_OUT + 1.5, -DEPTH + 3, -14, a0 + 0.8, a1 - 0.8, steps, "HullDark")
            S.arc_box(R_OUT - 0.5, R_OUT + 1.5, 14, DEPTH - 3, a0 + 0.8, a1 - 0.8, steps, "HullDark")
        # --- joint collar between segments (structural ring clamp)
        ja = (i + 1) * seg_span
        S.arc_box(R_IN - 3, R_OUT + 6, -DEPTH - 4, DEPTH + 4, ja - 1.6, ja + 1.6, 1, "HullDark" if level == 0 else "Hull")
        if level == 0:
            # collar bolts / clamp heads on both faces
            for sgn in (1, -1):
                for rr in (R_IN + 6, R_OUT - 4):
                    S.local_box(ja, rr, sgn * (DEPTH + 5), 4, 2.2, 4.2, "Hull")
        # --- inner emitter channel dashes (animated chase)
        if am % 90 != 45:  # pylon segments carry the big field nozzles instead
            C.arc_box(R_IN + 4.8, R_IN + 6.2, -3.2, 3.2, a0 + 2.0, a1 - 2.0, steps, "Emit", faces=("in", "front", "back"))
        # --- face light strips (front + back) - part of the chase sequence
        if am % 90 != 45:
            for sgn in (1, -1):
                y0, y1 = (DEPTH + 0.2, DEPTH + 1.0) if sgn > 0 else (-DEPTH - 1.0, -DEPTH - 0.2)
                C.arc_box(R_IN + 8.2, R_IN + 10.0, y0, y1, a0 + 1.8, a1 - 1.8, steps, "Emit",
                          faces=("front",) if sgn > 0 else ("back",))
        # --- outer details on plain segments
        if level == 0 and not any(abs(((am - s + 180) % 360) - 180) < seg_span * 0.6 for s in special):
            # radiator fin stacks
            for k in range(5):
                fa = a0 + 4 + k * (a1 - a0 - 8) / 4
                S.local_box(fa, R_OUT + 7, 0, 10, 26, 0.9, "HullDark")
            # service pipes on the outer face
            for py in (-22, 22):
                S.torus_arc(R_OUT + 2.2, py, 1.6, a0 + 0.5, a1 - 0.5, steps, 6, "HullDark")
            # small greebles on faces
            for k in range(6):
                ga = rnd.uniform(a0 + 3, a1 - 3)
                gr = rnd.uniform(R_IN + 16, R_OUT - 10)
                gs = rnd.choice((1, -1))
                S.local_box(ga, gr, gs * (DEPTH + 4.4), rnd.uniform(2, 6), rnd.uniform(1.2, 2.6), rnd.uniform(2, 7), "Hull")

    # ---------------------------------------------------- diagonal pylons
    for pa in PYLON_ANGLES:
        # heavy base housing wrapping the hoop
        S.arc_box(R_IN - 6, R_OUT + 10, -DEPTH - 8, DEPTH + 8, pa - 9, pa + 9, steps, "Hull")
        # tapered tower reaching out
        S.tapered_block(pa, R_OUT + 10, R_OUT + 52, 13, 8, DEPTH + 4, 18, "Hull")
        # tower cap with trim paint
        S.tapered_block(pa, R_OUT + 52, R_OUT + 60, 8.5, 6, 18.5, 14, "Trim")
        if level <= 1:
            # side cheek plates
            for sgn in (1, -1):
                S.tapered_block(pa, R_OUT + 8, R_OUT + 34, 15, 2, 6, 2, "HullDark", y_center=sgn * (DEPTH + 9))
            # front/back emitter slots on the base housing (static glow)
            for sgn in (1, -1):
                S.local_box(pa, R_OUT - 8, sgn * (DEPTH + 8.6), 30, 1.2, 9, "HullDark")
                E.local_box(pa, R_OUT - 8, sgn * (DEPTH + 9.3), 20, 0.6, 3.0, "Emit")
            # field nozzle pointing into the lane
            S.tapered_block(pa, R_IN - 6, R_IN - 16, 9, 6, 14, 9, "HullDark")
            E.tapered_block(pa, R_IN - 16, R_IN - 18.5, 5.5, 4.5, 7.5, 6, "Emit")
        else:
            E.tapered_block(pa, R_IN - 6, R_IN - 9, 6, 5, 8, 7, "Emit")
        if level == 0:
            # trim band and hazard caps around the base housing
            S.arc_box(R_OUT + 10, R_OUT + 11.5, -DEPTH - 8, DEPTH + 8, pa - 9, pa - 7.5, 1, "Trim")
            S.arc_box(R_OUT + 10, R_OUT + 11.5, -DEPTH - 8, DEPTH + 8, pa + 7.5, pa + 9, 1, "Trim")
            # pipes running up the tower
            a = math.radians(pa)
            u = Vector((math.cos(a), 0, math.sin(a)))
            t = Vector((-math.sin(a), 0, math.cos(a)))
            for sgn in (1, -1):
                for yy in (-10, 10):
                    p0 = u * (R_OUT + 10) + t * sgn * 12.5 + Vector((0, yy, 0))
                    p1 = u * (R_OUT + 38) + t * sgn * 8.6 + Vector((0, yy * 0.8, 0))
                    S.cylinder(p0, p1, 1.3, 8, "HullDark")
            # stacked heat-sink plates on the tower faces
            for k in range(4):
                rr = R_OUT + 16 + k * 6
                for sgn in (1, -1):
                    S.local_box(pa, rr, sgn * (DEPTH + 4 - k * 4.2 + 1.5), 3.2, 1.4, 18 - k * 2.4, "HullDark")
            # tip beacons
            B.local_box(pa, R_OUT + 61.2, 0, 2.4, 3.2, 3.2, "Beacon")

    # ---------------------------------------------------- top control module
    ta = TOP_ANGLE
    S.arc_box(R_OUT - 2, R_OUT + 14, -DEPTH + 4, DEPTH - 4, ta - 7, ta + 7, steps, "Hull")
    S.arc_box(R_OUT + 14, R_OUT + 22, -16, 16, ta - 4.5, ta + 4.5, max(1, steps - 1), "Hull")
    if level <= 1:
        # windows / status strip
        E.arc_box(R_OUT + 14.2, R_OUT + 14.8, DEPTH - 12, DEPTH - 8, ta - 5.5, ta + 5.5, steps, "Emit", faces=("out", "front"))
        E.arc_box(R_OUT + 14.2, R_OUT + 14.8, -DEPTH + 8, -DEPTH + 12, ta - 5.5, ta + 5.5, steps, "Emit", faces=("out", "back"))
        # antenna mast
        top = polar(R_OUT + 22, 0, ta)
        S.cylinder(top, top + Vector((0, 0, 26)), 1.1, 8, "HullDark")
        S.cylinder(top + Vector((0, -6, 8)), top + Vector((0, 6, 8)), 0.7, 6, "HullDark")
        S.cylinder(top + Vector((0, -4, 16)), top + Vector((0, 4, 16)), 0.6, 6, "HullDark")
        B.local_box(ta, R_OUT + 49, 0, 2.6, 2.6, 2.6, "Beacon")
    if level == 0:
        S.local_box(ta, R_OUT + 23, 0, 2, 22, 12, "Trim")
        for sgn in (-1, 1):
            S.local_box(ta + sgn * 3.5, R_OUT + 17, 0, 6, 10, 2, "HullDark")

    # ---------------------------------------------------- keel strut
    ka = KEEL_ANGLE
    S.arc_box(R_OUT - 2, R_OUT + 8, -DEPTH - 2, DEPTH + 2, ka - 6, ka + 6, steps, "Hull")
    S.tapered_block(ka, R_OUT + 8, R_OUT + 30, 9, 4, 20, 8, "Hull")
    S.tapered_block(ka, R_OUT + 30, R_OUT + 34, 4.5, 4.5, 9, 9, "Trim")
    if level <= 1:
        E.local_box(ka, R_OUT + 20, 0, 12, 18.5, 0.6, "Emit")  # side-facing bar (thin, tangential)
        B.local_box(ka, R_OUT + 35, 0, 2.2, 2.6, 2.6, "Beacon")

    objs = [S.finish(coll), E.finish(coll), C.finish(coll, uv_mode="angle"), B.finish(coll)]
    return objs


def build_collision(coll):
    S = Builder("LaneRing_Collision", ["Collision"])
    for i in range(SEGMENTS):
        a0 = i * 360 / SEGMENTS
        a1 = (i + 1) * 360 / SEGMENTS
        S.arc_box(R_IN - 4, R_OUT + 8, -DEPTH - 6, DEPTH + 6, a0, a1, 1, "Collision", caps=False)
    for pa in PYLON_ANGLES:
        S.tapered_block(pa, R_OUT + 8, R_OUT + 60, 13, 7, DEPTH + 6, 18, "Collision")
    return S.finish(coll)


# ---------------------------------------------------------------- finishing
def bevel_and_shade(obj, width):
    bpy.context.view_layer.objects.active = obj
    for o in bpy.context.selected_objects:
        o.select_set(False)
    obj.select_set(True)
    if width > 0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = width
        mod.segments = 1
        mod.limit_method = "ANGLE"
        mod.angle_limit = math.radians(40)
        mod.harden_normals = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(32))


def bake_ao(objs):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 48
    scene.cycles.device = "CPU"
    scene.world.light_settings.distance = 18.0
    for o in objs:
        me = o.data
        if "Col" not in me.color_attributes:
            me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        me.color_attributes.active_color = me.color_attributes["Col"]
    if not BAKE_AO:
        for o in objs:
            for d in o.data.color_attributes["Col"].data:
                d.color = (1, 1, 1, 1)
        return
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.bake(type="AO", target="VERTEX_COLORS")
    # lift the AO so it reads as restrained contact shadowing, not grime
    for o in objs:
        for d in o.data.color_attributes["Col"].data:
            c = d.color[0]
            v = 0.35 + 0.65 * min(1.0, c * 1.15)
            d.color = (v, v, v, 1)


def white_vertex_colors(obj):
    me = obj.data
    attr = me.color_attributes.get("Col") or me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    for d in attr.data:
        d.color = (1, 1, 1, 1)


def export(objs, path):
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    # Export names without the _LODn suffix so every LOD shares mesh names in game.
    old = [o.name for o in objs]
    for o in objs:
        o.name = o.name.rsplit("_LOD", 1)[0] + "__tmp"
    for o in objs:
        o.name = o.name.replace("__tmp", "")
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        global_scale=EXPORT_SCALE,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="OFF",
        use_tspace=False,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
        embed_textures=False,
        colors_type="LINEAR",
    )
    for o, n in zip(objs, old):
        o.name = n


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    make_materials()

    lods = []
    for level in range(3):
        coll = bpy.data.collections.new(f"LOD{level}")
        scene.collection.children.link(coll)
        objs = build_lod(level, coll)
        bevel_and_shade(objs[0], {0: 0.45, 1: 0.45, 2: 0.0}[level])
        for o in objs[1:]:
            bevel_and_shade(o, 0.0)
            white_vertex_colors(o)
        lods.append(objs)

    ccoll = bpy.data.collections.new("Collision")
    scene.collection.children.link(ccoll)
    col = build_collision(ccoll)
    white_vertex_colors(col)

    # AO bake per LOD structure (one pass each so LODs don't occlude each other)
    for level, objs in enumerate(lods):
        for other_level, other in enumerate(lods):
            for o in other:
                o.hide_render = other_level != level
        col.hide_render = True
        bake_ao([objs[0]])
    for objs in lods:
        for o in objs:
            o.hide_render = False

    for level, objs in enumerate(lods):
        export(objs, os.path.join(CONTENT_DIR, f"lane_ring_lod{level}.fbx"))
    export([col], os.path.join(HERE, "lane_ring_collision.fbx"))

    # hide LOD1/2 + collision in the saved file so it opens on the hero mesh
    for level, objs in enumerate(lods):
        for o in objs:
            o.hide_render = level != 0
            o.hide_set(level != 0)
    col.hide_render = True
    col.hide_set(True)
    col.display_type = "WIRE"

    for level, objs in enumerate(lods):
        tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)
        print(f"[lane_ring] LOD{level}: {tris} triangles")
    print(f"[lane_ring] collision: {sum(len(p.vertices) - 2 for p in col.data.polygons)} triangles")

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "lane_ring.blend"))
    print("[lane_ring] done")


if __name__ == "__main__":
    main()
