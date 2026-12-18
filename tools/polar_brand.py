# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# polar_brand.py - Kartenknopf und Kartensymbol des Christmas Eve Express.
#
# Beide entstehen aus den Bildern der Zugkarte von Unknown's Atlas (assets/train/button_train.png, icon_train.png),
# damit der Knopf zur Familie der uebrigen Karten passt. Der Winter legt darueber:
#   Knopf   Schriftzug etwas kleiner nach oben, darunter die Zeile "CHRISTMAS EVE", eine Lichterkette am oberen Rand,
#           ein Stern ueber der Vignette
#   Symbol  Kranz mit Schleife an der Rauchkammertuer, bunte Lichter in den Tannen, Stern auf der linken Tanne
# Aufruf:  python polar_brand.py [zielordner]     (ohne Ordner: Resources/maps/polarwinter)
# Ergebnis ist bei gleichem Eingang bytegleich (fester Zufall).

import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).resolve().parent
CC = HERE.parent
SRC = CC.parent / "UnknownsAtlas" / "assets" / "train"
OUT = CC / "Resources" / "maps" / "polarwinter"
S = 4                                    # Ueberabtastung fuer alles Gezeichnete
BG = (8, 8, 12, 255)                     # Grund des Atlas-Knopfs
OL = (24, 22, 30, 255)                   # Umrissfarbe
BULBS = [(240, 70, 70), (255, 200, 80), (90, 200, 110), (90, 150, 255), (255, 120, 200)]


def font(px):
    for name in ("ARLRDBD.TTF", "arialbd.ttf"):
        try:
            return ImageFont.truetype(name, px)
        except OSError:
            pass
    return ImageFont.load_default()


def star(d, cx, cy, r, fill, ol_w):
    pts = []
    for k in range(10):
        a = -math.pi / 2 + k * math.pi / 5
        rr = r if k % 2 == 0 else r * 0.45
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    d.polygon(pts, fill=fill, outline=OL)
    d.line(pts + [pts[0]], fill=OL, width=ol_w, joint="curve")


def glow(size, spots):
    """Weiche Lichtflecken: spots = [(x, y, radius, (r, g, b), alpha)] in Zielpixeln."""
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for x, y, r, col, a in spots:
        d.ellipse([x - r, y - r, x + r, y + r], fill=(*col, a))
    return layer.filter(ImageFilter.GaussianBlur(max(1.0, max(s[2] for s in spots) * 0.5)))


def bulb(d, x, y, r, col):
    d.ellipse([x - r, y - r, x + r, y + r], fill=(*col, 255), outline=OL, width=max(1, int(r * 0.32)))
    d.ellipse([x - r * 0.45, y - r * 0.55, x - r * 0.05, y - r * 0.15], fill=(255, 255, 255, 220))


def button():
    src = Image.open(SRC / "button_train.png").convert("RGBA")
    W, H = src.size                                   # 1000 x 250
    # Schriftzug ausschneiden, Innenflaeche rechts der Vignette leeren, verkleinert weiter oben wieder einsetzen
    box = (300, 14, 930, 232)
    word = src.crop(box)
    out = src.copy()
    ImageDraw.Draw(out).rectangle([252, 14, 984, 235], fill=BG)
    k = 0.80
    small = word.resize((int(word.width * k), int(word.height * k)), Image.LANCZOS)
    wx = int(618 - small.width / 2)
    out.alpha_composite(small, (wx, 16))

    big = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    # Schneeflocken auf dem dunklen Grund (die alten lagen im geleerten Feld)
    rnd = random.Random(24)
    for _ in range(26):
        x, y, r = rnd.uniform(262, 976), rnd.uniform(22, 228), rnd.uniform(1.6, 3.6)
        d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=(240, 246, 255, rnd.randint(150, 230)))
    # Zeile "CHRISTMAS EVE": rot mit weissem Rand, gesperrt, mittig unter dem Schriftzug
    f = font(35 * S)
    text, gap = "CHRISTMAS EVE", 6 * S
    widths = [d.textlength(c, font=f) for c in text]
    total = sum(widths) + gap * (len(text) - 1)
    x, y = 618 * S - total / 2, 224 * S
    for c, w in zip(text, widths):
        d.text((x + 2 * S, y + 3 * S), c, font=f, fill=(70, 10, 20, 255), anchor="ls", stroke_width=5 * S, stroke_fill=(70, 10, 20, 255))
        x += w + gap
    x = 618 * S - total / 2
    for c, w in zip(text, widths):
        d.text((x, y), c, font=f, fill=(226, 44, 52, 255), anchor="ls", stroke_width=4 * S, stroke_fill=(255, 250, 240, 255))
        x += w + gap
    # Lichterkette am oberen Rand: durchhaengende Schnur von der Vignette bis zum rechten Rand
    pts, lamps = [], []
    x0, x1, n = 232, 978, 7
    for i in range(0, 201):
        t = i / 200
        xx = x0 + (x1 - x0) * t
        sag = math.sin(t * n * math.pi)
        yy = 21 + 9 * abs(sag)
        pts.append((xx * S, yy * S))
    d.line(pts, fill=(96, 110, 96, 255), width=int(1.8 * S), joint="curve")
    spots = []
    for j in range(n * 2 + 1):
        t = j / (n * 2)
        xx = x0 + (x1 - x0) * t
        yy = 21 + 9 * abs(math.sin(t * n * math.pi)) + 5
        if 300 < xx < 940 and j % 2 == 0:
            continue                                # ueber dem Schriftzug nur die tiefen Punkte besetzen
        col = BULBS[j % len(BULBS)]
        lamps.append((xx, yy, col))
        spots.append((xx, yy, 12, col, 150))
    for xx, yy, col in lamps:
        bulb(d, xx * S, yy * S, 5.6 * S, col)
    # Stern ueber der Vignette
    star(d, 205 * S, 44 * S, 21 * S, (255, 214, 90, 255), int(2.2 * S))
    spots.append((205, 44, 26, (255, 220, 120), 120))
    out.alpha_composite(glow((W, H), spots))
    out.alpha_composite(big.resize((W, H), Image.LANCZOS))
    # nichts ueber den weissen Rahmen hinaus: Alpha der Vorlage bleibt
    out.putalpha(src.getchannel("A"))
    return out


def icon():
    src = Image.open(SRC / "icon_train.png").convert("RGBA")
    W, H = src.size                                   # 256 x 256
    out = src.copy()
    big = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    # Kranz um die Rauchkammertuer (Mitte 128|140, die Tuer hat etwa 42 px Radius)
    cx, cy, R = 128, 141, 47
    rnd = random.Random(7)
    for ring, (rad, col) in enumerate(((R, (22, 78, 44)), (R - 1, (38, 118, 62)), (R + 0.5, (58, 150, 80)))):
        n = 30
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * ring) / n
            rr = rad + rnd.uniform(-2.2, 2.2)
            x, y, r = cx + math.cos(a) * rr, cy + math.sin(a) * rr, rnd.uniform(5.2, 7.2) - ring * 1.1
            if ring == 0:
                d.ellipse([(x - r - 1.6) * S, (y - r - 1.6) * S, (x + r + 1.6) * S, (y + r + 1.6) * S], fill=OL)
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * ring) / n
            rr = rad + rnd.uniform(-2.2, 2.2)
            x, y, r = cx + math.cos(a) * rr, cy + math.sin(a) * rr, rnd.uniform(5.0, 7.0) - ring * 1.4
            d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=(*col, 255))
    for i in range(9):                                # Beeren
        a = 2 * math.pi * i / 9 + 0.35
        if abs(math.sin(a) - 1) < 0.25:
            continue                                  # unten sitzt die Schleife
        x, y = cx + math.cos(a) * R, cy + math.sin(a) * R
        d.ellipse([(x - 3.6) * S, (y - 3.6) * S, (x + 3.6) * S, (y + 3.6) * S], fill=(226, 44, 52, 255), outline=OL, width=S)
        d.ellipse([(x - 1.8) * S, (y - 2.2) * S, (x - 0.4) * S, (y - 0.8) * S], fill=(255, 210, 210, 255))
    # Schleife unten am Kranz
    bx, by = cx, cy + R + 1
    red, dark = (226, 44, 52, 255), (150, 22, 34, 255)
    for sgn in (-1, 1):
        loop = [(bx, by), (bx + sgn * 17, by - 10), (bx + sgn * 20, by + 5), (bx + sgn * 6, by + 5)]
        tail = [(bx + sgn * 2, by + 2), (bx + sgn * 13, by + 20), (bx + sgn * 5, by + 19), (bx, by + 8)]
        for poly, col in ((tail, dark), (loop, red)):
            p = [(x * S, y * S) for x, y in poly]
            d.polygon(p, fill=col)
            d.line(p + [p[0]], fill=OL, width=int(1.8 * S), joint="curve")
    d.ellipse([(bx - 5) * S, (by - 5) * S, (bx + 5) * S, (by + 5) * S], fill=red, outline=OL, width=int(1.8 * S))
    # Lichter in den Tannen (Spitzen der Vorlage: links etwa 30|118, rechts etwa 228|128) und Stern links
    spots = []
    lights = [(22, 150, 0), (38, 146, 1), (30, 132, 2), (17, 166, 3), (43, 164, 4),
              (220, 158, 2), (236, 154, 0), (228, 142, 1), (214, 172, 4), (240, 170, 3)]
    for x, y, c in lights:
        col = BULBS[c]
        bulb(d, x * S, y * S, 3.6 * S, col)
        spots.append((x, y, 8, col, 150))
    star(d, 30 * S, 108 * S, 10 * S, (255, 214, 90, 255), int(1.6 * S))
    spots.append((30, 108, 14, (255, 220, 120), 130))
    out.alpha_composite(glow((W, H), spots))
    out.alpha_composite(big.resize((W, H), Image.LANCZOS))
    return out


def main():
    target = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    target.mkdir(parents=True, exist_ok=True)
    button().save(target / "button_polarwinter.png", optimize=True)
    icon().save(target / "icon_polarwinter.png", optimize=True)
    print(f"Knopf und Symbol des Christmas Eve Express geschrieben: {target}")


if __name__ == "__main__":
    main()
