#!/bin/bash
# Rohbilder fuer "crows" (Shoo the Crows, Hollowmere Winter) mit dem lokalen Modell erzeugen (je Bild 4 bis 6 Minuten,
# unter der gemeinsamen Sperre von h3.sh).
#   bash gen_raw.sh [name ...]      ohne Namen: sheet, scene und bell; Ausgabe nach _rework/winter/roh/CR/<name>.png
#   SEED=11 bash gen_raw.sh sheet   anderer Seed
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
TOOLS="$TOR/_rework/winter/tools"
OUT="$TOR/_rework/winter/roh/CR"
mkdir -p "$OUT"
names="$*"
[ -z "$names" ] && names="sheet scene bell"
for n in $names; do
  seed=7; [ -n "$SEED" ] && seed="$SEED"
  W=1248; H=832
  [ "$n" = "bell" ] && { W=768; H=768; }                        # Einzelmotiv (Ersatz fuer Zelle 5 des Blatts)
  bash "$TOOLS/h3.sh" CR "$OUT/$n.png" "$HERE/prompts/$n.txt" $W $H $seed
done
