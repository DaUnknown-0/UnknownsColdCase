# Unknown's Cold Case

> **Unknown's Cold Case geht in Rust weiter: [ColdCase-rust](https://github.com/DaUnknown-0/ColdCase-rust).** Version 1.1.1 ist die letzte in C#. Sie holt die Rust-Fassungen aller
> installierten Mods von uns selbst und bittet um einen Neustart, deine Einstellungen bleiben. Klappt ein Start nicht, kommen die C#-Mods zurück.
> Für das 64-Bit-Spiel (Epic Games, Microsoft Store) gibt es keine Rust-Fassung, dort bleibt es bei 1.1.1.

Winter-Add-on für [Unknown's Collection](https://github.com/DaUnknown-0/UnknownsCollection) (The Other Roles, Among Us) ·
Copyright (C) 2026 DaUnknown-0 · GPL-3.0-or-later

Wiki: <https://daunknown-0.github.io/tor-mods-wiki/coldcase.html>

## Inhalt

- **Vier Winterkarten** für [Unknown's Atlas](https://github.com/DaUnknown-0/UnknownsAtlas): Hollowmere Manor im Winter
  (großes Herrenhaus mit Garten unter Schnee und Weihnachtsdekoration), Glacier Lodge (Bergstation mit fahrender Gondel
  und glatter Eisbahn), Krampus Market (Weihnachtsmarkt mit eigener Lichtsabotage) und der Christmas Eve Express. Jede
  Karte hat eigene Aufgabennamen, eigene Minispiele und eigene Bilder.
- **Winter Summoning Circle** auf Hollowmere Manor im Winter: Kreis, Buch und vier Winterwesen, jedes mit eigener
  Wirkung auf die Runde.
- **Christmas Cookies**: Plätzchen mit 51 Effekten, eigenem Menü und einer Karte, die nach dem Essen sagt, was das
  Plätzchen getan hat.
- **Winter-Extras**, alle einzeln schaltbar: Schneemann-Leichen, Fußspuren im Schnee, Schneeballschlacht und
  Weihnachtsbaum in der Lobby, Nikolausstiefel, Krampus-Ereignis, Mistelzweig-Waffenruhe, eingeschneite Lüftungen,
  Glatteis und Schneestürme.
- **21 Winter-Kostüme**: Ganzkörper-Kostümhüte mit Steh- und Laufanimation, Akzentfarbe des Trägers, Rückseite und
  Leiterbild.
- **Fünf Winter-Haustiere** im Haustier-Tab (braucht TOR - Forgotten Fixes): Mini Reindeer, Scarf Penguin, Gingerbread
  Man, Mini Krampus und Gingerdead Man.

## Installation

1. `UnknownsColdCase.dll` aus dem neuesten Release nach `BepInEx\plugins` legen, neben `UnknownsCollection.dll`.
2. Voraussetzungen: Among Us 2024.11.26, BepInEx 6 (be.697), Reactor 2.3.1, The Other Roles und Unknown's Collection.
   Für die Karten zusätzlich Unknown's Atlas, für die Haustiere TOR - Forgotten Fixes.
3. Die großen Bilder stecken nicht in der DLL. Beim ersten Start lädt die Mod ihre Bildpakete im Hintergrund aus dem
   Repository [UnknownsColdCase-Assets](https://github.com/DaUnknown-0/UnknownsColdCase-Assets) nach
   `BepInEx\coldcase-assets` und prüft sie per SHA-256. Ein Update lädt nur, was sich geändert hat.
4. **Alle Spieler** brauchen dieselbe Version, sobald eine Winterkarte gewählt oder eine Option an ist, die die Runde
   verändert. Fehlt die Mod bei jemandem, sperrt Cold Case den Start und nennt, wer fehlt.

Cold Case aktualisiert sich selbst (Hauptmenü und Mod Manager von Forgotten Fixes).

## Optionen

Die Host-Optionen stehen in den TOR-Einstellungen im Reiter General. Die IDs 2200 bis 2299 gehören Cold Case.

| Block | Optionen |
| --- | --- |
| Cold Case: Winter Extras | Snowman Bodies, Footprints In The Snow, Lobby Snowball Fight, Lobby Christmas Tree, St. Nicholas Boots, Krampus Event, Mistletoe Truce, Snowed-In Vents, Black Ice Patches, Blizzards |
| Cold Case: Hollowmere Winter | Winter Summoning Circle |

Die Christmas Cookies haben ein eigenes Menü in der Lobby (Eintrag im Lobby-Menü von Forgotten Fixes, ohne Forgotten
Fixes ein kleiner Knopf unten links). Die Auswahl liegt in `BepInEx\config\com.daunknown.unknownscoldcase.cookies.cfg`.

## Aufbau

Cold Case ist eigenständig: Kostüm-Engine, Paket-Store, Updater und Versionsabgleich gehören zur Mod. Harte
Abhängigkeiten sind The Other Roles und Unknown's Collection, weiche Abhängigkeiten Unknown's Atlas (Karten) und
TOR - Forgotten Fixes (Haustiere, Mod Manager).

| Datei | Zweck |
| --- | --- |
| `ColdCasePlugin.cs` | Einstieg, Mod-Manager-Eintrag, Versionszeile |
| `ColdCaseAssets.cs`, `ColdCaseAssetCatalog.g.cs` | Paket-Store (Ordner `BepInEx/coldcase-assets`) und der erzeugte Katalog |
| `ColdCaseHandshake.cs` | Versionsabgleich, UC-Modul-Byte 246 auf Kanal 230 |
| `ColdCaseUpdater.cs` | Selbst-Updater (GitHub-Releases dieses Repos); die Arbeit machen `ModUpdater.cs`, `ReleaseFeed.cs`, `PluginDownload.cs` und `FileDownload.cs`, Kopien der gemeinsamen Dateien aller Mods |
| `WinterMaps.cs`, `WinterManor/`, `Glacier*.cs`, `KrampusMarketWorld.cs`, `PolarWinterWorld.cs` | die vier Karten |
| `Cookies/` | Christmas Cookies |
| `WinterExtras.cs` und `Winter*.cs` | Winter-Extras, je Extra eine Datei |
| `WinterCostumes.cs`, `WinterBody.cs`, `ColdCaseExtraCostumes.cs` | Kostüm-Engine und Online-Kostümliste |
| `WinterPets.cs` | Haustiere |
| `TorKillCheckGuard.cs` | Wache über TORs Kill-Prüfung (Gondel-Schutz, Schilde) |

## Bildpakete bauen

`python tools/build_assets_repo.py <tag>` packt die Bilder aus `Resources/` in das Asset-Repository, schreibt den
Katalog und erzeugt `ColdCaseAssetCatalog.g.cs`. Reihenfolge bei einem Release: erst das Asset-Repository committen,
taggen und pushen, dann die Mod.

## Selbsttest

`UC_COLDCASE_DIAG=<Schlüssel>` startet ein Freeplay, prüft den genannten Teil, fotografiert und endet mit
`[ColdCase] diag: all done`. Ohne die Umgebungsvariable läuft nichts davon.

## Release

Den Workflow „Release“ von Hand mit der Nummer starten (`vX.Y.Z`); die CI baut gegen TOR, das neueste UC- und
Atlas-Release und legt `UnknownsColdCase.dll` in einen Entwurf.

Lizenz: GPL-3.0-or-later, siehe [LICENSE](LICENSE). Basiert auf The Other Roles (GPL-3.0).
