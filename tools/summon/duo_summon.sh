#!/bin/bash
# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# duo_summon.sh - Zwei-Client-Test des Winter-Beschwoerungskreises auf Hollowmere Winter: DuoTest-Plan "maps" nur mit
# "atlas-wintermanor", dazu UC_COLDCASE_DIAG=summon (WinterSummonDiag.cs, Klasse Duo). Host A steuert, Client B handelt
# selbst (Buch, Kerzen, Ruf) und meldet, was er sieht; A vergleicht und schreibt je Pruefung "duo check ...: OK|FAIL".
# Das Meeting und das Rundenende des Plans haelt der Test an, bis er so weit ist (ein Lauf dauert etwa 8 bis 10 Minuten).
#   bash duo_summon.sh            Lauf wie im Laeufer ueblich ohne Tiered Compilation (Ordner runs/wd_summon)
#   bash duo_summon.sh tiering    zweiter Lauf mit Tiering wie bei einem normalen Spielerstart (runs/wd_summon_tiering)
# Nur unter der gemeinsamen Sperre starten:
#   bash _rework/winter/tools/sperre.sh WD spiel bash UnknownsColdCase/tools/summon/duo_summon.sh [tiering]
# Die Spiele starten auf dem unsichtbaren Desktop (run.ps1, hidden_start.py), auf dem Bildschirm des Users erscheint nichts.
# Vorher Atlas und Cold Case mit pruefe.sh bauen (Release). Die Spielkopien A/B bekommen die aktuellen DLLs (setup.sh),
# Cold Case danach aus bin/Release. maps.txt von A wird gesichert und zurueckgelegt. Ergebnis:
#   %LOCALAPPDATA%\DuoTest\runs\<tag>\ (Logs log_A.log, log_B.log) und ...\runs\<tag>\shots_<A|B>\ (Fotos)
R="$(cd "$(dirname "$0")/../../.." && pwd)"
W="$(cygpath -u "$LOCALAPPDATA")/DuoTest"
TAG=wd_summon
# Pakete in den Cache einer Kopie legen: kopiert, was fehlt oder eine andere Groesse hat. Nicht "cp -u": laedt eine aeltere
# DLL in einem anderen Lauf ihr altes Paket nach, ist die Datei der Kopie juenger als die neue und bliebe liegen (12.12.).
packs() {
  mkdir -p "$2"
  for f in "$1"/*.hwp; do
    d="$2/$(basename "$f")"
    if [ ! -f "$d" ] || [ "$(stat -c %s "$f")" != "$(stat -c %s "$d")" ]; then cp "$f" "$d" || return 1; fi
  done
}
TIER=""
if [ "$1" = "tiering" ]; then TAG=wd_summon_tiering; TIER="-Tiering"; fi
tasklist 2>/dev/null | grep -qi "steam.exe" || echo "WARNUNG: Steam laeuft nicht, die EOS-Anmeldung endet dann nicht"
LETTERS="A B" bash "$R/DuoTest/duo/setup.sh" > /dev/null || { echo "setup.sh failed"; exit 1; }
for X in A B; do
  cp "$R/UnknownsColdCase/bin/Release/net6.0/UnknownsColdCase.dll" "$W/$X/BepInEx/plugins/" || exit 1
  # die Bilder stecken seit 12.12. nicht mehr in der DLL: die lokal gebauten Pakete in den Cache der Kopie legen
  packs "$R/UnknownsColdCase-Assets/files" "$W/$X/BepInEx/coldcase-assets" || exit 1
  rm -rf "$W/$X/AtlasShots"
done
[ -f "$W/A/maps.txt" ] && cp "$W/A/maps.txt" "$W/A/maps.txt.wd_backup"
echo "atlas-wintermanor" > "$W/A/maps.txt"
export UC_COLDCASE_DIAG=summon
powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$R/DuoTest/duo/run.ps1")" -Tag $TAG -Clients 1 -Plan maps -Minutes 20 $TIER
rc=$?
if [ -f "$W/A/maps.txt.wd_backup" ]; then mv -f "$W/A/maps.txt.wd_backup" "$W/A/maps.txt"; else rm -f "$W/A/maps.txt"; fi
O="$W/runs/$TAG"
for X in A B; do
  rm -rf "$O/shots_$X"
  [ -d "$W/$X/AtlasShots" ] && { mkdir -p "$O/shots_$X"; cp "$W/$X/AtlasShots/"*.png "$O/shots_$X/" 2>/dev/null; }
done
echo "duo run finished ($rc): $O"
# Zusammenfassung: alle Pruefzeilen des Hosts, Auffaelliges beider Seiten, Fehler aus dem Beschwoerungskreis
grep -h "ColdCase/Summon\] duo check" "$O/log_A.log" 2>/dev/null | sed 's/^.*\] duo check /check /'
echo "-- summary:"
grep -h "ColdCase/Summon\] duo host: summary" "$O/log_A.log" 2>/dev/null | sed 's/^.*summary: //'
echo "-- client FAIL lines and errors:"
grep -h "ColdCase/Summon\] duo client: FAIL\|ColdCase/Summon\].*failed (logged once)\|\[Error  *:ColdCase\|\[Error  *:Unknown's Cold" "$O/log_A.log" "$O/log_B.log" 2>/dev/null | head -20
grep -h "duo: .*plan reached\|duo: .* goes on after\|DUO .*DONE" "$O/log_A.log" 2>/dev/null | head -6
ok=$(grep -c "duo check .*: OK" "$O/log_A.log" 2>/dev/null)
fail=$(grep -c "duo check .*: FAIL" "$O/log_A.log" 2>/dev/null)
echo "checks: ${ok:-0} OK, ${fail:-0} FAIL"
exit $rc
