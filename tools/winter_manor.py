# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# winter_manor.py - Hollowmere Manor im Winter (User 05.11.: "Hollowmere für Winter vorbereiten", eigene Kopie in Cold Case).
#
# Nimmt die fertige grosse Variante aus Unknown's Halloween (Villa/VillaLarge.g.cs + Resources/villa) und schreibt eine eigene,
# eingeschneite Fassung nach Cold Case:
#   - WinterManor/WinterManorData.g.cs  (Kopie der Kartendaten, eigener Namensraum)
#   - Resources/wmanor/                 (Bodenkacheln mit Schnee draussen, Objekt-Atlanten mit Schneekappen auf den Dingen im
#                                        Freien, Konsolen, Minimap, Minispiel-Bilder, Logo und Symbol)
# Drinnen (Haus, Gewaechshaus, Gruft) bleibt alles, wie es ist; dort kommt spaeter die Weihnachtsdeko dazu.
#
#   python tools/winter_manor.py           alles
#   python tools/winter_manor.py --preview nur die Vorschau tools/_wmanor/preview.jpg (verkleinerter Boden)
#   python tools/winter_manor.py --fix-only nur COLLISION_FIXES, COLLISION_ADD und VENT_FIXES auf die vorhandene
#                                           WinterManorData.g.cs anwenden (keine Bilder)

import math
import random
import re
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from scipy import ndimage
from shapely.geometry import Point, box
from shapely.ops import unary_union

HERE = Path(__file__).resolve().parent
CC = HERE.parent
HW = CC.parent / "UnknownsHalloween"
SRC_CS = HW / "Villa" / "VillaLarge.g.cs"
SRC_RES = HW / "Resources" / "villa"
OUT = CC / "Resources" / "wmanor"
OUT_CS = CC / "WinterManor" / "WinterManorData.g.cs"
PREVIEW = HERE / "_wmanor"

ORIGIN = (17.0, 14.0)                  # villa_layout: Plan (x Osten, y Sueden) -> Welt wx = x - 17, wy = 14 - y
INDOOR_PLAN = [(0, 0, 34, 24),         # das ganze Haus
               (40, 2, 50, 12),        # Gewaechshaus
               (44, 28, 50, 36)]       # Familiengruft
SNOW = np.array([200, 210, 228], np.float32)


def W(x, y):
    return (x - ORIGIN[0], ORIGIN[1] - y)


# Kollision, die in der Winterfassung vom Hollowmere-Original abweicht (Kollisionspruefung 08.11.: Form gegen das heutige
# GPT-Bild gemessen). Schluessel = Bounding-Box der Form in Weltmetern, Wert = ("x", neues x0, neues x1) streckt die Form
# waagerecht, ("shift", dx, dy) verschiebt sie, ("rect", x0, y0, x1, y1) ersetzt sie durch dieses Rechteck. Eine Form, die
# nicht (mehr) passt, meldet sich beim Lauf.
COLLISION_FIXES = [
    ((11.50, 12.95, 13.40, 13.55), ("x", 11.80, 13.10)),     # Kleiderstange (Box Room): Gestell 11,80 bis 13,10
    ((14.45, -4.70, 16.15, -4.25), ("x", 14.00, 16.60)),     # Buecherregal (Study): GPT-Regal 13,97 bis 16,63
    ((5.12, -11.80, 6.12, -11.30), ("shift", -0.25, 0.0)),   # Lichtstativ (Driveway, gespiegelt): Beine 4,91 bis 5,84
    ((-11.80, 0.40, -10.00, 1.40), ("x", -11.60, -10.20)),   # Kohlenhaufen (Boiler Room, 15.11. W-4): Haufen + Schaufel -11,64 bis -10,16
    ((0.65, -15.45, 2.45, -15.00), ("rect", 0.55, -14.95, 2.55, -14.45)),   # Buffettisch (Driveway, 16.12. W-2): Block lag suedlich der Beine
]

# Glas-Sperren, die es im Hollowmere-Original gar nicht gibt (Kollisionspruefung 16.12.): (x0, y0, x1, y1) in Weltmetern,
# werden ans Ende von Glass gehaengt. Was schon drinsteht, kommt nicht ein zweites Mal.
COLLISION_ADD = [
    (19.16, -14.90, 19.34, -14.65),     # W-1: Pfahl der Vogelscheuche (ihre Grundflaeche ist in WinterManor.cs aus)
    (20.45, -14.90, 20.65, -14.65),     # W-1: Glockenpfosten daneben
    (-9.60, 7.50, -8.54, 7.85),         # W-3: westlicher Waeschestaender (Laundry)
    (-7.46, 7.50, -6.40, 7.85),         # W-3: oestlicher Waeschestaender; unter dem mittleren bleiben 1,08 m Durchgang
]

# Vents, die im Winter anders stehen (Kollisionspruefung 16.12.: unter Bildern aus dem Nachbarraum verdeckt). Weltmeter.
VENT_FIXES = {
    5: (-14.25, -3.75),                 # W-12: Long Library, lag unter der verhuellten Engelsstatue
    8: (14.90, -2.60),                  # W-11: Fireplace Room, lag unter dem Buecherregal
}


def fix_collision(cs):
    vec = re.compile(r"new\((-?[0-9.]+)f, (-?[0-9.]+)f\)")
    done = set()

    def one(m):
        pts = [(float(a), float(b)) for a, b in vec.findall(m.group(0))]
        bb = (min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts))
        for i, (key, how) in enumerate(COLLISION_FIXES):
            if i in done or any(abs(u - v) > 0.02 for u, v in zip(bb, key)):
                continue
            done.add(i)
            if how[0] == "x":
                k = (how[2] - how[1]) / (bb[2] - bb[0])
                pts = [(how[1] + (x - bb[0]) * k, y) for x, y in pts]
            elif how[0] == "rect":
                x0, y0, x1, y1 = how[1:]
                pts = [(x1, y1), (x1, y0), (x0, y0), (x0, y1)]
            else:
                pts = [(x + how[1], y + how[2]) for x, y in pts]
            return "new Vector2[] { " + ", ".join(f"new({x:.3f}f, {y:.3f}f)" for x, y in pts) + " }"
        return m.group(0)

    a = cs.index("Opaque =")
    b = cs.index("};", cs.index("Glass ="))
    body = re.sub(r"new Vector2\[\] \{[^}]*\}", one, cs[a:b])
    for i, (key, _how) in enumerate(COLLISION_FIXES):
        if i not in done:
            print(f"WARN collision fix {key} found no shape (schon angewandt oder Original geaendert?)")
    print(f"collision fixes: {len(done)}/{len(COLLISION_FIXES)}")
    added = 0
    for x0, y0, x1, y1 in COLLISION_ADD:
        poly = "new Vector2[] { " + ", ".join(f"new({x:.3f}f, {y:.3f}f)" for x, y in ((x1, y1), (x1, y0), (x0, y0), (x0, y1))) + " }"
        if poly in body:
            continue
        m = list(re.finditer(r"new Vector2\[\] \{[^}]*\}", body))[-1]
        body = body[:m.end()] + ",\n        " + poly + body[m.end():]
        added += 1
    print(f"collision adds: {added} neu, {len(COLLISION_ADD) - added} schon da")
    return cs[:a] + body + cs[b:]


def fix_vents(cs):
    a = cs.index("Vents = new()")
    b = cs.index("};", a)
    body = cs[a:b]
    for key, (x, y) in VENT_FIXES.items():
        body, n = re.subn(rf"(\[{key}\] = )new\(-?[0-9.]+f, -?[0-9.]+f\)", rf"\g<1>new({x:.3f}f, {y:.3f}f)", body)
        if n != 1:
            print(f"WARN vent fix {key}: {n} matches")
    return cs[:a] + body + cs[b:]


# Konsolen, die im Winter anders stehen als im Hollowmere-Original (Task-Umzuege 12/2026: die Plaetze kommen aus
# VillaLarge.g.cs, nur wo die Weihnachtsdeko aus winter_xmas.py im Weg steht, rueckt die Konsole hier ab). Weltmeter.
WINTER_CONSOLES = {
    "Electrical/FixWiringConsole/0": (-16.35, -7.10),    # Chapel: im Sommer an der Nordwand, dort steht der Adventskranz
    "LowerEngine/MakeBurger/0": (-11.50, 12.00),         # Kitchen: Bake Cookies am Lebkuchentisch statt am Herd (winter_xmas.py CONSOLE)
}


def winter_consoles(cs):
    for key, (x, y) in WINTER_CONSOLES.items():
        cs, n = re.subn(r'(\["' + re.escape(key) + r'"\] = )new\(-?[0-9.]+f, -?[0-9.]+f\)', rf"\g<1>new({x:.3f}f, {y:.3f}f)", cs)
        if n != 1:
            print(f"WARN winter console {key}: {n} matches")
    return cs


def indoor_geom():
    rects = []
    for x0, y0, x1, y1 in INDOOR_PLAN:
        a, b = W(x0, y1), W(x1, y0)
        rects.append(box(a[0], a[1], b[0], b[1]).buffer(0.25, join_style=2))     # Aussenwaende bleiben unverschneit
    return unary_union(rects)


def parse(text):
    ppm = float(re.search(r"FloorPixelsPerMeter = ([0-9.]+)f", text).group(1))
    pppm = float(re.search(r"PropPixelsPerMeter = ([0-9.]+)f", text).group(1))
    block = text[text.index("FloorTiles ="):text.index("};", text.index("FloorTiles ="))]
    tiles = [(int(a), float(b), float(c), int(d), int(e)) for a, b, c, d, e in
             re.findall(r"\((\d+), (-?[0-9.]+)f, (-?[0-9.]+)f, (\d+), (\d+)\)", block)]
    block = text[text.index("Props ="):text.index("};", text.index("Props ="))]
    props = [(k, int(a), int(x), int(y), int(w), int(h), float(wx), float(wy), float(by), float(f0), float(f1)) for
             k, a, x, y, w, h, wx, wy, by, f0, f1 in
             re.findall(r'\("([a-z_0-9]+)", (\d+), (\d+), (\d+), (\d+), (\d+), (-?[0-9.]+)f, (-?[0-9.]+)f, (-?[0-9.]+)f, (-?[0-9.]+)f, (-?[0-9.]+)f\)', block)]
    return ppm, pppm, tiles, props


# ------------------------------------------------------------------ Boden

NOISE_PPM = 8.0                          # Weltrauschen: ein Feld fuer die ganze Karte, damit an Kachelgrenzen nichts springt
_NOISE = None


def world_noise(bounds):
    """Grosse Flecken (Schneeverwehungen) als ein Feld ueber die ganze Karte, 0..1."""
    global _NOISE
    if _NOISE is None:
        x0, y0, x1, y1 = bounds
        w, h = int((x1 - x0) * NOISE_PPM) + 2, int((y1 - y0) * NOISE_PPM) + 2
        rnd = np.random.default_rng(11)
        n = ndimage.gaussian_filter(rnd.standard_normal((h, w)).astype(np.float32), 14)
        n = (n - n.min()) / max(1e-6, n.max() - n.min())
        _NOISE = (bounds, n)
    return _NOISE


def noise_for_tile(bounds, wx0, wy0, w, h, ppm):
    (bx0, by0, bx1, by1), n = world_noise(bounds)
    tw, th = w / ppm, h / ppm
    left, top = (wx0 - bx0) * NOISE_PPM, (by1 - (wy0 + th)) * NOISE_PPM
    crop = Image.fromarray(n).crop((left, top, left + tw * NOISE_PPM, top + th * NOISE_PPM))
    return np.asarray(crop.resize((w, h), Image.BILINEAR), np.float32)


def snow_tile(img, wx0, wy0, ppm, indoor, seed, bounds):
    """Schnee auf alles ausserhalb von indoor. Die Helligkeit der Vorlage toent den Schnee (dunkle Wege, Beete, Grabsteine und
    Wasser bleiben als dunklere Flecken lesbar), Kanten der Vorlage scheinen durch, Verwehungen kommen aus dem Weltrauschen."""
    w, h = img.size
    m = Image.new("L", (w, h), 255)
    d = ImageDraw.Draw(m)
    P = lambda x, y: ((x - wx0) * ppm, h - (y - wy0) * ppm)
    for g in getattr(indoor, "geoms", [indoor]):
        d.polygon([P(*q) for q in g.exterior.coords], fill=0)
    m = np.asarray(m.filter(ImageFilter.GaussianBlur(0.08 * ppm)), np.float32) / 255.0
    if m.max() <= 0.001:
        return img, False
    a = np.asarray(img, np.float32)
    lum = a.mean(axis=2)
    detail = lum - ndimage.gaussian_filter(lum, 3.0)                                 # Kanten und Struktur der Vorlage
    rnd = np.random.default_rng(seed)
    drift = noise_for_tile(bounds, wx0, wy0, w, h, ppm)
    cover = np.clip(0.72 + 0.24 * drift, 0, 1) * m                                   # fleckig, nie ganz voll
    fine = ndimage.gaussian_filter(rnd.standard_normal((h, w)).astype(np.float32), 1.2) * 4.0
    tone = np.clip(0.5 + 1.05 * lum / 255.0 + 0.12 * (drift - 0.5), 0.42, 1.12)
    # Baumkronen am Kartenrand (sehr dunkles Gruen) sahen verschneit wie ein grauer Schatten aus (User 09.12.). Sie werden
    # als verschneite Kronen aufgehellt: helle Kuppen, die Luecken dazwischen bleiben etwas dunkler.
    green = ((lum < 42) & (a[..., 1] - a[..., 0] > 4)).astype(np.float32)
    near = ndimage.gaussian_filter(green, 0.35 * ppm) > 0.06                         # auch die schwarzen Luecken zwischen den Kronen
    woods = ndimage.gaussian_filter(((lum < 42) & near).astype(np.float32), 2.0)
    crown = np.clip(0.74 + 2.4 * ndimage.gaussian_filter(lum, 1.5) / 255.0 + 0.06 * (drift - 0.5), 0.84, 1.04)
    tone = tone * (1 - woods) + crown * woods
    cover = np.clip(cover + 0.2 * woods * m, 0, 1)
    snow = SNOW[None, None, :] * tone[..., None] + (detail * 1.1 + fine)[..., None]
    sparkle = (rnd.random((h, w)) > 0.9994) & (lum > 60)                             # Glitzern im Mondlicht
    snow[sparkle] = (238, 244, 255)
    out = a * (1 - cover[..., None]) + snow * cover[..., None]
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)), True


# ------------------------------------------------------------------ Objekte: Schneekappen

def snow_cap(region, depth=8, seed=0):
    """Weisse Kappe auf allen nach oben offenen Kanten (Pixel deckend, darueber frei) und ein Hauch Frost auf allem."""
    a = np.asarray(region, np.float32).copy()
    al = a[..., 3] > 40
    if not al.any():
        return region
    cap = np.zeros(al.shape, np.float32)
    above_free = np.ones(al.shape, bool)
    for k in range(depth):
        shifted = np.zeros(al.shape, bool)
        shifted[k + 1:] = al[:-(k + 1)]                                              # deckend k+1 Zeilen hoeher?
        if k == 0:
            top = al & ~shifted
        cap = np.maximum(cap, np.where(al & ~shifted, 1.0 - k / depth, 0))
    # nur echte Oberkanten: die Kappe waechst von der obersten freien Zeile nach unten
    dist = ndimage.distance_transform_edt(al)
    cap = np.where(al, np.clip(1.0 - (dist - 1) / depth, 0, 1), 0) * (cap > 0)
    rnd = np.random.default_rng(seed)
    cap *= np.clip(0.75 + 0.35 * ndimage.gaussian_filter(rnd.random(al.shape).astype(np.float32), 2), 0, 1)
    frost = np.array([186, 204, 232], np.float32)
    a[..., :3] = a[..., :3] * 0.9 + frost * 0.1
    white = np.array([232, 240, 252], np.float32)
    a[..., :3] = a[..., :3] * (1 - cap[..., None]) + white * cap[..., None]
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")


def outdoor_props(props, indoor):
    out = []
    for p in props:
        kind, atlas, x, y, w, h, wx, wy, base, f0, f1 = p
        if not indoor.contains(Point((f0 + f1) / 2, base + 0.05)):
            out.append(p)
    return out


# ------------------------------------------------------------------ Logo, Symbol

def font(size):
    try:
        return ImageFont.truetype("georgiab.ttf", size)
    except OSError:
        try:
            return ImageFont.truetype("arialbd.ttf", size)
        except OSError:
            return ImageFont.load_default()


def brand():
    b = Image.open(SRC_RES / "button_villa.png").convert("RGBA")
    a = np.asarray(b, np.float32)
    a[..., :3] = a[..., :3] * 0.72 + np.array([170, 200, 240], np.float32) * 0.28   # kalt getoent
    b = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(b)
    f = font(int(b.height * 0.22))
    d.text((b.width * 0.5, b.height * 0.86), "WINTER", font=f, fill=(226, 238, 255, 255), anchor="mm", stroke_width=3,
           stroke_fill=(20, 30, 50, 255))
    rnd = random.Random(5)
    for _ in range(140):
        x, y, r = rnd.uniform(0, b.width), rnd.uniform(0, b.height), rnd.uniform(1.0, 3.2)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(240, 246, 255, rnd.randint(120, 220)))
    b.save(OUT / "button_wmanor.png", optimize=True)
    i = Image.open(SRC_RES / "icon_villa.png").convert("RGBA")
    a = np.asarray(i, np.float32)
    a[..., :3] = a[..., :3] * 0.7 + np.array([170, 200, 240], np.float32) * 0.3
    i = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(i)
    for _ in range(40):
        x, y, r = rnd.uniform(0, i.width), rnd.uniform(0, i.height), rnd.uniform(0.8, 2.2)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(240, 246, 255, 200))
    i.save(OUT / "icon_wmanor.png", optimize=True)


# ------------------------------------------------------------------ Ablauf

def floor_only():
    """Nur die Bodenkacheln neu verschneien (Vorlagen aus Unknown's Halloween, Lage aus den vorhandenen Winterdaten).
    Objekte, Konsolen, Aufgabenbilder und Kartendaten bleiben unberuehrt."""
    text = OUT_CS.read_text(encoding="utf-8")
    ppm, _pppm, tiles, _props = parse(text)
    indoor = indoor_geom()
    bounds = tuple(float(v) for v in re.search(r"MinX = (-?[0-9.]+)f, MinY = (-?[0-9.]+)f, MaxX = (-?[0-9.]+)f, MaxY = (-?[0-9.]+)f", text).groups())
    for idx, wx, wy, w, h in tiles:
        img = Image.open(SRC_RES / f"villa_floor_{idx}.jpg").convert("RGB")
        if img.size != (w, h):
            raise SystemExit(f"villa_floor_{idx}.jpg: Vorlage {img.size} passt nicht zu den Winterdaten {(w, h)}")
        img, _changed = snow_tile(img, wx, wy, ppm, indoor, seed=idx, bounds=bounds)
        img.save(OUT / f"villa_floor_{idx}.jpg", quality=90)
    print(f"floor only: {len(tiles)} tiles")


def main(argv):
    if "--fix-only" in argv:
        OUT_CS.write_text(fix_vents(fix_collision(OUT_CS.read_text(encoding="utf-8"))), encoding="utf-8")
        return
    if "--floor-only" in argv:
        floor_only()
        return
    text = SRC_CS.read_text(encoding="utf-8")
    ppm, pppm, tiles, props = parse(text)
    indoor = indoor_geom()
    print(f"VillaLarge: {len(tiles)} floor tiles @ {ppm:.0f} px/m, {len(props)} props @ {pppm:.0f} px/m")
    OUT.mkdir(parents=True, exist_ok=True)
    PREVIEW.mkdir(exist_ok=True)
    for old in OUT.glob("*"):
        old.unlink()

    # Boden
    bounds = tuple(float(v) for v in re.search(r"MinX = (-?[0-9.]+)f, MinY = (-?[0-9.]+)f, MaxX = (-?[0-9.]+)f, MaxY = (-?[0-9.]+)f", text).groups())
    snowed = 0
    for idx, wx, wy, w, h in tiles:
        img = Image.open(SRC_RES / f"villa_floor_{idx}.jpg").convert("RGB")
        img, changed = snow_tile(img, wx, wy, ppm, indoor, seed=idx, bounds=bounds)
        snowed += changed
        img.save(OUT / f"villa_floor_{idx}.jpg", quality=90)
    print(f"floor: {snowed}/{len(tiles)} tiles with snow")

    # Objekte: Schneekappen nur auf den Dingen im Freien
    outdoor = outdoor_props(props, indoor)
    atlases = {}
    for k in sorted({p[1] for p in props}):
        atlases[k] = Image.open(SRC_RES / f"villa_props_{k}.png").convert("RGBA")
    for n, (kind, atlas, x, y, w, h, *_rest) in enumerate(outdoor):
        im = atlases[atlas]
        top = im.height - y - h
        region = im.crop((x, top, x + w, top + h))
        im.paste(snow_cap(region, depth=max(5, int(0.05 * pppm)), seed=n), (x, top))
    for k, im in atlases.items():
        im.save(OUT / f"villa_props_{k}.png", optimize=True)
    print(f"props: snow caps on {len(outdoor)} outdoor props ({sorted({p[0] for p in outdoor})[:12]} ...)")

    # unveraendert: Konsolen, Minimaps, Minispiel-Bilder
    copied = 0
    for f in SRC_RES.iterdir():
        n = f.name
        if n.startswith("task_up_") or n.endswith("_up.png"):
            continue  # Winter Manor hat nur das Erdgeschoss.
        if (n.startswith("villa_consoles_") and n.endswith(".png")) or n.startswith("villa_minimap_") or n.startswith("task_"):
            shutil.copyfile(f, OUT / n)
            copied += 1
    brand()
    print(f"copied {copied} files, button + icon")

    # Kartendaten
    cs = text.replace("// Unknown's Halloween - Copyright", "// Unknown's Cold Case - Copyright")
    cs = cs.replace("// AUTOMATISCH ERZEUGT von tools/gen_villa.py aus tools/villa_layout.py - NICHT VON HAND AENDERN.",
                    "// AUTOMATISCH KOPIERT von tools/winter_manor.py aus Unknown's Halloween (Villa/VillaLarge.g.cs) - NICHT VON HAND AENDERN.")
    cs = cs.replace("namespace UnknownsHalloween;", "namespace UnknownsColdCase;")
    cs = cs.replace("internal static class VillaLarge", "internal static class WinterManorData")
    cs = fix_collision(cs)
    cs = fix_vents(cs)
    cs = winter_consoles(cs)
    OUT_CS.parent.mkdir(parents=True, exist_ok=True)
    OUT_CS.write_text(cs, encoding="utf-8")
    print(f"-> {OUT_CS.name}")

    # Vorschau: Boden verkleinert zusammengesetzt
    s = 16
    x0 = min(t[1] for t in tiles); y1 = max(t[2] + t[4] / ppm for t in tiles)
    x1 = max(t[1] + t[3] / ppm for t in tiles); y0 = min(t[2] for t in tiles)
    pv = Image.new("RGB", (int((x1 - x0) * s), int((y1 - y0) * s)))
    for idx, wx, wy, w, h in tiles:
        t = Image.open(OUT / f"villa_floor_{idx}.jpg").resize((int(w / ppm * s), int(h / ppm * s)))
        pv.paste(t, (int((wx - x0) * s), int((y1 - (wy + h / ppm)) * s)))
    pv.save(PREVIEW / "preview_floor.jpg", quality=88)
    print(PREVIEW / "preview_floor.jpg", pv.size)


if __name__ == "__main__":
    main(sys.argv[1:])
