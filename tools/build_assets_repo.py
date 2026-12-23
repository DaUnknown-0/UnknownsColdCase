# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# build_assets_repo.py [tag]: Bilder aus der DLL auslagern (Muster: UnknownsAtlas/tools/build_assets_repo.py).
# build_assets_repo.py --check: nichts schreiben, nur pruefen, ob Pakete und Katalog noch zu Resources/ passen (Status 1,
#   wenn ein Bild geaendert wurde und die Pakete neu gebaut werden muessen; der Testlaeufer ruft das vor jedem Bau).
#
# Packt alle Dateien, die Cold Case zur Laufzeit aus dem Asset-Repo laedt, zu Paketen (.hwp) in
# ../UnknownsColdCase-Assets/files/, schreibt dort catalog.json und erzeugt ColdCaseAssetCatalog.g.cs (Paketname,
# Groesse, SHA-256, Tag). Danach im Asset-Repo committen, Tag setzen (v1, v2 ...) und pushen; derselbe Tag steht dann
# im Katalog der DLL. Dateien im Ordner files/, die nicht mehr zum Katalog gehoeren, werden geloescht.
#
# Ein Paket ist eine einfache Liste (Format HWP1, siehe ColdCaseAssets.cs) mit den Ressourcennamen, wie die csproj sie
# vergeben wuerde ("hats.hw_santa_1.png", "maps.glacier.glacier_floor_0.jpg", "wmanor.villa_props_0.png" ...). Der Code
# fragt weiter nach dem Ressourcennamen; ColdCaseAssets sucht erst in der DLL, dann in den Paketen.
#
# Ausgelagert (12.12.2026, Vorgabe: die DLL so klein wie moeglich, damit ein Update nicht alles neu laedt): Kostueme,
# Kartenbilder und Minispielbilder aller Winterkarten, Beschwoerungskreis, Haustiere, Plaetzchen. In der DLL bleibt nur,
# was vor dem Download gebraucht wird: map.json, Kartenknopf und -symbol je Karte, das Menuesymbol der Plaetzchen.
# KEEP unten muss zu den EmbeddedResource-Eintraegen der csproj passen (das Skript prueft es).
#
# Paketnamen beginnen mit dem Praefix, auf den der Code wartet (ColdCaseAssets.WhenReady): "hats_", "glacier_",
# "krampusmarket_", "polarwinter_", "wmanor_", "pets_", "cookies_", "extras_". Vorspanne heissen "intro_<karte>", damit keine Karte auf ihren Film wartet. Karten sind in Kartenbild und Minispielbilder geteilt:
# aendert sich nur ein Minispiel, laedt der Client nur dieses Paket neu.

import fnmatch
import hashlib
import json
import re
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
RES = ROOT / "Resources"
REPO = ROOT.parent / "UnknownsColdCase-Assets"
CS = ROOT / "ColdCaseAssetCatalog.g.cs"
CSPROJ = ROOT / "UnknownsColdCase.csproj"

MAP_KEEP = ["map.json", "button_*.png", "icon_*.png"]
# Ordner -> (Praefix des Ressourcennamens wie in der csproj, Dateien, die eingebettet bleiben)
FOLDERS = {
    "hats": ("hats.", []),
    "maps/glacier": ("maps.glacier.", MAP_KEEP),
    "maps/krampusmarket": ("maps.krampusmarket.", MAP_KEEP),
    "maps/polarwinter": ("maps.polarwinter.", MAP_KEEP),
    "wmanor": ("wmanor.", MAP_KEEP),
    "pets": ("pets.", []),
    "cookies": ("cookies.", ["cookie_menu_icon.png"]),
    "extras": ("extras.", []),
    "sfx": ("sfx.", []),                                        # Aufnahmen (CcSfx.cs), eigenes kleines Paket
}

# Gerenderte Vorspanne (WinterMapIntro, WinterManorIntro), gebaut ausserhalb des Repos in Assets/Cinematics (Format HWP1).
# Paket -> (Praefix der Eintraege, Datei); der Code liest sie ueber ColdCaseAssets.Read(ResRoot + Praefix + Name).
CINE_PACKS = {
    "intro_krampusmarket": ("intro.krampusmarket.", ROOT.parent / "Assets" / "Cinematics" / "krampusmarket" / "krampusmarket_intro.cine"),
    "intro_wintermanor": ("intro.wintermanor.", ROOT.parent / "Assets" / "Cinematics" / "wintermanor" / "wintermanor_intro.cine"),
}


def read_pack(path):
    """Eintraege eines HWP1-Pakets als (Name, Daten)."""
    d = Path(path).read_bytes()
    if d[:4] != b"HWP1": raise SystemExit(f"{path}: kein HWP1-Paket")
    n, at, items = struct.unpack_from("<I", d, 4)[0], 8, []
    for _ in range(n):
        ln = struct.unpack_from("<H", d, at)[0]
        name = d[at + 2:at + 2 + ln].decode("utf-8")
        off, size = struct.unpack_from("<QI", d, at + 2 + ln)
        at += 2 + ln + 12
        items.append((name, d[off:off + size]))
    return items


def pack_of(folder, name):
    stem = name.rsplit(".", 1)[0]
    if folder == "hats":
        return "hats_" + "_".join(stem.split("_")[:2])          # hats_hw_santa, hats_hw_krampus ...
    if folder == "pets":
        return "pets_winter"
    if folder == "sfx":
        return "sfx"
    if folder == "cookies":
        return "cookies_art"
    if folder == "extras":
        return "extras_art"                                     # Winter-Extras (Mistelzweig, Baum, Schneemann ...), WinterArt.cs
    if folder == "wmanor":
        if name.startswith("summon_"): return "wmanor_summon"
        if name.startswith("task_"): return "wmanor_tasks"
        return "wmanor_map"
    key = folder.split("/")[1]
    if key == "glacier" and name.startswith("task_glacier_"): return "glacier_tasks"
    return key + "_map"


def pack_bytes(items):
    """HWP1: 'HWP1', uint32 Anzahl, je Eintrag uint16 Namenslaenge, Name (UTF-8), uint64 Offset, uint32 Laenge; dann Daten.
    Gleiche Dateien stehen nur einmal im Paket, ihre Eintraege zeigen auf denselben Offset."""
    names = [n.encode("utf-8") for n, _ in items]
    head = 8 + sum(2 + len(n) + 12 for n in names)
    out = bytearray(b"HWP1" + struct.pack("<I", len(items)))
    off = head
    at, blobs = {}, []
    for (n, data), nb in zip(items, names):
        key = hashlib.sha256(data).digest()
        if key not in at:
            at[key] = off
            blobs.append(data)
            off += len(data)
        out += struct.pack("<H", len(nb)) + nb + struct.pack("<QI", at[key], len(data))
    for data in blobs:
        out += data
    return bytes(out)


def write_pack(path, items):
    data = pack_bytes(items)
    if not path.exists() or path.read_bytes() != data:
        path.write_bytes(data)
    return data


def check(packs):
    """Passen catalog.json, die Pakete auf der Platte und der Katalog der DLL zu den Dateien in Resources/?"""
    cat = REPO / "catalog.json"
    if not cat.exists():
        print(f"Pakete fehlen ({cat}): python tools/build_assets_repo.py <tag>")
        return 1
    catalog = json.loads(cat.read_text(encoding="utf-8"))
    known = {e["name"]: e for e in catalog["files"]}
    cs = CS.read_text(encoding="utf-8") if CS.exists() else ""
    bad = []
    if f'Tag = "{catalog["tag"]}"' not in cs: bad.append(f"Katalog der DLL nennt nicht den Tag {catalog['tag']}")
    for name in sorted(set(known) - {n + ".hwp" for n in packs}): bad.append(f"{name}: steht im Katalog, wird nicht mehr gebraucht")
    for name in sorted(packs):
        sha = hashlib.sha256(pack_bytes(packs[name])).hexdigest()
        e = known.get(name + ".hwp")
        f = REPO / "files" / (name + ".hwp")
        if e is None: bad.append(f"{name}.hwp: neu, fehlt im Katalog")
        elif e["sha256"] != sha: bad.append(f"{name}.hwp: Bilder geaendert")
        elif not f.exists() or f.stat().st_size != e["size"]: bad.append(f"{name}.hwp: Datei fehlt oder hat die falsche Groesse")
        elif sha not in cs: bad.append(f"{name}.hwp: Katalog der DLL (ColdCaseAssetCatalog.g.cs) ist aelter")
    if bad:
        print(f"Asset-Pakete passen nicht mehr zu Resources/ (Katalog {catalog['tag']}):")
        for b in bad: print("  " + b)
        print("Neu bauen: python tools/build_assets_repo.py <tag> (neuer Tag, sobald der alte veroeffentlicht ist)")
        return 1
    print(f"Asset-Pakete in Ordnung: Katalog {catalog['tag']}, {len(packs)} Pakete")
    return 0


def embedded_by_csproj():
    """Dateien, die die csproj einbettet: {Ordner: [Muster]} aus den EmbeddedResource-Zeilen."""
    found = {}
    for include in re.findall(r'<EmbeddedResource Include="([^"]+)"', CSPROJ.read_text(encoding="utf-8")):
        for inc in include.split(";"):
            inc = inc.strip().replace("\\", "/")
            if not inc.startswith("Resources/"): continue
            folder, _, pattern = inc[len("Resources/"):].rpartition("/")
            found.setdefault(folder, []).append(pattern)
    return found


def main():
    only_check = "--check" in sys.argv[1:]
    args = [a for a in sys.argv[1:] if a != "--check"]
    tag = args[0] if args else "v1"
    embedded = embedded_by_csproj()
    packs, kept, wrong = {}, 0, []
    for folder, (prefix, keep) in FOLDERS.items():
        patterns = embedded.get(folder, [])
        for p in sorted((RES / folder).iterdir(), key=lambda p: p.name):
            if not p.is_file(): continue
            stays = any(fnmatch.fnmatch(p.name, k) for k in keep)
            in_dll = any(fnmatch.fnmatch(p.name, k) for k in patterns)
            if stays != in_dll:
                wrong.append(f"{folder}/{p.name}: {'bleibt laut KEEP in der DLL' if stays else 'gehoert ins Paket'}, "
                             f"die csproj {'bettet sie ein' if in_dll else 'bettet sie nicht ein'}")
            if stays:
                kept += p.stat().st_size
                continue
            packs.setdefault(pack_of(folder, p.name), []).append((prefix + p.name, p.read_bytes()))
    for folder in embedded:
        if folder not in FOLDERS: wrong.append(f"die csproj bettet {folder} ein, das Skript kennt den Ordner nicht")
    if wrong:
        print("KEEP und csproj passen nicht zusammen, nichts geschrieben:")
        for w in wrong[:40]: print("  " + w)
        if len(wrong) > 40: print(f"  ... und {len(wrong) - 40} weitere")
        return 1
    for pack, (prefix, path) in CINE_PACKS.items():
        packs[pack] = [(prefix + n, d) for n, d in read_pack(path)]
    if only_check:
        return check(packs)
    out = REPO / "files"
    out.mkdir(parents=True, exist_ok=True)
    keep_files = {n + ".hwp" for n in packs}
    for old in out.iterdir():
        if old.is_dir(): continue
        if old.name not in keep_files:
            old.unlink()
            print(f"removed {old.name}")
    entries = []
    for name in sorted(packs):
        data = write_pack(out / (name + ".hwp"), packs[name])
        if len(data) > 95 * 1048576:
            print(f"WARNUNG: {name}.hwp hat {len(data) / 1048576:.1f} MB, GitHub nimmt hoechstens 100 MB je Datei")
        entries.append({"name": name + ".hwp", "size": len(data), "sha256": hashlib.sha256(data).hexdigest(),
                        "files": len(packs[name])})
    (REPO / "catalog.json").write_text(json.dumps({"tag": tag, "files": entries}, indent=1), encoding="utf-8")
    lines = ["// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0",
             "// Licensed under GPL-3.0-or-later. See LICENSE for details.",
             "//",
             "// AUTOMATISCH ERZEUGT von tools/build_assets_repo.py - NICHT VON HAND AENDERN.",
             "// Pakete, die Cold Case aus dem Asset-Repo laedt (ColdCaseAssets), mit Groesse und SHA-256.",
             "",
             "namespace UnknownsColdCase;",
             "",
             "internal static class ColdCaseAssetCatalog",
             "{",
             f"    public const string Tag = \"{tag}\";",
             "",
             "    public static readonly (string Name, long Size, string Sha256)[] Files =",
             "    {"]
    for e in entries:
        lines.append(f"        (\"{e['name']}\", {e['size']}L, \"{e['sha256']}\"),")
    lines += ["    };", "}", ""]
    text = "\n".join(lines)
    if not CS.exists() or CS.read_text(encoding="utf-8") != text:
        CS.write_text(text, encoding="utf-8")
    total = sum(e["size"] for e in entries)
    print(f"{len(entries)} Pakete, {sum(e['files'] for e in entries)} Dateien, {total / 1048576:.1f} MB -> {out}")
    print(f"in der DLL bleiben {kept / 1024:.0f} KB Bilder und Kartendaten")
    print(f"Katalog {tag} -> {CS.name}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
