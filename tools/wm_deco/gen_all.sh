#!/bin/bash
# Alle Rohblaetter der Winterdeko (Auftrag MD) mit MiniMax H3 erzeugen (ueber _rework/winter/tools/h3.sh, unter der
# gemeinsamen Sperre). Vorhandene Rohbilder werden uebersprungen; zum Neuerzeugen das Rohbild loeschen.
#   bash gen_all.sh [name ...]     ohne Namen alle, sonst nur diese (z. B. a c)
HERE="$(cd "$(dirname "$0")" && pwd)"
TOR="$(cd "$HERE/../../.." && pwd)"
H3="$TOR/_rework/winter/tools/h3.sh"
ROH="$TOR/_rework/winter/roh/MD"
mkdir -p "$ROH"
# name breite hoehe seed
LIST="a 1248 832 31
b 1248 832 32
c 1248 832 33
e 1248 832 35
f 1248 832 36"
want=" $* "
echo "$LIST" | while read -r name w h seed; do
  [ $# -gt 0 ] && [[ "$want" != *" $name "* ]] && continue
  [ -f "$ROH/$name.png" ] && { echo "$name.png liegt schon da"; continue; }
  bash "$H3" MD "$ROH/$name.png" "$HERE/p_$name.txt" "$w" "$h" "$seed" < /dev/null
done
