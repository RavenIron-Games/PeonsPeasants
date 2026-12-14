#!/usr/bin/env python3
"""Fold the Peons & Peasants release package (same rules as BarrkUI/fold-packages.py).

THE RULE (the user, 2026-10-18): a RELEASE (plain Major.Minor.Patch) is ONE zip uploaded unchanged to Hexium AND
Thunderstore: HexiumDist/PeonsPeasants-v<ver>.zip. A PRE-RELEASE (-alpha.N / -beta.N / -rc.N, manifest only) is
Hexium-only: HexiumDist/PeonsPeasants-v<ver>-hexium.zip.

LAYOUT
    HexiumDist/manifest.json, {README,CHANGELOG,LICENSE}.md, icon.png, plugins/PeonsPeasants.dll + PeonsPeasants.pdb
    (studio rule, 2026-11-20: the PDB that matches the DLL, no home-folder path in either; new in 0.1.2),
    plugins/peonspeasants-vendors.json  -> the zip  (the NPC bodies are inside the DLL)

    README.md is FORGED from README.src.md (README schema v4.1 since 0.1.2, ../libs-Tools/readme-forge/forge_readme.py --schema 4,
    with screenshots/shots.json) at every fold; never edit HexiumDist/README.md by hand. The store texts are checked
    (v4.1.2 rules 3 and 4: sizes, and the changelog in the studio's "## [X.Y.Z] - Title" format).
    The fold is the LAST step of the chain (Order of Ops v1, step 12): it zips the DLL that was staged before the game
    tests, and prints its sha256 so the chain can compare it with the tested one.

USAGE
    dotnet build -c Release && python3 fold-package.py           forge the README, build the zip if it does not exist yet, verify it
    python3 fold-package.py --check-badges                       ... and fetch every badge once (200 + SVG)
    python3 fold-package.py --out-dir DIR                        write to DIR instead (trial builds)
    python3 fold-package.py --force                               rebuild a zip that exists

Every entry is stamped with the build time (see fold()), so two folds of the same source are different zips: test the zip you ship.

An existing zip is left alone unless --force: an uploaded version is frozen; change anything that ships and bump the
version instead. The fold is deterministic (fixed timestamps and attributes).
"""
import hashlib
import json
import os
import re
import struct
import subprocess
import sys
import time
import zipfile

ROOT = os.path.dirname(os.path.abspath(__file__))
HEX = os.path.join(ROOT, "HexiumDist")
BUILT_DLL = os.path.join(ROOT, "bin", "Release", "net48", "PeonsPeasants.dll")
BUILT_PDB = os.path.join(ROOT, "bin", "Release", "net48", "PeonsPeasants.pdb")
LIBS = os.path.abspath(os.environ.get("LIBS_TOOLS", os.path.join(ROOT, "..", "libs-Tools")))
FORGE = os.path.join(LIBS, "readme-forge", "forge_readme.py")
if not os.path.isfile(os.path.join(LIBS, "pdb_match.py")):
    raise SystemExit("libs-Tools/pdb_match.py not found (set LIBS_TOOLS)")
sys.dont_write_bytecode = True
sys.path.insert(0, LIBS)
from pdb_match import check as pdb_check  # noqa: E402

NAME = "PeonsPeasants"
VENDORS = "plugins/peonspeasants-vendors.json"
ENTRIES = ["manifest.json", "README.md", "CHANGELOG.md", "LICENSE.md", "icon.png", f"plugins/{NAME}.dll", f"plugins/{NAME}.pdb", VENDORS]
MAX_DESCRIPTION = 250   # Thunderstore's limit
PRE_RELEASE = r"-(alpha|beta|rc)\.[1-9][0-9]*"


def md5(data):
    return hashlib.md5(data).hexdigest()


def read(path):
    with open(path, "rb") as fh:
        return fh.read()


def code_version():
    """The one version property (PeonsVersion), which the build writes into PeonsBuild.Version and the assembly."""
    csproj = re.search(r"<PeonsVersion>([^<]+)</PeonsVersion>", read(os.path.join(ROOT, f"{NAME}.csproj")).decode("utf-8-sig"))
    return csproj.group(1).strip() if csproj else None


def pdb_documents(path):
    """The source paths a portable PDB records. pdb_match.py searches for "/home/" as one string, but these are stored
    split into parts, so a full source path gets past it: they are read out here."""
    data = read(path)
    pos = 16 + struct.unpack_from("<I", data, 12)[0]
    count = struct.unpack_from("<H", data, pos + 2)[0]
    pos += 4
    streams = {}
    for _ in range(count):
        off, size = struct.unpack_from("<II", data, pos)
        pos += 8
        end = data.index(b"\0", pos)
        streams[data[pos:end].decode("ascii")] = data[off:off + size]
        pos = (end + 4) & ~3

    blob, table = streams["#Blob"], streams["#~"]

    def compressed(i):
        x = blob[i]
        if x & 0x80 == 0:
            return x, i + 1
        if x & 0xC0 == 0x80:
            return ((x & 0x3F) << 8) | blob[i + 1], i + 2
        return ((x & 0x1F) << 24) | (blob[i + 1] << 16) | (blob[i + 2] << 8) | blob[i + 3], i + 4

    heaps = table[6]
    valid = struct.unpack_from("<Q", table, 8)[0]
    at, rows = 24, {}
    for i in range(64):
        if valid >> i & 1:
            rows[i] = struct.unpack_from("<I", table, at)[0]
            at += 4
    if not rows or min(rows) != 0x30:   # Document is the first table of a stand-alone portable PDB
        raise ValueError("no Document table")
    blob_index = 4 if heaps & 4 else 2
    guid_index = 4 if heaps & 2 else 2
    row_size = 2 * blob_index + 2 * guid_index

    names = []
    for r in range(rows[0x30]):
        index = struct.unpack_from("<I" if blob_index == 4 else "<H", table, at + r * row_size)[0]
        length, i = compressed(index)
        end = i + length
        separator = chr(blob[i]) if blob[i] else ""
        i += 1
        parts = []
        while i < end:
            part, i = compressed(i)
            if part == 0:
                parts.append("")
            else:
                n, j = compressed(part)
                parts.append(blob[j:j + n].decode("utf-8", "replace"))
        names.append(separator.join(parts))
    return names


def validate():
    errors, notes = [], []

    def need(ok, message):
        if not ok:
            errors.append(message)

    csproj_version = code_version()
    need(csproj_version is not None, "the csproj has no <PeonsVersion>")
    need(re.fullmatch(r"\d+\.\d+\.\d+", csproj_version or "") is not None,
         f"<PeonsVersion> {csproj_version!r} must stay plain Major.Minor.Patch")

    for name in ENTRIES:
        need(os.path.isfile(os.path.join(HEX, name)), f"missing: HexiumDist/{name}")

    staged = os.path.join(HEX, "plugins", f"{NAME}.dll")
    need(os.path.isfile(BUILT_DLL), "no Release build (dotnet build -c Release)")
    if os.path.isfile(staged) and os.path.isfile(BUILT_DLL):
        need(md5(read(staged)) == md5(read(BUILT_DLL)), "HexiumDist/plugins DLL is not the Release build (stale copy)")
    staged_pdb = os.path.join(HEX, "plugins", f"{NAME}.pdb")
    need(os.path.isfile(BUILT_PDB), "no PDB beside the Release build (the csproj must build DebugType portable)")
    if os.path.isfile(staged_pdb) and os.path.isfile(BUILT_PDB):
        need(md5(read(staged_pdb)) == md5(read(BUILT_PDB)), "HexiumDist/plugins PDB is not the Release build's (stale copy)")
    if os.path.isfile(staged) and os.path.isfile(staged_pdb):
        ok, msg = pdb_check(staged, staged_pdb)
        need(ok, "PDB: " + msg)
        if ok:
            notes.append(msg)
            try:
                documents = pdb_documents(staged_pdb)
                full = [d for d in documents if d.startswith(("/", "\\")) or re.match(r"[A-Za-z]:", d)]
                need(documents and not full,
                     f"PDB records {len(full)} of {len(documents)} source paths in full (add a <PathMap> entry): {full[:3]}")
                if documents and not full:
                    notes.append(f"PDB source paths: 0 full paths in {len(documents)}")
            except Exception as e:
                need(False, f"PDB source paths could not be read ({e})")

    built_vendors = os.path.join(os.path.dirname(BUILT_DLL), "peonspeasants-vendors.json")
    if os.path.isfile(os.path.join(HEX, VENDORS)):
        try:
            vendors = json.loads(read(os.path.join(HEX, VENDORS)).decode("utf-8-sig"))
            need(vendors.get("format") == 1 and isinstance(vendors.get("roles"), dict) and isinstance(vendors.get("lists"), dict),
                 "the vendor table is not a format 1 table with roles and lists")
        except ValueError as e:
            errors.append(f"the vendor table is not JSON: {e}")
        if os.path.isfile(built_vendors):
            need(md5(read(built_vendors)) == md5(read(os.path.join(HEX, VENDORS))), "the build's vendor table is not HexiumDist's (rebuild)")

    m = json.loads(read(os.path.join(HEX, "manifest.json")).decode("utf-8-sig"))
    v = m.get("version_number") or ""
    need(m.get("name") == NAME, f"manifest name is {m.get('name')!r}, expected {NAME!r}")
    need(re.fullmatch(re.escape(csproj_version or "") + "(" + PRE_RELEASE + ")?", v) is not None,
         f"manifest version {v!r} does not match the plugin version {csproj_version}")
    need(len(m.get("description", "")) <= MAX_DESCRIPTION, f"description is over {MAX_DESCRIPTION} characters")
    need(bool(m.get("dependencies")), "manifest lists no dependencies")
    need(re.fullmatch(r"[A-Za-z0-9_]+", m.get("name") or "") is not None, "name may only hold letters, digits and _")
    need(m.get("website_url", "").startswith("https://"), "website_url must be https://")
    icon = read(os.path.join(HEX, "icon.png")) if os.path.isfile(os.path.join(HEX, "icon.png")) else b""
    need(icon[:8] == b"\x89PNG\r\n\x1a\n" and icon[16:24] == (256).to_bytes(4, "big") * 2, "icon.png must be a 256x256 PNG")

    readme = read(os.path.join(HEX, "README.md")).decode("utf-8") if os.path.isfile(os.path.join(HEX, "README.md")) else ""
    need(readme.replace("\r\n", "\n").split("\n")[:4] == ["<!-- README schema v3 -->", "<!-- README schema v3.1 -->", "<!-- README schema v4 -->", "<!-- README schema v4.1 -->"],
         "README lines 1-4 are not the schema v3 / v3.1 / v4 / v4.1 markers (README.src.md must declare v4.1 on its first line; forge it)")
    need("](#" not in readme and '<a href="#' not in readme, "README has jump links (stores break them)")
    need(re.search(r"!\[[^\]]*\]\((?!https://)", readme) is None, "README has an image without an https:// address")
    need(f"VERSION-{v.replace('-', '--')}-" in readme, f"README VERSION badge does not say {v}")
    need(f"NEW_IN_{v.replace('-', '--')}" in readme, f"README has no NEW IN {v} banner")
    changelog = read(os.path.join(HEX, "CHANGELOG.md")).decode("utf-8") if os.path.isfile(os.path.join(HEX, "CHANGELOG.md")) else ""
    need(f"## [{v}]" in changelog, f"CHANGELOG has no '## [{v}]' entry")

    release = re.fullmatch(r"\d+\.\d+\.\d+", v) is not None
    notes.append("RELEASE: one zip for Hexium AND Thunderstore" if release
                 else "PRE-RELEASE: Hexium only (Thunderstore takes plain Major.Minor.Patch only)")
    return m, release, errors, notes


def fold(out_path):
    # EVERY ENTRY IS STAMPED WITH THE BUILD TIME: the time this fold runs, taken once (the owner, 2026-12-13: "The build time"). Entries used to
    # be stamped 1980-01-01 so that the same source gave the same zip; but BepInEx's plugin cache keys on a DLL's path and write time, so an
    # updated install whose new DLL extracted with the old one's time ran the NEW code under the OLD cached version, dependencies and filters.
    # (0.1.2 adds a soft dependency on the quest mod: with 0.1.1's cached list nothing would load this plugin after it.) So the same source no
    # longer folds to an identical zip, and the zip that is tested is the zip that ships, never a refold. The fact itself is in
    # libs-Tools/HEXIUM-AND-THUNDERSTORE-PUBLISHING-FACTS.md.
    stamp = time.localtime()[:6]
    # a zip entry holds its time to TWO seconds (the DOS date-time format): an odd second reads back one second early, and the check below
    # failed on a fold that started on an odd second (2026-12-14, chain-20261213-220836). The stamp is taken down to the even second it is kept as.
    stamp = stamp[:5] + (stamp[5] - stamp[5] % 2,)
    tmp = out_path + ".tmp"
    with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED) as zf:
        for entry in ENTRIES:
            info = zipfile.ZipInfo(entry, date_time=stamp)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            zf.writestr(info, read(os.path.join(HEX, entry)))
    with zipfile.ZipFile(tmp) as zf:
        assert zf.testzip() is None, "zip integrity check failed"
        assert all(i.date_time == stamp for i in zf.infolist()), "an entry does not carry this fold's build time"
        assert stamp[0] >= 2026, f"the build time {stamp} is not a real date"
        assert zf.namelist() == ENTRIES, f"unexpected entries: {zf.namelist()}"
        for entry in ENTRIES:
            assert zf.read(entry) == read(os.path.join(HEX, entry)), f"{entry} in the zip differs from the file on disk"
    os.replace(tmp, out_path)


def describe(path):
    with zipfile.ZipFile(path) as zf:
        m = json.loads(zf.read("manifest.json").decode("utf-8-sig"))
        dll = md5(zf.read(f"plugins/{NAME}.dll"))
        print(f"    {os.path.relpath(path, ROOT)}  {os.path.getsize(path):,} bytes  md5 {md5(read(path))[:12]}")
        stamps = sorted({i.date_time for i in zf.infolist()})
        print(f"    zip sha256 {hashlib.sha256(read(path)).hexdigest()}")
        print("    entries stamped (the build time): " + ", ".join("%04d-%02d-%02d %02d:%02d:%02d" % s for s in stamps)
              + ("" if len(stamps) == 1 and stamps[0][0] >= 2026 else "   <-- NOT one real build time: do not ship this zip"))
        for i in zf.infolist():
            print(f"      {i.file_size:>9,}  {i.filename}")
    print(f"    manifest: name={m['name']}  version={m['version_number']}  dependencies={', '.join(m['dependencies'])}")
    print(f"    inner DLL md5 {dll}")
    with zipfile.ZipFile(path) as z:
        print(f"    inner DLL sha256 {hashlib.sha256(z.read('plugins/' + NAME + '.dll')).hexdigest()}")


def main(argv):
    force = "--force" in argv
    out_dir = None
    if "--out-dir" in argv:
        out_dir = os.path.abspath(argv[argv.index("--out-dir") + 1])
        os.makedirs(out_dir, exist_ok=True)

    # -X utf8: -I ignores PYTHONUTF8, and the forge's rune summary dies on a cp1252 pipe
    forge = [sys.executable, "-I", "-X", "utf8", FORGE, os.path.join(ROOT, "README.src.md"), os.path.join(HEX, "README.md"),
             "--schema", "4", "--code-root", ROOT] + (["--check-badges"] if "--check-badges" in argv else [])
    if subprocess.run(forge).returncode != 0:
        print("NOT FOLDING - the README did not forge")
        return 1
    texts = [sys.executable, "-I", "-X", "utf8", os.path.join(os.path.dirname(FORGE), "check_store_texts.py"), HEX]
    if subprocess.run(texts).returncode != 0:
        print("NOT FOLDING - the store texts did not pass (README schema v4.1.2, rules 3 and 4)")
        return 1

    m, release, errors, notes = validate()
    for note in notes:
        print("note:", note)
    if errors:
        print("NOT FOLDING - fix these first:")
        for e in errors:
            print("  -", e)
        return 1

    v = m["version_number"]
    out_path = os.path.join(out_dir or HEX, f"{NAME}-v{v}.zip" if release else f"{NAME}-v{v}-hexium.zip")
    if os.path.exists(out_path) and not force:
        print(f"    {os.path.relpath(out_path, ROOT)} already exists - left alone (--force to rebuild; "
              "an uploaded version is frozen, bump the version instead)")
    else:
        fold(out_path)
        describe(out_path)
    print("Upload this same zip to Hexium AND Thunderstore." if release else "Pre-release: upload to Hexium only.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
