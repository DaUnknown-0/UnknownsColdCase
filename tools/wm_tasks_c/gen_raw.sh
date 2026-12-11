#!/bin/bash
# Rohbilder der Gruppe C mit dem lokalen Modell erzeugen (je Bild 4 bis 6 Minuten, unter der gemeinsamen Sperre).
#   bash gen_raw.sh [name ...]      ohne Namen: alle Blaetter des ersten Durchgangs (MC); Ausgabe nach _rework/winter/roh/MC/<name>.png
#   bash gen_raw.sh mf [name ...]   Feinschliff (MF): Szenen und Motivblatt; ohne Namen alle; Ausgabe nach _rework/winter/roh/MF/<name>.png
#                                   (zweiter Durchgang A/B: scene_backyard)
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
TOOLS="$TOR/_rework/winter/tools"
WHO=MC; OUT="$TOR/_rework/winter/roh/MC"
default="candles recipe fuel measure snap chestnuts pullstart orders warmup_scene"
if [ "$1" = "mf" ]; then
  shift
  WHO=MF; OUT="$TOR/_rework/winter/roh/MF"
  default="scene_recipe scene_greenhouse scene_workshop scene_counter scene_matchlight scene_campfire sheet_mf"
fi
mkdir -p "$OUT"
names="$*"
[ -z "$names" ] && names="$default"
for n in $names; do
  W=1248; H=832
  seed=7; [ -n "$SEED" ] && seed="$SEED"
  bash "$TOOLS/h3.sh" $WHO "$OUT/$n.png" "$HERE/prompts/$n.txt" $W $H $seed
done
