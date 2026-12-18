# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# polar_winter.py - Polaris Express als Heiligabend-Nachtfahrt (User 06.11.: "Heiligabend-Nachtfahrt"), eigene Karte in Cold Case.
#
# Die Zugkarte von Unknown's Atlas (assets/train, Kartendatei-Format) bleibt unberuehrt; dieses Werkzeug kopiert ihre Daten und Bilder
# nach Resources/maps/polarwinter (eigener Namensraum, darum duerfen die Dateinamen gleich bleiben) und macht daraus die Nacht:
#   - Landschaft (train_scroll_0.png): Nachtfarben, Nordlicht-Schimmer auf dem Schnee, beleuchtete Haeuser mit Lichtschein,
#     Lichterbaum, Laternen, Lichterketten an den Telegrafenmasten. Fernebene (Bergraender) nachtblau.
#   - Wagen: Weihnachtsdeko als eigene Requisiten (train_props_2.png, Zellen aus dem Hollowmere-Weihnachtsblatt) mit kleinen
#     Glas-Sperren am Fuss der Baeume, Girlanden mit Lichtern an den Nordwaenden (in die Bodenkacheln gemalt).
#   - Kartendatei: key/Name, Welt "polarwinter" (Cold Case: Zugfahrt von Atlas + Schnee + Atem), weihnachtliche Aufgabennamen.
# Geaenderte Bilder bekommen keine .atx (vorkomprimierte Pakete wuerden sonst das Original zeigen).
#
#   python tools/polar_winter.py

import json
import math
import random
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
CC = HERE.parent
SRC = CC.parent / "UnknownsAtlas" / "assets" / "train"
OUT = CC / "Resources" / "maps" / "polarwinter"
QWEN = Path(r"D:\KI\sdcpp\villa_qwen")
sys.path.insert(0, str(QWEN))
import angel_costume as AC  # noqa: E402
sys.path.insert(0, str(HERE))
import keep_foreign  # noqa: E402  Signatur-Tasks (map.json "foreignTasks", Assets/TaskRework/signature_tasks.py) ueberleben den Lauf

SHEET = QWEN / "gpt" / "wmanor" / "xmas_1.png"
PPM_SCROLL = 128
PPM_PROP = 160
KEY = "polarwinter"
NAME = "Polaris Express: Christmas Eve"

NIGHT = np.array([0.34, 0.40, 0.66])
WARM = (255, 150, 60)
FAIRY = [(255, 200, 120), (255, 70, 60), (90, 255, 120), (110, 160, 255), (255, 210, 90)]

# ----------------------------------------------------------------------------------------------- Requisiten (Weihnachten)
KINDS = {"xmas_baum": (0, 2.3, 0.9), "xmas_baum_klein": (1, 1.4, 0.55), "xmas_geschenke": (2, 0.6, 0.66), "xmas_adventskranz": (4, 0.5, 0.0),
         "xmas_lebkuchenhaus": (5, 0.6, 0.0)}
# Sperren, die nicht mittig unter dem Bild liegen: Art -> (x0, y0, x1, y1) in Weltmetern. Kollisionspruefung 16.12. (P-2): der
# grosse Baum ist samt Geschenken 1,5 m breit.
GLASS_RECT = {"xmas_baum": (-20.95, -6.50, -19.50, -6.10)}
# Plaetze ohne Sperre (Art, x, y): der Stapel im Postwagen verengte selbst mit 0,40 m Breite die Tueren dort auf 0,85 m.
GLASS_SKIP = {("xmas_geschenke", 12.2, 3.2)}
PLACES = [
    ("xmas_baum_klein", -24.8, 4.85),     # Schaffnerbuero, Nordwand
    ("xmas_geschenke", -18.0, 1.45),      # Gepaeckwagen
    ("xmas_baum_klein", -16.5, 1.45),
    ("xmas_adventskranz", -9.6, 1.8),     # Speisewagen, auf dem Tisch
    ("xmas_lebkuchenhaus", -6.2, 1.8),
    ("xmas_baum_klein", 0.7, 1.45),       # Telegraf
    ("xmas_geschenke", 12.2, 3.2),        # Postwagen
    ("xmas_baum", -20.3, -6.45),          # Schlafwagen (oben)
    ("xmas_geschenke", -19.1, -6.65),
    ("xmas_lebkuchenhaus", -9.3, -6.15),  # Kueche, auf der Anrichte
    ("xmas_baum_klein", 5.3, -5.65),      # Aussichtswagen
]
# Girlanden an den Nordwaenden der Wagen (x von, x bis, y der Wandkante)
GARLANDS = [(-28.6, -23.2, 5.62), (-21.2, -13.6, 5.62), (-11.6, -3.0, 5.62), (-1.0, 6.6, 5.62), (8.6, 14.7, 5.62),
            (-21.2, -13.6, -2.32), (-11.6, -3.0, -2.32), (-1.0, 6.6, -2.32)]

TASK_NAMES = {
    "FixWiring": "Hang the Fairy Lights", "SwipeCard": "Stamp the Christmas Mail", "UploadData": "Telegraph the Wish Lists",
    "InspectSample": "Taste the Cookies", "EmptyGarbage": "Empty the Ash Pan", "FuelEngines": "Shovel Coal",
    "PrimeShields": "Light the Window Candles", "ClearAsteroids": "Clear Snow off the Line", "SubmitScan": "Ticket Inspection",
}


def sprite(cell, height):
    h = int(round(height * PPM_PROP))
    w = max(1, int(round(cell.width * h / cell.height)))
    im = cell.resize((w, h), Image.LANCZOS)
    pad = int(0.1 * PPM_PROP)
    canvas = Image.new("RGBA", (w + 2 * pad, h + pad), (0, 0, 0, 0))
    sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([pad + w * 0.08, h - 0.12 * PPM_PROP, pad + w * 0.95, h + 0.06 * PPM_PROP], fill=(0, 0, 0, 95))
    canvas.alpha_composite(sh.filter(ImageFilter.GaussianBlur(0.05 * PPM_PROP)))
    canvas.alpha_composite(im, (pad, 0))
    return canvas, pad


def pack(images, width=2048):
    x = y = row = 0
    pos = {}
    for k, im in images:
        if x + im.width > width:
            x, y, row = 0, y + row + 4, 0
        pos[k] = (x, y)
        x += im.width + 4
        row = max(row, im.height)
    h = y + row
    atlas = Image.new("RGBA", (width, int(2 ** np.ceil(np.log2(max(h, 1))))), (0, 0, 0, 0))
    for k, im in images:
        atlas.alpha_composite(im, pos[k])
    return atlas, pos


# ----------------------------------------------------------------------------------------------- Lichter und Formen
def add_glow(acc, cx, cy, r, color, strength, sx=1.0, sy=1.0):
    """Additiver weicher Lichtschein (acc: float HxWx3, 0..255)."""
    H, W, _ = acc.shape
    x0, x1 = max(0, int(cx - 3 * r * sx)), min(W, int(cx + 3 * r * sx) + 1)
    y0, y1 = max(0, int(cy - 3 * r * sy)), min(H, int(cy + 3 * r * sy) + 1)
    if x0 >= x1 or y0 >= y1:
        return
    yy, xx = np.mgrid[y0:y1, x0:x1]
    d2 = ((xx - cx) / (r * sx)) ** 2 + ((yy - cy) / (r * sy)) ** 2
    g = np.exp(-d2 * 1.2) * strength
    acc[y0:y1, x0:x1] += g[..., None] * np.array(color, dtype=float)[None, None, :]


def wrap_glow(acc, cx, cy, r, color, strength, sx=1.0, sy=1.0):
    """Lichtschein, der ueber den Bildrand hinaus auf der anderen Seite weiterlaeuft (nahtloser Streifen)."""
    W = acc.shape[1]
    for off in (-W, 0, W):
        add_glow(acc, cx + off, cy, r, color, strength, sx, sy)


def cottage(dr, cx, cy, w, h, rot_long=True, seed=0):
    """Haus von oben: verschneites Satteldach mit First, Schornstein. Koordinaten in Pixeln."""
    rr = random.Random(seed)
    ol = (22, 26, 38, 255)
    x0, y0, x1, y1 = cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2
    dr.rectangle([x0 - 10, y0 - 10, x1 + 10, y1 + 10], fill=(46, 40, 50, 255), outline=ol, width=5)          # Traufe/Mauer
    lit, shade = (148, 158, 192, 255), (104, 114, 152, 255)
    if rot_long:
        dr.rectangle([x0, y0, x1, cy], fill=lit, outline=ol, width=4)
        dr.rectangle([x0, cy, x1, y1], fill=shade, outline=ol, width=4)
        dr.line([x0, cy, x1, cy], fill=(120, 130, 160, 255), width=5)
    else:
        dr.rectangle([x0, y0, cx, y1], fill=lit, outline=ol, width=4)
        dr.rectangle([cx, y0, x1, y1], fill=shade, outline=ol, width=4)
        dr.line([cx, y0, cx, y1], fill=(120, 130, 160, 255), width=5)
    for k in range(int(w / 18)):
        px = x0 + rr.uniform(8, w - 8)
        py = rr.uniform(y0 + 6, y1 - 6)
        dr.ellipse([px - 6, py - 3, px + 6, py + 3], fill=(178, 188, 220, 200))
    chx, chy = cx + w * rr.choice([-0.28, 0.3]), cy - h * 0.18
    dr.rectangle([chx - 18, chy - 18, chx + 18, chy + 18], fill=(92, 62, 52, 255), outline=ol, width=4)
    dr.rectangle([chx - 12, chy - 12, chx + 12, chy + 12], fill=(30, 26, 30, 255))
    return (chx, chy)


def topdown_tree(dr, cx, cy, r, seed=0):
    rr = random.Random(seed)
    ol = (14, 30, 22, 255)
    pts = []
    for k in range(18):
        a = 2 * math.pi * k / 18
        rad = r * (1.0 if k % 2 == 0 else 0.78)
        pts.append((cx + rad * math.cos(a), cy + rad * math.sin(a)))
    dr.polygon(pts, fill=(22, 72, 46, 255), outline=ol, width=5)
    pts2 = [(cx + (x - cx) * 0.6, cy + (y - cy) * 0.6) for (x, y) in pts]
    dr.polygon(pts2, fill=(30, 92, 58, 255))
    for k in range(9):
        a = rr.uniform(0, 2 * math.pi)
        d = rr.uniform(0.2, 0.8) * r
        x, y = cx + d * math.cos(a), cy + d * math.sin(a)
        dr.ellipse([x - 10, y - 5, x + 10, y + 5], fill=(170, 182, 214, 230))


def star(dr, cx, cy, r, color):
    pts = []
    for k in range(10):
        a = -math.pi / 2 + math.pi * k / 5
        rad = r if k % 2 == 0 else r * 0.45
        pts.append((cx + rad * math.cos(a), cy + rad * math.sin(a)))
    dr.polygon(pts, fill=color, outline=(80, 60, 10, 255), width=2)


# ----------------------------------------------------------------------------------------------- Landschaft
def winter_scroll():
    src = Image.open(SRC / "train_scroll_0.png").convert("RGB")
    W, H = src.size
    base = np.asarray(src).astype(float)
    lum = base.mean(axis=2, keepdims=True)
    night = (base * 0.75 + lum * 0.25) * NIGHT[None, None, :] + np.array([4, 6, 14])[None, None, :]
    acc = np.zeros_like(night)
    # Nordlicht-Schimmer auf dem Schnee (breite, schraeg laufende Baender, nahtlos ueber die Breite)
    yy, xx = np.mgrid[0:H, 0:W]
    for (col, amp, k, ph, yc) in (((60, 255, 170), 0.11, 2, 0.4, 0.78), ((170, 90, 255), 0.07, 3, 2.1, 0.88), ((60, 220, 255), 0.06, 1, 4.0, 0.12)):
        band = np.exp(-(((yy / H) - yc - 0.05 * np.sin(2 * np.pi * k * xx / W + ph)) / 0.07) ** 2)
        acc += (band * amp * 255)[..., None] * (np.array(col) / 255.0)[None, None, :]
    # Lichterketten zwischen den Telegrafenmasten (oberes Band), Masten automatisch gefunden
    r_, g_, b_ = base[..., 0], base[..., 1], base[..., 2]
    brown = (r_ > 60) & (r_ < 140) & (g_ > 40) & (g_ < 100) & (b_ < 70) & (r_ > g_ + 15)
    col = brown[40:260].sum(axis=0)
    poles = []
    x = 0
    while x < W:
        if col[x] > 25:
            seg = [i for i in range(x, min(W, x + 30)) if col[i] > 25]
            poles.append(int(np.mean(seg)))
            x += 40
        else:
            x += 1
    overlay = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    dr = ImageDraw.Draw(overlay)
    rr = random.Random(5)
    wy = 134
    lights = []
    ps = poles + [poles[0] + W]
    for a, b in zip(ps, ps[1:]):
        n = int((b - a) / 34)
        pts = []
        for i in range(n + 1):
            u = i / n
            x = a + (b - a) * u
            y = wy + 48 * math.sin(math.pi * u)
            pts.append((x, y))
        for (p, q) in zip(pts, pts[1:]):
            for off in (0, -W):
                dr.line([p[0] + off, p[1], q[0] + off, q[1]], fill=(30, 30, 34, 255), width=3)
        for i, (x, y) in enumerate(pts[1:-1]):
            c = FAIRY[i % len(FAIRY)]
            lights.append((x % W, y, c))
    # Haeuser, Lichterbaum, Laternen im unteren Feld
    spots = []
    for (cxm, cym, wm, hm, long_) in ((5.6, 12.9, 3.4, 2.4, True), (14.2, 14.4, 2.8, 2.2, False), (23.4, 12.6, 3.6, 2.5, True),
                                      (28.9, 15.2, 2.6, 2.0, True)):
        cx, cy = cxm * PPM_SCROLL, cym * PPM_SCROLL
        w, h = wm * PPM_SCROLL, hm * PPM_SCROLL
        chim = cottage(dr, cx, cy, w, h, long_, seed=int(cxm * 10))
        # Fensterlicht auf dem Schnee: rund ums Haus warme Flecken, Tuerlaterne
        for k in range(4):
            fx = cx - w / 2 + w * (k + 0.5) / 4
            wrap_glow(acc, fx, cy + h / 2 + 46, 36, WARM, 0.95, 1.4, 0.9)
            wrap_glow(acc, fx, cy - h / 2 - 46, 32, WARM, 0.6, 1.4, 0.9)
        wrap_glow(acc, cx + w * 0.22, cy + h / 2 + 30, 26, (255, 210, 140), 0.9)
        dr.ellipse([cx + w * 0.22 - 9, cy + h / 2 + 21, cx + w * 0.22 + 9, cy + h / 2 + 39], fill=(255, 226, 160, 255), outline=(30, 26, 30, 255), width=3)
        # Rauch
        for k in range(4):
            sx, sy = chim[0] - 26 * k - 10, chim[1] - 14 * k - 10
            dr.ellipse([sx - 16 - 4 * k, sy - 12 - 3 * k, sx + 16 + 4 * k, sy + 12 + 3 * k], fill=(200, 205, 220, 70 - 12 * k))
        spots.append((cx, cy))
    # Lichterbaum auf dem Feld (mit Stern) und Laternen am Weg
    for (txm, tym, seed) in ((9.6, 15.6, 3), (19.0, 11.6, 7)):
        tx, ty = txm * PPM_SCROLL, tym * PPM_SCROLL
        topdown_tree(dr, tx, ty, 92, seed)
        for k in range(16):
            a = 2 * math.pi * k / 16 + 0.2 * (k % 2)
            d = 74 if k % 2 == 0 else 46
            x, y = tx + d * math.cos(a), ty + d * math.sin(a)
            c = FAIRY[k % len(FAIRY)]
            lights.append((x, y, c))
        star(dr, tx, ty, 26, (255, 214, 90, 255))
        wrap_glow(acc, tx, ty, 120, (255, 190, 110), 0.35)
        wrap_glow(acc, tx, ty, 28, (255, 230, 140), 1.0)
    for lxm in (2.0, 11.5, 17.4, 26.8, 31.2):
        lx, ly = lxm * PPM_SCROLL, 9.85 * PPM_SCROLL
        dr.ellipse([lx - 12, ly - 12, lx + 12, ly + 12], fill=(40, 36, 40, 255))
        dr.ellipse([lx - 8, ly - 8, lx + 8, ly + 8], fill=(255, 220, 150, 255))
        wrap_glow(acc, lx, ly, 70, WARM, 0.55)
    # Lichtpunkte der Ketten zuletzt (mit Schein)
    for (x, y, c) in lights:
        dr.ellipse([x - 7, y - 7, x + 7, y + 7], fill=c + (255,), outline=(30, 26, 30, 255), width=2)
        wrap_glow(acc, x, y, 16, c, 0.5)
    out = np.clip(night + acc, 0, 255).astype(np.uint8)
    img = Image.fromarray(out, "RGB").convert("RGBA")
    img.alpha_composite(overlay)
    img = img.convert("RGB")
    # Lichter nach dem Ueberzeichnen noch einmal leicht aufhellen (Overlay-Formen liegen ueber dem Glow)
    return img


def winter_far():
    im = Image.open(SRC / "train_scroll_far_0.png").convert("RGBA")
    a = np.asarray(im).astype(float)
    a[..., :3] = a[..., :3] * NIGHT[None, None, :] * 1.1
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")


# ----------------------------------------------------------------------------------------------- Bodenkacheln: Girlanden
def floor_garlands(data):
    tiles = {t["index"]: t for t in data["floorTiles"]}
    ppm = data["floorPixelsPerMeter"]
    imgs = {i: Image.open(SRC / f"train_floor_{i}.png").convert("RGBA") for i in tiles}
    for (xa, xb, yw) in GARLANDS:
        n = max(1, int(round((xb - xa) / 1.4)))
        pts = []
        for i in range(n):
            a, b = xa + (xb - xa) * i / n, xa + (xb - xa) * (i + 1) / n
            for k in range(13):
                u = k / 12
                pts.append((a + (b - a) * u, yw - 0.16 * math.sin(math.pi * u)))
        for idx, t in tiles.items():
            im = imgs[idx]
            dr = ImageDraw.Draw(im)
            ox, oy = t["x"], t["y"]
            hpx = t["h"]

            def P(x, y):
                return ((x - ox) * ppm, hpx - (y - oy) * ppm)
            q = [P(x, y) for (x, y) in pts]
            if max(p[0] for p in q) < 0 or min(p[0] for p in q) > t["w"] or max(p[1] for p in q) < 0 or min(p[1] for p in q) > hpx:
                continue
            for (p0, p1) in zip(q, q[1:]):
                dr.line([p0, p1], fill=(14, 40, 24, 255), width=15)
                dr.line([p0, p1], fill=(34, 96, 52, 255), width=10)
            rr = random.Random(int(xa * 10 + yw))
            for j, p in enumerate(q[::3]):
                jx, jy = rr.uniform(-4, 4), rr.uniform(-4, 4)
                dr.ellipse([p[0] + jx - 7, p[1] + jy - 5, p[0] + jx + 7, p[1] + jy + 5], fill=(46, 120, 64, 255))
            for j, p in enumerate(q[2::4]):
                c = FAIRY[j % len(FAIRY)]
                dr.ellipse([p[0] - 5, p[1] - 5, p[0] + 5, p[1] + 5], fill=c + (255,), outline=(20, 20, 20, 255), width=1)
            for j in range(0, len(q), 13):
                p = q[j]
                dr.ellipse([p[0] - 9, p[1] - 7, p[0] - 1, p[1] + 1], fill=(190, 20, 30, 255), outline=(60, 0, 0, 255), width=2)
                dr.ellipse([p[0] + 1, p[1] - 7, p[0] + 9, p[1] + 1], fill=(190, 20, 30, 255), outline=(60, 0, 0, 255), width=2)
    return imgs


# ----------------------------------------------------------------------------------------------- Knopf und Symbol
def brand(src_name, dst_name, label):
    im = Image.open(SRC / src_name).convert("RGBA")
    a = np.asarray(im).astype(float)
    a[..., :3] = a[..., :3] * np.array([0.55, 0.62, 0.95])[None, None, :] + np.array([6, 10, 30])[None, None, :]
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")
    dr = ImageDraw.Draw(im)
    W, H = im.size
    rr = random.Random(2)
    for k in range(18):
        x, y = rr.uniform(0.05, 0.95) * W, rr.uniform(0.05, 0.6) * H
        r = rr.uniform(0.006, 0.014) * W
        dr.ellipse([x - r, y - r, x + r, y + r], fill=(235, 242, 255, 200))
    star(dr, W * 0.88, H * 0.2, W * 0.05, (255, 214, 90, 255))
    if label:
        try:
            from PIL import ImageFont
            f = ImageFont.truetype(r"C:\Windows\Fonts\georgiab.ttf", max(10, int(H * 0.16)))
            tw = dr.textlength(label, font=f)
            dr.text(((W - tw) / 2, H * 0.78), label, font=f, fill=(255, 230, 170, 255), stroke_width=max(1, int(H * 0.012)), stroke_fill=(30, 20, 40, 255))
        except Exception:
            pass
    im.save(OUT / dst_name)


# Task-Plaetze, die im Winter von der Zugkarte abweichen (Task-Rework 04.12.): im Schlafwagen steht der grosse Baum genau dort,
# wo die Zugkarte den Kabelkasten hat, also haengt er im Winter weiter oestlich an der Suedwand; im Telegraf rueckt das Schwungrad
# etwas nach Osten, weil der Schacht hier wegen des kleinen Baums bei 1,33 liegt.
WINTER_CONSOLES = {
    "Nav/FixWiringConsole/3": [-15.9, -6.5],
    "UpperEngine/AlignEngineConsole/0": [2.3, 1.45],
}


# ----------------------------------------------------------------------------------------------- Hauptablauf
def main():
    # Minispiel-Zuordnung und die eigenen Minispiel-Bilder dieser Karte (gen_winter_tasks.py, Titelschild) ueberleben
    # den Lauf: sonst schaltete er die Minispiele wieder ab und loeschte ihre Grafik.
    old = json.loads((OUT / "map.json").read_text(encoding="utf-8")) if (OUT / "map.json").exists() else {}
    # eigene Signatur-Tasks dieser Karte merken, bevor die Dateien weg sind; die mitkopierten der Zugkarte ersetzt restore
    foreign = keep_foreign.snapshot_or_none(OUT / "map.json", OUT)
    own = ("task_polarwinter_", "task_ui_plaque_polarwinter")
    if OUT.exists():
        for f in OUT.iterdir():
            if not f.name.startswith(own):
                f.unlink()
    OUT.mkdir(parents=True, exist_ok=True)
    changed = {"train_scroll_0.png", "train_scroll_far_0.png"} | {f"train_floor_{i}.png" for i in range(8)}
    for f in SRC.iterdir():
        if f.name == "map.json" or f.suffix == ".atx" and (f.stem + ".png") in changed:
            continue
        shutil.copy2(f, OUT / f.name)
    data = json.loads((SRC / "map.json").read_text(encoding="utf-8"))
    data["key"] = KEY
    data["displayName"] = NAME
    data["vents"].update({"7": [1.33, 1.50], "9": [3.30, 4.85], "13": [28.30, 4.85]})
    data["world"] = KEY
    data["taskNames"] = {**data.get("taskNames", {}), **TASK_NAMES}
    for k in ("customTasks", "taskArt", "taskText", "taskFx"):
        if old.get(k):
            data[k] = old[k]
    for t in old.get("customTasks") or {}:
        if t in (old.get("taskNames") or {}):
            data["taskNames"][t] = old["taskNames"][t]
    data["consoles"].update(WINTER_CONSOLES)
    winter_scroll().save(OUT / "train_scroll_0.png", optimize=True)
    winter_far().save(OUT / "train_scroll_far_0.png", optimize=True)
    for i, im in floor_garlands(data).items():
        im.save(OUT / f"train_floor_{i}.png", optimize=True)
    # Weihnachtsrequisiten
    cells = AC.cut_cells(str(SHEET), 4, 3)
    used = sorted({p[0] for p in PLACES})
    images, pads = [], {}
    for k in used:
        idx, height, _g = KINDS[k]
        im, pad = sprite(cells[idx], height)
        images.append((k, im))
        pads[k] = pad
    atlas, pos = pack(images)
    n_atlas = max(p["atlas"] for p in data["props"]) + 1
    atlas.save(OUT / f"train_props_{n_atlas}.png", optimize=True)
    size = dict(images)
    for kind, cx, base in PLACES:
        im = size[kind]
        x, top = pos[kind]
        pad = pads[kind]
        w_m = (im.width - 2 * pad) / PPM_PROP
        data["props"].append({"kind": kind, "atlas": n_atlas, "x": x, "y": atlas.height - top - im.height, "w": im.width, "h": im.height,
                              "worldX": round(cx - im.width / 2 / PPM_PROP, 3), "worldY": round(base - pad / PPM_PROP, 3), "baseY": round(base, 3),
                              "footX0": round(cx - w_m / 2, 3), "footX1": round(cx + w_m / 2, 3)})
        gw = KINDS[kind][2]
        if gw > 0 and (kind, cx, base) not in GLASS_SKIP:
            x0, y0, x1, y1 = GLASS_RECT.get(kind, (cx - gw / 2, base - 0.05, cx + gw / 2, base + 0.3))
            data["glass"].append([[x0, y0], [x1, y0], [x1, y1], [x0, y1]])
    # Kollisionspruefung 15.11. (P-1): das kleine Pult im Speisewagen steht knapp 0,45 m vor der Wand; Atlas nimmt Kabelkaesten
    # (FixWiring) von der Wand-Auffuellung aus, also hier eine feste Grundflaeche ueber dem Sockel.
    data.setdefault("consoleFootprints", {})["Cafeteria/FixWiringConsole/4"] = [-0.16, 0.02, 0.16, 0.5]
    # Kollisionspruefung 16.12. (P-3): der Ascheeimer steht frei im Speisewagen, Flaeche -8,92..-8,48 / 4,12..4,45
    gx, gy = data["consoles"]["Cafeteria/GarbageConsole/2"]
    data["consoleFootprints"]["Cafeteria/GarbageConsole/2"] = [round(-8.92 - gx, 3), round(4.12 - gy, 3), round(-8.48 - gx, 3), round(4.45 - gy, 3)]
    keep_foreign.restore(foreign, data)
    (OUT / "map.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    # Knopf und Symbol zeichnet seit 18.12. polar_brand.py (Kranz, Lichterkette, eigene Zeile); brand() oben bleibt nur
    # als Rueckfall stehen
    import polar_brand
    polar_brand.button().save(OUT / f"button_{KEY}.png", optimize=True)
    polar_brand.icon().save(OUT / f"icon_{KEY}.png", optimize=True)
    for f in ("button_train.png", "icon_train.png"):
        (OUT / f).unlink(missing_ok=True)
    total = sum(f.stat().st_size for f in OUT.iterdir())
    print(f"{KEY}: {len(list(OUT.iterdir()))} Dateien, {total / 1048576:.1f} MB, {len(PLACES)} Deko-Requisiten (Atlas {n_atlas})")


if __name__ == "__main__":
    main()
