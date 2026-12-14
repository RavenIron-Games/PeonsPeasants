"""mark_sheets.py <render dir> <out dir>: one plate per take of the mark, from mark_takes.py's frames.

A plate is the day frame over the night frame, both whole and unscaled (1920 x 1080, as the game would draw them), each
with its distances and marks named and, under it, the six far marks enlarged so they can be judged without a zoom.
Plain Python with Pillow; no Blender. Writes <out dir>/<form>-s<seed>.png.
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

FORM = {"mark-icon": "A flat icon that faces you", "mark-sign": "A small solid sign", "mark-glow": "A glow"}
TAKE = {11: "A", 23: "B", 37: "C"}
SAYS = {"offer": "an offer", "ready": "ready to hand in", "progress": "in progress"}
HEAD, STRIP, ZOOM, CROP = 104, 272, 3.5, 60
CYCLE_HEAD, CYCLE_FOOT = 92, 160
INK, MUTED, BG, LINE = (236, 232, 225), (167, 161, 171), (18, 17, 19), (46, 43, 50)


def font(size, bold=False):
    for name in (("segoeuib.ttf", "arialbd.ttf") if bold else ("segoeui.ttf", "arial.ttf")):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default()


def label(draw, xy, text, f, fill=INK, anchor="ma"):
    x, y = xy
    box = draw.textbbox((x, y), text, font=f, anchor=anchor)
    draw.rectangle((box[0] - 6, box[1] - 3, box[2] + 6, box[3] + 4), fill=(18, 17, 19))
    draw.text((x, y), text, font=f, fill=fill, anchor=anchor)


def plate(render, key, out):
    info = json.load(open(os.path.join(render, key + ".json"), encoding="utf-8"))
    w, h = info["w"], info["h"]
    cycle_path = os.path.join(render, key + "-strip.png")
    cycle = Image.open(cycle_path).convert("RGB") if os.path.exists(cycle_path) else None
    extra = (CYCLE_HEAD + cycle.height + CYCLE_FOOT) if cycle else 0
    sheet = Image.new("RGB", (w, HEAD + 2 * (h + STRIP) + extra), BG)
    d = ImageDraw.Draw(sheet)
    d.text((28, 16), info.get("title") or f"{FORM[info['form']]}  ·  take {TAKE[info['seed']]}: {info['name']}", font=font(40, True), fill=INK)
    d.text((28, 68), "Shapes only: flat colours, no textures. Each frame is 1920 x 1080 at the game's 65 degree view; every figure is 1.8 m tall. "
                     "Blender's light, not the game's.", font=font(20), fill=MUTED)
    f_row, f_kind, f_cap = font(22, True), font(18), font(17)
    y0 = HEAD
    for when in ("day", "night"):
        frame = Image.open(os.path.join(render, f"{key}-{when}.png")).convert("RGB")
        sheet.paste(frame, (0, y0))
        label(d, (w - 24, y0 + 18), "By day" if when == "day" else "By night (one torch by the near row)", font(24, True), anchor="ra")
        rows = {}
        for fig in info["figures"]:
            rows.setdefault(fig["distance"], []).append(fig)
        rise = 1.95 if key == "mark-glow-s37" else 0.9 if "-v2-" in key else 0.5       # the beam, and round 2's halos and rings, stand over the mark's own square
        for dist, figs in rows.items():
            xs = [f["feet"][0] for f in figs]
            top = min(f["mark"][1] - f["mark_px"] * rise for f in figs)
            label(d, (sum(xs) / len(xs), y0 + max(8, top - 74)), f"{dist:g} m away", f_row)
            for f in figs:
                label(d, (f["feet"][0], y0 + max(40, f["mark"][1] - f["mark_px"] * rise - 40)), SAYS[f["kind"]], f_kind, fill=MUTED)
        # the six far marks, enlarged
        sy = y0 + h
        d.rectangle((0, sy, w, sy + STRIP), fill=BG)
        d.line((0, sy, w, sy), fill=LINE, width=2)
        d.text((28, sy + 16), f"Enlarged {ZOOM:g} times", font=font(22, True), fill=INK)
        d.text((28, sy + 48), "the marks at 12 m and 28 m,\ncut from the frame above", font=f_cap, fill=MUTED, spacing=6)
        far = [f for f in info["figures"] if f["distance"] > 3.5]
        size = int(CROP * ZOOM)
        gap = (w - 330 - len(far) * size) // (len(far) + 1)
        for i, f in enumerate(far):
            cx, cy = f["mark"]
            box = (int(cx - CROP / 2), int(cy - CROP / 2), int(cx - CROP / 2) + CROP, int(cy - CROP / 2) + CROP)
            cut = frame.crop(box).resize((size, size), Image.LANCZOS)
            x = 330 + gap + i * (size + gap)
            sheet.paste(cut, (x, sy + 14))
            d.rectangle((x - 1, sy + 13, x + size, sy + 14 + size), outline=LINE)
            d.text((x + size / 2, sy + 20 + size), f"{f['distance']:g} m · {SAYS[f['kind']]} · {f['mark_px']:.0f} px wide", font=f_cap, fill=MUTED, anchor="ma")
        y0 += h + STRIP
    if cycle:       # round 2: one cycle of the effect, unnamed, then what a newcomer would make of the three
        d.line((0, y0, w, y0), fill=LINE, width=2)
        d.text((28, y0 + 14), "One cycle of the effect: six moments, left to right. Nothing is named here, on purpose.", font=font(26, True), fill=INK)
        d.text((28, y0 + 52), "Seen square on, at their own size, on a dusk backdrop. A still strip is not motion: how it moves in the game is NOT ASSESSED until it is seen there.",
               font=font(19), fill=MUTED)
        sheet.paste(cycle, (0, y0 + CYCLE_HEAD))
        ty = y0 + CYCLE_HEAD + cycle.height + 16
        d.text((28, ty), "What a player who has never seen them would take them to mean (my reading; yours is the test):", font=font(22, True), fill=INK)
        for i, (row, line) in enumerate(zip(("Top row", "Middle row", "Bottom row"), info.get("reading", []))):
            d.text((28, ty + 38 + i * 32), f"{row}: {line}", font=font(20), fill=MUTED)
    os.makedirs(out, exist_ok=True)
    sheet.save(os.path.join(out, key + ".png"))
    return sheet.size


def main(argv):
    render, out = argv[0], argv[1]
    keys = sorted(f[:-5] for f in os.listdir(render) if f.endswith(".json"))
    for key in keys:
        print("mark_sheets:", key, plate(render, key, out))
    print(f"mark_sheets: {len(keys)} plates -> {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
