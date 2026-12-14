"""ASSET-001 The mark above a townsperson's head, art step 1 (shapes): three forms, three takes each (11, 23, 37).

    blender -b --factory-startup --python-exit-code 1 -P mark_takes.py -- <ABSOLUTE out dir> [form-seed ...]

For each take it renders two 1920 x 1080 frames (day, night) of the same scene and writes <out>/<form>-s<seed>-day.png,
-night.png and <form>-s<seed>.json (where every figure and mark is on screen, for mark_sheets.py, which makes the plates).

The scene is what a player sees, in the game's own numbers: a 65 degree vertical field of view (GameCamera.m_fov), nine
1.8 m figures at 3 m, 12 m and 28 m from the camera, each row showing the three marks (offer, ready, in progress), every
mark with its lowest edge 2.08 m over the feet and grown past 12 m exactly as the mod grows it (Npcs/Rules/MarkRules.cs:
BottomHeight, BaseSide, GrowFrom, GrowMost; keep the constants below the same as that file).

SHAPES ONLY: flat colours, no textures. The light is an APPROXIMATION (Blender, not Valheim's shaders): how a mark looks
in the game is NOT ASSESSED until it runs there. The flat icons and the glows are unlit, as the mod's sprite shader is;
the solid signs are lit by the scene, as a model in the game would be.
"""
import json
import math
import os
import random
import sys

import bmesh
import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Matrix, Vector

# ---- the mod's own numbers (Npcs/Rules/MarkRules.cs) -------------------------------------------------------------
BOTTOM, SIDE, GROW_FROM, GROW_MOST = 2.08, 0.34, 12.0, 2.5
FOV_V, W, H = 65.0, 1920, 1080
EYE = 1.7
DISTANCES = (3.0, 12.0, 28.0)
# where each figure stands across the frame (-1 left edge, +1 right edge), row by row: offer, ready, in progress
FRACTIONS = ((-0.66, -0.40, -0.14), (0.10, 0.24, 0.38), (0.54, 0.68, 0.82))
KINDS = ("offer", "ready", "progress")

GOLD, GREEN, GREY = (0.95, 0.66, 0.10), (0.20, 0.78, 0.42), (0.70, 0.73, 0.78)
INK, WOOD, IRON, PAPER = (0.035, 0.03, 0.045), (0.30, 0.18, 0.09), (0.10, 0.10, 0.11), (0.86, 0.80, 0.66)
STATE = {"offer": GOLD, "ready": GREEN, "progress": GREY}

FORMS = {
    "mark-icon": {11: "rune disc", 23: "plain signs", 37: "shapes only"},
    "mark-sign": {11: "carved plaque", 23: "solid things", 37: "cut gems"},
    "mark-glow": {11: "wisp", 23: "halo ring", 37: "beam"},
}


def scale_at(d):
    return max(1.0, min(GROW_MOST, d / GROW_FROM))


# ---- materials ----------------------------------------------------------------------------------------------------
_mats = {}


def material(rgb, lit=False, strength=1.0, alpha=1.0):
    key = (tuple(round(c, 3) for c in rgb), lit, strength, alpha)
    if key in _mats:
        return _mats[key]
    mat = bpy.data.materials.new("m%d" % len(_mats))
    mat.use_nodes = True
    nt = mat.node_tree
    out = nt.nodes["Material Output"]
    bsdf = nt.nodes.get("Principled BSDF")
    if lit:
        bsdf.inputs["Base Color"].default_value = (*rgb, 1)
        bsdf.inputs["Roughness"].default_value = 0.9
        for name in ("Specular IOR Level", "Specular"):
            if name in bsdf.inputs:
                bsdf.inputs[name].default_value = 0.1
    else:
        nt.nodes.remove(bsdf)
        em = nt.nodes.new("ShaderNodeEmission")
        em.inputs["Color"].default_value = (*rgb, 1)
        em.inputs["Strength"].default_value = strength
        if alpha >= 0.999:
            nt.links.new(em.outputs[0], out.inputs["Surface"])
        else:
            tr = nt.nodes.new("ShaderNodeBsdfTransparent")
            mix = nt.nodes.new("ShaderNodeMixShader")
            mix.inputs[0].default_value = alpha
            nt.links.new(tr.outputs[0], mix.inputs[1])
            nt.links.new(em.outputs[0], mix.inputs[2])
            nt.links.new(mix.outputs[0], out.inputs["Surface"])
            for attr, val in (("surface_render_method", "BLENDED"), ("blend_method", "BLEND")):
                try:
                    setattr(mat, attr, val)
                except Exception:
                    pass
    mat.diffuse_color = (*rgb, 1)
    _mats[key] = mat
    return mat


def emit(bm, mat, xf, smooth=False, shadow=True):
    me = bpy.data.meshes.new("mesh")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    me.materials.append(mat)
    ob = bpy.data.objects.new("part", me)
    ob.matrix_world = xf
    ob.visible_shadow = shadow
    bpy.context.scene.collection.objects.link(ob)
    return ob


# ---- flat parts: in the mark's own plane (x right, z up), facing -y; a higher layer sits nearer the camera ----------
def flat_poly(pts, layer=0):
    bm = bmesh.new()
    y = -0.004 * layer
    bm.faces.new([bm.verts.new((x, y, z)) for x, z in pts])
    return bm


def flat_bar(p0, p1, w, layer=0):
    a, b = Vector(p0), Vector(p1)
    d = (b - a).normalized()
    n = Vector((-d.y, d.x)) * (w * 0.5)
    a, b = a - d * (w * 0.25), b + d * (w * 0.25)
    return flat_poly([a - n, b - n, b + n, a + n], layer)


def flat_disc(c, r, layer=0, n=48):
    return flat_poly([(c[0] + r * math.cos(2 * math.pi * i / n), c[1] + r * math.sin(2 * math.pi * i / n)) for i in range(n)], layer)


def flat_ring(c, r0, r1, layer=0, n=64, a0=0.0, a1=360.0):
    bm = bmesh.new()
    y = -0.004 * layer
    full = abs(a1 - a0 - 360.0) < 1e-6
    steps = n if full else n + 1
    ins, outs = [], []
    for i in range(steps):
        a = math.radians(a0 + (a1 - a0) * i / n)
        ins.append(bm.verts.new((c[0] + r0 * math.cos(a), y, c[1] + r0 * math.sin(a))))
        outs.append(bm.verts.new((c[0] + r1 * math.cos(a), y, c[1] + r1 * math.sin(a))))
    for i in range(n if full else n):
        j = (i + 1) % steps
        bm.faces.new((ins[i], outs[i], outs[j], ins[j]))
    return bm


# ---- solid parts, in the mark's own space -----------------------------------------------------------------------------
def along(p0, p1):
    """A matrix that carries the +z axis of a centred primitive onto p0 -> p1."""
    a, b = Vector(p0), Vector(p1)
    return Matrix.Translation((a + b) * 0.5) @ (b - a).to_track_quat('Z', 'Y').to_matrix().to_4x4()


def solid_cone(p0, p1, r0, r1, seg=20):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r0, radius2=r1, depth=(Vector(p1) - Vector(p0)).length)
    bm.transform(along(p0, p1))
    return bm


def solid_box(c, size, rz=0.0, ry=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bm.transform(Matrix.Translation(c) @ Matrix.Rotation(rz, 4, 'Z') @ Matrix.Rotation(ry, 4, 'Y') @ Matrix.Diagonal((*size, 1)))
    return bm


def solid_bar(p0, p1, w, depth, y=0.0):
    """A square-ended bar in the x-z plane (a raised stroke of a rune), `depth` thick about y."""
    a, b = Vector((p0[0], y, p0[1])), Vector((p1[0], y, p1[1]))
    d = b - a
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bm.transform(along(a - d.normalized() * w * 0.25, b + d.normalized() * w * 0.25) @ Matrix.Diagonal((w, depth, d.length + w * 0.5, 1)))
    return bm


def solid_sphere(c, r, seg=24):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2, radius=r)
    bm.transform(Matrix.Translation(c))
    return bm


def solid_torus(R, r, seg=48, sides=12, a0=0.0, a1=360.0, xf=None):
    """A torus about the z axis (a ring lying flat); xf turns or moves it."""
    bm = bmesh.new()
    full = abs(a1 - a0 - 360.0) < 1e-6
    steps = seg if full else seg + 1
    rings = []
    for i in range(steps):
        a = math.radians(a0 + (a1 - a0) * i / seg)
        rings.append([bm.verts.new(((R + r * math.cos(2 * math.pi * j / sides)) * math.cos(a), (R + r * math.cos(2 * math.pi * j / sides)) * math.sin(a),
                                    r * math.sin(2 * math.pi * j / sides))) for j in range(sides)])
    for i in range(seg):
        r0, r1 = rings[i], rings[(i + 1) % steps]
        for j in range(sides):
            bm.faces.new((r0[j], r0[(j + 1) % sides], r1[(j + 1) % sides], r1[j]))
    if not full:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
    if xf is not None:
        bm.transform(xf)
    return bm


def solid_octa(rx, rz):
    bm = bmesh.new()
    v = [bm.verts.new(p) for p in ((rx, 0, 0), (-rx, 0, 0), (0, rx, 0), (0, -rx, 0), (0, 0, rz), (0, 0, -rz))]
    for a, b, c in ((0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)):
        bm.faces.new((v[a], v[b], v[c]))
    return bm


FACE = Matrix.Rotation(math.radians(90), 4, 'X')       # a flat ring stood up to face the camera

# the three runes' strokes, in a box of about +-0.10 (Fehu: wealth, an offer; Tiwaz: an arrow, come; Dagaz: day turning, wait)
RUNES = {
    "offer": [((-0.035, -0.105), (-0.035, 0.105)), ((-0.035, 0.005), (0.070, 0.095)), ((-0.035, -0.070), (0.070, 0.020))],
    "ready": [((0.0, -0.105), (0.0, 0.105)), ((0.0, 0.105), (-0.075, 0.030)), ((0.0, 0.105), (0.075, 0.030))],
    "progress": [((-0.065, -0.085), (-0.065, 0.085)), ((0.065, -0.085), (0.065, 0.085)), ((-0.065, 0.085), (0.065, -0.085)), ((-0.065, -0.085), (0.065, 0.085))],
}


# ---- the nine designs: each returns (bmesh, material, smooth) parts in the mark's own space, within about +-0.17 ------
def icon_parts(seed, kind):
    col = material(STATE[kind])
    ink = material(INK)
    parts = []
    if seed == 11:      # a dark disc with a coloured rim and the state's rune
        parts += [(flat_disc((0, 0), 0.170), ink, False), (flat_ring((0, 0), 0.148, 0.164, 1), col, False)]
        parts += [(flat_bar(a, b, 0.030, 2), col, False) for a, b in RUNES[kind]]
    elif seed == 23:    # a plain picture of a thing, no backing: a scroll, a tick in a disc, an hourglass
        if kind == "offer":
            paper = material(PAPER)
            parts += [(flat_poly([(-0.118, -0.150), (0.118, -0.150), (0.118, 0.150), (-0.118, 0.150)]), ink, False),
                      (flat_poly([(-0.100, -0.118), (0.100, -0.118), (0.100, 0.118), (-0.100, 0.118)], 1), paper, False)]
            for z in (0.132, -0.132):
                parts += [(flat_bar((-0.125, z), (0.125, z), 0.060, 1), ink, False), (flat_bar((-0.118, z), (0.118, z), 0.036, 2), col, False)]
            parts += [(flat_bar((-0.060, z), (0.060 if z > -0.04 else 0.020, z), 0.018, 2), ink, False) for z in (0.055, 0.010, -0.035)]
        elif kind == "ready":
            parts += [(flat_disc((0, 0), 0.170), ink, False), (flat_disc((0, 0), 0.150, 1), col, False),
                      (flat_bar((-0.075, 0.000), (-0.022, -0.060), 0.042, 2), ink, False), (flat_bar((-0.022, -0.060), (0.080, 0.065), 0.042, 2), ink, False)]
        else:
            parts += [(flat_poly([(-0.120, 0.165), (0.120, 0.165), (0.120, -0.165), (-0.120, -0.165)]), ink, False),
                      (flat_poly([(-0.090, 0.125), (0.090, 0.125), (0.0, 0.0)], 1), col, False), (flat_poly([(-0.090, -0.125), (0.0, 0.0), (0.090, -0.125)], 1), col, False),
                      (flat_bar((-0.100, 0.140), (0.100, 0.140), 0.030, 2), col, False), (flat_bar((-0.100, -0.140), (0.100, -0.140), 0.030, 2), col, False)]
    else:               # the shape alone carries the meaning: a diamond, an arrow that points down at the person, an open ring
        if kind == "offer":
            parts += [(flat_poly([(0, 0.170), (0.125, 0), (0, -0.170), (-0.125, 0)]), ink, False), (flat_poly([(0, 0.138), (0.100, 0), (0, -0.138), (-0.100, 0)], 1), col, False)]
        elif kind == "ready":
            parts += [(flat_poly([(-0.165, 0.150), (0.165, 0.150), (0, -0.170)]), ink, False), (flat_poly([(-0.125, 0.127), (0.125, 0.127), (0, -0.118)], 1), col, False)]
        else:
            parts += [(flat_ring((0, 0), 0.085, 0.170), ink, False), (flat_ring((0, 0), 0.105, 0.150, 1), col, False)]
    return parts


def sign_parts(seed, kind):
    col = material(STATE[kind], lit=True)
    parts = []
    if seed == 11:      # a round wooden plaque in an iron band, the rune raised on both faces
        parts += [(solid_cone((0, -0.018, 0), (0, 0.018, 0), 0.150, 0.150, 32), material(WOOD, lit=True), False),
                  (solid_torus(0.152, 0.016, xf=FACE), material(IRON, lit=True), True)]
        for y in (-0.021, 0.021):
            parts += [(solid_bar(a, b, 0.030, 0.008, y), col, False) for a, b in RUNES[kind]]
    elif seed == 23:    # the thing itself, small and solid
        if kind == "offer":     # a rolled scroll with a seal
            parts += [(solid_cone((-0.150, 0, 0.040), (0.150, 0, 0.040), 0.050, 0.050, 20), material(PAPER, lit=True), True),
                      (solid_cone((-0.168, 0, 0.040), (-0.150, 0, 0.040), 0.060, 0.060, 20), col, True), (solid_cone((0.150, 0, 0.040), (0.168, 0, 0.040), 0.060, 0.060, 20), col, True),
                      (solid_box((0, -0.046, -0.040), (0.200, 0.006, 0.140)), material(PAPER, lit=True), False), (solid_cone((0, -0.058, -0.085), (0, -0.046, -0.085), 0.030, 0.030, 16), col, True)]
        elif kind == "ready":   # a ring with a tick across it
            parts += [(solid_torus(0.135, 0.024, xf=FACE), col, True), (solid_bar((-0.075, 0.000), (-0.022, -0.060), 0.042, 0.042), col, False),
                      (solid_bar((-0.022, -0.060), (0.080, 0.065), 0.042, 0.042), col, False)]
        else:                   # an hourglass
            wood = material(WOOD, lit=True)
            parts += [(solid_cone((0, 0, 0.118), (0, 0, 0.004), 0.085, 0.008, 20), col, True), (solid_cone((0, 0, -0.118), (0, 0, -0.004), 0.085, 0.008, 20), col, True),
                      (solid_cone((0, 0, 0.118), (0, 0, 0.142), 0.105, 0.105, 20), wood, False), (solid_cone((0, 0, -0.142), (0, 0, -0.118), 0.105, 0.105, 20), wood, False)]
            parts += [(solid_cone((0.090 * math.cos(a), 0.090 * math.sin(a), -0.120), (0.090 * math.cos(a), 0.090 * math.sin(a), 0.120), 0.009, 0.009, 8), wood, False)
                      for a in (math.radians(30), math.radians(150), math.radians(270))]
    else:               # cut gems: an eight-sided stone, a four-sided point that aims down, a ring
        if kind == "offer":
            parts += [(solid_octa(0.110, 0.170), col, False)]
        elif kind == "ready":
            parts += [(solid_cone((0, 0, 0.150), (0, 0, -0.170), 0.135, 0.0, 4), col, False), (solid_cone((0, 0, 0.150), (0, 0, 0.170), 0.135, 0.070, 4), col, False)]
        else:
            parts += [(solid_torus(0.125, 0.036, seg=8, sides=6, xf=FACE), col, False)]
    return parts


def glow_parts(seed, kind):
    rgb = STATE[kind]
    dim = 0.55 if kind == "progress" else 1.0       # in progress is the quiet one: nothing to do here yet
    core = material(rgb, strength=3.0 * dim)
    halo1, halo2 = material(rgb, strength=2.0 * dim, alpha=0.30), material(rgb, strength=1.5 * dim, alpha=0.10)
    parts = []
    if seed == 11:      # a wisp: a small bright core in two soft shells
        parts += [(solid_sphere((0, 0, 0), 0.050), core, True), (solid_sphere((0, 0, 0), 0.105), halo1, True), (solid_sphere((0, 0, 0), 0.170), halo2, True)]
    elif seed == 23:    # a ring of light lying flat over the head; in progress it is broken into three arcs
        arcs = ((0, 360),) if kind != "progress" else ((10, 110), (130, 230), (250, 350))
        for a0, a1 in arcs:
            parts += [(solid_torus(0.140, 0.016, a0=a0, a1=a1), core, True), (solid_torus(0.140, 0.040, a0=a0, a1=a1), halo1, True)]
        parts += [(solid_torus(0.140, 0.075), halo2, True)]
    else:               # a short beam that rises from over the head
        parts += [(solid_cone((0, 0, -0.170), (0, 0, 0.450), 0.045, 0.004, 16), core, True), (solid_cone((0, 0, -0.170), (0, 0, 0.520), 0.095, 0.010, 16), halo1, True),
                  (solid_cone((0, 0, -0.170), (0, 0, 0.600), 0.160, 0.020, 16), halo2, True)]
    return parts


# ---- the 1.8 m figure ------------------------------------------------------------------------------------------------------
def figure(at, yaw):
    m = Matrix.Translation(at) @ Matrix.Rotation(yaw, 4, 'Z')
    tunic, skin, hose = material((0.40, 0.30, 0.20), lit=True), material((0.74, 0.56, 0.44), lit=True), material((0.18, 0.16, 0.15), lit=True)
    squash = Matrix.Diagonal((1.0, 0.62, 1.0, 1))
    body = solid_cone((0, 0, 0.62), (0, 0, 1.47), 0.235, 0.165, 16)
    body.transform(squash)
    emit(body, tunic, m, smooth=True)
    emit(solid_cone((0, 0, 1.47), (0, 0, 1.60), 0.060, 0.050, 10), skin, m, smooth=True)
    head = solid_sphere((0, 0, 0), 0.11)
    head.transform(Matrix.Translation((0, 0, 1.69)) @ Matrix.Diagonal((0.90, 0.98, 1.0, 1)))        # crown at 1.80 m
    emit(head, skin, m, smooth=True)
    for sx in (-1, 1):
        emit(solid_cone((sx * 0.095, 0, 0.06), (sx * 0.095, 0, 0.70), 0.055, 0.080, 10), hose, m, smooth=True)
        emit(solid_box((sx * 0.095, -0.045, 0.035), (0.105, 0.25, 0.07)), hose, m)
        emit(solid_cone((sx * 0.215, 0, 1.43), (sx * 0.270, -0.03, 0.86), 0.058, 0.042, 10), tunic, m, smooth=True)
        emit(solid_sphere((sx * 0.272, -0.035, 0.82), 0.045, 12), skin, m, smooth=True)


# ---- the scene -----------------------------------------------------------------------------------------------------------
def build(form, seed):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _mats.clear()
    sc = bpy.context.scene
    for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            sc.render.engine = engine
            break
        except Exception:
            pass
    sc.view_settings.view_transform = 'Standard'
    sc.render.image_settings.file_format = 'PNG'
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = W, H, 100
    try:
        sc.eevee.taa_render_samples = 32
    except Exception:
        pass
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    sc.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN'))
    sun.rotation_euler = (math.radians(52), math.radians(6), math.radians(-38))
    sc.collection.objects.link(sun)
    torch = bpy.data.objects.new("torch", bpy.data.lights.new("torch", 'POINT'))       # a town's torch, by the near row
    torch.location = (0.4, 2.4, 2.3)
    torch.data.color = (1.0, 0.62, 0.30)
    sc.collection.objects.link(torch)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.sensor_fit = 'VERTICAL'
    cam.data.angle_y = math.radians(FOV_V)
    cam.data.clip_start, cam.data.clip_end = 0.1, 500
    cam.location = (0, 0, EYE)
    cam.rotation_euler = (math.radians(90), 0, 0)       # looking along +y, level
    sc.collection.objects.link(cam)
    sc.camera = cam

    ground = bmesh.new()
    bmesh.ops.create_grid(ground, x_segments=1, y_segments=1, size=200)
    emit(ground, material((0.16, 0.24, 0.09), lit=True), Matrix.Identity(4))

    rng = random.Random(seed)
    make = {"mark-icon": icon_parts, "mark-sign": sign_parts, "mark-glow": glow_parts}[form]
    half_w = math.tan(math.radians(FOV_V) * 0.5) * W / H
    where = []
    for row, d in enumerate(DISTANCES):
        for col, kind in enumerate(KINDS):
            theta = math.atan(FRACTIONS[row][col] * half_w)
            feet = Vector((d * math.sin(theta), d * math.cos(theta), 0.0))
            yaw = math.atan2(-feet.x, feet.y)            # the turn about z that points a thing's front (-y) at the camera
            figure(feet, yaw)
            s = scale_at(d)
            centre = Vector((feet.x, feet.y, BOTTOM + 0.5 * SIDE * s))
            if form == "mark-icon":                       # a flat card turned to the camera, as the mod turns it
                look = (Vector((0, 0, EYE)) - centre).normalized()
                rot = (-look).to_track_quat('Y', 'Z').to_matrix().to_4x4()
            elif form == "mark-sign":                     # a solid thing that turns slowly: caught part way round
                rot = Matrix.Rotation(yaw + math.radians(rng.uniform(18, 32)), 4, 'Z')
            else:
                rot = Matrix.Rotation(yaw, 4, 'Z')
            xf = Matrix.Translation(centre) @ rot @ Matrix.Diagonal((s, s, s, 1))
            tris, slots = 0, set()
            for bm, mat, smooth in make(seed, kind):
                ob = emit(bm, mat, xf, smooth=smooth, shadow=(form == "mark-sign"))
                tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
                slots.add(mat.name)
            if form == "mark-glow":                       # a glow lights the head under it
                lamp = bpy.data.objects.new("glow", bpy.data.lights.new("glow", 'POINT'))
                lamp.location = centre
                lamp.data.color = STATE[kind]
                lamp.data.energy = (4.0 if kind == "progress" else 8.0) * s * s
                lamp.data.shadow_soft_size = 0.1
                sc.collection.objects.link(lamp)
            bpy.context.view_layer.update()
            f2 = world_to_camera_view(sc, cam, feet)
            m2 = world_to_camera_view(sc, cam, centre)
            where.append({"kind": kind, "distance": d, "scale": round(s, 3), "feet": [round(f2.x * W, 1), round((1 - f2.y) * H, 1)],
                          "mark": [round(m2.x * W, 1), round((1 - m2.y) * H, 1)], "tris": tris, "materials": len(slots), "mark_px": round(SIDE * s * (H * 0.5) / (math.tan(math.radians(FOV_V) * 0.5) * feet.y), 1)})
    return sc, world, sun, torch, where


def light(world, sun, torch, night):
    bg = world.node_tree.nodes["Background"]
    if night:
        bg.inputs["Color"].default_value = (0.006, 0.010, 0.028, 1)
        bg.inputs["Strength"].default_value = 1.0
        sun.data.energy, sun.data.color = 0.10, (0.55, 0.65, 1.0)
        torch.data.energy = 220.0
    else:
        bg.inputs["Color"].default_value = (0.42, 0.60, 0.90, 1)
        bg.inputs["Strength"].default_value = 0.8
        sun.data.energy, sun.data.color = 2.6, (1.0, 0.95, 0.86)
        torch.data.energy = 0.0


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out = args[0]
    os.makedirs(out, exist_ok=True)
    only = set(args[1:])
    for form, takes in FORMS.items():
        for seed, name in takes.items():
            key = "%s-s%d" % (form, seed)
            if only and key not in only:
                continue
            sc, world, sun, torch, where = build(form, seed)
            for night in (False, True):
                light(world, sun, torch, night)
                sc.render.filepath = os.path.join(out, key + ("-night.png" if night else "-day.png"))
                bpy.ops.render.render(write_still=True)
            json.dump({"form": form, "seed": seed, "name": name, "w": W, "h": H, "fov_v": FOV_V, "figures": where,
                       "blender": bpy.app.version_string, "engine": sc.render.engine},
                      open(os.path.join(out, key + ".json"), "w", encoding="utf-8"), indent=1)
            print("mark_takes: %s (%s) rendered" % (key, name))


if __name__ == "__main__":
    main()
