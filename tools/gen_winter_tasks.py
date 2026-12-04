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

from PIL import Image, ImageChops, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ATLAS = HERE.parent.parent / "UnknownsAtlas"
sys.path.insert(0, str(ATLAS / "tools"))
import gen_tasks as G                                           # noqa: E402
from gen_tasks import C, S, INK, frame_wood                     # noqa: E402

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


if __name__ == "__main__":
    main()
