#!/bin/bash
# Rohbilder der Glacier-Gruppe B mit dem lokalen Modell erzeugen (je Bild 4 bis 6 Minuten, unter der gemeinsamen Sperre).
#   bash gen_raw.sh [name ...]      ohne Namen: alle Blaetter; Ausgabe nach _rework/winter/roh/GB/<name>.png
#   SEED=11 bash gen_raw.sh wood     anderer Seed fuer einen Neuversuch
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
TOOLS="$TOR/_rework/winter/tools"
OUT="$TOR/_rework/winter/roh/GB"
mkdir -p "$OUT"
names="$*"
[ -z "$names" ] && names="sauna barstove wood patrol ski"
for n in $names; do
  W=1248; H=832
  seed=7; [ -n "$SEED" ] && seed="$SEED"
  bash "$TOOLS/h3.sh" GB "$OUT/$n.png" "$HERE/prompts/$n.txt" $W $H $seed
done
