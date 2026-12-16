#!/bin/bash
# Rohbilder der Winter-Extras und Plaetzchen mit dem lokalen Modell (MiniMax H3) erzeugen, eines nach dem anderen unter der
# gemeinsamen Sperre. Vorhandene Rohbilder bleiben stehen (zum Neuerzeugen die Datei in _rework/winter/roh/G16 loeschen).
#   bash roh_erzeugen.sh [name ...]       ohne Namen: alle
# Bricht das grosse Modell ab (Arbeitsspeicher), wird einmal h3klein.sh versucht. Ein Seed laesst sich mit
# prompts/<name>.seed ueberschreiben. Danach: python bilder_bauen.py
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
TOOLS="$TOR/_rework/winter/tools"
ROH="$TOR/_rework/winter/roh/G16"
mkdir -p "$ROH"
NAMES="$*"
[ -z "$NAMES" ] && NAMES="snowman lobby_tree cookies1 cookies2 cookies3 cookie_burnt boot_empty boot_filling boot_gift_rod krampus_sack small4 mistletoe snow_heap black_ice"
for n in $NAMES; do
  out="$ROH/$n.png"
  [ -f "$out" ] && { echo "$n: schon da"; continue; }
  case "$n" in
    snowman|lobby_tree|mistletoe) w=832; h=1248 ;;
    snow_heap|boot_gift_rod) w=1248; h=832 ;;
    cookies*|small4) w=1024; h=1024 ;;
    *) w=768; h=768 ;;
  esac
  seed=7; [ -f "$HERE/prompts/$n.seed" ] && seed=$(cat "$HERE/prompts/$n.seed")
  echo "$n: start $(date +%T)"
  bash "$TOOLS/h3.sh" G16 "$out" "$HERE/prompts/$n.txt" $w $h $seed
  if [ ! -f "$out" ] && grep -q "capacity exceeded" "$ROH/$n.log" 2>/dev/null; then
    echo "$n: grosses Modell abgebrochen, kleines Modell"
    bash "$TOOLS/h3klein.sh" G16 "$out" "$HERE/prompts/$n.txt" $w $h $seed
  fi
done
echo "fertig"
