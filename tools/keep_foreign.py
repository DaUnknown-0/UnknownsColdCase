# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# keep_foreign.py - Signatur-Tasks (Aufgaben anderer Karten als Reiter, map.json "foreignTasks") ueber einen Generatorlauf
# retten. Die Generatoren kennen sie nicht: ohne diesen Haken loeschte jeder Lauf die Reiter samt Konsolenplatz, Konsolenbild
# (eigener Konsolen-Atlas "<praefix>_consoles_<n>"), Namen, Minispiel-Zuordnung und Minispiel-Texten.
#
#   snap = keep_foreign.snapshot(OUT / "map.json", OUT)     # GANZ AM ANFANG, bevor der Lauf Dateien loescht
#   ...
#   keep_foreign.restore(snap, data)                        # kurz bevor map.json geschrieben wird
#
# snapshot merkt sich aus der alten Kartendatei: foreignTasks, deren Konsolen (consoles), Konsolenbilder (consoleSprites),
# taskNames und customTasks der Reiter-Typen, taskText/taskArt der zugehoerigen Minispiel-Arten ("art:SCHLUESSEL") sowie
# die Bytes der Konsolen-Atlanten, die NUR von Reiter-Bildern benutzt werden (png und atx).
# restore haengt alles wieder an. Die Atlanten bekommen die Nummern hinter dem letzten Atlas, den der Lauf selbst
# belegt (der Lauf kann mehr oder weniger Atlanten schreiben als zuvor). Reiter-Eintraege mit gleichem Konsolenschluessel,
# die der Lauf schon mitbringt (eine kopierte Kartendatei), werden ersetzt; ihre nicht mehr benutzten Atlas-Dateien
# kommen weg. Eintraege von Hand sind erlaubt, alles hier ist idempotent.
#
# Erzeugt und gepflegt werden die Signatur-Tasks mit Assets/TaskRework/signature_tasks.py (ausserhalb der Repos).

import json
from pathlib import Path


def _load(path):
    path = Path(path)
    if not path.exists():
        return None
    return json.loads(path.read_text(encoding="utf-8-sig"))


def _prefix(m):
    return m.get("resourcePrefix") or m.get("key")


def snapshot(map_json, asset_dir):
    """Reiter der vorhandenen Kartendatei merken. None, wenn es keine gibt."""
    old = _load(map_json)
    if not old or not old.get("foreignTasks"):
        return None
    foreign = list(old["foreignTasks"])
    keys = {f["console"] for f in foreign}
    types = {f["type"] for f in foreign}
    sprites_all = old.get("consoleSprites") or []
    sprites = [dict(s) for s in sprites_all if s.get("key") in keys]
    other = {s["atlas"] for s in sprites_all if s.get("key") not in keys}
    own = sorted({s["atlas"] for s in sprites} - other)
    prefix = _prefix(old)
    files = {}
    for a in own:
        for ext in (".png", ".atx"):
            f = Path(asset_dir) / f"{prefix}_consoles_{a}{ext}"
            if f.exists():
                files[(a, ext)] = f.read_bytes()
    custom = {t: v for t, v in (old.get("customTasks") or {}).items() if t in types}
    kinds = set(custom.values())

    def by_kind(d):
        return {k: v for k, v in (d or {}).items() if ":" in k and k.split(":", 1)[0] in kinds}

    return {
        "foreign": foreign,
        "consoles": {k: v for k, v in (old.get("consoles") or {}).items() if k in keys},
        "sprites": sprites, "own": own, "files": files, "prefix": prefix, "dir": Path(asset_dir),
        "names": {t: v for t, v in (old.get("taskNames") or {}).items() if t in types},
        "custom": custom,
        "text": by_kind(old.get("taskText")),
        "art": by_kind(old.get("taskArt")),
    }


def restore(snap, data, log=print):
    """Reiter aus snapshot in data (die neue Kartendatei, noch nicht geschrieben) zuruecklegen und ihre Atlanten schreiben."""
    if not snap:
        return
    keys = {f["console"] for f in snap["foreign"]}
    prefix, out = snap["prefix"], snap["dir"]
    before = data.get("consoleSprites") or []
    brought = {s["atlas"] for s in before if s.get("key") in keys}             # Reiter-Atlanten einer kopierten Kartendatei
    kept = [s for s in before if s.get("key") not in keys]
    used = {s["atlas"] for s in kept}
    base = max(used) + 1 if used else 0
    remap = {a: base + i for i, a in enumerate(snap["own"])}
    for a in snap["own"]:
        # Reiter-Atlas rueckt weiter, der Lauf belegt seine alte Nummer selbst: die alte .atx des Reiters schluege dort die
        # neue PNG des Laufs (Atlas laedt .atx vor .png). Nur loeschen, wenn sie noch genau die gemerkte Datei ist.
        old_atx = out / f"{prefix}_consoles_{a}.atx"
        if remap[a] != a and a in used and old_atx.exists() and old_atx.read_bytes() == snap["files"].get((a, ".atx")):
            old_atx.unlink()
            log(f"keep_foreign: {old_atx.name} war das Reiter-Bild, entfernt; die neue PNG des Laufs neu packen")
    for (a, ext), blob in snap["files"].items():
        (out / f"{prefix}_consoles_{remap[a]}{ext}").write_bytes(blob)
    for a in (brought | set(snap["own"])) - used - set(remap.values()):
        for ext in (".png", ".atx"):
            (out / f"{prefix}_consoles_{a}{ext}").unlink(missing_ok=True)
    data["consoleSprites"] = kept + [dict(s, atlas=remap.get(s["atlas"], s["atlas"])) for s in snap["sprites"]]
    data["consoles"] = {**(data.get("consoles") or {}), **snap["consoles"]}
    data["foreignTasks"] = [f for f in (data.get("foreignTasks") or []) if f.get("console") not in keys] + snap["foreign"]
    for field, add in (("taskNames", snap["names"]), ("customTasks", snap["custom"]), ("taskText", snap["text"]), ("taskArt", snap["art"])):
        if add:
            data[field] = {**(data.get(field) or {}), **add}
    log(f"keep_foreign: {len(snap['foreign'])} Signatur-Task(s) behalten ({', '.join(f['type'] for f in snap['foreign'])}), "
        f"Atlas {', '.join(f'{prefix}_consoles_{a}->{b}' for a, b in remap.items()) or '-'}")


def snapshot_or_none(map_json, asset_dir):
    """Wie snapshot, aber ein Fehler bricht den Generatorlauf nicht ab."""
    try:
        return snapshot(map_json, asset_dir)
    except Exception as e:  # noqa: BLE001
        print(f"keep_foreign: alte Kartendatei nicht lesbar ({e}), Signatur-Tasks gehen verloren")
        return None

