#!/bin/bash
# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# duo_extras.sh - Zwei-Client-Test der Netzwege der Winter-Extras und der Christmas Cookies auf Glacier Lodge: DuoTest-Plan
# "maps" nur mit "atlas-glacier", dazu UC_COLDCASE_DIAG=extrasduo (WinterExtrasDuo.cs). Host A steuert, Client B handelt
# selbst und meldet, was er sieht; A vergleicht und schreibt je Pruefung "duo check ...: OK|FAIL". Rundenstart, Meeting und
# Rundenende des Plans haelt der Test an, bis er so weit ist (ein Lauf dauert etwa 8 bis 10 Minuten).
#   bash duo_extras.sh            Lauf wie im Laeufer ueblich ohne Tiered Compilation (Ordner runs/xd_extras)
#   bash duo_extras.sh tiering    zweiter Lauf mit Tiering wie bei einem normalen Spielerstart (runs/xd_extras_tiering)
# Nur unter der gemeinsamen Sperre starten:
#   bash _rework/winter/tools/sperre.sh XD spiel bash UnknownsColdCase/tools/extras/duo_extras.sh [tiering]
# Die Spiele starten auf dem unsichtbaren Desktop (run.ps1, hidden_start.py), auf dem Bildschirm des Users erscheint nichts.
# Vorher Atlas und Cold Case mit pruefe.sh bauen (Release). Die Spielkopien A/B bekommen die aktuellen DLLs (setup.sh),
# Cold Case danach aus bin/Release. maps.txt von A wird gesichert und zurueckgelegt. Ergebnis:
#   %LOCALAPPDATA%\DuoTest\runs\<tag>\ (Logs log_A.log, log_B.log) und ...\runs\<tag>\shots_<A|B>\ (Fotos)
R="$(cd "$(dirname "$0")/../../.." && pwd)"
W="$(cygpath -u "$LOCALAPPDATA")/DuoTest"
TAG=xd_extras
# Pakete in den Cache einer Kopie legen: kopiert, was fehlt oder eine andere Groesse hat (wie duo_summon.sh)
packs() {
  mkdir -p "$2"
  for f in "$1"/*.hwp; do
    d="$2/$(basename "$f")"
    if [ ! -f "$d" ] || [ "$(stat -c %s "$f")" != "$(stat -c %s "$d")" ]; then cp "$f" "$d" || return 1; fi
  done
}
TIER=""
if [ "$1" = "tiering" ]; then TAG=xd_extras_tiering; TIER="-Tiering"; fi
tasklist 2>/dev/null | grep -qi "steam.exe" || echo "WARNUNG: Steam laeuft nicht, die EOS-Anmeldung endet dann nicht"
LETTERS="A B" bash "$R/DuoTest/duo/setup.sh" > /dev/null || { echo "setup.sh failed"; exit 1; }
for X in A B; do
  cp "$R/UnknownsColdCase/bin/Release/net6.0/UnknownsColdCase.dll" "$W/$X/BepInEx/plugins/" || exit 1
  packs "$R/UnknownsColdCase-Assets/files" "$W/$X/BepInEx/coldcase-assets" || exit 1
  rm -rf "$W/$X/AtlasShots"
done
[ -f "$W/A/maps.txt" ] && cp "$W/A/maps.txt" "$W/A/maps.txt.xd_backup"
echo "atlas-glacier" > "$W/A/maps.txt"
export UC_COLDCASE_DIAG=extrasduo
echo "start: $(date '+%F %T')"
powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$R/DuoTest/duo/run.ps1")" -Tag $TAG -Clients 1 -Plan maps -Minutes 20 $TIER
rc=$?
if [ -f "$W/A/maps.txt.xd_backup" ]; then mv -f "$W/A/maps.txt.xd_backup" "$W/A/maps.txt"; else rm -f "$W/A/maps.txt"; fi
O="$W/runs/$TAG"
for X in A B; do
  rm -rf "$O/shots_$X"
  [ -d "$W/$X/AtlasShots" ] && { mkdir -p "$O/shots_$X"; cp "$W/$X/AtlasShots/"*.png "$O/shots_$X/" 2>/dev/null; }
done
echo "duo run finished ($rc) $(date '+%F %T'): $O"
ls -l --time-style=+%T "$O"/log_A.log "$O"/log_B.log 2>/dev/null | awk '{print $6, $7}'
# Zusammenfassung: alle Pruefzeilen des Hosts, Auffaelliges beider Seiten, Fehler
grep -h "ColdCase/ExtrasDuo\] duo check" "$O/log_A.log" 2>/dev/null | sed 's/^.*\] duo check /check /'
echo "-- summary:"
grep -h "ColdCase/ExtrasDuo\] duo host: summary" "$O/log_A.log" 2>/dev/null | sed 's/^.*summary: //'
echo "-- script problems and errors:"
grep -h "ColdCase/ExtrasDuo\].*\(script\|FAIL cue\|failed\|threw\|not found\)\|\[Error  *:Unknown's Cold" "$O/log_A.log" "$O/log_B.log" 2>/dev/null | grep -v "duo check" | head -20
grep -h "duo: .*plan reached\|duo: .* goes on after\|DUO .*DONE" "$O/log_A.log" 2>/dev/null | head -10
ok=$(grep -c "duo check .*: OK" "$O/log_A.log" 2>/dev/null)
fail=$(grep -c "duo check .*: FAIL" "$O/log_A.log" 2>/dev/null)
echo "checks: ${ok:-0} OK, ${fail:-0} FAIL"
exit $rc
