"""make_review.py <batch> "<title>" "<one-sentence ask>" [--url <published page address>] [--foot "<footer text>"]

Build a review page for one batch of takes, from review-template.html beside this file.
Written 2026-12-08 for the Brain's art kit, cut down from the studio's own builder (artgen-local\\ninefall\\make_review.py):
the same steps, with the project's names taken out. The page it writes keeps the same buttons and the same saved layout
(collection "picks", one doc per take), so verdicts are read back the same way everywhere.

  This copy (Peons & Peasants, 2026-12-13) adds what a REDO page needs, which the kit does not have yet:
    - two optional columns, before (the file stem of the earlier round's take, copied from review/<--before-from>/img) and note
      (the person's note on it, quoted on the page beside that picture);
    - --question "key|title|question|answer-key=label|answer-key=label|..." : one question card with its own answers, saved to
      the same collection under its key (the questionnaire layout: the answer's key is the verdict).
  reads   prompts/<batch>.tsv        subject, prompt, and optionally name, slot (a short label), desc (one line under the title)
          out/<batch>/<subject>-s<seed>.png   the takes artq.py drew
  writes  review/<batch>/index.html  and  review/<batch>/img/<subject>-s<seed>.jpg  (JPEG quality 86, metadata stripped)

A take that is not drawn yet shows as "Still being made" with its buttons off. Windows only as written: the JPEG step uses
Windows' own System.Drawing through PowerShell, as the studio's does.
"""
import csv, json, os, struct, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
SEEDS = (11, 23, 37)


def strip_jpeg_meta(folder):
    """Dynamic Review Standard v1 (2.6): review JPEGs carry no metadata. Drops APP1-APP15 and COM segments (EXIF, XMP, comments)."""
    n = 0
    for f in os.listdir(folder):
        if not f.endswith(".jpg"):
            continue
        p = os.path.join(folder, f); b = open(p, "rb").read()
        out, i = bytearray(b[:2]), 2
        while i + 4 <= len(b) and b[i] == 0xFF and b[i + 1] != 0xDA:
            L = struct.unpack(">H", b[i + 2:i + 4])[0]
            if not (0xE1 <= b[i + 1] <= 0xEF or b[i + 1] == 0xFE):
                out += b[i:i + 2 + L]
            i += 2 + L
        out += b[i:]
        if len(out) != len(b):
            open(p, "wb").write(out); n += 1
    return n


def to_jpeg(pairs):
    """PNG -> JPEG quality 86 with System.Drawing. The paths go in a file, never on the command line (quotes in a path)."""
    if not pairs:
        return
    lst = os.path.join(HERE, "review", "_convert.tsv")
    open(lst, "w", encoding="utf-8").write("".join(f"{a}\t{b}\n" for a, b in pairs))
    ps = ("Add-Type -AssemblyName System.Drawing; "
          "$c=[System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders()|?{$_.MimeType -eq 'image/jpeg'}; "
          "$p=New-Object System.Drawing.Imaging.EncoderParameters 1; "
          "$p.Param[0]=New-Object System.Drawing.Imaging.EncoderParameter([System.Drawing.Imaging.Encoder]::Quality,[long]86); "
          "Get-Content -LiteralPath $env:REVIEW_LIST -Encoding UTF8 | ForEach-Object { $a,$b = $_ -split \"`t\"; "
          "$i=[System.Drawing.Image]::FromFile($a); $i.Save($b,$c,$p); $i.Dispose() }")
    subprocess.run(["powershell", "-NoProfile", "-Command", ps], check=True, env=dict(os.environ, REVIEW_LIST=lst))
    os.remove(lst)


def js(v):
    return json.dumps(v, ensure_ascii=False).replace("<", "\\u003c")


def esc(t):
    return t.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")


def main(argv):
    if len(argv) < 3:
        print(__doc__); return 2
    batch, title, ask = argv[0], argv[1], argv[2]
    url = argv[argv.index("--url") + 1] if "--url" in argv else ""
    foot = argv[argv.index("--foot") + 1] if "--foot" in argv else f"Batch {batch}."
    before_from = argv[argv.index("--before-from") + 1] if "--before-from" in argv else ""
    question = None
    if "--question" in argv:
        q = argv[argv.index("--question") + 1].split("|")
        question = {"k": q[0], "t": q[1], "q": q[2], "o": [a.split("=", 1) for a in q[3:]]}
    rows = list(csv.DictReader(open(os.path.join(HERE, "prompts", batch + ".tsv"), encoding="utf-8-sig"), delimiter="\t"))
    if not 1 <= len(rows) <= 12:
        print(f"make_review: {len(rows)} subjects; a page holds 1 to 12 (Dynamic Review Standard 2.6: larger pages were slow). Split the batch."); return 2
    src, dst = os.path.join(HERE, "out", batch), os.path.join(HERE, "review", batch)
    img = os.path.join(dst, "img"); os.makedirs(img, exist_ok=True)
    want = [f"{r['subject']}-s{s}" for r in rows for s in SEEDS]
    have = [w for w in want if os.path.exists(os.path.join(src, w + ".png"))]
    todo = [(os.path.join(src, w + ".png"), os.path.join(img, w + ".jpg")) for w in have
            if not os.path.exists(os.path.join(img, w + ".jpg")) or os.path.getmtime(os.path.join(img, w + ".jpg")) < os.path.getmtime(os.path.join(src, w + ".png"))]
    to_jpeg(todo)
    stripped = strip_jpeg_meta(img)
    subjects = [[r["subject"], (r.get("name") or r["subject"]).strip(), (r.get("slot") or "").strip(), (r.get("desc") or "").strip(),
                 (r.get("before") or "").strip(), (r.get("note") or "").strip()] for r in rows]
    for s in subjects:      # the earlier round's take, a byte copy of the JPEG that page showed
        if s[4]:
            import shutil
            shutil.copyfile(os.path.join(HERE, "review", before_from, "img", s[4] + ".jpg"), os.path.join(img, s[4] + ".jpg"))
    prompts = {r["subject"]: r["prompt"] for r in rows}
    s = open(os.path.join(HERE, "review-template.html"), encoding="utf-8").read()
    for key, val in (("__TITLE__", esc(title)), ("__LEDE__", esc(ask)), ("__FOOT__", esc(foot)),
                     ("__SEARCH__", esc(f"A review board of modelled shape studies: {len(rows)} forms of one mark, three takes each, with Pick, Reject and Change buttons and a note box per take. Dark gallery layout.")),
                     ("__SUBJECTS__", js(subjects)), ("__PROMPTS__", js(prompts)), ("__TOTAL__", str(len(want) + (1 if question else 0))), ("__QUESTION__", js(question)), ("__PAGE_URL__", js(url))):
        if key not in s:
            print(f"make_review: the template has no {key}"); return 2
        s = s.replace(key, val)
    open(os.path.join(dst, "index.html"), "w", encoding="utf-8", newline="\n").write(s)
    big = [f for f in os.listdir(img) if os.path.getsize(os.path.join(img, f)) > 1024 * 1024]
    print(f"make_review: {batch}: {len(rows)} subjects, {len(want)} takes, {len(have)} drawn ({len(todo)} converted, {stripped} stripped of metadata), "
          f"{len(want) - len(have)} still to draw -> {dst}")
    if big:
        print(f"make_review: NOTE {len(big)} picture(s) over 1 MiB: {', '.join(big[:5])}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
