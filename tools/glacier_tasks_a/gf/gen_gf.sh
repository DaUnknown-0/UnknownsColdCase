#!/bin/bash
# Rohbilder der Feinschliff-Runde GF (11.12.) ueber h3.sh erzeugen. Aufruf: bash gen_gf.sh <name> [<name> ...]
# Namen: taproom_back stickroast_scene infusion_scene chop_scene stoke_scene skiwax_scene resurface_machine (Prompts in
# glacier_tasks_b/prompts/gf/) sowie skipass_scene windgauge_scene siren_scene cablebrake_scene (Prompts hier).
# Ausgabe: _rework/winter/roh/GF/<name>.png. Vorhandene Bilder werden nicht neu erzeugt.
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../../.." && pwd)"
OUT="$TOR/_rework/winter/roh/GF"
mkdir -p "$OUT"
for n in "$@"; do
  p="$HERE/$n.txt"; [ -f "$p" ] || p="$HERE/../../glacier_tasks_b/prompts/gf/$n.txt"
  [ -f "$p" ] || { echo "kein Prompt: $n"; continue; }
  [ -f "$OUT/$n.png" ] && { echo "schon da: $n"; continue; }
  w=1248; h=832; seed=7
  [ "$n" = resurface_machine ] && { w=768; h=768; }
  bash "$TOR/_rework/winter/tools/h3.sh" GF "$OUT/$n.png" "$p" $w $h $seed
done
