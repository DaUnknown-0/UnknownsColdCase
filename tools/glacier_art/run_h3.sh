#!/bin/bash
# Alle GK-Bögen nacheinander mit H3 erzeugen (Rohbilder nach _rework/winter/roh/GK). Vorhandene werden übersprungen.
#   bash run_h3.sh [name ...]
cd "$(dirname "$0")"
ROOT="$(cd ../../.. && pwd)"
ROH="$ROOT/_rework/winter/roh/GK"
mkdir -p "$ROH"
NAMES="${@:-gk_consoles_3 gk_consoles_4 gk_props_3 gk_props_4 gk_props_5 gk_rocks}"
for n in $NAMES; do
  [ -f "$ROH/$n.png" ] && { echo "$n schon da"; continue; }
  bash "$ROOT/_rework/winter/tools/h3.sh" GK "$ROH/$n.png" "prompts/$n.txt" 1248 832 7
done
