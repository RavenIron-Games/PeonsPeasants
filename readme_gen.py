"""Generated blocks for README.src.md (called by libs-Tools/readme-forge/forge_readme.py).

Everything numeric on the store page is read from the code or the shipped vendor table here, so the page cannot drift
from the DLL:
  - {{gen bodies}}  the body count, from Npcs/Rules/BodyChoice.cs (base bodies + alternate looks),
  - {{gen kits}}    the kit count (the part of a body key before "_m" / "_f"),
  - {{gen trades}}  the number of roles that keep a shop, from HexiumDist/plugins/peonspeasants-vendors.json,
  - {{gen ledger}}  every setting's default and range, from PeonsConfig.cs and Npcs/NpcMoveConfig.cs (the cfg.Bind calls),
                    and the vendor table's own defaults (what shopkeepers pay back, how often they restock, the purse).
"""
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))

# What each rune seals on this page (the rune legend's last column).
RUNE_SEALS = {
    "ᚹ": "the name: joy, fellowship, a town of people",
    "ᛞ": "what is new",
    "ᚾ": "what you need to know first",
    "ᛖ": "the townsfolk, who move about",
    "ᛈ": "the shops, a trade by lot",
    "ᚱ": "placing people",
    "ᛜ": "the world files",
    "ᚨ": "the API for other mods",
    "ᛃ": "the ledger of defaults",
    "ᚷ": "multiplayer",
    "ᛗ": "other mods",
    "ᛚ": "the settings",
    "ᛟ": "the credits",
}

UNITS = {
    "Greet Range": "m", "Body Turn": "°", "Shopkeeper Roam Metres": "m", "Wanderer Roam Metres": "m",
    "Walker Pace Metres Per Second": "m/s", "Stop For Players Metres": "m", "Stop For Players Seconds": "s",
    "Vendor Purse": "coins", "Mark Distance": "m",
}

# The synced ones are all but these (PeonsSync.cs LocalKeys).
LOCAL = ["Meshy Bodies", "Body Turn", "NPC Diagnostics", "Write Hammer Tools", "Show Marks", "Mark Size", "Mark Distance", "Rune Twirl", "Vendor Diagnostics", "Store X", "Store Y"]

HIGHLIGHTS = ["Seed Town NPCs", "Greet Range", "Move About", "Shopkeeper Roam Metres", "Wanderer Roam Metres",
              "Stop For Players Metres", "Stop For Players Seconds", "Town Vendors", "Vendor Price Scale", "Vendor Purse"]


def _read(*parts):
    with open(os.path.join(HERE, *parts), encoding="utf-8-sig") as fh:
        return fh.read()


def _bodies():
    src = _read("Npcs", "Rules", "BodyChoice.cs")
    base = re.search(r"Assets = new Dictionary<string, string>.*?\{(.*?)\n        \};", src, re.S).group(1)
    alt = re.search(r"Alternates = new Dictionary<string, string>.*?\{(.*?)\n        \};", src, re.S).group(1)
    keys = re.findall(r'\{\s*"(\w+)"\s*,\s*"\w+"\s*\}', base)
    alts = re.findall(r'\{\s*"(\w+)"\s*,\s*"\w+"\s*\}', alt)
    if len(keys) < 10:
        raise SystemExit(f"readme_gen: read only {len(keys)} body keys from BodyChoice.cs")
    return keys, alts


def bodies(forge):
    keys, alts = _bodies()
    return str(len(keys) + len(alts))


def kits(forge):
    keys, _ = _bodies()
    return str(len({k.rsplit("_", 1)[0] for k in keys}))


def trades(forge):
    path = os.path.join(HERE, "HexiumDist", "plugins", "peonspeasants-vendors.json")
    with open(path, encoding="utf-8-sig") as fh:
        return str(len(json.load(fh)["roles"]))


BIND = re.compile(r'cfg\.Bind\(\s*(\w+),\s*"([^"]+)",\s*(.+?),\s*(?:new ConfigDescription\(|")')
RANGE = re.compile(r"AcceptableValueRange<\w+>\(\s*([-\d.]+)f?,\s*([-\d.]+)f?\s*\)")
SECTIONS = {"NpcSection": "NPCs", "VendorSection": "Vendors", "WindowsSection": "Windows", "Section": "NPCs"}


def _num(v):
    return re.sub(r"(?<=\d)f$", "", v)


def _const(name):
    """A default given as a named constant (RoamRules.Patience = 12f): look it up in the Npcs sources."""
    for fn in ("NpcRoam.cs",):
        m = re.search(r"\b" + re.escape(name) + r"\s*=\s*([\d.]+)f?", _read("Npcs", "Rules", fn))
        if m:
            return m.group(1)
    raise SystemExit(f"readme_gen: cannot find the constant {name}")


def _settings():
    out = []
    for rel in (("PeonsConfig.cs",), ("Npcs", "NpcMoveConfig.cs")):
        src = _read(*rel)
        for m in BIND.finditer(src):
            sec, name, default = m.groups()
            nxt = src.find("cfg.Bind(", m.end())
            window = src[m.end(): nxt if nxt != -1 else len(src)]
            rng = RANGE.search(window)
            d = default.strip()
            if re.match(r"^\w+\.\w+$", d):
                d = _const(d.split(".")[1])
            out.append({"section": SECTIONS[sec], "name": name, "default": d,
                        "range": (rng.group(1), rng.group(2)) if rng else None, "synced": name not in LOCAL})
    if len(out) < 18:
        raise SystemExit(f"readme_gen: read only {len(out)} settings (expected 18 or more)")
    return out


def _default(s):
    d = s["default"]
    if d in ("true", "false"):
        return "on" if d == "true" else "off"
    return _num(d) + (" " + UNITS[s["name"]] if s["name"] in UNITS else "")


def _range(s):
    return f"{_num(s['range'][0])} to {_num(s['range'][1])}" if s["range"] else ""


def _row(s):
    return f"| {s['section']} | `{s['name']}` | **{_default(s)}** | {_range(s)} |"


def ledger(forge):
    rows = _settings()
    by_name = {s["name"]: s for s in rows}
    head = "| Section | Setting | Default | Range |\n|---|---|---|---|"
    out = [head] + [_row(by_name[k]) for k in HIGHLIGHTS]

    with open(os.path.join(HERE, "HexiumDist", "plugins", "peonspeasants-vendors.json"), encoding="utf-8-sig") as fh:
        table = json.load(fh)
    pct = f"{round(table['buyBack'] * 100)}%"
    out += ["", f"**The vendor table's own defaults** (`peonspeasants-vendors.json`): a vendor pays back **{pct}** of a price, "
                f"restocks every **{table['restockGameDays']}** game day, and keeps a purse of **{table['purse']:,}** coins.",
            "", "<details>"]
    server = [s for s in rows if s["synced"]]
    local = [s for s in rows if not s["synced"]]
    out += [f"<summary>📜 <b>The whole ledger</b> — all {len(rows)} settings: {len(server)} the server's, {len(local)} yours</summary>",
            "", "🔒 **The server's**", "", head] + [_row(s) for s in server]
    out += ["", "🖥️ **Yours alone**", "", head] + [_row(s) for s in local]
    out += ["", "</details>"]
    return "\n".join(out)
