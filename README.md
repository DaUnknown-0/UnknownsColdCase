# Unknown's Cold Case

Winter-Add-on für Unknown's Collection (The Other Roles). Öffentlich seit dem 09.12.2026, bisher nur als Testversion (Releases mit vierstelliger Versionsnummer).

## Inhalt

- **Winter-Kostüme** (`WinterCostumes.cs`): 21 Ganzkörper-Kostümhüte mit Steh- und Laufanimation, Akzentfarbe des Trägers,
  Rückseite und Leiterbild. Die Wiedergabe für Kill-Szenen ist eingebaut (Option "Winter Costume Kill Animations"),
  eigene Kill-Szenen haben die Winter-Kostüme aber noch nicht.
- **Winterkarten** für Unknown's Atlas (weiche Abhängigkeit): Glacier Lodge (mit glatter Eisbahn), Krampus Market (mit
  eigener Lichtsabotage), Hollowmere Manor im Winter und der Christmas Eve Express, jeweils mit eigenen Aufgaben.
- **Winter-Haustiere** (`WinterPets.cs`): Mini Reindeer, Scarf Penguin, Gingerbread Man und Mini Krampus im Haustier-Tab
  (braucht Forgotten Fixes).
- **Christmas Cookies** (`Cookies/`): Plätzchen mit Effekten, eigenes Menü und Karte.
- **Dezember-Lobby** (`WinterExtras.cs`): Schneemann-Leichen, Fußspuren im Schnee, Schneeballschlacht in der Lobby,
  Nikolausstiefel in der ersten Runde und das Krampus-Ereignis, alles einzeln schaltbar (Optionen 2230-2238).

## Aufbau

Cold Case ist vollständig eigenständig: Kostüm-Engine, Asset-Store, Updater und Handshake sind Kopien aus Unknown's
Halloween, nichts hier verweist auf Halloween. Harte Abhängigkeiten: The Other Roles und Unknown's Collection.

| Datei | Zweck |
| --- | --- |
| `ColdCasePlugin.cs` | Einstieg, Mod-Manager-Eintrag (inkl. `DeletePaths`), Versionszeile |
| `WinterCostumes.cs` | Kostüm-Engine (Kopie von HalloweenCostumes), Optionen 2200-2219 |
| `WinterBody.cs` | Körper ausblenden bei Ganzkörper-Kostümen |
| `ColdCaseAssets.cs` | Paket-Store (Ordner `BepInEx/coldcase-assets`), bisher leer: alles ist in die DLL eingebettet |
| `ColdCaseExtraCostumes.cs` | Online-Kostümliste (`extra/costumes.json` im Asset-Repo), `/loadwinter` |
| `ColdCaseHandshake.cs` | Versionsabgleich, UC-Modul-Byte 246 auf Kanal 230 |
| `ColdCaseUpdater.cs` | Selbst-Updater (GitHub-Releases dieses Repos) |

## Kostümbilder

`Resources/hats/hw_<key>_<n>.png` (Stehen, bis 16), `hw_<key>_walk_<n>.png` (Laufen, 12), `hw_<key>_acc_<n>.png` und
`hw_<key>_walk_acc_<n>.png` (Akzentmasken), `hw_<key>_back.png`, `hw_<key>_climb.png`, optional `hw_<key>_main.png`
(Shop-Bild). Hut-Leinwand 450 x 562 wie bei TOR.

## Selbsttest

`UC_COLDCASE_DIAG=1` (alle Kostüme) oder `UC_COLDCASE_DIAG=costumes:snowman,yeti` startet ein Freeplay, fotografiert nach
`<Spiel>\UCShots\coldcase\` und beendet das Spiel mit `[ColdCase] diag: all done`.

## Release

Tag `vX.Y.Z` (stabil) oder `vX.Y.Z.W` (Testversion, Prerelease) pushen; die CI baut gegen TOR, das neueste UC- und
Atlas-Release und hängt `UnknownsColdCase.dll` an.

Lizenz: GPL-3.0-or-later.
