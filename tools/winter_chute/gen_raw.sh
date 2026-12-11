#!/bin/bash
# Rohbilder des Bausteins "chute" (Auftrag EC) mit dem lokalen Modell erzeugen (je Bild 4 bis 6 Minuten, unter der gemeinsamen Sperre).
#   bash gen_raw.sh [name ...]      ohne Namen: alle; Ausgabe nach _rework/winter/roh/EC/<name>.png
#   SEED=11 bash gen_raw.sh wm_sheet   anderer Seed fuer einen Neuversuch
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
TOOLS="$TOR/_rework/winter/tools"
OUT="$TOR/_rework/winter/roh/EC"
mkdir -p "$OUT"
names="$*"
[ -z "$names" ] && names="wm_sheet gl_sheet"
for n in $names; do
  seed=7; [ -n "$SEED" ] && seed="$SEED"
  bash "$TOOLS/h3.sh" EC "$OUT/$n.png" "$HERE/prompts/$n.txt" 1248 832 $seed
done
