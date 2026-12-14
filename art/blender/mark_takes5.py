"""ASSET-001 The mark a townsperson carries, ROUND 4: round 3's coil pushed toward TortalPortal's twirl.

    blender -b --factory-startup --python-exit-code 1 -P mark_takes5.py -- <ABSOLUTE out dir> <runes dir> <bodies dir> [key ...]

The owner on round 3's take B (the coil), read from the page's database: "more of this, see the tortal portal twirl".

What TortalPortal's twirl is (TortalPortal/VFX/TortalPortalRuneVFX.cs, layer 5, read in full; nothing of that repo is changed):
an invisible HEAD circles the gate and DROPS its trail where it passes: a dense ribbon of soft glow (one blob every 0.10 m,
gone in about a second) with rune glyphs strung sparsely along it (each a different glyph, at any turn, living about two
seconds), nothing launched, everything fading in and out where it was dropped. The head's height wanders on a slow sine,
so the ribbon weaves round the stone instead of drawing a flat hoop. It is two particle systems, fed by hand.

What changes from round 3's take B: there the runes sat evenly on two fixed strands and only rose. Here a head (or two,
or three) runs round the person and the runes hang where it dropped them, on a glowing ribbon that thins out behind it,
rising AND falling; and the runes sit at any turn, as the portal's do. The ring at the feet, its symbols and the dark band
under it are round 3's. Three takes (11, 23, 37): how full the twirl is, how fast and how tall, how much ring stays.

Still stills and strips: motion is NOT ASSESSED until it is seen in the game.
"""
import json
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import mark_takes3 as M  # noqa: E402
import mark_takes4 as R  # noqa: E402

# heads, turns a second (the head's speed), how low and how high it weaves (m), ring glyphs on the ground, motes
TAKES = {
    11: {"name": "one ribbon, the whole ring", "heads": 1, "omega": 2.2, "low": 0.35, "high": 1.35, "ring": 12, "motes": 0,
         "changed": "Changed from round 3's take B: its two fixed strands of evenly spaced runes are gone. ONE head runs round the person, knee to shoulder, and its trail hangs where it "
                    "was dropped. Taken from TortalPortal: the dropped trail (a glow blob every 0.10 m, runes strung along it, each at its own turn), the slow weave up and down, the fade. "
                    "The ring at the feet is round 3's, whole."},
    23: {"name": "two ribbons, taller and faster", "heads": 2, "omega": 2.8, "low": 0.20, "high": 1.65, "ring": 12, "motes": 0,
         "changed": "Changed from round 3's take B: the same two strands in number, but no longer fixed: TWO heads chase each other round the person, ankle to head, a quarter faster than "
                    "take A, each dropping its own ribbon. Taken from TortalPortal: the dropped trail, the weave, the fade, and its many shades of one colour. The ring at the feet is round 3's, whole."},
    37: {"name": "three ribbons, the ring pared back", "heads": 3, "omega": 3.2, "low": 0.15, "high": 1.80, "ring": 4, "motes": 8,
         "changed": "Changed from round 3's take B: THREE heads, the fastest and tallest (ankle to over the head), so the person stands in a cage of runes; the ring on the ground is pared "
                    "back to its circle and the four symbols. Taken from TortalPortal: the dropped trail, the weave, the fade, its shades, and its slow embers rising from the ground."},
}
RADIUS_TWIRL = 0.47
GLOW_STEP, GLOW_LIFE = 0.10, 1.0            # TortalPortal: a glow blob every 0.10 m, alive 0.7 to 1.1 s
RUNE_STEP, RUNE_LIFE = 0.20, 2.0            # TortalPortal: runes every 0.55 / (intensity x density) m (0.18 at its defaults), alive 1.5 to 2.3 s


def fade(u):
    """TortalPortal's FadeInOut: in quickly, out over the rest of the life."""
    return min(1.0, u / 0.10) * (1.0 - u) ** 1.25


def height(theta, k, low, high):
    """The head's slow vertical wander (the portal's sin(angle x 0.6)), per head."""
    mid, amp = (low + high) * 0.5, (high - low) * 0.5
    return mid + amp * math.sin(theta * 0.6 + k * 2.1)


def hashed(seed, k, j):
    return random.Random((seed * 1000003) ^ (k * 7919) ^ (j * 104729))


def tone(rgb, r):
    """Many-toned, as the portal's veil is: a shade either side of the mark's colour."""
    t = r.choice((0.86, 1.0, 1.0, 1.12))
    return tuple(min(1.0, c * t + (0.10 if t > 1 else 0.0)) for c in rgb)


def marked(whole, seed, kind, at, yaw, phase, cam_at, up=Vector((0, 0, 1)), action=None, lamp_ok=True, size=1.0):
    take = TAKES[seed]
    rgb = M.STATE[kind]
    quiet = 0.6 if kind == "progress" else 1.0
    speed = take["omega"] * (1.45 if kind == "ready" else 0.70 if kind == "progress" else 1.0)     # ready whips, in progress lazes
    body_id, act = M.BODY[kind]
    arm, meshes = M.body(body_id, action or act, 1)
    M.stand(arm, at, yaw)
    up = Vector(up)
    lean = Vector((0, 0, 1)).rotation_difference(up).to_matrix().to_4x4()
    base = Matrix.Translation(Vector(at) + up * M.LIFT) @ lean
    rng = random.Random(seed * 131 + M.KINDS.index(kind))
    turn = math.radians(-60.0 * phase + 15.0)                  # the ring on the ground turns against the twirl, as the portal's sigil does
    glow = 2.6 * quiet
    # at the feet: round 3's dark band, pool, circle and ring (take C keeps only the circle and the four symbols)
    M.emit(R.annulus(0.36 * size, 0.66 * size), M.glow_mat((0.012, 0.012, 0.02), 1.0, 0.42), base @ Matrix.Translation((0, 0, -0.004)), shadow=False, name="band")
    M.emit(M.plane(1.05 * size), R.additive(R.tex("soft"), rgb, 0.50 * quiet), base, shadow=False, name="pool")
    M.emit(R.annulus(0.598 * size, 0.612 * size), R.additive("", rgb, 1.6 * quiet), base @ Matrix.Translation((0, 0, 0.004)), shadow=False, name="circle")
    if take["ring"] == 12:
        R.rune_ring(base, rgb, rng, kind, 0.50 * size, 12, 0.082 * size, turn, glow, True)
    else:
        for q in range(4):
            a = turn + math.pi / 2 * q
            xf = base @ Matrix.Translation((0.50 * size * math.cos(a), 0.50 * size * math.sin(a), 0.002)) @ Matrix.Rotation(a + math.pi / 2, 4, 'Z')
            M.emit(M.plane(0.082 * 1.55 * size), R.additive(R.tex("sym-" + kind), rgb, glow * 0.8), xf, shadow=False, name="glyph")
    # the twirl: each head runs round the person and its trail hangs where it was dropped
    heads = take["heads"] if lamp_ok else max(1, take["heads"] - 1)          # one ribbon fewer beyond 15 m
    r = RADIUS_TWIRL * size
    d_glow, d_rune = GLOW_STEP / RADIUS_TWIRL, RUNE_STEP / RADIUS_TWIRL       # the drop spacing as an angle
    for k in range(heads):
        head = 2 * math.pi * (phase * 1.0 + k / heads) + 0.6 * seed           # the strip's six moments are one turn of the head
        for j in range(int(math.floor(head / d_glow)), int(math.floor((head - speed * GLOW_LIFE) / d_glow)), -1):
            theta = j * d_glow
            u = (head - theta) / (speed * GLOW_LIFE)
            pr = hashed(seed, k, j)
            pos = Vector(at) + Vector((r * math.cos(theta), r * math.sin(theta), height(theta, k, take["low"], take["high"])))
            M.emit(M.plane((0.050 + 0.030 * pr.random()) * size), R.additive(R.tex("soft"), rgb, 2.2 * quiet * fade(u)), R.facing(pos, cam_at, 0.0), shadow=False, name="ribbon")
        for j in range(int(math.floor(head / d_rune)), int(math.floor((head - speed * RUNE_LIFE) / d_rune)), -1):
            theta = j * d_rune
            u = (head - theta) / (speed * RUNE_LIFE)
            pr = hashed(seed, k + 50, j)
            f = fade(u)
            if f < 0.05:
                continue
            pos = Vector(at) + Vector((r * math.cos(theta), r * math.sin(theta), height(theta, k, take["low"], take["high"])))
            name = "sym-" + kind if pr.random() < 0.16 else "rune-%02d" % pr.randrange(16)
            M.emit(M.plane((0.060 + 0.035 * pr.random()) * size), R.additive(R.tex(name), tone(rgb, pr), glow * f),
                   R.facing(pos, cam_at, pr.uniform(0, 2 * math.pi) if not name.startswith("sym") else pr.uniform(-0.3, 0.3)), shadow=False, name="twirl")
    # the portal's motes, for the fullest take: slow embers rising out of the ring
    for i in range(take["motes"] if lamp_ok else 0):
        pr = hashed(seed, 99, i + 1000 * M.KINDS.index(kind))
        u = (phase + pr.random()) % 1.0
        a, rr = pr.uniform(0, 2 * math.pi), pr.uniform(0.15, 0.58) * size
        pos = Vector(at) + Vector((rr * math.cos(a), rr * math.sin(a), 0.05 + 1.2 * u))
        M.emit(M.plane(0.022 * size), R.additive(R.tex("soft"), rgb, 2.4 * quiet * fade(u)), R.facing(pos, cam_at, 0.0), shadow=False, name="mote")
    return arm


def cost(take):
    """What one marked person is in the game, counted the way TortalPortal builds its twirl: particles alive at once, in two systems."""
    glow = int(take["heads"] * take["omega"] * GLOW_LIFE / (GLOW_STEP / RADIUS_TWIRL) + 0.5)
    runes = int(take["heads"] * take["omega"] * RUNE_LIFE / (RUNE_STEP / RADIUS_TWIRL) + 0.5)
    return {"glow": glow, "runes": runes, "motes": take["motes"], "ground": 3 + (1 if take["ring"] == 12 else 0), "systems": 2 + (1 if take["motes"] else 0)}


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out, M.ARGS["tex"], M.ARGS["bodies"] = args[0], args[1], args[2]
    os.makedirs(out, exist_ok=True)
    only = set(args[3:])
    M.marked = marked
    for seed, take in TAKES.items():
        key = "mark-twirl-s%d" % seed
        if only and key not in only:
            continue
        R._add.clear()
        where, engine = M.frames_nine("mark-twirl", seed, out, key)
        for name in ("side", "above", "crowd", "slope", "stairs", "grass"):
            R._add.clear()
            M.panel("mark-twirl", seed, out, key, name)
        R._add.clear()
        M.strip("mark-twirl", seed, out, key)
        c = cost(take)
        json.dump({"key": key, "seed": seed, "name": take["name"], "title": "The rune twirl  ·  take %s: %s" % ({11: "A", 23: "B", 37: "C"}[seed], take["name"]),
                   "cost": "What it costs in the game, built as TortalPortal builds its twirl: %d particle systems for each marked person (about %d glow and %d rune particles "
                           "alive at once%s) and %d flat pieces on the ground; no light, no shader of its own, nothing sent or saved. Round 3's take B was 14 sprites."
                           % (c["systems"], c["glow"], c["runes"], ", %d motes" % c["motes"] if c["motes"] else "", c["ground"]),
                   "subtitle": take["changed"],
                   "strip_title": "Six moments of one turn, left to right: the head runs round and its ribbon hangs where it was dropped. Nothing is named here, on purpose.",
                   "counts": c, "take": take, "w": M.W, "h": M.H, "fov_v": M.FOV_V, "figures": where,
                   "panels": ["side", "above", "crowd", "slope", "stairs", "grass"], "blender": bpy.app.version_string, "engine": engine},
                  open(os.path.join(out, key + ".json"), "w", encoding="utf-8"), indent=1)
        print("mark_takes5: %s (%s) rendered; cost %s" % (key, take["name"], c))


if __name__ == "__main__":
    main()
