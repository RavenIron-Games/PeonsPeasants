"""mark_sheets3.py <render dir> <out dir>: one plate per take of round 3 (the rune mark on the mod's own townsfolk).

A plate: the nine-people frame by day and by night (whole, 1920 x 1080, the game's 65 degree view), the six cases only a
mark on the ground raises, a strip of six moments with nothing named, what a newcomer would take the three to mean, and what
one marked person costs. Plain Python with Pillow; no Blender. Writes <out dir>/<key>.png.
"""
import json
import os
import sys

from PIL import Image, ImageDraw

from mark_sheets import BG, INK, LINE, MUTED, font, label

SAYS = {"offer": "an offer", "ready": "ready to hand in", "progress": "in progress"}
TAKE = {11: "A", 23: "B", 37: "C"}
CASES = {
    "side": "From the side, on a plank floor",
    "above": "From above, on snow (the dark band is what keeps the runes there)",
    "crowd": "Three together, one walking: each ring goes with its person",
    "slope": "A 20 degree slope: the ring leans, the person stands upright",
    "stairs": "On a stair: the step in front hides part of the ring",
    "grass": "Tall grass at dusk: it hides the ring, the rising runes still show",
}
READING = [
    "Gold, a scroll in the ring: something written, for me. This person has a task or a message.",
    "Green, a tick: done. A newcomer may read it as 'finished, nothing more here' as easily as 'come and finish it'. The weak one of the three.",
    "Pale grey and dimmer, an hourglass: wait, time is running. Something of mine is under way.",
]
HEAD, CAP, FOOT = 104, 40, 280


def plate(render, key, out):
    info = json.load(open(os.path.join(render, key + ".json"), encoding="utf-8"))
    w, h = info["w"], info["h"]
    strip = Image.open(os.path.join(render, key + "-strip.png")).convert("RGB")
    HEAD = 104 + (60 if info.get("subtitle") else 0)
    total = HEAD + 2 * h + 70 + 2 * (540 + CAP) + 96 + strip.height + FOOT
    sheet = Image.new("RGB", (w, total), BG)
    d = ImageDraw.Draw(sheet)
    d.text((28, 16), info.get("title") or f"The rune mark  ·  take {TAKE[info['seed']]}: {info['name']}", font=font(40, True), fill=INK)
    sub = info.get("subtitle") or "The mod's own townsfolk and Njord's own runes. Each big frame is 1920 x 1080 at the game's 65 degree view. Blender's ground and light, not the game's."
    line, ty = "", 68
    for word in sub.split(" "):
        if d.textlength((line + " " + word).strip(), font=font(20)) > w - 56:
            d.text((28, ty), line, font=font(20), fill=MUTED)
            line, ty = word, ty + 27
        else:
            line = (line + " " + word).strip()
    d.text((28, ty), line, font=font(20), fill=MUTED)
    y = HEAD
    for when in ("day", "night"):
        sheet.paste(Image.open(os.path.join(render, f"{key}-{when}.png")).convert("RGB"), (0, y))
        label(d, (w - 24, y + 18), "By day" if when == "day" else "By night (one torch by the near row)", font(24, True), anchor="ra")
        rows = {}
        for f in info["figures"]:
            rows.setdefault(f["distance"], []).append(f)
        for dist, figs in rows.items():
            xs = [f["head"][0] for f in figs]
            top = min(f["head"][1] for f in figs)
            label(d, (sum(xs) / len(xs), y + max(8, top - 96)), f"{dist:g} m away", font(22, True))
            for f in figs:
                label(d, (f["head"][0], y + max(44, f["head"][1] - 60)), SAYS[f["kind"]], font(18), fill=MUTED)
        y += h
    d.line((0, y, w, y), fill=LINE, width=2)
    d.text((28, y + 18), "What only a mark on the ground raises", font=font(26, True), fill=INK)
    y += 70
    for i, name in enumerate(info["panels"]):
        x, yy = (i % 3) * 640, y + (i // 3) * (540 + CAP)
        sheet.paste(Image.open(os.path.join(render, f"{key}-{name}.png")).convert("RGB"), (x, yy))
        d.text((x + 12, yy + 540 + 8), CASES[name], font=font(19), fill=MUTED)
    y += 2 * (540 + CAP)
    d.line((0, y, w, y), fill=LINE, width=2)
    d.text((28, y + 14), info.get("strip_title") or "Six moments, left to right: the ring turns, the runes rise and fade. Nothing is named here, on purpose.", font=font(26, True), fill=INK)
    d.text((28, y + 52), "A strip of stills is not motion: how it moves in the game is NOT ASSESSED until it is seen there.", font=font(19), fill=MUTED)
    y += 96
    sheet.paste(strip, (0, y))
    y += strip.height + 16
    d.text((28, y), "What a player who has never seen them would take them to mean (my reading; yours is the test):", font=font(22, True), fill=INK)
    for i, (row, line) in enumerate(zip(("Top row", "Middle row", "Bottom row"), READING)):
        d.text((28, y + 38 + i * 32), f"{row}: {line}", font=font(20), fill=MUTED)
    words = info.get("cost") or (f"What it costs in the game: about {info.get('quads')} small sprites for each marked person (half of the rising ones beyond 15 m), all from one "
                                 "shared pool as Njord's are; no light, no shader of its own, nothing sent or saved.")
    line, ty = "", y + 38 + 3 * 32 + 14
    for word in words.split(" "):       # wrapped to the plate's width
        if d.textlength((line + " " + word).strip(), font=font(20)) > w - 56:
            d.text((28, ty), line, font=font(20), fill=INK)
            line, ty = word, ty + 28
        else:
            line = (line + " " + word).strip()
    d.text((28, ty), line, font=font(20), fill=INK)
    os.makedirs(out, exist_ok=True)
    sheet.save(os.path.join(out, key + ".png"))
    return sheet.size


def main(argv):
    render, out = argv[0], argv[1]
    keys = sorted(f[:-5] for f in os.listdir(render) if f.endswith(".json"))
    for key in keys:
        print("mark_sheets3:", key, plate(render, key, out))
    return 0


if __name__ == "__main__":
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    sys.exit(main(sys.argv[1:]))
