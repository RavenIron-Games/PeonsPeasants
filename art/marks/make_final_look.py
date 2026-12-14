#!/usr/bin/env python3
"""Build the FINAL-LOOK review page of the rune mark (ASSET-001) from a client run's real game pictures.

    python art/marks/make_final_look.py <run folder> <cards.json> [--url <the page's own address>] [--out <folder>]      (not python -I: it needs PIL)

The run folder is the one run-autotest.ps1 -Shots wrote (img\\F-*.png, results.txt, cost.tsv, dll.sha256). cards.json is written
by hand AFTER every picture has been looked at: the page says what is in each picture, so it cannot be written before.

The page is the studio's decisions page (libs-Tools\\review-kit\\decisions-page.html: dark, Approve / Change / Reject, a note,
verdicts saved to the page's own "picks" collection, one document per card) with pictures added to its cards: a kind the kit
has no template for yet (its README says so). Nothing else of the kit's page is changed, so its saving is the kit's.

cards.json: {"title", "lede", "foot", "cards": [ {
    "g", "gp"          a group heading and its line (optional; a card without "g" stays in the group above)
    "k", "t"           the card's key (the saved document's id) and its title
    "ask", "why"       what is proposed, as a sentence to say yes to; and what the pictures show, what was changed, what is not shown
    "where"            the facts: run, DLL, date, how it was taken
    "quote"            the owner's own earlier words this card answers (optional)
    "imgs"             [ {"f": "F-three-states-3m-day", "cap": "...", "run": "<another run folder>"} ]: pictures from the run's img folder
                       (PNG -> JPEG 86, no metadata); "run" takes the picture from another run's folder (an approved look beside a new take)
    "pick"             true: the card is a TAKE: its buttons are Pick / Change / Reject (saved verdict "pick") instead of Approve
spec "retake": true    a README-shots page (Dynamic Review Standard, section 1): every card's Reject is Retake (saved verdict "retake")
    "strips"           [ {"name": "strip-offer", "frames": ["F-motion-offer-1", ...], "cap": "..."} ]: frames laid side by side
    "plate"            {"f": "<path in the repo>", "crop": [x0, y0, x1, y1], "cap": "..."}: the picked Blender plate beside it (optional)
    "table"            "cost": the run's cost.tsv as a table (optional)
} ] }

It refuses a picture the run does not hold, more than 12 cards, and any private string in the page (a user name, a local path).
"""
import html
import io
import json
import os
import re
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
KIT = os.path.abspath(os.path.join(ROOT, "..", "libs-Tools", "review-kit", "decisions-page.html"))
PRIVATE = [r"C:\\Users", r"/c/Users", "AppData", "valheim-testbed", "WubarrkCODING", os.environ.get("USERNAME", "\0") or "\0"]

EXTRA_CSS = """
.shots{display:grid;gap:10px}
.shots figure{margin:0}
.shots img{width:100%;height:auto;display:block;border:1px solid var(--line);border-radius:4px;cursor:zoom-in;background:#000}
.shots figcaption{font-size:14px;color:var(--mute);margin-top:4px}
.two{grid-template-columns:1fr 1fr}@media(max-width:800px){.two{grid-template-columns:1fr}}
.plate[data-v=pick]{outline:3px solid var(--pick)}.vs button[aria-pressed=true][data-v=pick]{background:var(--pick);border-color:var(--pick);color:#fff}
.plate[data-v=retake]{outline:3px solid var(--rej)}.vs button[aria-pressed=true][data-v=retake]{background:var(--rej);border-color:var(--rej);color:#fff}
.quote{margin:0;padding:8px 12px;border-left:3px solid var(--chg);color:var(--ink);background:#1f1c16}
table.cost{border-collapse:collapse;width:100%;font-size:14px}table.cost th,table.cost td{border:1px solid var(--line);padding:6px 8px;text-align:right}
table.cost th:first-child,table.cost td:first-child{text-align:left}
.tablewrap{overflow-x:auto}
#zoom{position:fixed;inset:0;background:#000d;display:none;overflow:auto;z-index:9;cursor:zoom-out}#zoom img{display:block;max-width:none;margin:0 auto}
"""


def jpeg(src, dst, crop=None):
    im = Image.open(src).convert("RGB")
    if crop:
        im = im.crop(tuple(crop))
    clean = Image.new("RGB", im.size)            # a new picture: no metadata block comes along
    clean.paste(im)
    clean.save(dst, "JPEG", quality=86, optimize=True)
    return clean.size


def strip(run_img, frames, dst, box=(660, 90, 1260, 1020), height=620):
    """Frames of one held camera laid side by side: the same crop of each, so only the mark moves."""
    tiles = []
    for f in frames:
        p = os.path.join(run_img, f + ".png")
        if not os.path.isfile(p):
            raise SystemExit(f"the run holds no picture {f}.png")
        im = Image.open(p).convert("RGB").crop(box)
        w = round(im.width * height / im.height)
        tiles.append(im.resize((w, height), Image.LANCZOS))
    sheet = Image.new("RGB", (sum(t.width for t in tiles) + 4 * (len(tiles) - 1), height), (18, 17, 19))
    x = 0
    for t in tiles:
        sheet.paste(t, (x, 0))
        x += t.width + 4
    sheet.save(dst, "JPEG", quality=86, optimize=True)
    return sheet.size


def main(argv):
    if len(argv) < 3:
        raise SystemExit(__doc__)
    run, cards_path = argv[1], argv[2]
    url = argv[argv.index("--url") + 1] if "--url" in argv else ""
    out = argv[argv.index("--out") + 1] if "--out" in argv else os.path.join(HERE, "review", "final-look")
    spec = json.load(io.open(cards_path, encoding="utf-8"))
    cards = spec["cards"]
    if not 1 <= len(cards) <= 12:
        raise SystemExit(f"{len(cards)} cards: a page holds 1 to 12")
    keys = [c["k"] for c in cards]
    if len(set(keys)) != len(keys) or any(not re.fullmatch(r"[a-z0-9-]+", k) for k in keys):
        raise SystemExit("card keys must be unique and made of a-z, 0-9 and -")
    run_img = os.path.join(run, "img")
    os.makedirs(os.path.join(out, "img"), exist_ok=True)
    made = 0
    for c in cards:
        for shot in c.get("imgs", []):
            src = os.path.join(shot.pop("run", run), "img", shot["f"] + ".png")
            if not os.path.isfile(src):
                raise SystemExit(f"card {c['k']}: the run holds no picture {shot['f']}.png")
            shot["src"] = "img/" + shot["f"] + ".jpg"
            shot["size"] = jpeg(src, os.path.join(out, shot["src"]))
            made += 1
        for s in c.get("strips", []):
            s["src"] = "img/" + s["name"] + ".jpg"
            s["size"] = strip(run_img, s["frames"], os.path.join(out, s["src"]), tuple(s.get("box", (660, 90, 1260, 1020))))
            made += 1
        if c.get("plate"):
            p = c["plate"]
            p["src"] = "img/plate-" + c["k"] + ".jpg"
            p["size"] = jpeg(os.path.join(ROOT, p["f"]), os.path.join(out, p["src"]), p.get("crop"))
            made += 1
        if c.get("table") == "cost":
            rows = [l.split("\t") for l in io.open(os.path.join(run, "cost.tsv"), encoding="utf-8").read().strip().split("\n")]
            c["rows"] = rows

    page = io.open(KIT, encoding="utf-8").read()

    def sub(old, new, count=1):
        nonlocal page
        if page.count(old) != count:
            raise SystemExit(f"the kit's page changed: expected {count} of {old[:50]!r}, found {page.count(old)}")
        page = page.replace(old, new)

    sub("<title>REPLACE: what is being decided</title>", f"<title>{html.escape(spec['title'])}</title>")
    sub("<h1>REPLACE: what is being decided</h1>", f"<h1>{html.escape(spec['title'])}</h1>")
    sub('<p class="lede">REPLACE: one sentence on what waits on the reader. Each card is one proposal: choose <b>Approve</b>, <b>Change</b> or <b>Reject</b>, and say what to change. Nothing is acted on from a card with no verdict.</p>',
        f'<p class="lede">{html.escape(spec["lede"])} Choose <b>Approve</b>, <b>Change</b> or <b>Reject</b> on each card, and say what to change. Click a picture to see it whole. Nothing is acted on from a card with no verdict.</p>')
    sub('<section class="band note">REPLACE: the round and its date. Verdicts save to this page as you click; there is no Submit button.</section>',
        f'<section class="band note">{html.escape(spec["foot"])} Verdicts save to this page as you click; there is no Submit button.</section>\n<div id="zoom"><img alt=""></div>')
    sub("</style>", EXTRA_CSS + "</style>")
    a, b = page.index('<script type="application/json" id="items">'), page.index("</script>", page.index('<script type="application/json" id="items">'))
    page = page[:a] + '<script type="application/json" id="items">' + json.dumps(cards, ensure_ascii=False, indent=1).replace("</", "<\\/") + page[b:]
    # the kit's card, with its pictures, the owner's words and a table between the title and the proposal
    sub('''  <p class="ask"><b>Proposed:</b> ${esc(it.ask)}</p>''',
        '''  ${it.quote?`<p class="quote">${esc(it.quote)}</p>`:""}
  ${(it.imgs||[]).length?`<div class="shots${(it.imgs||[]).length>1&&it.two?" two":""}">${it.imgs.map(s=>`<figure><img src="${s.src}" width="${s.size[0]}" height="${s.size[1]}" loading="lazy" alt="${esc(s.cap)}"><figcaption>${esc(s.cap)}</figcaption></figure>`).join("")}</div>`:""}
  ${(it.strips||[]).length?`<div class="shots">${it.strips.map(s=>`<figure><img src="${s.src}" width="${s.size[0]}" height="${s.size[1]}" loading="lazy" alt="${esc(s.cap)}"><figcaption>${esc(s.cap)}</figcaption></figure>`).join("")}</div>`:""}
  ${it.plate?`<div class="shots"><figure><img src="${it.plate.src}" width="${it.plate.size[0]}" height="${it.plate.size[1]}" loading="lazy" alt="${esc(it.plate.cap)}"><figcaption>${esc(it.plate.cap)}</figcaption></figure></div>`:""}
  ${it.rows?`<div class="tablewrap"><table class="cost"><thead><tr>${it.rows[0].map(h=>`<th>${esc(h)}</th>`).join("")}</tr></thead><tbody>${it.rows.slice(1).map(r=>`<tr>${r.map(v=>`<td>${esc(v)}</td>`).join("")}</tr>`).join("")}</tbody></table></div>`:""}
  <p class="ask"><b>Proposed:</b> ${esc(it.ask)}</p>''')
    sub('''  <p class="where">Where: <code>${esc(it.where)}</code></p>''', '''  <p class="where">${esc(it.where)}</p>''')
    sub('''   <button data-v="approve" aria-pressed="false">Approve</button>''',
        '''   ${it.pick?`<button data-v="pick" aria-pressed="false">Pick</button>`:`<button data-v="approve" aria-pressed="false">Approve</button>`}''')
    sub('<b>${n("approve")}</b>approved</span>', '<b>${n("approve")+n("pick")}</b>approved or picked</span>')
    if spec.get("retake"):
        sub('''<button data-v="reject" aria-pressed="false">Reject</button>''', '''<button data-v="retake" aria-pressed="false">Retake</button>''')
        sub('<b>${n("reject")}</b>rejected', '<b>${n("retake")}</b>to retake')
    sub('const PAGE_URL="";', f"const PAGE_URL={json.dumps(url)};")
    sub("tally();\n\nconst PAGE_URL", '''tally();
const zoom=document.getElementById("zoom");
root.addEventListener("click",e=>{const im=e.target.closest(".shots img");if(!im)return;zoom.firstElementChild.src=im.currentSrc||im.src;zoom.style.display="block";zoom.scrollTop=0});
zoom.addEventListener("click",()=>{zoom.style.display="none"});
document.addEventListener("keydown",e=>{if(e.key==="Escape")zoom.style.display="none"});

const PAGE_URL''')
    if "REPLACE" in page:
        raise SystemExit("a REPLACE text of the kit's page was left in")
    leaks = [p for p in PRIVATE if p and p != "\0" and p.lower() in page.lower()]
    if leaks:
        raise SystemExit(f"private text in the page: {leaks}")
    io.open(os.path.join(out, "index.html"), "w", encoding="utf-8", newline="\n").write(page)
    script = page[page.rindex("<script>") + 8:page.rindex("</script>")]
    io.open(os.path.join(out, "page-script.js"), "w", encoding="utf-8", newline="\n").write(script)
    total = sum(os.path.getsize(os.path.join(out, "img", f)) for f in os.listdir(os.path.join(out, "img")))
    print(f"final-look page: {len(cards)} cards, {made} pictures made ({total:,} bytes in img), index.html {len(page):,} chars -> {out}")
    print("check the script: node --check " + os.path.join(out, "page-script.js"))


if __name__ == "__main__":
    main(sys.argv)
