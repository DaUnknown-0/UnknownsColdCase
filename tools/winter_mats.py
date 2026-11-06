# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# winter_mats.py - Materialkacheln und Wandstirnseiten der Winterkarten (Glacier Lodge bei Tag, Krampus Market bei Nacht).
#
# Baut auf den Zeichenhilfen der Halloween-Karten auf (UnknownsHalloween/tools: villa_floor.Sheet mit Supersampling und
# nahtlosem Kachelmodus, graveyard_mats-Kacheln fuer Dielen/Kopfstein/Fliesen, Atlas handdraw.py). Alle Kacheln sind nahtlos
# (TILE_M x TILE_M m), Bildkoordinaten u rechts / v unten in Metern. "night=True" toent fuer Krampus Market ab (kuehles Blau,
# warme Toene nur dort, wo Licht ist).

import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

HALLOWEEN = Path(__file__).resolve().parents[2] / "UnknownsHalloween" / "tools"
ATLAS = Path(__file__).resolve().parents[2] / "UnknownsAtlas" / "tools"
for p in (str(HALLOWEEN), str(ATLAS)):
    if p not in sys.path:
        sys.path.insert(0, p)

import villa_floor as VF  # noqa: E402
from villa_floor import Sheet, _tone, _tint, edge_light, mottle, shrink  # noqa: E402
import graveyard_mats as GM  # noqa: E402
import handdraw as HD  # noqa: E402

TILE_M = VF.TILE_M
INK = (26, 30, 40, 255)
SNOW = (232, 238, 247)
SNOW_SH = (176, 196, 226)
SNOW_N = (122, 134, 166)          # Schnee bei Nacht (Mondlicht)
SNOW_N_SH = (84, 94, 128)


def soft(sh, fn, blur=0.0):
    """Wie Sheet.blend, aber fuer RGB-Flaechen: fn(draw) auf eigener Ebene zeichnen, weich ueberblenden."""
    layer = Image.new("RGBA", sh.N, (0, 0, 0, 0))
    fn(ImageDraw.Draw(layer, "RGBA"))
    if blur and len(sh.offs) > 1:                                                     # periodisch weichzeichnen, sonst Kachelkanten
        w, h = layer.size
        big = Image.new("RGBA", (w * 3, h * 3), (0, 0, 0, 0))
        for i in range(3):
            for j in range(3):
                big.paste(layer, (i * w, j * h))
        layer = big.filter(ImageFilter.GaussianBlur(sh.px(blur))).crop((w, h, 2 * w, 2 * h))
    elif blur:
        layer = layer.filter(ImageFilter.GaussianBlur(sh.px(blur)))
    base = sh.img.convert("RGBA")
    base.alpha_composite(layer)
    sh.img = base.convert("RGB")
    sh.d = ImageDraw.Draw(sh.img, "RGBA")


def _night(col, night):
    if not night:
        return col
    return (int(col[0] * 0.5), int(col[1] * 0.56), int(col[2] * 0.78))


# ------------------------------------------------------------------ Schnee und Eis

def tile_schnee(ppm, seed=1, night=False):
    """Pulverschnee: weiche Verwehungen (helle Kaemme, blaue Mulden), Windriffel, Glitzer."""
    T = TILE_M
    base, shade = (SNOW_N, SNOW_N_SH) if night else (SNOW, SNOW_SH)
    sh = Sheet(T, T, ppm, base, periodic=True)
    rnd = random.Random(seed)

    def drifts(d):
        for _ in range(9):
            x, y = rnd.uniform(0, T), rnd.uniform(0, T)
            rx, ry = rnd.uniform(0.3, 0.8), rnd.uniform(0.12, 0.3)
            for dx, dy in sh._offs(x - rx, y - ry, x + rx, y + ry):
                a, b = sh.P([(x - rx, y - ry), (x + rx, y + ry)], dx, dy)
                d.ellipse([a, b], fill=shade + (70,))
                a2, b2 = sh.P([(x - rx * 0.8, y - ry * 1.1), (x + rx * 0.7, y - ry * 0.3)], dx, dy)
                d.ellipse([a2, b2], fill=(255, 255, 255, 60 if not night else 30))
    soft(sh, drifts, blur=0.12)
    for _ in range(14):                                                               # Windriffel
        y = rnd.uniform(0, T)
        x0 = rnd.uniform(0, T)
        pts = [(x0 + k * 0.06, y + 0.012 * math.sin(k * 0.9 + seed)) for k in range(rnd.randint(5, 10))]
        sh.line(pts, fill=shade + (55,), width=0.008)
    for _ in range(int(T * T * 45)):                                                  # Glitzer
        x, y = rnd.uniform(0, T), rnd.uniform(0, T)
        r = rnd.uniform(0.004, 0.009)
        sh.ellipse(x, y, r, r, fill=(255, 255, 255, rnd.randint(120, 230)) if not night else (220, 232, 255, rnd.randint(80, 170)))
    img = sh.finish(grain=0.012, seed=seed)
    return mottle(img, 0.035, seed + 3, periods=(1, 2, 3))


def tile_trittschnee(ppm, seed=1, night=False):
    """Festgetretener Weg: grauer, Fussstapfen in Paaren, Schlittenspuren, Matschflecken."""
    T = TILE_M
    base = _night((192, 200, 216), night)
    sh = Sheet(T, T, ppm, base, periodic=True)
    rnd = random.Random(seed)
    dark = _night((150, 162, 186), night)
    for _ in range(5):
        sh.poly(HD.wobble_ellipse(rnd.uniform(0, T), rnd.uniform(0, T), rnd.uniform(0.2, 0.5), rnd.uniform(0.1, 0.25), amp=0.04, seed=rnd.randint(0, 99)),
                fill=dark + (28,))
    for _ in range(22):                                                               # Stapfen
        x, y = rnd.uniform(0, T), rnd.uniform(0, T)
        a = rnd.choice([0, math.pi / 2, math.pi, -math.pi / 2]) + rnd.uniform(-0.3, 0.3)
        for k in range(rnd.randint(2, 4)):
            px_ = x + math.cos(a) * k * 0.32 + math.cos(a + math.pi / 2) * (0.08 if k % 2 else -0.08)
            py_ = y + math.sin(a) * k * 0.32 + math.sin(a + math.pi / 2) * (0.08 if k % 2 else -0.08)
            sh.ellipse(px_, py_, 0.04, 0.062, fill=dark + (55,))
            sh.ellipse(px_ - 0.006, py_ - 0.01, 0.026, 0.04, fill=_tone(dark, 0.9) + (45,))
    for _ in range(2):                                                                # Schlittenspur
        y = rnd.uniform(0, T)
        for off in (-0.13, 0.13):
            sh.line([(x_, y + off + 0.03 * math.sin(x_ * 2 + seed)) for x_ in [k * 0.2 for k in range(11)]], fill=dark + (50,), width=0.022)
    for _ in range(int(T * T * 20)):
        x, y = rnd.uniform(0, T), rnd.uniform(0, T)
        sh.ellipse(x, y, 0.005, 0.005, fill=(255, 255, 255, 140) if not night else (210, 220, 255, 90))
    img = sh.finish(grain=0.015, seed=seed)
    return mottle(img, 0.05, seed + 5)


def tile_piste(ppm, seed=1, night=False):
    """Praeparierte Piste: Kordmuster (feine Rillen quer), einzelne Skispuren in Boegen."""
    T = TILE_M
    base = _night((236, 241, 250), night)
    sh = Sheet(T, T, ppm, base, periodic=True)
    rnd = random.Random(seed)
    groove = _night((198, 212, 236), night)
    n = int(T / 0.045)
    for k in range(n):
        v = k * T / n
        sh.line([(u * 0.25, v + 0.004 * math.sin(u * 0.25 * 3 + k * 0.4)) for u in range(9)], fill=groove + (110 if k % 2 else 60,), width=0.012)
    for _ in range(3):                                                                # Skispuren (Carving-Boegen)
        u0 = rnd.uniform(0, T)
        pts = [(u0 + 0.35 * math.sin(v * 2.4 + seed), v) for v in [k * 0.1 for k in range(21)]]
        sh.line(pts, fill=_tone(groove, 0.9) + (120,), width=0.014)
        sh.line([(p[0] + 0.07, p[1]) for p in pts], fill=_tone(groove, 0.9) + (120,), width=0.014)
    img = sh.finish(grain=0.01, seed=seed)
    return mottle(img, 0.03, seed + 7, periods=(1, 2))


def tile_eis(ppm, seed=1, night=False):
    """Eisflaeche: helles Tuerkis mit Glanzflaechen, Kufenkratzer in Boegen, Risse, Luftblasen."""
    T = TILE_M
    base = _night((178, 214, 236), night)
    sh = Sheet(T, T, ppm, base, periodic=True)
    rnd = random.Random(seed)

    def gloss(d):
        for _ in range(6):
            x, y = rnd.uniform(0, T), rnd.uniform(0, T)
            rx, ry = rnd.uniform(0.3, 0.7), rnd.uniform(0.15, 0.4)
            for dx, dy in sh._offs(x - rx, y - ry, x + rx, y + ry):
                a, b = sh.P([(x - rx, y - ry), (x + rx, y + ry)], dx, dy)
                d.ellipse([a, b], fill=(255, 255, 255, 55 if not night else 30))
        for _ in range(5):
            x, y = rnd.uniform(0, T), rnd.uniform(0, T)
            rx, ry = rnd.uniform(0.25, 0.6), rnd.uniform(0.15, 0.35)
            for dx, dy in sh._offs(x - rx, y - ry, x + rx, y + ry):
                a, b = sh.P([(x - rx, y - ry), (x + rx, y + ry)], dx, dy)
                d.ellipse([a, b], fill=_night((120, 170, 210), night) + (55,))
    soft(sh, gloss, blur=0.15)
    for _ in range(16):                                                               # Kufenspuren
        cx, cy = rnd.uniform(0, T), rnd.uniform(0, T)
        r = rnd.uniform(0.3, 1.0)
        a0 = rnd.uniform(0, math.tau)
        arc = [(cx + r * math.cos(a0 + t * 0.12), cy + r * 0.55 * math.sin(a0 + t * 0.12)) for t in range(rnd.randint(5, 12))]
        sh.line(arc, fill=(250, 254, 255, 150 if not night else 90), width=0.006)
    for _ in range(4):                                                                # Risse
        x, y = rnd.uniform(0, T), rnd.uniform(0, T)
        pts = [(x, y)]
        for _k in range(rnd.randint(3, 6)):
            x += rnd.uniform(-0.15, 0.15)
            y += rnd.uniform(-0.15, 0.15)
            pts.append((x, y))
        sh.line(pts, fill=(240, 250, 255, 170), width=0.005)
        sh.line([(p[0] + 0.004, p[1] + 0.004) for p in pts], fill=_night((90, 140, 180), night) + (120,), width=0.004)
    for _ in range(30):                                                               # Luftblasen
        x, y = rnd.uniform(0, T), rnd.uniform(0, T)
        r = rnd.uniform(0.006, 0.016)
        sh.ellipse(x, y, r, r, outline=(250, 254, 255, 160), width=0.003)
    img = sh.finish(grain=0.008, seed=seed)
    return mottle(img, 0.03, seed + 9, periods=(1, 2))


def tile_fels(ppm, seed=1, night=False):
    """Verschneiter Fels: unregelmaessige Brocken in Schiefergrau mit Schneekappen auf den Oberseiten, dunkle Spalten."""
    T = TILE_M
    sh = Sheet(T, T, ppm, _night((44, 50, 62), night), periodic=True)
    rnd = random.Random(seed)
    rocks = []
    for _ in range(400):
        if len(rocks) >= 16:
            break
        x, y = rnd.uniform(0, T), rnd.uniform(0, T)
        rx, ry = rnd.uniform(0.28, 0.55), rnd.uniform(0.2, 0.38)
        rocks.append((x, y, rx, ry))
    rocks = [(x, y, rx * 1.45, ry * 1.45) for x, y, rx, ry in rocks[:9]]
    rocks.sort(key=lambda r: r[1])
    for i, (x, y, rx, ry) in enumerate(rocks):
        pts = HD.wobble_ellipse(x, y, rx, ry, amp=0.07, seed=seed * 50 + i)
        col = _night(_tint(_tone((112, 120, 136), 1 + rnd.uniform(-0.14, 0.1)), rnd.choice([(1, 1, 1), (0.95, 0.98, 1.05), (1.04, 1.0, 0.96)])), night)
        sh.poly(pts, fill=col)
        sh.poly([p for p in pts if p[1] >= y], fill=_tone(col, 0.78))              # Vorderseite im Schatten
        yl = y - ry * 0.1
        top = [p for p in pts if p[1] <= yl]
        if len(top) > 2:
            top.sort(key=lambda p: math.atan2(p[1] - y, p[0] - x))
            xs = [p[0] for p in top]
            wav = [(xx, yl + 0.025 * math.sin(xx * 23 + i)) for xx in [max(xs) - k * (max(xs) - min(xs)) / 8 for k in range(9)]]
            cap = top + wav
            sh.poly(cap, fill=_night(SNOW, night))
            sh.line(wav, fill=_night(SNOW_SH, night), width=0.02)
        sh.ink(pts, (24, 26, 34, 255), 0.014, seed=i, var=0.3)
    return mottle(sh.finish(seed=seed), 0.06, seed + 11)


# ------------------------------------------------------------------ Innenboeden

def tile_beton(ppm, seed=1, night=False):
    """Betonplatten 1 m mit Fugen, Ölflecken, Reifen- und Schneeschmelzspuren."""
    T = TILE_M
    sh = Sheet(T, T, ppm, _night((70, 72, 78), night), periodic=True)
    rnd = random.Random(seed)
    for r, c, pts in HD.jitter_grid(0, 0, T, T, 1.0, seed=seed, jitter=0.004, periodic=True):
        q = shrink(pts, 0.006)
        col = _night(_tone((150, 152, 156), 1 + rnd.uniform(-0.06, 0.05)), night)
        sh.poly(q, fill=col)
        edge_light(sh, q, _tone(col, 1.1) + (120,), (0, 0, 0, 60), 0.01)
    for _ in range(5):
        sh.poly(HD.wobble_ellipse(rnd.uniform(0, T), rnd.uniform(0, T), rnd.uniform(0.08, 0.2), rnd.uniform(0.05, 0.14), amp=0.02, seed=rnd.randint(0, 99)),
                fill=rnd.choice([(40, 40, 46, 70), (110, 120, 140, 60)]))
    for _ in range(140):
        sh.ellipse(rnd.uniform(0, T), rnd.uniform(0, T), 0.006, 0.006, fill=rnd.choice([(110, 110, 116), (180, 180, 184)]))
    return mottle(sh.finish(seed=seed), 0.05, seed + 13)


def tile_riffelblech(ppm, seed=1, night=False):
    """Riffelblech (Liftwarte, Generator, Stationen): Rautenmuster, Kratzer, Rostpunkte."""
    T = TILE_M
    base = _night((118, 124, 132), night)
    sh = Sheet(T, T, ppm, base, periodic=True)
    rnd = random.Random(seed)
    s = 0.1
    n = int(T / s)
    for i in range(n):
        for j in range(n):
            x, y = i * s + (s / 2 if j % 2 else 0), j * s
            a = math.radians(45 if (i + j) % 2 else -45)
            dx, dy = math.cos(a) * 0.03, math.sin(a) * 0.03
            sh.line([(x - dx, y - dy), (x + dx, y + dy)], fill=_tone(base, 1.3) + (230,), width=0.014)
            sh.line([(x - dx + 0.004, y - dy + 0.006), (x + dx + 0.004, y + dy + 0.006)], fill=_tone(base, 0.65) + (200,), width=0.008)
    for _ in range(6):
        x, y = rnd.uniform(0, T), rnd.uniform(0, T)
        sh.line([(x, y), (x + rnd.uniform(-0.4, 0.4), y + rnd.uniform(-0.2, 0.2))], fill=(200, 205, 212, 90), width=0.004)
    for _ in range(12):
        sh.ellipse(rnd.uniform(0, T), rnd.uniform(0, T), 0.012, 0.009, fill=(130, 80, 50, 120))
    return mottle(sh.finish(seed=seed), 0.05, seed + 15)


def tile_zeder(ppm, seed=1, night=False):
    """Sauna: helle Zedernlatten 0,09 m mit Luftspalt, warm, Wasserflecken."""
    T = TILE_M
    sh = Sheet(T, T, ppm, (60, 36, 22), periodic=True)
    rnd = random.Random(seed)
    w = 0.09
    for k in range(int(T / w)):
        u0 = k * w + 0.008
        col = _tone((206, 150, 96), 1 + rnd.uniform(-0.08, 0.08))
        pts = [(u0, 0), (u0 + w - 0.016, 0), (u0 + w - 0.016, T), (u0, T)]
        sh.poly(pts, fill=col)
        for g in range(3):
            uu = u0 + rnd.uniform(0.01, w - 0.03)
            sh.line([(uu + 0.005 * math.sin(v * 3 + g), v) for v in [x * 0.25 for x in range(9)]], fill=_tone(col, 0.86) + (140,), width=0.004)
        sh.line([(u0 + 0.004, 0), (u0 + 0.004, T)], fill=_tone(col, 1.15) + (160,), width=0.006)
    for _ in range(5):
        sh.poly(HD.wobble_ellipse(rnd.uniform(0, T), rnd.uniform(0, T), rnd.uniform(0.06, 0.16), rnd.uniform(0.04, 0.1), amp=0.02, seed=rnd.randint(0, 99)),
                fill=(120, 80, 50, 60))
    return mottle(sh.finish(seed=seed), 0.04, seed + 17)


def tile_dielen(ppm, seed=1, night=False, base=(150, 106, 66)):
    b = _night(base, night) if night else base
    return GM.tile_dielen(ppm, seed, base=b)


def tile_kopfstein(ppm, seed=1, night=False):
    """Altstadtpflaster mit Schnee in den Fugen und an den Raendern."""
    img = GM.tile_kopfstein(ppm, seed, base=(118, 116, 122) if not night else (74, 76, 92), joint=(60, 62, 70) if not night else (38, 40, 54)).convert("RGBA")
    T = TILE_M
    sh = Sheet(T, T, ppm, (0, 0, 0, 0), periodic=True, mode="RGBA")
    rnd = random.Random(seed + 40)
    snow = SNOW_N if night else SNOW
    for _ in range(int(T * T * 260)):
        x, y = rnd.uniform(0, T), rnd.uniform(0, T)
        sh.ellipse(x, y, rnd.uniform(0.01, 0.03), rnd.uniform(0.006, 0.015), fill=snow + (rnd.randint(120, 220),))
    def drift(d):
        for _ in range(4):
            x, y = rnd.uniform(0, T), rnd.uniform(0, T)
            rx, ry = rnd.uniform(0.2, 0.4), rnd.uniform(0.1, 0.22)
            for dx, dy in sh._offs(x - rx, y - ry, x + rx, y + ry):
                a, b = sh.P([(x - rx, y - ry), (x + rx, y + ry)], dx, dy)
                d.ellipse([a, b], fill=snow + (70 if night else 110,))
    sh.blend(drift, blur=0.12)
    layer = sh.finish(grain=0, seed=seed)
    img.alpha_composite(layer)
    return img.convert("RGB")


def tile_fliesen(ppm, seed=1, night=False):
    return GM.tile_kacheln(ppm, seed)


def tile_teppich(ppm, seed=1, night=False, base=(150, 40, 46)):
    return VF.tile_teppich(ppm, seed, base=base)


def tile_schachbrett(ppm, seed=1, night=False):
    return VF.tile_fliesen(ppm, seed, dark=(60, 50, 46), light=(200, 186, 160), grout=(96, 86, 76))


def tile_terrakotta(ppm, seed=1, night=False):
    return VF.tile_fliesen(ppm, seed, dark=(150, 82, 56), light=(178, 104, 70), grout=(112, 72, 54))


_TILES = {"terrakotta": tile_terrakotta, "schnee": tile_schnee, "trittschnee": tile_trittschnee, "piste": tile_piste, "eis": tile_eis, "fels": tile_fels,
          "beton": tile_beton, "riffelblech": tile_riffelblech, "zeder": tile_zeder, "dielen": tile_dielen, "kopfstein": tile_kopfstein,
          "fliesen": tile_fliesen, "teppich": tile_teppich, "schachbrett": tile_schachbrett}
_CACHE = {}


def tile(name, ppm, seed=1, **kw):
    k = (name, ppm, seed, tuple(sorted(kw.items())))
    if k not in _CACHE:
        _CACHE[k] = _TILES[name](ppm, seed, **kw)
    return _CACHE[k]


# ------------------------------------------------------------------ Wandstirnseiten (RGBA, W x H Bildmeter, v nach unten)

def _snow_cap(sh, W, rnd, night, h=0.06):
    pts = [(0, 0)] + [(x, h + 0.02 * math.sin(x * 9 + rnd.uniform(0, 1))) for x in [k * W / 20 for k in range(21)]] + [(W, 0)]
    sh.poly(pts, fill=(SNOW_N if night else SNOW) + (255,))
    sh.line([(x, h + 0.02 * math.sin(x * 9)) for x in [k * W / 20 for k in range(21)]], fill=(SNOW_N_SH if night else SNOW_SH) + (255,), width=0.012)


def wall_blockhaus(W, H, ppm, seed=1, night=False, items=None):
    """Blockhauswand innen: liegende Rundstaemme mit Fugen, Astlocher, Schnee oben auf der Krone; Gegenstaende an der Wand."""
    sh = Sheet(W, H, ppm, (54, 34, 22, 255), mode="RGBA")
    rnd = random.Random(seed)
    lh = 0.17
    n = int(H / lh) + 1
    for k in range(n):
        v0 = k * lh
        col = _tone((150, 98, 58), 1 + rnd.uniform(-0.1, 0.08))
        if night:
            col = _tone(col, 0.7)
        sh.rect(0, v0 + 0.01, W, v0 + lh - 0.005, fill=col + (255,))
        sh.rect(0, v0 + 0.01, W, v0 + 0.04, fill=_tone(col, 1.18) + (255,))
        sh.rect(0, v0 + lh - 0.04, W, v0 + lh - 0.005, fill=_tone(col, 0.72) + (255,))
        for _ in range(int(W * 1.5)):
            x = rnd.uniform(0.1, W - 0.1)
            sh.ellipse(x, v0 + lh / 2, 0.022, 0.016, fill=_tone(col, 0.6) + (255,))
        sh.line([(0, v0 + lh - 0.003), (W, v0 + lh - 0.003)], fill=(30, 18, 10, 255), width=0.01)
    for x in (0.0, W):                                                                 # Balkenkoepfe an den Enden
        for k in range(n):
            sh.ellipse(x, k * lh + lh / 2, 0.09, lh / 2 - 0.01, fill=(170, 120, 74, 255), outline=(40, 24, 14, 255), width=0.01)
    for it, fx in (items or []):
        x = fx * W
        if it == "ski":
            for d_ in (-0.05, 0.05):
                sh.rect(x + d_ - 0.025, 0.1 * H, x + d_ + 0.025, 0.95 * H, fill=rnd.choice([(200, 40, 40), (40, 90, 200), (230, 190, 40)]) + (255,), outline=INK, width=0.008)
        elif it == "geweih":
            sh.ellipse(x, 0.35 * H, 0.08, 0.06, fill=(120, 80, 50, 255), outline=INK, width=0.008)
            for s in (-1, 1):
                sh.line([(x, 0.33 * H), (x + s * 0.18, 0.12 * H), (x + s * 0.22, 0.05 * H)], fill=(220, 200, 160, 255), width=0.025)
        elif it == "bild":
            sh.rect(x - 0.18, 0.15 * H, x + 0.18, 0.5 * H, fill=(90, 130, 170, 255), outline=(150, 110, 60, 255), width=0.03)
            sh.poly([(x - 0.15, 0.47 * H), (x, 0.22 * H), (x + 0.15, 0.47 * H)], fill=(240, 244, 250, 255))
        elif it == "laterne":
            sh.rect(x - 0.05, 0.2 * H, x + 0.05, 0.4 * H, fill=(255, 210, 130, 255), outline=INK, width=0.01)
        elif it == "fenster":
            sh.rect(x - 0.3, 0.12 * H, x + 0.3, 0.72 * H, fill=(150, 200, 240, 255) if not night else (40, 60, 110, 255), outline=(90, 60, 36, 255), width=0.04)
            sh.line([(x, 0.12 * H), (x, 0.72 * H)], fill=(90, 60, 36, 255), width=0.03)
            sh.line([(x - 0.3, 0.42 * H), (x + 0.3, 0.42 * H)], fill=(90, 60, 36, 255), width=0.03)
            sh.poly([(x - 0.3, 0.72 * H), (x + 0.3, 0.72 * H), (x + 0.24, 0.62 * H), (x - 0.24, 0.62 * H)], fill=(SNOW if not night else SNOW_N) + (255,))
    _snow_cap(sh, W, rnd, night)
    return sh.finish(grain=0.02, seed=seed)


def wall_beton(W, H, ppm, seed=1, night=False, stripe=(200, 40, 40)):
    """Betonwand innen (Stationen, Generator, Liftwarte): Platten mit Ankerloechern, Warnstreifen, Kabelkanal."""
    sh = Sheet(W, H, ppm, _night((150, 150, 156), night) + (255,), mode="RGBA")
    rnd = random.Random(seed)
    for x in [k * 1.2 for k in range(int(W / 1.2) + 1)]:
        sh.line([(x, 0), (x, H)], fill=(90, 90, 96, 255), width=0.012)
        for v in (0.2, 0.6):
            sh.ellipse(x + 0.15, v * H, 0.012, 0.012, fill=(80, 80, 86, 255))
    sh.rect(0, 0.55 * H, W, 0.62 * H, fill=_night(stripe, night) + (255,))
    sh.rect(0, 0.82 * H, W, 0.86 * H, fill=(60, 62, 70, 255))
    for _ in range(int(W * 2)):
        sh.poly(HD.wobble_ellipse(rnd.uniform(0, W), rnd.uniform(0.7 * H, H), 0.05, 0.08, amp=0.02, seed=rnd.randint(0, 99)), fill=(120, 120, 126, 40))
    _snow_cap(sh, W, rnd, night, h=0.05)
    return sh.finish(grain=0.02, seed=seed)


def wall_fachwerk(W, H, ppm, seed=1, night=False, lit=True):
    """Fachwerkfassade (Krampus Market): weisser Putz, dunkle Balken mit Andreaskreuzen, Fenster mit Licht."""
    sh = Sheet(W, H, ppm, _night((226, 214, 190), night) + (255,), mode="RGBA")
    rnd = random.Random(seed)
    beam = (64, 40, 26, 255)
    sh.rect(0, 0, W, 0.05, fill=beam)
    sh.rect(0, H - 0.08, W, H, fill=beam)
    step = 0.9
    x = 0.0
    while x < W + 0.01:
        sh.rect(x - 0.03, 0, x + 0.03, H, fill=beam)
        nx = min(W, x + step)
        if rnd.random() < 0.5 and nx - x > 0.5:
            sh.line([(x, 0.05), (nx, H - 0.08)], fill=beam, width=0.05)
            sh.line([(nx, 0.05), (x, H - 0.08)], fill=beam, width=0.05)
        elif nx - x > 0.5:
            cx = (x + nx) / 2
            glow = (255, 196, 110, 255) if lit and night else (120, 150, 180, 255)
            sh.rect(cx - 0.18, 0.18 * H, cx + 0.18, 0.7 * H, fill=glow, outline=beam, width=0.03)
            sh.line([(cx, 0.18 * H), (cx, 0.7 * H)], fill=beam, width=0.02)
            sh.rect(cx - 0.22, 0.68 * H, cx + 0.22, 0.74 * H, fill=(SNOW_N if night else SNOW) + (255,))
        x += step
    _snow_cap(sh, W, rnd, night, h=0.05)
    return sh.finish(grain=0.02, seed=seed)


def wall_putz(W, H, ppm, seed=1, night=False, base=(196, 176, 150)):
    """Innenwand Altstadt: Putz mit Holzvertaefelung unten, Kerzenleuchter."""
    sh = Sheet(W, H, ppm, _night(base, night) + (255,), mode="RGBA")
    rnd = random.Random(seed)
    sh.rect(0, 0.55 * H, W, H, fill=(96, 62, 38, 255))
    for x in [k * 0.5 for k in range(int(W / 0.5) + 1)]:
        sh.rect(x + 0.05, 0.6 * H, x + 0.45, 0.95 * H, outline=(70, 44, 26, 255), width=0.015)
    sh.rect(0, 0.53 * H, W, 0.57 * H, fill=(120, 80, 50, 255))
    for x in [k * 1.6 + 0.8 for k in range(int(W / 1.6))]:
        sh.rect(x - 0.03, 0.2 * H, x + 0.03, 0.35 * H, fill=(180, 140, 70, 255))
        sh.ellipse(x, 0.17 * H, 0.025, 0.04, fill=(255, 220, 140, 255))
    _snow_cap(sh, W, rnd, night, h=0.04)
    return sh.finish(grain=0.02, seed=seed)


def wall_felswand(W, H, ppm, seed=1, night=False):
    """Felsstufe am Wegrand (Glacier, aussen): Schichtfels mit Schneewechte oben, Eiszapfen."""
    sh = Sheet(W, H, ppm, _night((84, 92, 108), night) + (255,), mode="RGBA")
    rnd = random.Random(seed)
    v = 0.0
    while v < H:
        hh = rnd.uniform(0.08, 0.18)
        col = _night(_tone((110, 118, 134), 1 + rnd.uniform(-0.12, 0.1)), night)
        sh.rect(0, v, W, v + hh, fill=col + (255,))
        sh.line([(0, v + hh), (W, v + hh)], fill=(40, 44, 56, 255), width=0.01)
        for _ in range(int(W * 2)):
            x = rnd.uniform(0, W)
            sh.line([(x, v), (x + rnd.uniform(-0.03, 0.03), v + hh)], fill=(50, 54, 66, 200), width=0.008)
        v += hh
    _snow_cap(sh, W, rnd, night, h=0.1)
    for _ in range(int(W * 3)):                                                       # Eiszapfen
        x = rnd.uniform(0.05, W - 0.05)
        ln = rnd.uniform(0.05, 0.18)
        sh.poly([(x - 0.015, 0.1), (x + 0.015, 0.1), (x, 0.1 + ln)], fill=(220, 238, 252, 230))
    return sh.finish(grain=0.02, seed=seed)


def wall_schneewall(W, H, ppm, seed=1, night=False):
    """Schneewall (Wegrand im Freien): geschichteter Schnee mit Schaufelspuren."""
    sh = Sheet(W, H, ppm, (SNOW_N_SH if night else SNOW_SH) + (255,), mode="RGBA")
    rnd = random.Random(seed)
    for k in range(int(W / 0.35) + 1):
        x = k * 0.35 + rnd.uniform(-0.05, 0.05)
        sh.poly(HD.wobble_ellipse(x, H * 0.5, 0.2, H * 0.45, amp=0.03, seed=k + seed), fill=_tone(SNOW_N if night else SNOW, 0.95 + rnd.uniform(-0.04, 0.04)) + (255,))
    _snow_cap(sh, W, rnd, night, h=0.08)
    return sh.finish(grain=0.015, seed=seed)


WALLS = {"blockhaus": wall_blockhaus, "beton": wall_beton, "fachwerk": wall_fachwerk, "putz": wall_putz, "felswand": wall_felswand,
         "schneewall": wall_schneewall}


def wall_front(W, H, style, ppm, seed=1, **kw):
    return WALLS[style](W, H, ppm, seed, **kw)


if __name__ == "__main__":
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("winter_mats_preview.png")
    names = list(_TILES)
    tiles = []
    for night in (False, True):
        for n in names:
            tiles.append(tile(n, 96, 3, night=night).resize((192, 192)))
    walls = [wall_front(4, 0.95, s, 96, 2, night=False).resize((384, 92)) for s in WALLS] + \
            [wall_front(4, 0.95, s, 96, 2, night=True).resize((384, 92)) for s in WALLS]
    W_ = 192 * len(names)
    sheet = Image.new("RGB", (W_, 192 * 2 + 92 * 4 + 20), (30, 30, 36))
    for i, t in enumerate(tiles):
        sheet.paste(t.convert("RGB"), ((i % len(names)) * 192, (i // len(names)) * 192))
    for i, w in enumerate(walls):
        bg = Image.new("RGBA", w.size, (30, 30, 36, 255))
        bg.alpha_composite(w)
        sheet.paste(bg.convert("RGB"), ((i % 6) * 390 if (i % 6) * 390 + 384 <= W_ else 0, 192 * 2 + 10 + (i // 6) * 2 * 92 + ((i % 6) * 390 + 384 > W_) * 92))
    sheet.save(out)
    print(out, sheet.size)
