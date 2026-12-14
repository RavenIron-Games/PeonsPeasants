#!/usr/bin/env bash
# build-bodies.sh - builds peonspeasants-bodies.bundle (the villager bodies, their clips and the tool models) in unity-project/:
#   1. copies each civilian body's bake (<source>/<dir>/bake/<id>.fbx, <id>_albedo.png, <id>_normal.png) to Assets/PeonsPeasantsBodies/, the tool
#      models (<source>/_props/prop_<name>.fbx and prop_<name>_albedo.png) to its props/ folder, and the reference rig's bake to
#      shared/humanoid_clips.fbx (the import source of the shared "h.<Name>" Humanoid clips; its own mesh never enters the bundle). Only what
#      changed is copied, so Unity keeps its import cache. Guard/soldier bakes are never copied.
#   2. runs the editor in batch mode WITH a graphics device (`unity run`; never -nographics) on BuildPeonsBodies.Build;
#   3. copies the bundle to Bundles/peonspeasants-bodies.bundle (or to $PEONS_BUNDLE_OUT).
# Usage: tools/build-bodies.sh [source-folder]
# Environment:
#   PEONS_BODY_SOURCE   the folder holding <dir>/bake/ and _props/ (the first argument wins; default below)
#   PEONS_CLIP_SOURCE   the FBX the shared Humanoid clips are imported from (default: <source>/pilot_guard_V2/bake/guard_v2.fbx)
#   PEONS_BODIES        comma list of body ids to build (default: every civilian body that has a bake)
#   PEONS_BUNDLE_OUT    folder for the finished bundle (default: Bundles/ of the repo)
#   PEONS_UNITY_PROJECT the Unity project (default: unity-project/ of the repo)
# Heavy: run it through ~/valheim-testbed/heavy.sh (e.g. heavy.sh 8G peons-bodies tools/build-bodies.sh). The editor must not have the project open.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DEFAULT_SOURCE="$HOME/WubarrkCODING/ValheimMods/ValtimaOnline/unity-project/Sources/npc"   # or pass the folder, or set PEONS_BODY_SOURCE
SRC="${1:-${PEONS_BODY_SOURCE:-$DEFAULT_SOURCE}}"
CLIP_SOURCE="${PEONS_CLIP_SOURCE:-$SRC/pilot_guard_V2/bake/guard_v2.fbx}"
PROJ="${PEONS_UNITY_PROJECT:-$ROOT/unity-project}"
OUT="${PEONS_BUNDLE_OUT:-$ROOT/Bundles}"
METHOD="BuildPeonsBodies.Build"
BUNDLE="peonspeasants-bodies.bundle"
[ -d "$PROJ/Assets" ] || { echo "no Unity project at $PROJ"; exit 2; }
[ -d "$SRC" ] || { echo "no body source folder at $SRC"; exit 2; }
PROJ="$(cd "$PROJ" && pwd)"
if pgrep -f -- "-projectpath[= ]$PROJ( |$)" > /dev/null || pgrep -f -- "-projectPath[= ]$PROJ( |$)" > /dev/null; then
  echo "the Unity editor has $PROJ open: close it first"; exit 2
fi
DEST="$PROJ/Assets/PeonsPeasantsBodies"
mkdir -p "$DEST/shared" "$DEST/props" "$PROJ/Assets/Editor"

# guard and soldier bodies never go into this bundle (the editor script refuses them too)
excluded() { [[ "$1" =~ guard|pilot|soldier|warrior ]]; }

# copy only what changed (a re-copy of an unchanged FBX would make Unity import it again)
sync_file() { if ! cmp -s "$1" "$2"; then cp "$1" "$2"; echo "  copied $(basename "$2")"; fi; }

# a body that is excluded but was copied before is taken out again (with its .meta files)
for fbx in "$DEST"/*.fbx; do
  [ -f "$fbx" ] || continue
  id="$(basename "$fbx" .fbx)"
  if excluded "$id"; then
    rm -f "$DEST/$id".fbx{,.meta} "$DEST/${id}"_albedo.png{,.meta} "$DEST/${id}"_normal.png{,.meta}
    echo "  removed excluded body $id"
  fi
done

n=0; ids=()
for dir in "$SRC"/*/bake; do
  [ -d "$dir" ] || continue
  excluded "$(basename "$(dirname "$dir")")" && continue
  for fbx in "$dir"/*.fbx; do
    [ -f "$fbx" ] || continue
    id="$(basename "$fbx" .fbx)"
    excluded "$id" && continue
    if [ -n "${PEONS_BODIES:-}" ] && ! [[ ",${PEONS_BODIES// /,}," == *",$id,"* ]]; then continue; fi
    for f in "$id.fbx" "${id}_albedo.png" "${id}_normal.png"; do
      [ -f "$dir/$f" ] && sync_file "$dir/$f" "$DEST/$f"
    done
    ids+=("$id"); n=$((n + 1))
  done
done
[ "$n" -gt 0 ] || { echo "no civilian body bake in $SRC/*/bake"; exit 2; }
echo "$n body bake(s) copied/checked: ${ids[*]}"

[ -f "$CLIP_SOURCE" ] || { echo "no shared clip source ($CLIP_SOURCE): the shared Humanoid clips are imported from it"; exit 2; }
sync_file "$CLIP_SOURCE" "$DEST/shared/humanoid_clips.fbx"

k=0
for f in "$SRC"/_props/prop_*.fbx "$SRC"/_props/prop_*_albedo.png; do
  [ -f "$f" ] || continue
  sync_file "$f" "$DEST/props/$(basename "$f")"
  k=$((k + 1))
done
echo "$k tool model file(s) copied/checked"

mkdir -p "$PROJ/Logs"
LOG="$PROJ/Logs/build-bodies.log"
start=$(date +%s)
if ! unity run "$PROJ" --no-tail -- -executeMethod "$METHOD" -logFile "$LOG"; then
  echo "Unity failed after $(( $(date +%s) - start )) s; the log is $LOG:"
  grep -n -i '\[Peons\]\|error\|exception' "$LOG" | tail -40
  exit 1
fi
grep '\[Peons\]' "$LOG" | grep -v '^UnityEngine' || true
mkdir -p "$OUT"
cp "$PROJ/Build/PeonsPeasantsBodies/$BUNDLE" "$OUT/$BUNDLE"
echo "Unity took $(( $(date +%s) - start )) s"
echo "bundle: $OUT/$BUNDLE ($(stat -c%s "$OUT/$BUNDLE") bytes, md5 $(md5sum "$OUT/$BUNDLE" | cut -d' ' -f1))"
echo "contents: $PROJ/Build/PeonsPeasantsBodies/peonspeasants-bodies.contents.txt"
