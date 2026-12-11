#!/bin/bash
# Rohbilder des Winter-Beschwoerungskreises mit dem lokalen Modell (MiniMax H3) erzeugen, eines nach dem anderen unter der
# gemeinsamen Sperre. Vorhandene Rohbilder bleiben stehen (zum Neuerzeugen die Datei in _rework/winter/roh/WS loeschen).
#   bash roh_erzeugen.sh [name ...]       ohne Namen: alle
# Danach: python bilder_bauen.py (freistellen, einpassen, nach Resources/wmanor/summon_*.png).
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
H3="$TOR/_rework/winter/tools/h3.sh"
ROH="$TOR/_rework/winter/roh/WS"
mkdir -p "$ROH"
NAMES="$*"
[ -z "$NAMES" ] && NAMES="sheet krampus perchta_fair wendigo julkatze krampus_act perchta_ugly wendigo_act julkatze_act circle"
for n in $NAMES; do
  out="$ROH/$n.png"
  [ -f "$out" ] && { echo "$n: schon da"; continue; }
  if [ "$n" = "sheet" ] || [ "$n" = "circle" ]; then w=1248; h=832; else w=768; h=768; fi
  seed=7; [ -f "$HERE/prompts/$n.seed" ] && seed=$(cat "$HERE/prompts/$n.seed")
  bash "$H3" WS "$out" "$HERE/prompts/$n.txt" $w $h $seed
done
echo "fertig"
