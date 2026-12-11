#!/bin/bash
# Rohbilder der Glacier-Gruppe C (GD) mit dem lokalen Modell erzeugen (je Bild 4 bis 6 Minuten, unter der gemeinsamen Sperre).
#   bash gen_raw.sh [name ...]      ohne Namen: alle; Ausgabe nach _rework/winter/roh/GD/<name>.png
#   SEED=11 bash gen_raw.sh slope   anderer Seed fuer einen Neuversuch
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
TOOLS="$TOR/_rework/winter/tools"
OUT="$TOR/_rework/winter/roh/GD"
mkdir -p "$OUT"
names="$*"
[ -z "$names" ] && names="parts slope kitchen rescue"
for n in $names; do
  seed=7; [ -n "$SEED" ] && seed="$SEED"
  bash "$TOOLS/h3.sh" GD "$OUT/$n.png" "$HERE/prompts/$n.txt" 1248 832 $seed
done
