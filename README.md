# Unknown's Cold Case

Winter-Add-on für Unknown's Collection (The Other Roles). **Privat**, nicht veröffentlichen, bis es ausdrücklich freigegeben ist.

## Inhalt

- **Winter-Kostüme** (`WinterCostumes.cs`): Ganzkörper-Kostümhüte mit Steh- und Laufanimation, Akzentfarbe des Trägers,
  Rückseite und Leiterbild. Geplant: Krampus, Snowman, Gingerbread, Yeti, Christmas Sweater (zuerst nur Stehen und Laufen,
  Kill-Szenen später; die Wiedergabe ist schon da).
- **Winterkarten** für Unknown's Atlas (weiche Abhängigkeit): Glacier Lodge und Krampus Market (Graybox), später ein
  winterliches Hollowmere und die Winter-Edition des Polaris Express.

## Aufbau

Cold Case ist vollständig eigenständig: Kostüm-Engine, Asset-Store, Updater und Handshake sind Kopien aus Unknown's
Halloween, nichts hier verweist auf Halloween. Harte Abhängigkeiten: The Other Roles und Unknown's Collection.

| Datei | Zweck |
| --- | --- |
| `ColdCasePlugin.cs` | Einstieg, Mod-Manager-Eintrag (inkl. `DeletePaths`), Versionszeile |
| `WinterCostumes.cs` | Kostüm-Engine (Kopie von HalloweenCostumes), Optionen 2200-2219 |
| `WinterBody.cs` | Körper ausblenden bei Ganzkörper-Kostümen |
| `ColdCaseAssets.cs` | Paket-Store (Ordner `BepInEx/coldcase-assets`), solange privat leer: alles eingebettet |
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
