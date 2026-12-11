#!/bin/bash
# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# duo_gondola.sh - Zwei-Client-Test der Gondel auf Glacier Lodge: DuoTest-Plan "maps" nur mit "atlas-glacier", dazu
# UC_COLDCASE_DIAG=gondola (GlacierGondola.Diag.DuoTick): der Host faehrt nach dem Vorspann los, Client B schaut vom
# Serpentinenweg zu, das Meeting faellt in die Fahrt. Danach haelt der Test das Rundenende des Plans an und prueft mit
# einer weiteren Fahrt den Kill- und Meldeschutz auf beiden Clients (GlacierGondolaDiag.cs): B ruft
# Helpers.checkMuderAttempt(B, Fahrgast), der Fahrgast umgekehrt, vor, waehrend und nach der Fahrt; niemand stirbt.
#   bash duo_gondola.sh            Lauf ohne Tiered Compilation, wie im Laeufer ueblich (Ordner runs/gt_gondola)
#   bash duo_gondola.sh tiering    mit Tiering wie bei einem normalen Spielerstart; jede Seite provoziert vor der Fahrt
#                                  den Ausfall der Umleitung auf checkMuderAttempt (runs/gt_gondola_tiering)
# Nur unter der gemeinsamen Sperre starten:
#   bash _rework/winter/tools/sperre.sh GT spiel bash UnknownsColdCase/tools/gondola/duo_gondola.sh [tiering]
# Vorher Atlas und Cold Case mit pruefe.sh bauen (Release). Die Spielkopien A/B bekommen die aktuellen DLLs (setup.sh),
# Cold Case danach aus bin/Release. maps.txt von A wird gesichert und zurueckgelegt. Ergebnis:
#   %LOCALAPPDATA%\DuoTest\runs\<tag>\ (Logs log_A.log, log_B.log) und ...\runs\<tag>\shots_<A|B>\ (Fotos)
R="$(cd "$(dirname "$0")/../../.." && pwd)"
W="$(cygpath -u "$LOCALAPPDATA")/DuoTest"
TAG=gt_gondola
TIER=""
if [ "$1" = "tiering" ]; then TAG=gt_gondola_tiering; TIER="-Tiering"; fi
tasklist 2>/dev/null | grep -qi "steam.exe" || echo "WARNUNG: Steam laeuft nicht, die EOS-Anmeldung endet dann nicht"
LETTERS="A B" bash "$R/DuoTest/duo/setup.sh" > /dev/null || { echo "setup.sh failed"; exit 1; }
for X in A B; do
  cp "$R/UnknownsColdCase/bin/Release/net6.0/UnknownsColdCase.dll" "$W/$X/BepInEx/plugins/" || exit 1
  rm -rf "$W/$X/AtlasShots"
done
[ -f "$W/A/maps.txt" ] && cp "$W/A/maps.txt" "$W/A/maps.txt.gg_backup"
echo "atlas-glacier" > "$W/A/maps.txt"
export UC_COLDCASE_DIAG=gondola
powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$R/DuoTest/duo/run.ps1")" -Tag $TAG -Clients 1 -Plan maps -Minutes 16 $TIER
rc=$?
if [ -f "$W/A/maps.txt.gg_backup" ]; then mv -f "$W/A/maps.txt.gg_backup" "$W/A/maps.txt"; else rm -f "$W/A/maps.txt"; fi
O="$W/runs/$TAG"
for X in A B; do
  rm -rf "$O/shots_$X"
  [ -d "$W/$X/AtlasShots" ] && { mkdir -p "$O/shots_$X"; cp "$W/$X/AtlasShots/"*.png "$O/shots_$X/" 2>/dev/null; }
done
echo "duo run finished ($rc): $O"
# Ablauf der Fahrten (wie bisher), dann alle Pruefzeilen des Hosts, Messwerte beider Seiten, Fehler
grep -h "ColdCase/Gondola\|Atlas/Ferry" "$O/log_A.log" "$O/log_B.log" 2>/dev/null | grep -i "meeting\|ready\|arrived\|cut short\|ride over\|after the meeting\|FAIL" | grep -v "duo check" | head -40
echo "-- kill guard test (both sides):"
grep -h "ColdCase/Gondola\] duo \(host\|client\):" "$O/log_A.log" "$O/log_B.log" 2>/dev/null | sed 's/^.*\] duo /duo /' | head -60
echo "-- checks:"
grep -h "ColdCase/Gondola\] duo check" "$O/log_A.log" 2>/dev/null | sed 's/^.*\] duo check /check /'
echo "-- errors:"
grep -h "\[Error  *:Unknown's Cold\|ColdCase/Gondola\].*\(failed\|threw\)" "$O/log_A.log" "$O/log_B.log" 2>/dev/null | head -20
grep -h "duo: .*plan reached\|duo: .* goes on after\|DUO .*DONE" "$O/log_A.log" 2>/dev/null | head -6
ok=$(grep -c "duo check .*: OK" "$O/log_A.log" 2>/dev/null)
fail=$(grep -c "duo check .*: FAIL" "$O/log_A.log" 2>/dev/null)
echo "checks: ${ok:-0} OK, ${fail:-0} FAIL"
exit $rc
