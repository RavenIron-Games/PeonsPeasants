"""rune_prep.py <Njord's NjordRuneTextureGenerator.cs> <out dir>: the studio's own rune glyphs, as textures for the previews.

The owner (2026-12-13, typed to this session): "think more runes vfx like WoV, Njord, etc". So the mark is drawn in the
studio's rune VFX language, and its glyphs are not redrawn by me: this script READS the 16 rune patterns out of Njord's
generator (the DrawLine / DrawCircle calls of each `case`) and rasterises them the way that file does: a dim, wider glow
pass under a full, thinner stroke, on a clear ground. Wings of the Valkyrie's generator draws the same family.

It also draws the three object symbols the owner kept (a scroll, a tick, an hourglass) in the SAME two-pass line style, so
they sit among the runes as one hand. Everything is written white: the previews tint it to the mark's colour.

    rune-00.png .. rune-15.png   256 x 256 RGBA (Njord's 128 grid, doubled)
    sym-offer.png, sym-ready.png, sym-progress.png   256 x 256 RGBA
    soft.png                     a soft round pool of light (Njord's GenerateSoftTrail falloff)
Plain Python with Pillow and numpy; no Blender.
"""
import os
import re
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

S = 2           # the 128 grid drawn at twice the size
N = 128 * S


def draw(calls):
    """calls: (x0, y0, x1, y1, thickness, pass) in Njord's 128 grid, y up as Unity's texture rows are."""
    glow, stroke = Image.new("L", (N, N), 0), Image.new("L", (N, N), 0)
    for x0, y0, x1, y1, t, which in calls:
        d = ImageDraw.Draw(glow if which == "glow" else stroke)
        w = int(round((2 * t + 1) * S))
        p0, p1 = (x0 * S, N - 1 - y0 * S), (x1 * S, N - 1 - y1 * S)
        d.line([p0, p1], fill=255, width=w)
        for p in (p0, p1):
            d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=255)
    g, s = np.asarray(glow, np.float32) / 255.0, np.asarray(stroke, np.float32) / 255.0
    # Njord: glow = colour x 0.6 at alpha 0.6, then the stroke at full colour and alpha 1 over it
    value = np.maximum(g * 0.6, s)
    alpha = np.maximum(g * 0.6, s)
    # the game's bloom is on (libs-Tools MASTER_IMPLEMENTATIONS: Built-in RP, HDR, bloom): a wide, faint halo stands in for it here
    halo = np.asarray(Image.fromarray((s * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(7 * S)), np.float32) / 255.0
    alpha = np.maximum(alpha, np.clip(halo * 1.2, 0, 0.28))
    value = np.maximum(value, np.clip(halo * 1.2, 0, 0.28))
    rgba = np.dstack([value, value, value, alpha])
    return Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA")


def runes_from(cs_path):
    src = open(cs_path, encoding="utf-8-sig").read()
    body = src[src.index("switch (runeIndex)"):]
    cases = re.split(r"\bcase\s+(\d+)\s*:", body)[1:]
    out = {}
    for i in range(0, len(cases), 2):
        idx, text = int(cases[i]), cases[i + 1].split("break;")[0]
        calls = []
        for m in re.finditer(r"DrawLine\(tex,\s*(\d+),\s*(\d+),\s*(\d+),\s*(\d+),\s*(glow|stroke),\s*(\d+)\)", text):
            x0, y0, x1, y1, which, t = m.groups()
            calls.append((int(x0), int(y0), int(x1), int(y1), int(t), which))
        if calls:
            out[idx] = calls
    return out


def both(segs, glow=6, stroke=3):
    return [(*s, glow, "glow") for s in segs] + [(*s, stroke, "stroke") for s in segs]


# the three objects, in the runes' own hand: straight strokes on the 128 grid
SYMBOLS = {
    # a scroll: two rolled ends, the sheet between them, three lines of writing
    "offer": both([(30, 104, 98, 104), (30, 24, 98, 24), (38, 104, 38, 24), (90, 104, 90, 24), (24, 110, 30, 104), (104, 110, 98, 104), (24, 18, 30, 24), (104, 18, 98, 24),
                   (24, 110, 104, 110), (24, 18, 104, 18)], 6, 3)
             + both([(50, 82, 78, 82), (50, 64, 78, 64), (50, 46, 66, 46)], 4, 2),
    # a tick: one short stroke down, one long stroke up
    "ready": both([(26, 60, 52, 30), (52, 30, 104, 100)], 9, 5),
    # an hourglass: two plates, two crossing sides, the sand's line down the middle
    "progress": both([(32, 108, 96, 108), (32, 20, 96, 20), (38, 108, 90, 20), (90, 108, 38, 20)], 6, 3) + both([(52, 92, 76, 92), (64, 58, 64, 40)], 4, 2),
}


def soft():
    yy, xx = np.mgrid[0:N, 0:N]
    a = np.clip(1.0 - np.hypot(xx - N / 2 + 0.5, yy - N / 2 + 0.5) / (N / 2), 0, 1)
    a = (a * a * (3 - 2 * a)) ** 1.6
    return Image.fromarray((np.dstack([np.ones_like(a), np.ones_like(a), np.ones_like(a), a]) * 255).astype(np.uint8), "RGBA")


def main(argv):
    cs, out = argv[0], argv[1]
    os.makedirs(out, exist_ok=True)
    runes = runes_from(cs)
    for idx, calls in sorted(runes.items()):
        draw(calls).save(os.path.join(out, "rune-%02d.png" % idx))
    for kind, calls in SYMBOLS.items():
        draw(calls).save(os.path.join(out, "sym-%s.png" % kind))
    soft().save(os.path.join(out, "soft.png"))
    sheet = Image.new("RGB", (N * 8, N * 3), (14, 16, 26))
    names = ["rune-%02d.png" % i for i in sorted(runes)] + ["sym-offer.png", "sym-ready.png", "sym-progress.png", "soft.png"]
    for i, n in enumerate(names):
        im = Image.open(os.path.join(out, n))
        sheet.paste(im, ((i % 8) * N, (i // 8) * N), im)
    sheet.save(os.path.join(out, "_sheet.png"))
    print("rune_prep: %d runes read from %s, 3 symbols, 1 soft pool -> %s" % (len(runes), os.path.basename(cs), out))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
