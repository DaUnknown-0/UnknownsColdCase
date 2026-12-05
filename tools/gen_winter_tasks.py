# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_winter_tasks.py - Minispiel-Grafik der Winterkarten Glacier Lodge und Krampus Market.
#
# Die Karten nutzen die Atlas-Bausteine; "taskArt" der Kartendatei leitet deren Dateien auf die Bilder hier um.
# Jede Datei hat exakt die Groesse der Atlas-Datei, die sie ersetzt (Drehpunkte, Fenster, Raster bleiben gueltig).
# Stil wie Atlas gen_tasks.py (flache Toene, Glanz, dunkle Kontur).
#   Glacier Lodge:  Kiefernbretter, Reif in den Ecken, Schneewehe, Eiszapfen, kaltes Tageslicht
#   Krampus Market: Lebkuchenrahmen mit Zuckerguss, tannengruener Stoff, Zuckerperlen, warmes Budenlicht
#
#   python tools/gen_winter_tasks.py   ->  Resources/maps/<karte>/task_<karte>_*.png

import math
import random
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ATLAS = HERE.parent.parent / "UnknownsAtlas"
sys.path.insert(0, str(ATLAS / "tools"))
import gen_tasks as G                                           # noqa: E402
from gen_tasks import C, S, INK, frame_wood, dark                     # noqa: E402

RES = HERE.parent / "Resources" / "maps"
PINE, PINE_L, PINE_D = (150, 106, 62, 255), (172, 126, 76, 255), (124, 86, 48, 255)
LOG = (98, 66, 38, 255)
SNOW, SNOW_D = (248, 251, 255, 255), (190, 210, 230, 255)
ICE, ICE_L = (170, 212, 238, 255), (226, 242, 252, 255)
GINGER, GINGER_D = (150, 92, 48, 255), (112, 66, 32, 255)
ICING = (255, 250, 240, 255)
FIR, FIR_L, FIR_D = (34, 78, 58, 255), (48, 100, 74, 255), (24, 56, 42, 255)
CANDY_R, CANDY_G = (214, 54, 62, 255), (58, 160, 92, 255)
STARGOLD = (236, 196, 96, 255)


def icicles(c, x0, x1, y, seed):
    rnd = random.Random(seed)
    x = x0
    while x < x1:
        w = rnd.uniform(9, 15)
        h = rnd.uniform(16, 40)
        c.poly([(x, y), (x + w, y), (x + w / 2, y + h)], ICE, lw=3)
        c.line([(x + w * 0.3, y + 3), (x + w * 0.42, y + h * 0.6)], ICE_L, 2)
        x += w + rnd.uniform(1, 5)


def glacier_panel():
    """Huettenwand: Rundholzrahmen, Kiefernbretter, Reif in den Ecken, Schneewehe unten (720 x 520)."""
    c = C(720, 520)
    frame_wood(c, LOG)
    c.rrect(26, 26, 694, 494, 14, PINE_D, lw=4)
    m, md = c.mask()
    md.rounded_rectangle([30 * S, 30 * S, 690 * S, 490 * S], 11 * S, fill=255)
    layer = Image.new("RGBA", c.img.size, PINE_D)
    d = ImageDraw.Draw(layer)
    for i, x in enumerate(range(30, 690, 60)):                            # senkrechte Bretter
        d.rectangle([x * S, 30 * S, (x + 58) * S, 490 * S], fill=PINE if i % 2 == 0 else PINE_L)
    c.img.paste(layer, (0, 0), m)
    c.d = ImageDraw.Draw(c.img)
    c.grain(30, 30, 690, 490, 0.06, seed=9, freq=0.22, mask=m)
    rnd = random.Random(5)
    for _ in range(9):                                                    # Astloecher
        x, y = rnd.uniform(60, 660), rnd.uniform(90, 420)
        c.ell(x, y, 6, 4, PINE_D, lw=2, outline=(96, 64, 34, 255))
    c.vignette(0.4, 26, 26, 694, 494)
    c.glow(360, 60, 330, 120, (214, 236, 255, 26), 46)                   # kaltes Tageslicht
    frost = Image.new("RGBA", c.img.size, (0, 0, 0, 0))                  # Reif in den Ecken, nur innerhalb der Wand
    fd = ImageDraw.Draw(frost)
    for cx, cy in ((40, 44), (680, 44), (40, 470), (680, 470)):
        fd.ellipse([(cx - 80) * S, (cy - 58) * S, (cx + 80) * S, (cy + 58) * S], fill=(236, 246, 255, 150))
    frost = frost.filter(ImageFilter.GaussianBlur(24 * S))
    frost.putalpha(ImageChops.multiply(frost.getchannel("A"), m))
    c.img.alpha_composite(frost)
    c.d = ImageDraw.Draw(c.img)
    # Schneewehe unten, in der Mitte flach (dort liegen Bedienelemente der Minispiele)
    pts = [(30, 490)]
    for k in range(0, 67):
        x = 30 + k * 10
        edge = abs(x - 360) / 330
        pts.append((x, 478 - 24 * edge ** 2 - 3 * math.sin(x * 0.045) - 2 * math.sin(x * 0.11 + 1)))
    pts.append((690, 490))
    c.poly(pts, SNOW, lw=4, sh=(0.0, 0.14))
    c.line([(60, 484), (200, 480)], SNOW_D, 2)
    c.line([(520, 481), (660, 485)], SNOW_D, 2)
    # Eiszapfen nur in den oberen Ecken: oben in der Mitte stehen die Minispiel-Texte
    icicles(c, 32, 150, 30, 3)
    icicles(c, 572, 688, 30, 4)
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    G.OUT = RES / "glacier"
    c.save("task_glacier_panel.png")


def peppermint(c, x, y, r):
    c.ell(x, y, r, r, ICING, lw=3)
    for k in range(4):
        a0 = math.radians(k * 90 + 10)
        a1 = math.radians(k * 90 + 50)
        c.poly([(x, y), (x + math.cos(a0) * (r - 2), y + math.sin(a0) * (r - 2)), (x + math.cos(a1) * (r - 2), y + math.sin(a1) * (r - 2))],
               CANDY_R, lw=0)
    c.ell(x, y, r, r, None, lw=3)
    c.glint(x - r * 0.3, y - r * 0.35, r * 0.3, r * 0.2, 150)


def krampus_panel():
    """Budenwand: Lebkuchenrahmen mit Zuckergusskante, tannengruener Stoff mit Goldsternen (720 x 520)."""
    c = C(720, 520)
    c.rrect(4, 4, 716, 516, 26, GINGER, lw=8, sh=(0.14, 0.22))
    m, md = c.mask()
    md.rounded_rectangle([8 * S, 8 * S, 712 * S, 512 * S], 22 * S, fill=255)
    c.mottle(0.08, 7, seed=21, mask=m)                                    # Lebkuchen: feinporig
    c.rrect(26, 26, 694, 494, 14, FIR_D, lw=4)
    fm, fd = c.mask()
    fd.rounded_rectangle([30 * S, 30 * S, 690 * S, 490 * S], 11 * S, fill=255)
    layer = Image.new("RGBA", c.img.size, FIR)
    d = ImageDraw.Draw(layer)
    for i, x in enumerate(range(30, 690, 44)):                            # Stoffbahnen
        d.rectangle([x * S, 30 * S, (x + 44) * S, 490 * S], fill=FIR if i % 2 == 0 else FIR_L)
    c.img.paste(layer, (0, 0), fm)
    c.d = ImageDraw.Draw(c.img)
    for x in range(30, 690, 44):                                          # Falten
        c.soft_poly([(x + 3, 34), (x + 8, 34), (x + 8, 486), (x + 3, 486)], (220, 255, 230, 16), 3)
        c.soft_poly([(x + 38, 34), (x + 43, 34), (x + 43, 486), (x + 38, 486)], (0, 0, 0, 44), 3)
    rnd = random.Random(8)
    for _ in range(26):                                                   # kleine Goldsterne, oben in der Mitte ausgespart
        x, y = rnd.uniform(50, 670), rnd.uniform(60, 470)
        if 200 < x < 520 and y < 130:
            continue
        r = rnd.choice((3, 4, 5))
        pts = []
        for k in range(8):
            a = math.radians(-90 + k * 45)
            rr = r if k % 2 == 0 else r * 0.42
            pts.append((x + math.cos(a) * rr, y + math.sin(a) * rr))
        c.poly(pts, STARGOLD, lw=0)
    c.mottle(0.05, 16, seed=23, mask=fm)
    c.vignette(0.5, 26, 26, 694, 494)
    c.glow(360, 44, 320, 110, (255, 214, 140, 30), 40)                   # Budenlicht von oben
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    for x in range(40, 690, 26):                                          # Zuckerguss-Bogenkante auf dem Rahmen
        for y in (15, 505):
            c.ell(x, y, 11, 6, ICING, lw=0)
    for y in range(40, 490, 26):
        for x in (15, 705):
            c.ell(x, y, 6, 11, ICING, lw=0)
    for i, x in enumerate(range(53, 680, 52)):                            # Zuckerperlen
        for y in (15, 505):
            c.ell(x, y, 3.4, 3.4, CANDY_R if i % 2 == 0 else CANDY_G, lw=1)
    for x in (17, 703):
        for y in (17, 503):
            peppermint(c, x, y, 12)
    G.OUT = RES / "krampusmarket"
    c.save("task_krampus_panel.png")


def night_scene(top, bottom, frame=(48, 36, 30, 255), stars=60, star_y=200, seed=6):
    """720 x 520 Hintergrund mit Rahmen und Himmelsverlauf (wie Atlas task_dock_night.png); gibt Flaeche und Maske zurueck."""
    c = C(720, 520)
    frame_wood(c, frame)
    c.frame_only = c.img.copy()                                           # fuer clip(): was ueber den Rahmen ragt, faellt weg
    W, H = c.img.size
    sky = Image.new("RGBA", (W, H))
    sd = ImageDraw.Draw(sky)
    for y in range(H):
        t = y / (H - 1)
        sd.line([(0, y), (W, y)], fill=tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,))
    m, md = c.mask()
    md.rounded_rectangle([26 * S, 26 * S, 694 * S, 494 * S], 14 * S, fill=255)
    c.img.paste(sky, (0, 0), m)
    c.d = ImageDraw.Draw(c.img)
    rnd = random.Random(seed)
    for _ in range(stars):
        c.ell(rnd.uniform(40, 680), rnd.uniform(36, star_y), 1.5, 1.5, (255, 250, 230, 220), lw=0)
    return c, m


def clip(c, m):
    """Alles ausserhalb der Bildflaeche (Baeume am Rand) wieder durch den Rahmen ersetzen."""
    c.img = Image.composite(c.img, c.frame_only, m)
    c.d = ImageDraw.Draw(c.img)


def moon(c, x, y, r=26):
    c.glow(x, y, r * 2, r * 2, (255, 244, 200, 80), 20)
    c.ell(x, y, r, r, (250, 244, 214, 255), lw=0)
    for mx, my, mr in ((x - 8, y - 8, 5), (x + 8, y + 8, 3)):
        c.ell(mx, my, mr, mr, (222, 214, 184, 255), lw=0)


def ridge(c, y, amp, col, seed, cap=None, step=46):
    """Bergkette als Zackenlinie bis zum unteren Rand; cap = Farbe der Schneekappen."""
    rnd = random.Random(seed)
    pts, peaks = [(30, 494)], []
    x, up = 30, True
    while x <= 690:
        yy = y - (rnd.uniform(0.55, 1.0) * amp if up else rnd.uniform(0.0, 0.3) * amp)
        pts.append((x, yy))
        if up: peaks.append((x, yy))
        x += rnd.uniform(step * 0.7, step * 1.2)
        up = not up
    pts += [(690, y), (690, 494)]
    c.poly(pts, col, lw=0)
    if cap:
        for px, py in peaks:
            if py > y - amp * 0.5: continue
            c.poly([(px, py), (px + 16, py + 22), (px + 7, py + 17), (px, py + 26), (px - 8, py + 16), (px - 16, py + 22)], cap, lw=0)


def fir(c, x, y, h, col, snow=None):
    for k in range(3):
        yy = y - h + k * h * 0.28
        hw = (h * 0.26) * (0.55 + k * 0.3)
        c.poly([(x, yy), (x + hw, yy + h * 0.44), (x - hw, yy + h * 0.44)], col, lw=3)
        if snow: c.poly([(x, yy), (x + hw * 0.5, yy + h * 0.2), (x, yy + h * 0.14), (x - hw * 0.5, yy + h * 0.2)], snow, lw=0)


LANTERN_X = (120, 280, 440, 600)                                  # Laternen des Bausteins bei y 140 (120 x 170 Pixel)


def glacier_slope_night():
    """Skipiste bei Nacht (Baustein lanterns): vier Laternenpfosten, Piste mit Spuren, Schachtel unten links frei."""
    c, m = night_scene((14, 24, 52), (44, 70, 110), frame=LOG)
    moon(c, 560, 66)
    ridge(c, 250, 120, (40, 56, 90, 255), 31, cap=(206, 222, 240, 255))
    ridge(c, 268, 60, (30, 44, 72, 255), 32, step=60)
    for x in (52, 96, 660, 618):                                          # Tannen am Pistenrand
        fir(c, x, 300, 90, (22, 48, 44, 255), snow=(214, 228, 242, 255))
    pts = [(30, 494), (30, 286)]                                          # Piste: sanfter Hang
    for k in range(0, 67):
        x = 30 + k * 10
        pts.append((x, 280 + 10 * math.sin(x * 0.012 + 0.6) + 4 * math.sin(x * 0.05)))
    pts += [(690, 286), (690, 494)]
    c.poly(pts, (214, 228, 244, 255), lw=4)
    sm, sd = c.mask()
    sd.rectangle([30 * S, 300 * S, 690 * S, 490 * S], fill=255)
    c.shade(sm, 0.0, 0.2)
    for x0 in (250, 300):                                                 # zwei Skispuren den Hang hinunter
        tr = [(x0 + 60 * math.sin(k * 0.5) + k * 9, 300 + k * 12) for k in range(0, 16)]
        c.line(tr, (176, 198, 224, 255), 3)
    for x, col in ((200, CANDY_R), (380, (60, 110, 200, 255)), (520, CANDY_R)):   # Slalomstangen
        c.line([(x, 372), (x, 336)], INK, 4)
        c.poly([(x, 336), (x + 22, 343), (x, 350)], col, lw=3)
    for x in LANTERN_X:                                                   # Pfosten, die Laterne sitzt obenauf
        c.rrect(x - 7, 200, x + 7, 304, 3, LOG, lw=4, shx=(0.2, 0.3))
        c.rrect(x - 20, 212, x + 20, 224, 4, PINE_D, lw=4)
        c.ell(x, 304, 20, 7, (236, 244, 252, 255), lw=3)                  # Schneehaufen am Fuss
    clip(c, m)
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    c.vignette(0.3, 26, 26, 694, 494)
    G.OUT = RES / "glacier"
    c.save("task_glacier_slope_night.png")


def glacier_alpine_meadow():
    """Verschneiter Berghang (Baustein census): Tiere laufen bei y 240..450, die Eule fliegt bei y 80..200."""
    c, m = night_scene((16, 26, 54), (52, 78, 112), frame=LOG, stars=50, star_y=150, seed=4)
    moon(c, 600, 90, 30)
    ridge(c, 236, 130, (44, 60, 94, 255), 41, cap=(206, 222, 240, 255))
    rnd = random.Random(9)
    for i, (y0, col) in enumerate(((206, (22, 46, 44, 255)), (246, (28, 58, 50, 255)))):   # Kiefern in zwei Reihen
        for x in range(34, 700, 30):
            fir(c, x + rnd.uniform(-6, 6), y0 + 30, rnd.uniform(60, 104) + i * 24, col, snow=(206, 222, 238, 255) if i else None)
    c.rrect(30, 262, 690, 490, 6, (208, 222, 240, 255), lw=0)             # Schneefeld
    gm, gd = c.mask()
    gd.rectangle([30 * S, 262 * S, 690 * S, 490 * S], fill=255)
    c.mottle(0.05, 14, seed=17, mask=gm)
    c.shade(gm, 0.04, 0.2)
    c.line([(30, 262), (690, 262)], (236, 244, 252, 255), 4)
    for x, y, w in ((110, 300, 44), (560, 318, 56), (330, 286, 34), (640, 440, 40), (70, 430, 36)):   # Felsen mit Schneekappe
        c.poly([(x - w, y + 14), (x - w * 0.6, y - w * 0.4), (x + w * 0.2, y - w * 0.55), (x + w, y + 14)], (96, 104, 122, 255), lw=4, sh=(0.1, 0.25))
        c.poly([(x - w * 0.62, y - w * 0.36), (x + w * 0.2, y - w * 0.55), (x + w * 0.6, y - w * 0.2), (x + w * 0.1, y - w * 0.28), (x - w * 0.3, y - w * 0.16)],
               (240, 246, 252, 255), lw=3)
    for _ in range(26):                                                   # Verwehungen
        x, y = rnd.uniform(50, 660), rnd.uniform(290, 476)
        c.line([(x, y), (x + rnd.uniform(18, 46), y)], (184, 204, 228, 255), 2)
    clip(c, m)
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    c.vignette(0.35, 26, 26, 694, 494)
    G.OUT = RES / "glacier"
    c.save("task_glacier_alpine_meadow.png")


def krampus_church():
    """Kirchenschiff bei Nacht (Baustein lanterns): vier Wandhalter, dazwischen Spitzbogenfenster, unten Kirchenbaenke."""
    c = C(720, 520)
    frame_wood(c, (58, 40, 30, 255))
    STONE, STONE_L, MORTAR = (62, 64, 78, 255), (74, 76, 92, 255), (40, 42, 54, 255)
    c.rrect(26, 26, 694, 494, 14, MORTAR, lw=4)
    m, md = c.mask()
    md.rounded_rectangle([30 * S, 30 * S, 690 * S, 490 * S], 11 * S, fill=255)
    layer = Image.new("RGBA", c.img.size, MORTAR)
    d = ImageDraw.Draw(layer)
    rnd = random.Random(14)
    for row, y in enumerate(range(30, 490, 34)):                          # Quadermauerwerk im Verband
        x = 30 - (40 if row % 2 else 0)
        while x < 690:
            w = rnd.choice((70, 80, 90))
            d.rounded_rectangle([(x + 2) * S, (y + 2) * S, (x + w - 2) * S, (y + 32) * S], 4 * S, fill=STONE if rnd.random() < 0.6 else STONE_L)
            x += w
    c.img.paste(layer, (0, 0), m)
    c.d = ImageDraw.Draw(c.img)
    c.mottle(0.05, 12, seed=33, mask=m)
    for x in (200, 360, 520):                                             # Spitzbogenfenster zwischen den Kerzen
        arch = [(x - 44, 300), (x - 44, 150)] + [(x - 44 + 44 * (1 - math.cos(a)), 150 - 78 * math.sin(a)) for a in [k * math.pi / 16 for k in range(1, 9)]]
        arch += [(2 * x - px, py) for px, py in reversed(arch[1:-1])] + [(x + 44, 300)]
        c.poly(arch, (30, 30, 40, 255), lw=5)
        inner = [(x + (px - x) * 0.82, 300 + (py - 300) * 0.93 - 2) for px, py in arch]
        c.poly(inner, (36, 58, 104, 255), lw=0)
        for k, col in enumerate(((150, 60, 70, 255), (60, 120, 90, 255), (190, 150, 70, 255))):   # bunte Scheiben
            yy = 250 - k * 46
            c.poly([(x, yy - 20), (x + 16, yy), (x, yy + 20), (x - 16, yy)], col, lw=3)
        c.line([(x, 78), (x, 298)], (30, 30, 40, 255), 3)
        for yy in (150, 200, 250):
            c.line([(x - 36, yy), (x + 36, yy)], (30, 30, 40, 255), 3)
        c.glow(x, 190, 40, 90, (120, 160, 230, 26), 24)
    for x in LANTERN_X:                                                   # Wandhalter aus Messing unter jeder Kerze
        c.rrect(x - 26, 216, x + 26, 228, 5, STARGOLD, lw=4, sh=(0.2, 0.2))
        c.poly([(x - 8, 228), (x + 8, 228), (x, 252)], (176, 138, 60, 255), lw=4)
    c.rrect(30, 332, 690, 490, 0, (72, 46, 30, 255), lw=0)                # Kirchenbaenke: Rueckenlehnen in zwei Reihen
    for row, y in enumerate((332, 410)):
        c.rrect(30, y, 690, y + 14, 4, (112, 74, 44, 255), lw=4, sh=(0.2, 0.2))
        for x in range(60, 690, 105):
            c.rrect(x, y + 18, x + 84, y + 70, 5, (94, 60, 36, 255), lw=4, sh=(0.1, 0.25))
            cx = x + 42
            c.line([(cx, y + 30), (cx, y + 58)], (60, 38, 24, 255), 3)   # eingeschnitztes Kreuz
            c.line([(cx - 9, y + 40), (cx + 9, y + 40)], (60, 38, 24, 255), 3)
    c.vignette(0.5, 26, 26, 694, 494)
    c.glow(360, 60, 300, 90, (255, 214, 140, 18), 40)
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    G.OUT = RES / "krampusmarket"
    c.save("task_krampus_church.png")


def krampus_gingerbread():
    """Lebkuchenmann am Stiel, hochkant (Baustein pigment, ersetzt das Roehrchen; 70 x 200, der Code toent ihn leicht)."""
    c = C(70, 200)
    c.capsule((35, 112), (35, 190), 9, (206, 170, 120, 255), lw=4, sh=(0.1, 0.2))      # Holzstiel
    for a, b in (((35, 62), (10, 50)), ((35, 62), (60, 50)), ((30, 96), (20, 128)), ((40, 96), (50, 128))):   # Arme, Beine
        c.capsule(a, b, 17, GINGER, lw=4)
    c.rrect(19, 46, 51, 104, 13, GINGER, lw=4, sh=(0.12, 0.2))                         # Rumpf
    c.ell(35, 27, 19, 19, GINGER, lw=4, sh=(0.14, 0.2))                                # Kopf
    for a, b in (((35, 62), (12, 51)), ((35, 62), (58, 51)), ((30, 96), (21, 126)), ((40, 96), (49, 126))):   # Konturen im Inneren schliessen
        c.capsule(a, b, 10, GINGER, lw=0)
    c.rrect(23, 50, 47, 100, 10, GINGER, lw=0)
    c.ell(28, 23, 2.6, 2.6, INK, lw=0)                                                 # Gesicht
    c.ell(42, 23, 2.6, 2.6, INK, lw=0)
    c.arc((26, 22, 44, 38), 20, 160, ICING, 3)
    for y, col in ((60, CANDY_R), (74, CANDY_G), (88, CANDY_R)):                       # Knoepfe
        c.ell(35, y, 4, 4, col, lw=2)
    for (x0, y0), (x1, y1) in (((9, 46), (15, 56)), ((61, 46), (55, 56)), ((17, 120), (26, 124)), ((53, 120), (44, 124))):   # Zuckerguss-Baender
        c.line([(x0, y0), (x1, y1)], ICING, 4)
    c.glint(27, 15, 6, 3, 110, rot=-20)
    G.OUT = RES / "krampusmarket"
    c.save("task_krampus_gingerbread.png")
    G.OUT = RES / "polarwinter"          # Christmas Eve Express: "Taste the Cookies" nutzt denselben Lebkuchen
    c.save("task_polarwinter_cookie.png")


def grate_bits():
    """Teile fuer den Baustein grate (liegen auf dem Gitter, +-35 Grad gedreht): Schneeklumpen, Eiszapfen, Eisbrocken."""
    c = C(96, 96)                                                          # Schneeklumpen (ersetzt das Laub)
    for x, y, r in ((40, 56, 26), (62, 46, 20), (30, 38, 16), (58, 66, 18)):
        c.ell(x, y + 2, r, r * 0.86, SNOW_D, lw=4)
    for x, y, r in ((40, 56, 26), (62, 46, 20), (30, 38, 16), (58, 66, 18)):
        c.ell(x, y - 1, r - 3, r * 0.86 - 4, SNOW, lw=0)
    c.glint(32, 34, 7, 4, 150, rot=-20)
    G.OUT = RES / "glacier"
    c.save("task_glacier_snowclump.png")
    c = C(110, 60)                                                         # Eiszapfen, liegend (ersetzt den Zweig)
    c.poly([(8, 16), (20, 10), (104, 30), (20, 50), (8, 44)], ICE, lw=4)
    c.poly([(14, 20), (22, 16), (84, 29), (22, 30)], ICE_L, lw=0)
    c.line([(30, 38), (70, 33)], (132, 180, 212, 255), 2)
    G.OUT = RES / "glacier"
    c.save("task_glacier_icicle.png")
    c = C(96, 96)                                                          # Eisbrocken (Krampus Market, ersetzt das Laub)
    c.poly([(14, 62), (22, 30), (48, 12), (78, 26), (84, 60), (58, 84), (30, 82)], ICE, lw=4)
    c.poly([(22, 30), (48, 12), (78, 26), (50, 38)], ICE_L, lw=0)
    c.poly([(50, 38), (78, 26), (84, 60), (58, 84)], (140, 188, 220, 255), lw=0)
    c.line([(22, 30), (50, 38), (58, 84)], (110, 160, 196, 255), 2)
    c.line([(50, 38), (78, 26)], (110, 160, 196, 255), 2)
    c.poly([(14, 62), (22, 30), (48, 12), (78, 26), (84, 60), (58, 84), (30, 82)], None, lw=4)
    c.glint(40, 24, 9, 4, 170, rot=-25)
    G.OUT = RES / "krampusmarket"
    c.save("task_krampus_icechunk.png")


def glacier_weather_icons():
    """Fuenf Wettersymbole (Baustein audio, ersetzen die Exponat-Symbole): Kachel wie in Atlas, 110 x 110."""
    CLOUD, CLOUD_D = (236, 242, 250, 255), (150, 164, 186, 255)
    SUN = (250, 200, 70, 255)

    def cloud(c, x, y, s=1.0, col=CLOUD):
        for dx, dy, r in ((-16, 4, 13), (0, -6, 17), (17, 3, 13)):
            c.ell(x + dx * s, y + dy * s, r * s, r * s, col, lw=4)
        c.rrect(x - 24 * s, y + 2 * s, x + 26 * s, y + 16 * s, 7 * s, col, lw=4)
        for dx, dy, r in ((-16, 4, 13), (0, -6, 17), (17, 3, 13)):
            c.ell(x + dx * s, y + dy * s, r * s - 3, r * s - 3, col, lw=0)
        c.rrect(x - 21 * s, y + 4 * s, x + 23 * s, y + 13 * s, 5 * s, col, lw=0)

    for name in ("sun", "snow", "storm", "wind", "fog"):
        c = C(110, 110)
        c.rrect(6, 10, 104, 108, 16, (0, 0, 0, 90), lw=0)
        c.rrect(6, 6, 104, 104, 16, (226, 238, 248, 255), lw=5, sh=(0.06, 0.12))
        c.rrect(14, 14, 96, 96, 10, None, lw=2, outline=(170, 196, 220, 255))
        if name == "sun":
            for k in range(8):
                a = math.radians(k * 45)
                c.capsule((55 + math.cos(a) * 26, 55 + math.sin(a) * 26), (55 + math.cos(a) * 36, 55 + math.sin(a) * 36), 7, SUN, lw=3)
            c.ell(55, 55, 19, 19, SUN, lw=4, sh=(0.15, 0.2))
        elif name == "snow":
            cloud(c, 55, 40)
            for x, y in ((36, 72), (55, 82), (74, 72)):
                for k in range(3):
                    a = math.radians(k * 60)
                    c.line([(x - math.cos(a) * 8, y - math.sin(a) * 8), (x + math.cos(a) * 8, y + math.sin(a) * 8)], (90, 150, 210, 255), 3)
        elif name == "storm":
            cloud(c, 55, 38, col=CLOUD_D)
            c.poly([(58, 54), (40, 76), (53, 76), (46, 96), (72, 68), (58, 68), (66, 54)], SUN, lw=4)
        elif name == "wind":
            for y, x1, r in ((40, 78, 9), (58, 88, 10), (76, 68, 8)):
                c.line([(22, y), (x1, y)], INK, 9)
                c.arc([x1 - r, y - 2 * r, x1 + r, y], 270, 90, INK, 9)
                c.line([(22, y), (x1, y)], (120, 170, 220, 255), 4)
                c.arc([x1 - r + 2.5, y - 2 * r + 2.5, x1 + r - 2.5, y - 2.5], 270, 90, (120, 170, 220, 255), 4)
        else:
            cloud(c, 55, 36, 0.9)
            for y, x0, x1 in ((62, 24, 86), (74, 32, 78), (86, 24, 86)):
                c.capsule((x0, y), (x1, y), 8, CLOUD_D, lw=3)
        G.OUT = RES / "glacier"
        c.save(f"task_glacier_icon_{name}.png")


def krampus_crows():
    """Baustein moths auf dem Markt: Nachtmarkt als Hintergrund, Kraehe statt Motte, Sack statt Glas."""
    c, m = night_scene((14, 18, 44), (40, 50, 86), frame=(58, 40, 30, 255), stars=50, star_y=170, seed=12)
    moon(c, 120, 80, 24)
    c.poly([(300, 300), (300, 150), (330, 60), (360, 150), (360, 300)], (26, 30, 52, 255), lw=0)     # Kirchturm als Silhouette
    c.rrect(318, 170, 342, 206, 10, (230, 190, 100, 255), lw=0)
    for x, w in ((60, 150), (430, 120), (560, 130)):                                                 # Giebel dahinter
        c.poly([(x, 300), (x, 220), (x + w / 2, 170), (x + w, 220), (x + w, 300)], (30, 34, 58, 255), lw=0)
        c.poly([(x - 6, 222), (x + w / 2, 166), (x + w + 6, 222), (x + w / 2, 180)], (206, 220, 238, 255), lw=0)
        c.rrect(x + w / 2 - 12, 232, x + w / 2 + 12, 262, 3, (230, 190, 100, 255), lw=0)
    c.rrect(30, 384, 690, 490, 0, (214, 226, 242, 255), lw=0)                                         # Schnee auf dem Platz
    gm, gd = c.mask()
    gd.rectangle([30 * S, 384 * S, 690 * S, 490 * S], fill=255)
    c.mottle(0.04, 14, seed=27, mask=gm)
    c.shade(gm, 0.0, 0.18)
    for i, (x, col) in enumerate(((50, CANDY_R), (270, CANDY_G), (490, CANDY_R))):                    # drei Buden
        c.rrect(x + 10, 296, x + 170, 392, 4, (112, 74, 44, 255), lw=4, sh=(0.1, 0.25))
        c.rrect(x + 24, 312, x + 156, 352, 3, (40, 28, 22, 255), lw=4)
        c.glow(x + 90, 332, 60, 22, (255, 200, 110, 70), 12)
        for k in range(4):                                                                            # Ware im Fenster
            c.ell(x + 44 + k * 30, 340, 8, 8, (STARGOLD, CANDY_R, ICING, CANDY_G)[(k + i) % 4], lw=2)
        c.rrect(x + 10, 356, x + 170, 368, 3, (150, 100, 60, 255), lw=4)
        aw = [(x - 4, 296), (x + 20, 250), (x + 160, 250), (x + 184, 296)]                            # gestreifte Markise
        c.poly(aw, ICING, lw=4)
        for k in range(0, 8, 2):
            xa, xb = x - 4 + k * 23.5, x - 4 + (k + 1) * 23.5
            ta, tb = x + 20 + k * 17.5, x + 20 + (k + 1) * 17.5
            c.poly([(xa, 296), (ta, 250), (tb, 250), (xb, 296)], col, lw=0)
        c.poly(aw, None, lw=4)
        c.rrect(x + 14, 240, x + 166, 254, 7, (236, 244, 252, 255), lw=3)                             # Schnee auf dem Dach
    pts = [(40 + k * 16, 214 + 16 * math.sin(k * 0.33)) for k in range(41)]                           # Lichterkette
    c.line(pts, (30, 30, 40, 255), 2)
    for k, (x, y) in enumerate(pts[::2]):
        col = (STARGOLD, CANDY_R, CANDY_G, (110, 170, 240, 255))[k % 4]
        c.glow(x, y + 5, 9, 9, col[:3] + (70,), 5)
        c.ell(x, y + 5, 3.6, 3.6, col, lw=1)
    clip(c, m)
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    c.vignette(0.35, 26, 26, 694, 494)
    G.OUT = RES / "krampusmarket"
    c.save("task_krampus_market.png")
    c = C(90, 70)                                                                                     # Kraehe im Flug, schaut nach rechts
    BLACK, SHEEN, RIM = (46, 48, 64, 255), (96, 104, 134, 255), (176, 186, 212, 255)   # helle Kontur: sonst verschwindet sie im Nachthimmel
    c.poly([(40, 34), (20, 8), (10, 12), (14, 24), (6, 26), (16, 36), (30, 42)], BLACK, lw=3, outline=RIM)        # hinterer Fluegel
    c.poly([(8, 44), (22, 36), (30, 46), (16, 54)], BLACK, lw=3, outline=RIM)                                      # Schwanz
    c.ell(42, 44, 22, 12, BLACK, lw=3, outline=RIM)                                                                # Rumpf
    c.ell(64, 36, 11, 10, BLACK, lw=3, outline=RIM)                                                                # Kopf
    c.poly([(73, 33), (88, 38), (73, 42)], (236, 180, 60, 255), lw=3, outline=RIM)                                 # Schnabel
    c.poly([(34, 40), (44, 8), (56, 6), (54, 18), (64, 16), (58, 30), (52, 42)], BLACK, lw=3, outline=RIM)        # vorderer Fluegel
    c.line([(44, 14), (48, 34)], SHEEN, 2)
    c.line([(54, 20), (54, 34)], SHEEN, 2)
    c.ell(66, 34, 2.6, 2.6, ICING, lw=0)
    c.ell(66.6, 34, 1.2, 1.2, INK, lw=0)
    c.save("task_krampus_crow.png")
    c = C(130, 160)                                                                                   # offener Jutesack
    JUTE, JUTE_D = (150, 112, 70, 255), (112, 80, 48, 255)
    c.poly([(26, 44), (14, 110), (22, 148), (108, 148), (116, 110), (104, 44)], JUTE, lw=5, sh=(0.1, 0.25))
    sm, sd = c.mask()
    sd.polygon([(v[0] * S, v[1] * S) for v in ((26, 44), (14, 110), (22, 148), (108, 148), (116, 110), (104, 44))], fill=255)
    c.mottle(0.08, 6, seed=3, mask=sm)
    c.ell(65, 42, 44, 16, JUTE_D, lw=5)                                                               # Oeffnung
    c.ell(65, 44, 36, 11, (40, 28, 22, 255), lw=0)
    c.rrect(46, 92, 84, 124, 4, (176, 138, 92, 255), lw=3)                                            # Flicken
    for x in (52, 62, 72, 80):
        c.line([(x, 90), (x - 3, 96)], (60, 44, 30, 255), 2)
    c.capsule((22, 62), (10, 84), 6, (206, 180, 130, 255), lw=3)                                      # Kordel
    c.save("task_krampus_sack.png")


def sky_image(w, h, top, bottom, power=1.0):
    arr = np.zeros((h * S, w * S, 4), dtype=np.float32)
    t = ((np.arange(h * S) / (h * S)) ** power)[:, None, None]
    arr[..., :3] = np.array(top[:3], dtype=np.float32) * (1 - t) + np.array(bottom[:3], dtype=np.float32) * t
    arr[..., 3] = 255
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def glacier_gondola_view():
    """Rundes Bild (Baustein projector, ersetzt den Sternenhimmel): Gondel am Seil vor der Bergkulisse, 440 x 440."""
    s = C(440, 440)
    s.img = sky_image(440, 440, (96, 158, 222), (214, 234, 250), 0.7)
    s.d = ImageDraw.Draw(s.img)
    for x, y, k in ((90, 80, 1.0), (330, 60, 0.8), (250, 130, 0.6)):                                  # Wolken
        for dx, dy, r in ((-26, 5, 15), (-4, -6, 21), (22, 2, 16)):
            s.ell(x + dx * k, y + dy * k, r * k * 1.3, r * k * 0.85, (255, 255, 255, 235), lw=0)
    for pts, col, cap in (([(0, 300), (70, 190), (130, 250), (210, 130), (290, 240), (350, 170), (440, 280), (440, 440), (0, 440)], (132, 150, 184, 255), True),
                          ([(0, 340), (90, 270), (170, 320), (260, 250), (340, 310), (440, 262), (440, 440), (0, 440)], (176, 194, 220, 255), False)):
        s.poly(pts, col, lw=4)
        if cap:
            for px, py in ((70, 190), (210, 130), (350, 170)):
                s.poly([(px, py), (px + 24, py + 34), (px + 10, py + 26), (px, py + 40), (px - 12, py + 24), (px - 24, py + 34)], SNOW, lw=0)
    s.poly([(0, 360), (120, 338), (260, 362), (440, 332), (440, 440), (0, 440)], SNOW, lw=4, outline=(150, 176, 206, 255))   # Schneehang
    for x, y, h in ((40, 392, 70), (88, 372, 50), (380, 366, 56), (416, 392, 78), (330, 350, 36)):
        fir(s, x, y, h, FIR, snow=SNOW)
    px, py = 96, 150                                                                                  # Stuetze
    s.poly([(px - 9, 352), (px - 4, py), (px + 4, py), (px + 9, 352)], (84, 92, 104, 255), lw=4)
    s.rrect(px - 26, py - 8, px + 26, py + 4, 4, (84, 92, 104, 255), lw=4)
    cable = [(0, 118), (px, py - 8), (440, 250)]
    s.line(cable, INK, 5)
    s.line(cable, (196, 204, 216, 255), 2)
    gx = 270                                                                                          # Gondel haengt am Seil
    gy = py - 8 + (250 - (py - 8)) * (gx - px) / (440 - px)
    s.line([(gx, gy), (gx, gy + 34)], INK, 6)
    s.rrect(gx - 12, gy - 5, gx + 12, gy + 5, 4, (84, 92, 104, 255), lw=3)
    s.rrect(gx - 46, gy + 30, gx + 46, gy + 100, 14, CANDY_R, lw=6, sh=(0.14, 0.24))
    s.rrect(gx - 38, gy + 40, gx + 38, gy + 68, 6, (206, 232, 250, 255), lw=4)
    s.line([(gx, gy + 40), (gx, gy + 68)], INK, 4)
    s.rrect(gx - 46, gy + 76, gx + 46, gy + 84, 0, ICING, lw=0)
    s.rrect(gx - 46, gy + 30, gx + 46, gy + 100, 14, None, lw=6)
    s.glint(gx - 22, gy + 50, 9, 4, 150, rot=-30)
    c = C(440, 440)
    m, md = c.mask()
    md.ellipse([12 * S, 12 * S, 428 * S, 428 * S], fill=255)
    c.ell(220, 220, 212, 212, (60, 90, 130, 255), lw=8)
    c.img.paste(s.img, (0, 0), m)
    c.d = ImageDraw.Draw(c.img)
    c.vignette(0.22, 8, 8, 432, 432, power=3)
    c.ell(220, 220, 212, 212, None, lw=8)
    c.ell(220, 220, 204, 204, None, lw=2, outline=(150, 176, 206, 255))
    G.OUT = RES / "glacier"
    c.save("task_glacier_gondola_view.png")


def krampus_trammap():
    """Stadtplan (Baustein patrol, ersetzt die Wanderkarte): Ringstrasse, Trambahnlinie, Fluss; oben heller Titelstreifen."""
    paper, paper_l, paper_d = (232, 222, 196, 255), (246, 240, 222, 255), (186, 170, 132, 255)
    block, block_d = (206, 190, 160, 255), (160, 142, 110, 255)
    c = C(720, 520)
    c.rrect(40, 34, 680, 494, 20, (0, 0, 0, 100), lw=0)
    c.rrect(40, 30, 680, 490, 20, paper, lw=8, sh=(0.04, 0.08))
    m, md = c.mask()
    md.rounded_rectangle([44 * S, 34 * S, 676 * S, 486 * S], 20 * S, fill=255)
    c.mottle(0.05, 12, seed=9, mask=m)
    c.rrect(52, 42, 668, 84, 10, paper_l, lw=2, outline=paper_d)                                      # Titelstreifen
    rnd = random.Random(77)
    for gy in range(104, 460, 46):                                                                    # Haeuserblocks im Raster
        x = 64
        while x < 640:
            w = rnd.choice((44, 58, 72))
            if x + w > 656: break
            if not (300 < x + w / 2 < 420 and 230 < gy + 18 < 330):                                   # Marktplatz bleibt frei
                c.rrect(x, gy, x + w, gy + 34, 4, block, lw=2, outline=block_d)
            x += w + 12
    river = [(x, 440 - 0.42 * (x - 56) + 16 * math.sin(x / 60)) for x in range(56, 668, 18)]
    c.line(river, (116, 158, 200, 255), 16)
    c.line(river, (172, 206, 234, 255), 9)
    ring = [(360 + 236 * math.cos(math.radians(a)), 284 + 150 * math.sin(math.radians(a))) for a in range(0, 361, 8)]
    c.line(ring, block_d, 12)                                                                         # Ringstrasse
    c.line(ring, paper_l, 7)
    tram = [(70, 150), (190, 170), (300, 250), (360, 284), (430, 320), (540, 400), (650, 420)]
    c.line(tram, INK, 8)                                                                              # Trambahn
    c.line(tram, CANDY_R, 4)
    for x, y in tram:
        c.ell(x, y, 7, 7, ICING, lw=3)
    c.rrect(322, 250, 398, 318, 8, (240, 232, 206, 255), lw=3, outline=block_d)                       # Marktplatz mit Baum
    fir(c, 360, 306, 44, FIR)
    c.poly([(360, 254), (363, 261), (370, 261), (364, 266), (367, 273), (360, 269), (353, 273), (356, 266), (350, 261), (357, 261)], STARGOLD, lw=1)
    c.rrect(560, 150, 584, 196, 3, (150, 150, 162, 255), lw=3)                                        # Kirche
    c.poly([(556, 152), (572, 122), (588, 152)], (110, 110, 124, 255), lw=3)
    c.rrect(52, 92, 668, 478, 12, None, lw=2, outline=paper_d)
    c.ell(104, 436, 26, 26, (244, 238, 220, 255), lw=3)                                               # Kompassrose
    c.poly([(104, 414), (110, 436), (104, 458), (98, 436)], (200, 60, 50, 255), lw=2)
    c.poly([(82, 436), (104, 430), (126, 436), (104, 442)], (120, 110, 90, 255), lw=2)
    G.OUT = RES / "krampusmarket"
    c.save("task_krampus_trammap.png")


def krampus_rooftop_target():
    """Peilziel (Baustein binoculars, ersetzt den Hirsch): Krampus mit Hoernern hockt auf einem Dachfirst, schaut nach rechts."""
    c = C(160, 130)
    FUR, FUR_L, RIM = (50, 42, 56, 255), (92, 80, 100, 255), (190, 196, 220, 255)   # helle Kontur gegen den Nachthimmel
    HORN = (216, 200, 164, 255)
    c.poly([(4, 128), (80, 100), (156, 128)], (78, 54, 60, 255), lw=4, outline=RIM)                   # First
    c.poly([(26, 120), (80, 99), (134, 120), (112, 117), (80, 107), (48, 117)], SNOW, lw=0)
    c.capsule((40, 88), (18, 66), 7, FUR, lw=3, outline=RIM)                                          # Schwanz mit Quaste
    c.ell(16, 62, 7, 7, FUR_L, lw=2, outline=RIM)
    c.ell(66, 82, 30, 24, FUR, lw=4, outline=RIM)                                                     # geduckter Rumpf
    for x, y in ((42, 68), (52, 62), (64, 58)):                                                       # Fellzacken am Ruecken
        c.poly([(x - 2, y + 6), (x - 8, y - 6), (x + 8, y + 2)], FUR, lw=3, outline=RIM)
    c.ell(66, 82, 26, 20, FUR, lw=0)
    c.ell(52, 98, 17, 12, FUR, lw=3, outline=RIM)                                                     # Schenkel und Huf
    c.capsule((58, 107), (80, 108), 8, (30, 26, 34, 255), lw=3, outline=RIM)
    c.capsule((84, 80), (110, 98), 10, FUR, lw=3, outline=RIM)                                        # Arm mit Klauen
    for dx in (-4, 2, 8):
        c.line([(110 + dx, 99), (113 + dx, 108)], RIM, 2)
    for pts in (((96, 36), (88, 18), (96, 5), (110, 2)), ((107, 34), (104, 18), (114, 6), (128, 6))): # Hoerner, vorn gebogen
        c.line(list(pts), RIM, 10)
        c.line(list(pts), HORN, 5)
    c.poly([(90, 38), (80, 28), (96, 32)], FUR, lw=3, outline=RIM)                                    # Ohr
    c.ell(100, 48, 17, 16, FUR, lw=4, outline=RIM)                                                    # Kopf
    c.poly([(111, 44), (132, 51), (113, 59)], FUR, lw=3, outline=RIM)                                 # Schnauze
    c.ell(103, 50, 12, 11, FUR, lw=0)
    c.line([(119, 56), (121, 66), (118, 76)], CANDY_R, 5)                                             # rote Zunge
    c.glow(106, 44, 7, 7, (255, 190, 60, 120), 3)
    c.ell(106, 44, 3.6, 3.2, (255, 200, 70, 255), lw=1)                                               # gluehendes Auge
    for x in (58, 70, 80):
        c.line([(x, 78), (x - 3, 88)], FUR_L, 2)
    G.OUT = RES / "krampusmarket"
    c.save("task_krampus_krampus.png")


def krampus_rooftops():
    """Daecher und Giebel des Marktes bei Nacht, breit (Baustein binoculars, 1600 x 520); das Ziel sitzt bei y 300."""
    rnd = random.Random(19)
    c = C(1600, 520)
    c.img = sky_image(1600, 520, (12, 16, 42), (58, 62, 104), 0.8)
    c.d = ImageDraw.Draw(c.img)
    for _ in range(140):
        c.ell(rnd.uniform(0, 1600), rnd.uniform(0, 230), 1.5, 1.5, (255, 250, 230, 210), lw=0)
    c.glow(1240, 96, 70, 70, (255, 244, 200, 80), 24)
    c.ell(1240, 96, 34, 34, (250, 244, 214, 255), lw=0)
    for mx, my, mr in ((1230, 86, 7), (1250, 106, 4)):
        c.ell(mx, my, mr, mr, (222, 214, 184, 255), lw=0)
    rows = ((300, (30, 34, 60, 255), 96, 0.0), (368, (44, 46, 76, 255), 130, 0.55), (446, (62, 56, 78, 255), 170, 1.0))
    for ri, (base, col, w, lit) in enumerate(rows):
        x = -rnd.uniform(0, w)
        while x < 1600:
            ww = w * rnd.uniform(0.8, 1.3)
            rh = ww * rnd.uniform(0.34, 0.5)
            top = base - rh
            c.poly([(x, 520), (x, base), (x + ww / 2, top), (x + ww, base), (x + ww, 520)], col, lw=4 if ri else 0)
            snow = [(x - 5, base + 2), (x + ww / 2, top - 4), (x + ww + 5, base + 2), (x + ww * 0.78, base - rh * 0.34),
                    (x + ww / 2, top + 12), (x + ww * 0.22, base - rh * 0.34)]
            c.poly(snow, (204, 216, 236, 255) if ri else (120, 132, 170, 255), lw=3 if ri else 0)
            if rnd.random() < 0.5:                                                                    # Schornstein
                sx = x + ww * rnd.choice((0.25, 0.72))
                sy = base - rh * 0.45
                c.rrect(sx - 7, sy - 26, sx + 7, sy + 4, 2, dark(col, 0.8), lw=3 if ri else 0)
                c.rrect(sx - 9, sy - 30, sx + 9, sy - 24, 2, (204, 216, 236, 255), lw=2 if ri else 0)
            if ri:                                                                                    # erleuchtete Fenster
                for k in range(int(ww / 44)):
                    wx = x + 22 + k * 44
                    if rnd.random() < lit:
                        c.glow(wx, base + 30, 16, 16, (255, 200, 110, 60), 8)
                        c.rrect(wx - 9, base + 18, wx + 9, base + 44, 3, (240, 196, 104, 255), lw=3)
                        c.line([(wx, base + 18), (wx, base + 44)], INK, 2)
                    else:
                        c.rrect(wx - 9, base + 18, wx + 9, base + 44, 3, dark(col, 0.7), lw=3)
            x += ww + rnd.uniform(-8, 10)
        if ri == 0:                                                                                   # Kirchturm in der hinteren Reihe
            for tx in (420, 1040):
                c.poly([(tx - 26, 320), (tx - 26, 190), (tx, 110), (tx + 26, 190), (tx + 26, 320)], col, lw=0)
                c.ell(tx, 214, 12, 12, (240, 196, 104, 255), lw=0)
    G.OUT = RES / "krampusmarket"
    c.save("task_krampus_rooftops.png")


def krampus_telegraph():
    """Baustein trailcam auf dem Markt: Telegrafenapparat mit Lochstreifenschlitz (300 x 240) und Lochstreifen-Rolle (70 x 90)."""
    BRASS, BRASS_L, BRASS_D = (196, 160, 82, 255), (236, 206, 122, 255), (146, 112, 52, 255)
    c = C(300, 240)
    c.rrect(14, 150, 290, 234, 12, (0, 0, 0, 80), lw=0)
    c.rrect(12, 144, 288, 228, 12, (112, 74, 44, 255), lw=6, sh=(0.14, 0.24))                         # Holzsockel
    c.rrect(104, 182, 196, 208, 6, (24, 20, 20, 255), lw=5)                                           # Schlitz bei (150|195)
    c.rrect(110, 187, 190, 193, 2, (60, 52, 50, 255), lw=0)
    c.poly([(128, 176), (150, 164), (172, 176)], STARGOLD, lw=3)                                      # Pfeil zum Schlitz
    c.rrect(30, 60, 124, 150, 10, BRASS, lw=6, sh=(0.2, 0.24))                                        # Schreibwerk
    c.ell(77, 100, 28, 28, (236, 228, 204, 255), lw=5)                                                # Papierrad
    c.ell(77, 100, 9, 9, BRASS_D, lw=4)
    for k in range(8):
        a = math.radians(k * 45)
        c.ell(77 + math.cos(a) * 19, 100 + math.sin(a) * 19, 2.4, 2.4, INK, lw=0)
    c.rrect(150, 96, 236, 150, 8, (58, 96, 74, 255), lw=6, sh=(0.2, 0.24))                            # Spule
    for x in range(160, 232, 9):
        c.line([(x, 100), (x, 146)], (196, 120, 60, 255), 4)
    c.rrect(150, 96, 236, 150, 8, None, lw=6)
    c.capsule((176, 74), (270, 58), 9, BRASS_L, lw=4, sh=(0.2, 0.2))                                  # Taste mit Knopf
    c.ell(270, 52, 14, 10, (40, 36, 40, 255), lw=4)
    c.rrect(186, 70, 198, 98, 3, BRASS_D, lw=4)
    for x, y in ((26, 216), (274, 216)):
        c.screw(x, y, 6, BRASS_L)
    c.glint(52, 74, 14, 5, 130, rot=-30)
    G.OUT = RES / "krampusmarket"
    c.save("task_krampus_telegraph.png")
    c = C(70, 90)
    c.ell(35, 34, 28, 28, (236, 228, 204, 255), lw=5, sh=(0.1, 0.2))                                  # aufgerollter Streifen
    for r in (20, 13):
        c.ell(35, 34, r, r, None, lw=2, outline=(186, 170, 132, 255))
    c.ell(35, 34, 7, 7, (112, 74, 44, 255), lw=3)
    c.poly([(42, 58), (62, 58), (62, 86), (42, 86)], (246, 240, 222, 255), lw=4)                      # loses Ende mit Lochung
    for i, y in enumerate((64, 71, 78)):
        for j, x in enumerate((47, 52, 57)):
            if (i * 3 + j) % 4 != 1:
                c.ell(x, y, 1.6, 1.6, INK, lw=0)
    c.save("task_krampus_punchtape.png")


def krampus_kettles():
    """Baustein saw auf dem Markt: zwei Kessel von oben mit Kelle (je 300 x 300, drehen): Gluehwein und Punsch."""
    COPPER, COPPER_L, COPPER_D = (190, 112, 66, 255), (228, 158, 104, 255), (140, 76, 44, 255)
    for name, liquid, liquid_l in (("wine", (122, 30, 46, 255), (160, 50, 66, 255)), ("punch", (226, 128, 40, 255), (246, 170, 70, 255))):
        c = C(300, 300)
        for a in (20, 200):                                                                           # Henkel
            ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
            c.ell(150 + ca * 132, 150 + sa * 132, 20, 20, None, lw=14, outline=INK)
            c.ell(150 + ca * 132, 150 + sa * 132, 20, 20, None, lw=7, outline=COPPER_D)
        c.ell(150, 154, 126, 126, (0, 0, 0, 80), lw=0)
        c.ell(150, 150, 126, 126, COPPER, lw=7, sh=(0.2, 0.25))
        c.ell(150, 150, 104, 104, COPPER_D, lw=5)
        c.ell(150, 150, 100, 100, liquid, lw=0)
        c.arc([70, 70, 230, 230], 190, 300, liquid_l, 6)                                              # Strudel
        c.arc([96, 96, 204, 204], 20, 130, liquid_l, 5)
        if name == "wine":
            for x, y, r in ((104, 120, 22), (190, 190, 20)):                                          # Orangenscheiben
                c.ell(x, y, r, r, (240, 150, 50, 255), lw=4)
                c.ell(x, y, r - 6, r - 6, (252, 190, 90, 255), lw=0)
                for k in range(6):
                    a = math.radians(60 * k)
                    c.line([(x, y), (x + math.cos(a) * (r - 6), y + math.sin(a) * (r - 6))], (240, 150, 50, 255), 2)
            sx, sy = 98, 174                                                                          # Sternanis
            for k in range(8):
                a = math.radians(45 * k)
                c.poly([(sx, sy), (sx + math.cos(a - 0.3) * 10, sy + math.sin(a - 0.3) * 10), (sx + math.cos(a) * 20, sy + math.sin(a) * 20),
                        (sx + math.cos(a + 0.3) * 10, sy + math.sin(a + 0.3) * 10)], (112, 66, 32, 255), lw=2)
            c.capsule((126, 226), (166, 234), 8, (150, 92, 48, 255), lw=3)                             # Zimtstange
        else:
            for x, y, col in ((108, 112, (214, 54, 62, 255)), (196, 124, (214, 54, 62, 255)), (124, 196, (250, 220, 90, 255)), (186, 196, (214, 54, 62, 255)),
                              (150, 100, (250, 220, 90, 255))):                                       # Beeren und Zitronenstuecke
                c.ell(x, y, 11, 11, col, lw=3, sh=(0.2, 0.25))
                c.glint(x - 3, y - 4, 3, 2, 160)
        c.ell(150, 150, 104, 104, None, lw=5)
        c.capsule((150, 150), (268, 56), 13, (150, 152, 162, 255), lw=5, sh=(0.2, 0.2))               # Kelle, ragt ueber den Rand
        c.ell(150, 150, 30, 30, (190, 194, 204, 255), lw=5, sh=(0.25, 0.3))
        c.ell(150, 150, 20, 20, liquid_l, lw=3)
        c.glint(92, 62, 24, 7, 120, rot=40)
        G.OUT = RES / "krampusmarket"
        c.save(f"task_krampus_kettle_{name}.png")


def ring(prefix, i, R, base, deco):
    """Ring des Bausteins tomb (Kontrakt aus Atlas gen_tasks.tomb): Radius R, Band 62 breit, Loch transparent, Marke oben.
    deco(c, k, gx, gy, m, R) zeichnet das Feld k (0 = oben, im Uhrzeigersinn gegen die Mathematik: wie im Original)."""
    size = R * 2 + 16
    c = C(size, size)
    m = size // 2
    c.ell(m, m + 4, R, R, (0, 0, 0, 90), lw=0)
    c.ell(m, m, R, R, base, lw=7, sh=(0.1, 0.18))
    c.ell(m, m, R - 8, R - 8, None, lw=3, outline=G.light(base, 0.4))
    c.ell(m, m, R - 54, R - 54, None, lw=3, outline=dark(base, 0.8))
    c.ell(m, m, R - 62, R - 62, (0, 0, 0, 0), lw=6)
    c.d.ellipse([(m - R + 65) * S, (m - R + 65) * S, (m + R - 65) * S, (m + R - 65) * S], fill=(0, 0, 0, 0))
    for k in range(8):
        a = math.radians(90 + k * 45)
        deco(c, k, m + math.cos(a) * (R - 31), m - math.sin(a) * (R - 31), m, R)
    c.save(f"{prefix}{i}.png")


def teeth(c, m, R, col, n=32):
    """Zahnkerben am Aussenrand eines Rings."""
    for k in range(n):
        a = math.radians(360 / n * (k + 0.5))
        c.line([(m + math.cos(a) * (R - 12), m - math.sin(a) * (R - 12)), (m + math.cos(a) * (R - 3), m - math.sin(a) * (R - 3))], col, 5)


def krampus_clock():
    """Baustein tomb als Turmuhr ("Set the Clock"): Ziffernring mit XII oben, zwei Zahnringe, Zeigernabe."""
    BRASS, BRASS_L, BRASS_D = (196, 160, 82, 255), (236, 206, 122, 255), (146, 112, 52, 255)
    ENAMEL = (240, 234, 216, 255)
    G.OUT = RES / "krampusmarket"

    def face(c, k, gx, gy, m, R):
        if k == 0:
            c.rrect(gx - 30, gy - 22, gx + 30, gy + 22, 8, STARGOLD, lw=5, sh=(0.25, 0.3))
            G.label(c, gx, gy, "XII", 26, (96, 60, 16, 255))
        elif k % 2 == 0:
            G.label(c, gx, gy, {2: "IX", 4: "VI", 6: "III"}[k], 30, (40, 36, 44, 255))
        else:
            c.poly([(gx, gy - 12), (gx + 9, gy), (gx, gy + 12), (gx - 9, gy)], (40, 36, 44, 255), lw=0)
        if k == 0:
            for j in range(48):                                               # Minutenstriche am Rand
                a = math.radians(j * 7.5)
                c.line([(m + math.cos(a) * (R - 12), m - math.sin(a) * (R - 12)), (m + math.cos(a) * (R - 5), m - math.sin(a) * (R - 5))], (40, 36, 44, 255), 2)

    def gear(c, k, gx, gy, m, R):
        if k == 0:
            teeth(c, m, R, BRASS_D)
            c.ell(gx, gy, 22, 22, STARGOLD, lw=5, sh=(0.25, 0.3))
            c.poly([(gx, gy - 13), (gx + 11, gy + 8), (gx - 11, gy + 8)], (96, 60, 16, 255), lw=0)
        else:
            c.ell(gx, gy, 9, 9, BRASS_D, lw=3)
            c.ell(gx, gy, 3, 3, BRASS_L, lw=0)

    ring("task_krampus_clockring", 0, 260, ENAMEL, face)
    ring("task_krampus_clockring", 1, 190, BRASS, gear)
    ring("task_krampus_clockring", 2, 120, BRASS_D, gear)
    c = C(140, 140)
    c.ell(70, 70, 60, 60, BRASS, lw=7, sh=(0.2, 0.25))
    c.ell(70, 70, 50, 50, None, lw=3, outline=BRASS_D)
    c.capsule((70, 70), (70, 26), 9, (44, 56, 92, 255), lw=4)                 # Minutenzeiger auf zwoelf
    c.capsule((70, 70), (98, 82), 11, (44, 56, 92, 255), lw=4)                # Stundenzeiger
    c.ell(70, 70, 11, 11, BRASS_L, lw=4)
    c.save("task_krampus_clockcenter.png")


def glacier_liftgear():
    """Baustein tomb als Liftantrieb ("Restart the Lift"): drei Zahnkraenze aus Stahl, rote Marke oben, Achsnabe."""
    ST, ST_L, ST_D = (150, 160, 176, 255), (204, 212, 226, 255), (98, 108, 126, 255)
    G.OUT = RES / "glacier"

    def gear(c, k, gx, gy, m, R):
        if k == 0:
            teeth(c, m, R, ST_D, 40)
            c.rrect(gx - 24, gy - 22, gx + 24, gy + 22, 7, CANDY_R, lw=5, sh=(0.2, 0.3))
            c.poly([(gx, gy - 13), (gx + 12, gy + 9), (gx - 12, gy + 9)], ICING, lw=0)
        elif k % 2 == 0:
            c.screw(gx, gy, 11, ST_L, rot=30 + k * 20)
        else:
            c.rrect(gx - 10, gy - 4, gx + 10, gy + 4, 3, ST_D, lw=0)

    ring("task_glacier_gear", 0, 260, ST, gear)
    ring("task_glacier_gear", 1, 190, (128, 140, 160, 255), gear)
    ring("task_glacier_gear", 2, 120, ST, gear)
    c = C(140, 140)
    c.ell(70, 70, 60, 60, ST_D, lw=7, sh=(0.2, 0.25))
    for k in range(6):
        a = math.radians(60 * k + 30)
        c.screw(70 + math.cos(a) * 42, 70 + math.sin(a) * 42, 7, ST_L)
    c.ell(70, 70, 24, 24, ST_L, lw=5, sh=(0.3, 0.3))
    c.ell(70, 70, 9, 9, ST_D, lw=3)
    c.glint(50, 44, 12, 4, 150, rot=-30)
    c.save("task_glacier_hub.png")


def polarwinter_windows():
    """Christmas Eve Express, Baustein lanterns ("Light the Window Candles"): Wagenwand bei Nacht, vier Fenster mit Sims."""
    WINE, WINE_D = (122, 34, 44, 255), (88, 22, 32, 255)
    WOOD, WOOD_D = (112, 74, 44, 255), (78, 50, 30, 255)
    c = C(720, 520)
    frame_wood(c, (58, 40, 30, 255))
    c.rrect(26, 26, 694, 494, 14, WOOD_D, lw=4)
    m, md = c.mask()
    md.rounded_rectangle([30 * S, 30 * S, 690 * S, 490 * S], 11 * S, fill=255)
    layer = Image.new("RGBA", c.img.size, WOOD_D)
    d = ImageDraw.Draw(layer)
    for i, x in enumerate(range(30, 690, 44)):                                # Holzpaneele
        d.rectangle([x * S, 30 * S, (x + 42) * S, 490 * S], fill=WOOD if i % 2 == 0 else (104, 68, 40, 255))
    c.img.paste(layer, (0, 0), m)
    c.d = ImageDraw.Draw(c.img)
    c.grain(30, 30, 690, 490, 0.06, seed=9, freq=0.22, mask=m)
    rnd = random.Random(8)
    for x in LANTERN_X:                                                       # Fenster: Nacht mit Schnee, Tannen, Sims
        c.rrect(x - 62, 50, x + 62, 236, 16, (16, 22, 50, 255), lw=6)
        for _ in range(16):
            c.ell(x + rnd.uniform(-52, 52), rnd.uniform(60, 190), 2, 2, (236, 244, 255, 230), lw=0)
        c.poly([(x - 59, 233), (x - 59, 200), (x - 20, 184), (x + 24, 198), (x + 59, 186), (x + 59, 233)], (190, 206, 230, 255), lw=0)
        for fx, fh in ((x - 36, 46), (x + 34, 56)):
            fir(c, fx, 204, fh, (22, 44, 40, 255))
        c.rrect(x - 62, 50, x + 62, 236, 16, None, lw=6)
        c.line([(x, 54), (x, 232)], INK, 4)
        c.rrect(x - 74, 232, x + 74, 250, 6, STARGOLD, lw=5, sh=(0.2, 0.25))  # Messingsims, darauf steht die Kerze
    c.rrect(30, 306, 690, 322, 4, STARGOLD, lw=4, sh=(0.2, 0.2))              # Gepaeckstange
    for x in range(40, 690, 132):                                             # Polsterbaenke
        c.rrect(x, 344, x + 118, 490, 16, WINE, lw=5, sh=(0.1, 0.25))
        for bx in (x + 30, x + 59, x + 88):
            for by in (376, 420):
                c.ell(bx, by, 4, 4, WINE_D, lw=0)
    c.vignette(0.45, 26, 26, 694, 494)
    c.glow(360, 70, 300, 90, (255, 214, 140, 16), 40)
    c.rrect(26, 26, 694, 494, 14, None, lw=4)
    G.OUT = RES / "polarwinter"
    c.save("task_polarwinter_windows.png")


def main():
    glacier_panel()
    krampus_panel()
    glacier_slope_night()
    glacier_alpine_meadow()
    krampus_church()
    krampus_gingerbread()
    grate_bits()
    glacier_weather_icons()
    krampus_crows()
    glacier_gondola_view()
    krampus_trammap()
    krampus_rooftop_target()
    krampus_rooftops()
    krampus_telegraph()
    krampus_kettles()
    krampus_clock()
    glacier_liftgear()
    polarwinter_windows()


if __name__ == "__main__":
    main()
