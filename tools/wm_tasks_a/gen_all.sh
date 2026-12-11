#!/bin/bash
# Alle Rohbilder der Gruppe A mit MiniMax H3 erzeugen (ueber _rework/winter/tools/h3.sh, unter der gemeinsamen Sperre).
# Vorhandene Rohbilder werden uebersprungen; zum Neuerzeugen eines Motivs das Rohbild loeschen.
#   bash gen_all.sh [name ...]     ohne Namen alle, sonst nur diese (z. B. tapedeck hall)
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
H3="$TOR/_rework/winter/tools/h3.sh"
ROH="$TOR/_rework/winter/roh/MA"
mkdir -p "$ROH"
# name breite hoehe seed
LIST="tapedeck 1248 832 11
sack 1248 832 12
bulbs 1248 832 13
rail 1600 512 14
sigsmall 1248 832 15
book 1248 832 16
wallsafe 1248 832 17
symbols 1248 832 18
hall 1248 832 19
boilers 1248 832 20
pipes 1248 832 21
icons 1248 832 22
board 1248 832 23"
want=" $* "
echo "$LIST" | while read -r name w h seed; do
  [ $# -gt 0 ] && [[ "$want" != *" $name "* ]] && continue
  [ -f "$ROH/$name.png" ] && { echo "$name.png liegt schon da"; continue; }
  bash "$H3" MA "$ROH/$name.png" "$HERE/p_$name.txt" "$w" "$h" "$seed" < /dev/null
done
