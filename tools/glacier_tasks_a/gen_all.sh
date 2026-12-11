#!/bin/bash
# Alle Rohbilder der Glacier-Gruppe A mit MiniMax H3 erzeugen (ueber _rework/winter/tools/h3.sh, unter der gemeinsamen Sperre).
# Vorhandene Rohbilder werden uebersprungen; zum Neuerzeugen eines Motivs das Rohbild loeschen.
#   bash gen_all.sh [name ...]     ohne Namen alle, sonst nur diese (z. B. lift sky)
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
H3="$TOR/_rework/winter/tools/h3.sh"
ROH="$TOR/_rework/winter/roh/GA"
mkdir -p "$ROH"
# name breite hoehe seed
LIST="turnstile 1248 832 31
lift 1248 832 32
grate 1248 832 33
weather 1248 832 34
ice 1248 832 35
sky 1248 832 46
slope 1248 832 37
plate 1248 832 38
icetex 768 768 39"
want=" $* "
echo "$LIST" | while read -r name w h seed; do
  [ $# -gt 0 ] && [[ "$want" != *" $name "* ]] && continue
  [ -f "$ROH/$name.png" ] && { echo "$name.png liegt schon da"; continue; }
  bash "$H3" GA "$ROH/$name.png" "$HERE/p_$name.txt" "$w" "$h" "$seed" < /dev/null
done
