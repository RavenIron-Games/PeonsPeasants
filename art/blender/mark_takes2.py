"""ASSET-001 The mark above a townsperson's head, art step 1 (shapes), ROUND 2: the redo of round 1's two B takes.

    blender -b --factory-startup --python-exit-code 1 -P mark_takes2.py -- <ABSOLUTE out dir> [key ...]

The owner's notes on round 1 (2026-12-13, read from the review page's database):
    the flat icon, take B (plain signs):   "this but better vfx, we have good runies everywhere but must stay relatable"
    the small solid sign, take B:          "this but better"
So both keep their three things (a scroll, a tick, an hourglass) and are taken further. What differs between the takes is
a real choice: how the meaning is carried (the plain symbol; the symbol in a runic frame; a rune beside the symbol) and how
strong the effect is. Runes are dressing here, never the message.

Per take: <key>-day.png and <key>-night.png (the same nine-figure scene as round 1, one moment of the effect),
<key>-strip.png (six moments across one cycle of the effect, three rows: offer, ready, in progress; no labels, on a dusk
backdrop) and <key>.json. Still SHAPES in flat colour. Motion in the game is NOT ASSESSED until it is seen there.
"""
import json
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bmesh  # noqa: E402
import bpy  # noqa: E402
from bpy_extras.object_utils import world_to_camera_view  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import mark_takes as T  # noqa: E402

GLASS = (0.74, 0.84, 0.90)
TAKES = {
    "mark-icon-b-v2": {11: "plain symbols, a soft glow", 23: "symbols in a runic ring, a ripple", 37: "a rune beside each symbol, motes and rays"},
    "mark-sign-b-v2": {11: "solid things that turn, lit from within", 23: "a carved plaque that faces you", 37: "solid things that face you, over a ring of runes"},
}
READING = {
    "offer": "a scroll: something written, for me. This person has a task or a message.",
    "ready": "a tick: done. Easy to read as 'finished, nothing more here' as well as 'come and finish it': the weak one of the three.",
    "progress": "an hourglass: wait, time is running. Something of mine is under way.",
}
STRIP_PHASES = 6
FRAME_PHASE = {"offer": 0.20, "ready": 0.10, "progress": 0.45}       # the moment of the cycle the big frames show


def mat(rgb, **kw):
    return T.material(rgb, **kw)


def turned(parts, m):
    for bm, _, _ in parts:
        bm.transform(m)
    return parts


def spin(deg):
    """A turn in the mark's own plane (about the axis that points at the viewer)."""
    return Matrix.Rotation(math.radians(deg), 4, 'Y')


def grow(s):
    return Matrix.Diagonal((s, 1.0, s, 1.0))


def capsule(p0, p1, w, m, layer):
    return [(T.flat_bar(p0, p1, w, layer), m, False), (T.flat_disc(p0, w * 0.5, layer, 20), m, False), (T.flat_disc(p1, w * 0.5, layer, 20), m, False)]


def rect(x0, z0, x1, z1, m, layer):
    return (T.flat_poly([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], layer), m, False)


# ---- the three symbols, flat (within about +-0.17) ----------------------------------------------------------------------
def sym_scroll(col, L=0):
    ink, paper = mat(T.INK), mat(T.PAPER)
    parts = [rect(-0.112, -0.128, 0.112, 0.128, ink, L), rect(-0.094, -0.110, 0.094, 0.110, paper, L + 1)]
    for z in (0.130, -0.130):
        parts += capsule((-0.112, z), (0.112, z), 0.074, ink, L + 1) + capsule((-0.112, z), (0.112, z), 0.044, col, L + 2)
    parts += [(T.flat_bar((-0.058, z), (0.058 if z > -0.02 else 0.0, z), 0.018, L + 2), ink, False) for z in (0.062, 0.022, -0.018)]
    parts += [(T.flat_disc((0.050, -0.066), 0.043, L + 2, 24), ink, False), (T.flat_disc((0.050, -0.066), 0.031, L + 3, 24), col, False)]
    return parts


def sym_tick(col, L=0):
    ink = mat(T.INK)
    return ([(T.flat_disc((0, 0), 0.170, L), ink, False), (T.flat_disc((0, 0), 0.150, L + 1), col, False)]
            + capsule((-0.078, 0.004), (-0.022, -0.062), 0.050, ink, L + 2) + capsule((-0.022, -0.062), (0.086, 0.070), 0.050, ink, L + 2))


def sym_hourglass(col, L=0, phase=0.4):
    ink, glass = mat(T.INK), mat(GLASS)
    f, g = math.sqrt(max(0.02, 1.0 - phase)), math.sqrt(max(0.02, phase))
    parts = [(T.flat_poly([(-0.118, 0.165), (0.118, 0.165), (0.118, 0.118), (0.030, 0.0), (-0.030, 0.0), (-0.118, 0.118)], L), ink, False),
             (T.flat_poly([(-0.030, 0.0), (0.030, 0.0), (0.118, -0.118), (0.118, -0.165), (-0.118, -0.165), (-0.118, -0.118)], L), ink, False),
             (T.flat_poly([(-0.088, 0.116), (0.088, 0.116), (0.0, 0.006)], L + 1), glass, False),
             (T.flat_poly([(-0.088, -0.116), (0.0, -0.006), (0.088, -0.116)], L + 1), glass, False),
             (T.flat_poly([(-0.088 * f, 0.006 + 0.110 * f), (0.088 * f, 0.006 + 0.110 * f), (0.0, 0.006)], L + 2), col, False),      # the sand still above
             (T.flat_poly([(-0.088 * g, -0.116), (0.0, -0.116 + 0.085 * g), (0.088 * g, -0.116)], L + 2), col, False),              # the heap below
             (T.flat_bar((0.0, 0.004), (0.0, -0.110), 0.008, L + 2), col, False)]
    for z in (0.142, -0.142):
        parts += capsule((-0.104, z), (0.104, z), 0.030, col, L + 2)
    return parts


def symbol(kind, col, phase, L=0):
    return sym_scroll(col, L) if kind == "offer" else sym_tick(col, L) if kind == "ready" else sym_hourglass(col, L, phase)


# ---- the effects, flat ----------------------------------------------------------------------------------------------------
def halo(rgb, s, strength=1.0):
    return [(T.flat_disc((0, 0), 0.285 * s, -4), mat(rgb, strength=1.4, alpha=0.10 * strength), False),
            (T.flat_disc((0, 0), 0.225 * s, -3), mat(rgb, strength=1.4, alpha=0.20 * strength), False)]


def ripple(rgb, phase):
    r = 0.20 + 0.13 * phase
    return [(T.flat_ring((0, 0), r, r + 0.014, -2), mat(rgb, strength=1.4, alpha=round(0.6 * (1.0 - phase), 2)), False)]


def rays(rgb, phase, n=8):
    parts = []
    reach = 0.30 + 0.03 * math.sin(4 * math.pi * phase)
    for i in range(n):
        a = math.radians(360.0 * i / n + 45.0 * phase)
        d, side = Vector((math.cos(a), math.sin(a))), Vector((-math.sin(a), math.cos(a)))
        parts.append((T.flat_poly([d * 0.195 - side * 0.016, d * 0.195 + side * 0.016, d * reach], -2), mat(rgb, strength=1.4, alpha=0.55), False))
    return parts


def motes(rgb, phase, rng):
    parts = []
    for i in range(6):
        x, off, size = rng.uniform(-0.19, 0.19), rng.random(), rng.uniform(0.012, 0.022)
        up = (phase + off) % 1.0
        z = -0.12 + 0.46 * up
        parts.append((T.flat_poly([(x, z + size * 1.5), (x + size, z), (x, z - size * 1.5), (x - size, z)], 6),
                      mat(rgb, strength=1.6, alpha=round(0.85 * (1.0 - up) + 0.05, 2)), False))
    return parts


def beam(rgb):
    return [(T.flat_poly([(-0.075, -0.15), (0.075, -0.15), (0.0, -0.42)], -4), mat(rgb, strength=1.4, alpha=0.16), False)]


def rune_ring(col, phase):
    """A dark band round the symbol with eight small runes on it, turning slowly: dressing, not the message."""
    ink = mat(T.INK)
    parts = [(T.flat_ring((0, 0), 0.178, 0.246, -1), ink, False), (T.flat_ring((0, 0), 0.240, 0.250, 0), col, False)]
    glyphs = list(T.RUNES.values())
    for i in range(8):
        a = math.radians(360.0 * i / 8 + 45.0 * phase)
        c = Vector((0.211 * math.cos(a), 0.211 * math.sin(a)))
        rot = Matrix.Rotation(a - math.pi / 2, 2)
        for p0, p1 in glyphs[i % 3]:
            q0, q1 = c + rot @ (Vector(p0) * 0.19), c + rot @ (Vector(p1) * 0.19)
            parts.append((T.flat_bar(q0, q1, 0.0075, 0), col, False))
    return parts


def rune_badge(kind, col):
    c = Vector((-0.128, -0.128))       # lower left: the scroll's seal is on the right
    parts = [(T.flat_disc(c, 0.066, 4, 24), mat(T.INK), False), (T.flat_ring(c, 0.056, 0.064, 5, 32), col, False)]
    parts += [(T.flat_bar(c + Vector(p0) * 0.40, c + Vector(p1) * 0.40, 0.013, 5), col, False) for p0, p1 in T.RUNES[kind]]
    return parts


def icon2(seed, kind, phase, rng):
    rgb = T.STATE[kind]
    col = mat(rgb)
    quiet = 0.55 if kind == "progress" else 1.0                           # in progress is the quiet one
    beat = math.sin(4 * math.pi * phase) if kind == "ready" else math.sin(2 * math.pi * phase)     # ready beats twice as fast
    if seed == 11:      # the plain symbol, a soft glow that breathes
        return halo(rgb, 1.0 + 0.06 * beat, quiet) + turned(symbol(kind, col, phase), grow(1.0 + 0.03 * beat))
    if seed == 23:      # the symbol in a runic ring that turns; ready sends out a ripple
        parts = halo(rgb, 1.08 + 0.05 * beat, quiet) + rune_ring(col, phase) + turned(symbol(kind, col, phase, 1), grow(0.84))
        return parts + (ripple(rgb, (phase * 2.0) % 1.0) if kind == "ready" else [])
    # a rune beside the symbol; motes rise from an offer, rays turn behind ready, the hourglass turns over at the end of its cycle
    parts = halo(rgb, 1.10 + 0.07 * beat, quiet) + beam(rgb)
    sym = symbol(kind, col, min(1.0, phase / 0.8) if kind == "progress" else phase, 1)
    if kind == "progress" and phase > 0.8:
        sym = turned(sym, spin(180.0 * (phase - 0.8) / 0.2))
    parts += sym + rune_badge(kind, col)
    if kind == "offer":
        parts += motes(rgb, phase, rng)
    if kind == "ready":
        parts += rays(rgb, phase)
    return parts


# ---- the three things, solid: the front is -y; a state's own colour is unlit, so it is seen at night -------------------
def thing(kind, glow, phase):
    paper, wood, glass = mat(T.PAPER, lit=True), mat(T.WOOD, lit=True), mat(GLASS, lit=True)
    parts = []
    if kind == "offer":         # a rolled scroll tied with a ribbon and sealed, held at a slant
        parts += [(T.solid_cone((-0.135, 0, 0), (0.135, 0, 0), 0.054, 0.054, 24), paper, True),
                  (T.solid_cone((-0.135, 0, 0), (-0.100, 0, 0), 0.058, 0.058, 24), paper, True), (T.solid_cone((0.100, 0, 0), (0.135, 0, 0), 0.058, 0.058, 24), paper, True),
                  (T.solid_cone((-0.150, 0, 0), (-0.135, 0, 0), 0.020, 0.034, 16), glow, True), (T.solid_cone((0.135, 0, 0), (0.150, 0, 0), 0.034, 0.020, 16), glow, True),
                  (T.solid_torus(0.057, 0.013, seg=24, sides=8, xf=Matrix.Rotation(math.radians(90), 4, 'Y')), glow, True),
                  (T.solid_cone((0, -0.050, -0.030), (0, -0.068, -0.030), 0.036, 0.036, 18), glow, True),
                  (T.solid_box((0, -0.058, -0.068), (0.022, 0.006, 0.060)), glow, False)]
        return turned(parts, Matrix.Rotation(math.radians(24), 4, 'Y'))
    if kind == "ready":         # a ring with a thick tick across it
        parts += [(T.solid_torus(0.138, 0.024, xf=T.FACE), glow, True), (T.solid_bar((-0.078, 0.004), (-0.022, -0.062), 0.050, 0.050), glow, False),
                  (T.solid_bar((-0.022, -0.062), (0.086, 0.070), 0.050, 0.050), glow, False), (T.solid_sphere((-0.022, 0, -0.062), 0.034, 16), glow, True)]
        return parts
    f = max(0.05, 1.0 - phase)  # an hourglass: glass bulbs, the sand in the state's colour running down
    parts += [(T.solid_cone((0, 0, 0.118), (0, 0, 0.006), 0.086, 0.010, 20), glass, True), (T.solid_cone((0, 0, -0.118), (0, 0, -0.006), 0.086, 0.010, 20), glass, True),
              (T.solid_cone((0, 0, 0.006 + 0.112 * f), (0, 0, 0.004), 0.088 * f, 0.011, 20), glow, True),
              (T.solid_cone((0, 0, -0.120), (0, 0, -0.120 + 0.10 * (1.0 - f) + 0.008), 0.089, 0.089 * f + 0.004, 20), glow, True),
              (T.solid_cone((0, 0, 0.118), (0, 0, 0.142), 0.106, 0.106, 20), wood, False), (T.solid_cone((0, 0, -0.142), (0, 0, -0.118), 0.106, 0.106, 20), wood, False)]
    parts += [(T.solid_cone((0.092 * math.cos(a), 0.092 * math.sin(a), -0.120), (0.092 * math.cos(a), 0.092 * math.sin(a), 0.120), 0.009, 0.009, 8), wood, False)
              for a in (math.radians(30), math.radians(150), math.radians(270))]
    return parts


def relief(kind, glow, phase):
    """The symbol raised on a plaque's face (the face is at y = -0.016): thick, simple, the state's colour unlit."""
    paper, ink = mat(T.PAPER, lit=True), mat(T.INK, lit=True)
    y = -0.026
    if kind == "offer":
        parts = [(T.solid_box((0, y, 0), (0.150, 0.016, 0.170)), paper, False)]
        parts += [(T.solid_cone((-0.092, y, z), (0.092, y, z), 0.022, 0.022, 14), glow, True) for z in (0.092, -0.092)]
        parts += [(T.solid_box((0 if z > -0.02 else -0.022, y - 0.010, z), (0.096 if z > -0.02 else 0.052, 0.004, 0.014)), ink, False) for z in (0.042, 0.010, -0.022)]
        return parts + [(T.solid_cone((0.040, y - 0.008, -0.052), (0.040, y - 0.016, -0.052), 0.024, 0.024, 14), glow, True)]
    if kind == "ready":
        return [(T.solid_torus(0.098, 0.013, seg=32, sides=8, xf=Matrix.Translation((0, y, 0)) @ T.FACE), glow, True),
                (T.solid_bar((-0.058, 0.004), (-0.018, -0.046), 0.038, 0.022, y), glow, False), (T.solid_bar((-0.018, -0.046), (0.064, 0.052), 0.038, 0.022, y), glow, False)]
    f = math.sqrt(max(0.03, 1.0 - phase))
    flat = Matrix.Translation((0, y, 0)) @ Matrix.Diagonal((1.0, 0.22, 1.0, 1))
    parts = [(T.solid_cone((0, 0, 0.088), (0, 0, 0.004), 0.066, 0.009, 18), mat(GLASS, lit=True), True), (T.solid_cone((0, 0, -0.088), (0, 0, -0.004), 0.066, 0.009, 18), glow, True),
             (T.solid_cone((0, 0, 0.004 + 0.084 * f), (0, 0, 0.003), 0.066 * f, 0.010, 18), glow, True)]
    parts = turned(parts, flat)
    return parts + [(T.solid_box((0, y, z), (0.160, 0.020, 0.020)), glow, False) for z in (0.100, -0.100)]


def runes_on_circle(glow, radius, phase, upright, count=8, size=0.20, depth=0.008):
    """Small raised runes round a circle: on a plaque's face (upright) or on a ring lying flat."""
    parts = []
    glyphs = list(T.RUNES.values())
    for i in range(count):
        a = math.radians(360.0 * i / count + 45.0 * phase)
        c = Vector((radius * math.cos(a), radius * math.sin(a)))
        rot = Matrix.Rotation(a - math.pi / 2, 2)
        for p0, p1 in glyphs[i % 3]:
            q0, q1 = c + rot @ (Vector(p0) * size), c + rot @ (Vector(p1) * size)
            bm = T.solid_bar(q0, q1, 0.009, depth, -0.020 if upright else 0.0)
            if not upright:
                bm.transform(Matrix.Rotation(math.radians(-90), 4, 'X'))      # from standing to lying flat
            parts.append((bm, glow, False))
    return parts


def sign2(seed, kind, phase):
    rgb = T.STATE[kind]
    glow = mat(rgb, strength=0.55 if kind == "progress" else 0.95)
    if seed == 11:      # the thing itself, turning slowly, its colour lit from within
        return turned(thing(kind, glow, phase), Matrix.Rotation(math.radians(360.0 * phase), 4, 'Z'))
    if seed == 23:      # a round plaque in an iron band, the symbol raised on it, small runes round the rim; it turns to face you
        parts = [(T.solid_cone((0, -0.016, 0), (0, 0.016, 0), 0.170, 0.170, 36), mat(T.WOOD, lit=True), False),
                 (T.solid_torus(0.172, 0.017, xf=T.FACE), mat(T.IRON, lit=True), True)]
        return parts + relief(kind, glow, phase) + runes_on_circle(glow, 0.140, phase, True, size=0.15, depth=0.006)
    # the thing itself, turned to face you, over a thin ring of runes that turns
    ring = [(T.solid_torus(0.200, 0.010, seg=48, sides=8), mat(T.IRON, lit=True), True)] + runes_on_circle(glow, 0.200, phase, False, size=0.17, depth=0.030)
    return thing(kind, glow, phase) + turned(ring, Matrix.Translation((0, 0, -0.205)))


def parts_for(form, seed, kind, phase, rng):
    return icon2(seed, kind, phase, rng) if form == "mark-icon-b-v2" else sign2(seed, kind, phase)


def emit_mark(form, parts, xf, lamp_at=None, rgb=None, energy=0.0):
    tris, slots = 0, set()
    for bm, m, smooth in parts:
        ob = T.emit(bm, m, xf, smooth=smooth, shadow=(form == "mark-sign-b-v2"))
        tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
        slots.add(m.name)
    if lamp_at is not None and energy > 0:
        lamp = bpy.data.objects.new("own", bpy.data.lights.new("own", 'POINT'))
        lamp.location, lamp.data.color, lamp.data.energy, lamp.data.shadow_soft_size = lamp_at, rgb, energy, 0.1
        bpy.context.scene.collection.objects.link(lamp)
    return tris, len(slots)


def new_scene(w, h):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    T._mats.clear()
    sc = bpy.context.scene
    for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            sc.render.engine = engine
            break
        except Exception:
            pass
    sc.view_settings.view_transform = 'Standard'
    sc.render.image_settings.file_format = 'PNG'
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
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
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, world, sun, cam


def frames(form, seed, out, key):
    """The nine-figure scene of round 1, by day and by night."""
    sc, world, sun, cam = new_scene(T.W, T.H)
    torch = bpy.data.objects.new("torch", bpy.data.lights.new("torch", 'POINT'))
    torch.location, torch.data.color = (0.4, 2.4, 2.3), (1.0, 0.62, 0.30)
    sc.collection.objects.link(torch)
    cam.data.sensor_fit, cam.data.angle_y = 'VERTICAL', math.radians(T.FOV_V)
    cam.data.clip_start, cam.data.clip_end = 0.1, 500
    cam.location, cam.rotation_euler = (0, 0, T.EYE), (math.radians(90), 0, 0)
    ground = bmesh.new()
    bmesh.ops.create_grid(ground, x_segments=1, y_segments=1, size=200)
    T.emit(ground, mat((0.16, 0.24, 0.09), lit=True), Matrix.Identity(4))
    rng = random.Random(seed)
    half_w = math.tan(math.radians(T.FOV_V) * 0.5) * T.W / T.H
    where = []
    for row, d in enumerate(T.DISTANCES):
        for col, kind in enumerate(T.KINDS):
            theta = math.atan(T.FRACTIONS[row][col] * half_w)
            feet = Vector((d * math.sin(theta), d * math.cos(theta), 0.0))
            yaw = math.atan2(-feet.x, feet.y)
            T.figure(feet, yaw)
            s = T.scale_at(d)
            centre = Vector((feet.x, feet.y, T.BOTTOM + 0.5 * T.SIDE * s))
            phase = FRAME_PHASE[kind]
            if form == "mark-icon-b-v2":
                look = (Vector((0, 0, T.EYE)) - centre).normalized()
                rot = (-look).to_track_quat('Y', 'Z').to_matrix().to_4x4()
            else:
                rot = Matrix.Rotation(yaw, 4, 'Z')        # the sign's own turning, where it has one, is inside its parts
            xf = Matrix.Translation(centre) @ rot @ Matrix.Diagonal((s, s, s, 1))
            sign = form == "mark-sign-b-v2"
            tris, slots = emit_mark(form, parts_for(form, seed, kind, phase, random.Random(seed * 7 + col)), xf,
                                    centre if sign else None, T.STATE[kind], (2.0 if kind == "progress" else 4.0) * s * s if sign else 0.0)
            bpy.context.view_layer.update()
            f2, m2 = world_to_camera_view(sc, cam, feet), world_to_camera_view(sc, cam, centre)
            where.append({"kind": kind, "distance": d, "scale": round(s, 3), "feet": [round(f2.x * T.W, 1), round((1 - f2.y) * T.H, 1)],
                          "mark": [round(m2.x * T.W, 1), round((1 - m2.y) * T.H, 1)], "tris": tris, "materials": slots,
                          "mark_px": round(T.SIDE * s * (T.H * 0.5) / (math.tan(math.radians(T.FOV_V) * 0.5) * feet.y), 1)})
    for night in (False, True):
        T.light(world, sun, torch, night)
        sc.render.filepath = os.path.join(out, key + ("-night.png" if night else "-day.png"))
        bpy.ops.render.render(write_still=True)
    return where, sc.render.engine


def strip(form, seed, out, key):
    """Six moments of one cycle, a row per mark, seen square on against a dusk backdrop; nothing is named."""
    cell, cols, rows = 0.78, STRIP_PHASES, 3
    w, h = 1920, 960
    sc, world, sun, cam = new_scene(w, h)
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value, bg.inputs["Strength"].default_value = (0.30, 0.36, 0.50, 1), 0.9
    sun.data.energy, sun.data.color = 2.2, (1.0, 0.95, 0.88)
    sun.rotation_euler = (math.radians(58), 0, math.radians(-24))
    cam.data.type, cam.data.ortho_scale = 'ORTHO', cell * cols
    cam.data.clip_start, cam.data.clip_end = 0.1, 50
    cam.location, cam.rotation_euler = (0, -6, 0), (math.radians(90), 0, 0)
    back = bmesh.new()
    bmesh.ops.create_grid(back, x_segments=1, y_segments=1, size=6)
    T.emit(back, mat((0.055, 0.070, 0.115)), Matrix.Translation((0, 0.9, 0)) @ Matrix.Rotation(math.radians(90), 4, 'X'), shadow=False)
    for r, kind in enumerate(T.KINDS):
        for c in range(cols):
            phase = c / cols
            centre = Vector(((c - (cols - 1) / 2) * cell, 0, ((rows - 1) / 2 - r) * cell * (h / w) * cols / rows))
            sign = form == "mark-sign-b-v2"
            emit_mark(form, parts_for(form, seed, kind, phase, random.Random(seed * 7)), Matrix.Translation(centre),
                      centre + Vector((0, -0.25, 0.05)) if sign else None, T.STATE[kind], 1.5 if sign else 0.0)
    sc.render.filepath = os.path.join(out, key + "-strip.png")
    bpy.ops.render.render(write_still=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out = args[0]
    os.makedirs(out, exist_ok=True)
    only = set(args[1:])
    for form, takes in TAKES.items():
        for seed, name in takes.items():
            key = "%s-s%d" % (form, seed)
            if only and key not in only:
                continue
            where, engine = frames(form, seed, out, key)
            strip(form, seed, out, key)
            what = "The flat icon, round 2" if form == "mark-icon-b-v2" else "The small solid sign, round 2"
            json.dump({"form": form, "seed": seed, "name": name, "title": "%s  ·  take %s: %s" % (what, {11: "A", 23: "B", 37: "C"}[seed], name),
                       "w": T.W, "h": T.H, "fov_v": T.FOV_V, "figures": where, "strip": {"phases": STRIP_PHASES, "rows": list(T.KINDS)},
                       "reading": [READING[k] for k in T.KINDS], "blender": bpy.app.version_string, "engine": engine},
                      open(os.path.join(out, key + ".json"), "w", encoding="utf-8"), indent=1)
            print("mark_takes2: %s (%s) rendered" % (key, name))


if __name__ == "__main__":
    main()
