"""ASSET-001 The mark a townsperson carries, ROUND 3: the studio's rune VFX at their feet and round them.

    blender -b --factory-startup --python-exit-code 1 -P mark_takes4.py -- <ABSOLUTE out dir> <runes dir> <bodies dir> [key ...]

The owner's words, in order (2026-12-13): "Mark the person, not the air"; "B & D with the cicle at there feet and the glow";
and, typed to this session, "think more runes vfx like WoV, Njord, etc". So: nothing floats over a head; a circle of runes of
light lies at the townsperson's feet and runes rise round them and dissolve, as they rise from Njord's wake and stream from
the Valkyrie's wings; the colour is the mark's (gold an offer, green ready to hand in, grey in progress); and the scroll,
the tick and the hourglass are drawn in the runes' own hand and set among them, so the meaning is not colour alone.

What is real here and what is not:
  - THE TOWNSFOLK are the mod's own approved bodies, in a frame of their own Work or Walk loop (mark_takes3.py: body, stand).
  - THE RUNES are Njord's, read out of Njord/VFX/NjordRuneTextureGenerator.cs by rune_prep.py and drawn its way (a dim wide
    glow pass under a full thin stroke). Blended additively, as Njord's and the Valkyrie's are.
  - THE MOTION is the house's: sprites from a pool that rise, slow, tumble a little and fade (Njord's fader). Here it is
    frozen into stills; a strip of six moments stands in for it. Motion in the game is NOT ASSESSED until it is seen there.
  - THE GROUND and THE LIGHT are Blender's, and the halo round each stroke stands in for the game's bloom. How it looks
    under the game's own light, grass, fog and bloom is NOT ASSESSED until it runs there.

Three takes (11, 23, 37): how much is going on round the person.
    11  quiet     a ring of runes at the feet, a pool of light, four runes rising at a time
    23  the coil  the ring, and two strands of runes winding up round the body
    37  strong    two rings turning against each other, more runes rising, the symbol among them, a ripple on "ready"
"""
import json
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import mark_takes3 as M  # noqa: E402

NAMES = {11: "quiet: a ring of runes, four rising", 23: "the coil: runes winding up round them", 37: "strong: two rings, more runes, a ripple"}
QUADS = {11: 6, 23: 14, 37: 21}          # what one marked person costs in the game: sprites from one shared pool, no light
_add = {}


def additive(tex, rgb, strength):
    """Light added to what is behind it (Njord's and the Valkyrie's blend: One One, no depth write), tinted to the mark's colour."""
    key = (tex, tuple(round(c, 3) for c in rgb), round(strength, 2))
    if key in _add:
        return _add[key]
    mat, nt, bsdf, out = M.nodes_of("add")
    nt.nodes.remove(bsdf)
    em, tr, add, mul = nt.nodes.new("ShaderNodeEmission"), nt.nodes.new("ShaderNodeBsdfTransparent"), nt.nodes.new("ShaderNodeAddShader"), nt.nodes.new("ShaderNodeMath")
    em.inputs["Color"].default_value = (*rgb, 1)
    mul.operation = 'MULTIPLY'
    mul.inputs[1].default_value = strength
    if tex:
        img = nt.nodes.new("ShaderNodeTexImage")
        img.image, img.extension = M.image(tex), 'CLIP'
        nt.links.new(img.outputs["Alpha"], mul.inputs[0])
    else:
        mul.inputs[0].default_value = 1.0
    nt.links.new(mul.outputs[0], em.inputs["Strength"])
    nt.links.new(em.outputs[0], add.inputs[0])
    nt.links.new(tr.outputs[0], add.inputs[1])
    nt.links.new(add.outputs[0], out.inputs["Surface"])
    M.blended(mat)
    _add[key] = mat
    return mat


def tex(name):
    return os.path.join(M.ARGS["tex"], name + ".png")


def annulus(r0, r1, n=72):
    bm = bmesh.new()
    ins = [bm.verts.new((r0 * math.cos(2 * math.pi * i / n), r0 * math.sin(2 * math.pi * i / n), 0)) for i in range(n)]
    outs = [bm.verts.new((r1 * math.cos(2 * math.pi * i / n), r1 * math.sin(2 * math.pi * i / n), 0)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((ins[i], outs[i], outs[j], ins[j]))
    return bm


def facing(pos, cam_at, roll):
    q = (Vector(cam_at) - Vector(pos)).to_track_quat('Z', 'Y')
    return Matrix.Translation(pos) @ q.to_matrix().to_4x4() @ Matrix.Rotation(roll, 4, 'Z')


def rune_ring(base, rgb, rng, kind, radius, count, half, turn, strength, symbols):
    """Glyphs of light lying on the ground in a circle, each with its top to the middle; every third is the mark's own symbol."""
    for i in range(count):
        a = turn + 2 * math.pi * i / count
        is_sym = symbols and i % 3 == 0
        name = "sym-" + kind if is_sym else "rune-%02d" % rng.randrange(16)
        h = half * (1.55 if is_sym else 1.0)
        xf = base @ Matrix.Translation((radius * math.cos(a), radius * math.sin(a), 0.002 * (i % 3))) @ Matrix.Rotation(a + math.pi / 2, 4, 'Z')
        M.emit(M.plane(h), additive(tex(name), rgb, strength * (0.80 if is_sym else 0.90)), xf, shadow=False, name="glyph")


def marked(whole, seed, kind, at, yaw, phase, cam_at, up=Vector((0, 0, 1)), action=None, lamp_ok=True, size=1.0):
    rgb = M.STATE[kind]
    quiet = 0.6 if kind == "progress" else 1.0                               # in progress is the quiet one
    breath = 1.0 + 0.22 * math.sin(2 * math.pi * phase * (2 if kind == "ready" else 1))
    body_id, act = M.BODY[kind]
    arm, meshes = M.body(body_id, action or act, 1)
    M.stand(arm, at, yaw)
    up = Vector(up)
    lean = Vector((0, 0, 1)).rotation_difference(up).to_matrix().to_4x4()
    base = Matrix.Translation(Vector(at) + up * M.LIFT) @ lean
    rng = random.Random(seed * 131 + M.KINDS.index(kind))
    turn = math.radians(60.0 * phase + 15.0)                                   # 10 degrees a second, six seconds across the strip
    glow = 2.6 * quiet * breath
    # at the feet: a faint dark band first (added light is lost on snow and pale stone: the band gives the runes something to stand on),
    # then a pool of light, a thin circle of light, and the ring of runes with the mark's symbol at its four quarters
    M.emit(annulus(0.36 * size, 0.66 * size), M.glow_mat((0.012, 0.012, 0.02), 1.0, 0.42), base @ Matrix.Translation((0, 0, -0.004)), shadow=False, name="band")
    M.emit(M.plane(1.05 * size), additive(tex("soft"), rgb, 0.50 * quiet * breath), base, shadow=False, name="pool")
    M.emit(annulus(0.598 * size, 0.612 * size), additive("", rgb, 1.6 * quiet * breath), base @ Matrix.Translation((0, 0, 0.004)), shadow=False, name="circle")
    rune_ring(base, rgb, rng, kind, 0.50 * size, 12, 0.082 * size, turn, glow, True)
    if seed == 37:      # a second, smaller ring turning the other way, and on "ready" a ripple running outward
        M.emit(annulus(0.352 * size, 0.362 * size), additive("", rgb, 1.2 * quiet), base @ Matrix.Translation((0, 0, 0.006)), shadow=False, name="circle")
        rune_ring(base, rgb, rng, kind, 0.285 * size, 8, 0.055 * size, -turn * 1.5, glow * 0.8, False)
        if kind == "ready":
            r = (0.62 + 0.38 * ((phase * 2.0) % 1.0)) * size
            M.emit(annulus(r, r + 0.02), additive("", rgb, 1.8 * (1.0 - (phase * 2.0) % 1.0)), base @ Matrix.Translation((0, 0, 0.008)), shadow=False, name="ripple")
    # round the body: runes that rise, slow and fade (fewer beyond 15 m)
    count = {11: 4, 23: 10, 37: 8}[seed]
    if not lamp_ok:
        count = max(3, count // 2)
    for j in range(count):
        if seed == 23:      # two strands winding up round the body
            u = (phase + j / count) % 1.0
            ang, r = 2 * math.pi * (1.15 * u + 0.5 * (j % 2)) + turn, 0.43 * size
        else:
            u = (phase + rng.random()) % 1.0
            ang, r = rng.uniform(0, 2 * math.pi) + 0.7 * u, rng.uniform(0.30, 0.52) * size
        h = 0.12 + 1.50 * (1.0 - (1.0 - u) ** 1.6)                              # quick off the ground, slowing as it rises (the fader's drag)
        fade = min(1.0, u / 0.12) * (1.0 - max(0.0, (u - 0.50) / 0.50)) ** 1.2
        if fade < 0.04:
            rng.random(), rng.random()
            continue
        is_sym = seed == 37 and j % 4 == 0
        name = "sym-" + kind if is_sym else "rune-%02d" % rng.randrange(16)
        half = (0.085 if is_sym else 0.062 + 0.025 * rng.random()) * size
        pos = Vector(at) + Vector((r * math.cos(ang), r * math.sin(ang), h))
        M.emit(M.plane(half), additive(tex(name), rgb, glow * fade), facing(pos, cam_at, math.radians(rng.uniform(-22, 22) + 30 * u)), shadow=False, name="rising")
    if seed == 23:          # the strands themselves: a faint thread of light under the runes
        for strand in (0, 1):
            for k in range(26):
                u = k / 26.0
                ang = 2 * math.pi * (1.15 * u + 0.5 * strand) + turn + 2 * math.pi * 1.15 * phase
                pos = Vector(at) + Vector((0.43 * size * math.cos(ang), 0.43 * size * math.sin(ang), 0.12 + 1.50 * (1.0 - (1.0 - u) ** 1.6)))
                M.emit(M.plane(0.035 * size), additive(tex("soft"), rgb, 1.3 * quiet * (1.0 - u)), facing(pos, cam_at, 0.0), shadow=False, name="thread")
    return arm


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out, M.ARGS["tex"], M.ARGS["bodies"] = args[0], args[1], args[2]
    os.makedirs(out, exist_ok=True)
    only = set(args[3:])
    M.marked = marked            # the scenes of mark_takes3 (nine people, the six cases, the strip) with this round's mark
    for seed in (11, 23, 37):
        key = "mark-runes-s%d" % seed
        if only and key not in only:
            continue
        _add.clear()
        where, engine = M.frames_nine("mark-runes", seed, out, key)
        for name in ("side", "above", "crowd", "slope", "stairs", "grass"):
            _add.clear()
            M.panel("mark-runes", seed, out, key, name)
        _add.clear()
        M.strip("mark-runes", seed, out, key)
        json.dump({"key": key, "seed": seed, "name": NAMES[seed], "quads": QUADS[seed], "w": M.W, "h": M.H, "fov_v": M.FOV_V, "figures": where,
                   "panels": ["side", "above", "crowd", "slope", "stairs", "grass"], "blender": bpy.app.version_string, "engine": engine},
                  open(os.path.join(out, key + ".json"), "w", encoding="utf-8"), indent=1)
        print("mark_takes4: %s (%s) rendered" % (key, NAMES[seed]))


if __name__ == "__main__":
    main()
