"""ring_prep.py <drawn dir> <out dir>: turn the drawn ring and symbol takes into the textures the previews lay on the ground.

Plain Python (Pillow, numpy); no Blender. Reads the picture model's takes as they were drawn (a ring or a symbol in white
light on flat black) and writes, per ring style, seed and mark:

    <style>-s<seed>-<mark>.png        RGBA: the ring with the mark's symbol set into it at its four quarters, the light
                                      tinted to the mark's colour (gold an offer, green ready, grey in progress)
    <style>-s<seed>-<mark>-glow.png   grey: where the light is (what shines at night)
    sigil-s<seed>-<mark>.png          RGBA: the symbol alone, tinted (for a small standing stone)

Nothing is painted here: the black is keyed out, the white light is tinted, the symbol is laid over the ring. The drawn
takes themselves are never changed.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

STATE = {"offer": (0.98, 0.74, 0.18), "ready": (0.30, 0.90, 0.52), "progress": (0.78, 0.82, 0.88)}
SIGIL = {"offer": "sigil-scroll", "ready": "sigil-tick", "progress": "sigil-hourglass"}
STYLES = ("ring-stone", "ring-iron", "ring-light")
SEEDS = (11, 23, 37)
SIZE = 1024


def ramp(x, lo, hi):
    return np.clip((x - lo) / (hi - lo), 0.0, 1.0)


def load(path):
    return np.asarray(Image.open(path).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS), dtype=np.float32) / 255.0


def light_of(rgb):
    """Where the picture is white light: bright and nearly colourless."""
    v, lo = rgb.max(-1), rgb.min(-1)
    sat = (v - lo) / (v + 1e-4)
    return ramp(v, 0.55, 0.92) * (1.0 - ramp(sat, 0.25, 0.60))


def ring_layers(rgb):
    """(colour, alpha, light): the black ground keyed out, softly."""
    v = rgb.max(-1)
    alpha = ramp(v, 0.035, 0.16)
    return rgb, alpha, light_of(rgb)


def band(alpha):
    """The ring's inner and outer radius, as fractions of the half picture, from where it is solid."""
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]
    r = np.hypot(xx - SIZE / 2 + 0.5, yy - SIZE / 2 + 0.5) / (SIZE / 2)
    bins = np.clip((r * 200).astype(int), 0, 219)
    mean = np.bincount(bins.ravel(), weights=alpha.ravel(), minlength=220) / np.maximum(np.bincount(bins.ravel(), minlength=220), 1)
    solid = np.where(mean[:200] > 0.35)[0]
    if len(solid) == 0:
        return 0.6, 0.9
    return solid.min() / 200.0, min(1.0, solid.max() / 200.0)


def sigil_mask(rgb):
    v = rgb.max(-1)
    m = ramp(v, 0.30, 0.80)
    ys, xs = np.where(m > 0.5)
    if len(xs) == 0:
        return np.zeros((8, 8), np.float32)
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    side = max(x1 - x0, y1 - y0)
    cx, cy = (x0 + x1) // 2, (y0 + y1) // 2
    half = side // 2 + 6
    pad = np.pad(m, half + 8)
    return pad[cy + 8:cy + 8 + 2 * half, cx + 8:cx + 8 + 2 * half]


def paste(dst_rgb, dst_a, dst_l, mask, rgb, cx, cy, turn, patch):
    """Lay a symbol (a mask of light) at a point of the ring, its top towards the ring's centre, on a dark round patch."""
    img = Image.fromarray((mask * 255).astype(np.uint8)).rotate(turn, resample=Image.BICUBIC, expand=False)
    m = np.asarray(img, dtype=np.float32) / 255.0
    h, w = m.shape
    x0, y0 = int(cx - w / 2), int(cy - h / 2)
    yy, xx = np.mgrid[0:h, 0:w]
    disc = 1.0 - ramp(np.hypot(xx - w / 2, yy - h / 2), w * 0.50, w * 0.56)
    sl = (slice(max(0, y0), min(SIZE, y0 + h)), slice(max(0, x0), min(SIZE, x0 + w)))
    ms = (slice(sl[0].start - y0, sl[0].stop - y0), slice(sl[1].start - x0, sl[1].stop - x0))
    d, mm = disc[ms] * patch, m[ms]
    base = np.array([0.045, 0.045, 0.055], np.float32)
    dst_rgb[sl] = dst_rgb[sl] * (1 - d[..., None]) + base * d[..., None]
    dst_a[sl] = np.maximum(dst_a[sl], d)
    dst_l[sl] = dst_l[sl] * (1 - d)
    dst_rgb[sl] = dst_rgb[sl] * (1 - mm[..., None]) + np.array(rgb, np.float32) * mm[..., None]
    dst_a[sl] = np.maximum(dst_a[sl], mm)
    dst_l[sl] = np.maximum(dst_l[sl], mm)


def main(argv):
    src, out = argv[0], argv[1]
    os.makedirs(out, exist_ok=True)
    made = 0
    for seed in SEEDS:
        sig = {k: sigil_mask(load(os.path.join(src, f"{SIGIL[k]}-s{seed}.png"))) for k in STATE}
        for kind, rgb in STATE.items():        # the symbol alone, for a small standing stone
            m = np.asarray(Image.fromarray((sig[kind] * 255).astype(np.uint8)).resize((256, 256), Image.LANCZOS), dtype=np.float32) / 255.0
            Image.fromarray((np.dstack([np.tile(np.array(rgb, np.float32), (256, 256, 1)), m]) * 255).astype(np.uint8), "RGBA").save(
                os.path.join(out, f"sigil-s{seed}-{kind}.png"))
        for style in STYLES:
            base, alpha, light = ring_layers(load(os.path.join(src, f"{style}-s{seed}.png")))
            r_in, r_out = band(alpha)
            for kind, rgb in STATE.items():
                tint = np.array(rgb, np.float32)
                v = base.max(-1, keepdims=True)
                col = base * (1 - light[..., None]) + tint * v * light[..., None]
                a, l = alpha.copy(), light.copy()
                # the symbol at the four quarters, on the ring's own line, as large as the picture allows
                side = int(SIZE * 0.27)
                r_mid = (r_in + r_out) / 2 * SIZE / 2
                r_mid = min(r_mid, SIZE / 2 - side * 0.56)
                small = np.asarray(Image.fromarray((sig[kind] * 255).astype(np.uint8)).resize((side, side), Image.LANCZOS), dtype=np.float32) / 255.0
                for q in range(4):
                    ang = np.radians(90 * q)
                    cx, cy = SIZE / 2 + r_mid * np.sin(ang), SIZE / 2 + r_mid * np.cos(ang)      # q 0 is the picture's lower middle
                    paste(col, a, l, small, rgb, cx, cy, 90 * q, 0.92 if style != "ring-light" else 0.55)      # turned so its top points at the centre
                rgba = np.dstack([np.clip(col, 0, 1), np.clip(a, 0, 1)])
                Image.fromarray((rgba * 255).astype(np.uint8), "RGBA").save(os.path.join(out, f"{style}-s{seed}-{kind}.png"))
                Image.fromarray((np.clip(l, 0, 1) * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(1.2)).save(
                    os.path.join(out, f"{style}-s{seed}-{kind}-glow.png"))
                made += 1
            print(f"ring_prep: {style}-s{seed}: band {r_in:.2f} to {r_out:.2f} of the half picture")
    print(f"ring_prep: {made} ring textures -> {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
