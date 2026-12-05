# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_signature_consoles.py - Welt-Konsolen der Signatur-Tasks der Winterkarten (Aufgaben, die es nur dort gibt).
# Je Task ein Einzelbild, transparent, 100 px = 1 Einheit, Fusspunkt unten Mitte. Zeichenhelfer und Grundformen
# (Postregal, Herd, Flamme) kommen aus dem gleichnamigen Skript von Unknown's Atlas.
#
#   polarwinter    sortrecords  Postregal mit Girlande        makeburger      Herd mit Festbraten
#   glacier        cleantoilet  Feuerschale mit Marshmallows  polishruby      Wetterhuette
#   krampusmarket  sortrecords  Postregal des Postamts        putawaypistols  Fahrkartenpult
#
#   python tools/gen_signature_consoles.py   ->  tools/signature/<karte>/<name>.png

import sys
from pathlib import Path

from PIL import ImageDraw

HERE = Path(__file__).resolve().parent
ATLAS = HERE.parent.parent / "UnknownsAtlas"
sys.path.insert(0, str(ATLAS / "tools"))
import gen_tasks as G                                                     # noqa: E402
import gen_signature_consoles as A                                        # noqa: E402
from gen_tasks import C, INK, BRASS, BRASS_L, WOOD, WOOD_D, STEEL, STEEL_L, STEEL_D, CREAM, WHITE, GOLD, label   # noqa: E402

RED, RED_D = (206, 58, 62, 255), (156, 40, 48, 255)
FIR, FIR_L, FIR_D = (34, 78, 58, 255), (48, 100, 74, 255), (24, 56, 42, 255)
SNOW, SNOW_D, SNOW_E = (248, 251, 255, 255), (196, 214, 234, 255), (96, 124, 164, 255)
GINGER, GINGER_D = (150, 92, 48, 255), (112, 66, 32, 255)


def out(karte):
    G.OUT = HERE / "signature" / karte
    G.OUT.mkdir(parents=True, exist_ok=True)


def snowcap(c, x0, x1, y, h=9):
    """Schneehaube auf einer Oberkante: Wulst aus Kuppen, unten gerade, mit blauer Kontur und hellem Schatten."""
    n = max(2, int((x1 - x0) / 16))
    step = (x1 - x0) / n
    r = step * 0.62
    c.rrect(x0 - r - 2, y - 2, x1 + r + 2, y + h + 2, 4, SNOW_E, lw=0)
    for i in range(n + 1):
        c.ell(x0 + i * step, y, r + 2, h + 2, SNOW_E, lw=0)
    c.rrect(x0 - r, y, x1 + r, y + h, 3, SNOW_D, lw=0)
    for i in range(n + 1):
        c.ell(x0 + i * step, y, r, h, SNOW, lw=0)


def bow(c, x, y, k=1.0):
    c.poly([(x, y), (x - 9 * k, y - 6 * k), (x - 9 * k, y + 6 * k)], RED, lw=3)
    c.poly([(x, y), (x + 9 * k, y - 6 * k), (x + 9 * k, y + 6 * k)], RED, lw=3)
    c.ell(x, y, 3 * k, 3 * k, RED_D, lw=2)


def garland(c, x0, x1, y):
    n = int((x1 - x0) / 9)
    for i in range(n + 1):
        x = x0 + (x1 - x0) * i / n
        yy = y + 5 * (1 - abs(2 * i / n - 1) ** 2)
        c.ell(x, yy, 7, 6, FIR if i % 2 else FIR_L, lw=2)
    for x in (x0 + 4, (x0 + x1) / 2, x1 - 4):
        c.ell(x, y + 8, 3, 3, RED, lw=2)


# ------------------------------------------------------------------------------------------------------- polarwinter
def polar_mail():
    c = C(124, 156)
    sub = C(110, 150)
    A.mail_shelf(sub)
    c.img.alpha_composite(sub.img, (0, 6 * G.S))
    c.d = ImageDraw.Draw(c.img)
    garland(c, 12, 98, 20)
    bow(c, 55, 22)
    c.rrect(80, 116, 118, 150, 3, RED, lw=4, sh=(0.12, 0.2))             # Paket vor dem Regal
    c.rrect(96, 116, 102, 150, 0, GOLD, lw=0)
    c.rrect(80, 130, 118, 136, 0, GOLD, lw=0)
    c.rrect(80, 116, 118, 150, 3, None, lw=4)
    bow(c, 99, 114, 0.8)
    c.save("sortrecords.png")


def polar_dinner():
    c = C(120, 142)
    A.stove(c)
    c.ell(60, 52, 40, 7, CREAM, lw=4)                                    # Platte
    c.ell(58, 40, 26, 15, (200, 124, 56, 255), lw=4, sh=(0.25, 0.25))    # Braten
    c.capsule((80, 42), (94, 34), 8, (200, 124, 56, 255), lw=3)
    c.ell(96, 32, 4, 4, CREAM, lw=2)
    c.capsule((36, 42), (24, 34), 8, (200, 124, 56, 255), lw=3)
    c.ell(22, 32, 4, 4, CREAM, lw=2)
    c.glint(52, 34, 8, 4, 120)
    for x, y in ((98, 50), (104, 46)):                                   # Stechpalme
        c.ell(x, y, 5, 3.5, FIR_L, lw=2)
    c.ell(101, 51, 2.5, 2.5, RED, lw=2)
    c.save("makeburger.png")


# ----------------------------------------------------------------------------------------------------------- glacier
def glacier_firebowl():
    c = C(150, 136)
    A.shadow(c, 75, 124, 60, 9)
    for a, b in (((46, 96), (30, 126)), ((104, 96), (120, 126)), ((75, 98), (75, 128))):   # Dreibein
        c.capsule(a, b, 6, STEEL_D, lw=3)
    A.flame(c, 75, 84, 60, 46)
    A.marshmallow_stick(c, (12, 110), (50, 44))
    A.marshmallow_stick(c, (140, 110), (102, 48))
    c.poly([(24, 78), (126, 78), (112, 102), (38, 102)], STEEL, lw=5, sh=(0.2, 0.25))        # Schale
    c.rrect(20, 72, 130, 82, 4, STEEL_L, lw=4)
    for x in (44, 75, 106):
        c.ell(x, 92, 3, 3, STEEL_L, lw=2)
    for x, y, r in ((22, 126, 10), (128, 126, 10), (60, 130, 8)):         # Schnee am Fuss
        c.ell(x, y, r + 2, r * 0.6 + 2, SNOW_E, lw=0)
        c.ell(x, y, r, r * 0.6, SNOW, lw=0)
    c.save("cleantoilet.png")


def glacier_weather():
    c = C(116, 176)
    A.shadow(c, 58, 166, 36)
    c.capsule((58, 162), (58, 96), 8, WOOD_D, lw=4)                      # Pfosten
    c.capsule((58, 46), (58, 22), 4, STEEL_L, lw=3)                      # Windmesser
    for dx, dy in ((-22, -2), (22, -2), (0, -10)):
        c.line([(58, 22), (58 + dx, 22 + dy)], INK, 5)
        c.line([(58, 22), (58 + dx, 22 + dy)], STEEL_L, 2)
        c.ell(58 + dx, 22 + dy, 7, 6, RED, lw=3)
    c.rrect(22, 48, 94, 104, 5, (240, 244, 250, 255), lw=5, sh=(0.06, 0.16))   # Lamellenkasten
    for y in range(58, 100, 9):
        c.line([(28, y), (88, y)], (150, 170, 196, 255), 3)
    c.rrect(74, 56, 86, 98, 5, WHITE, lw=3)                              # Thermometer
    c.rrect(78, 72, 82, 92, 2, RED, lw=0)
    c.ell(80, 93, 5, 5, RED, lw=2)
    snowcap(c, 30, 86, 44)
    for x, y, r in ((40, 164, 16), (74, 166, 14)):                       # Schneehaufen
        c.ell(x, y, r + 2, r * 0.5 + 2, SNOW_E, lw=0)
        c.ell(x, y, r, r * 0.5, SNOW, lw=0)
    c.save("polishruby.png")


# ----------------------------------------------------------------------------------------------------- krampusmarket
def krampus_mail():
    c = C(116, 164)
    sub = C(110, 150)
    A.mail_shelf(sub, body=FIR, cell=(22, 44, 34, 255), plate="POST")
    c.img.alpha_composite(sub.img, (3 * G.S, 14 * G.S))
    c.d = ImageDraw.Draw(c.img)
    for x in range(20, 106, 12):                                         # Zuckerguss-Bogenkante
        c.ell(x, 34, 6, 5, (255, 250, 240, 255), lw=2)
    snowcap(c, 22, 94, 26)
    c.ell(58, 14, 11, 9, GOLD, lw=4)                                     # Posthorn
    c.ell(58, 14, 5, 4, FIR_D, lw=2)
    c.poly([(68, 10), (84, 4), (84, 22), (68, 18)], GOLD, lw=3)
    c.save("sortrecords.png")


def krampus_tickets():
    c = C(116, 166)
    A.shadow(c, 54, 156, 40)
    c.capsule((98, 154), (98, 40), 6, GINGER_D, lw=4)                    # Schildpfosten
    c.rrect(50, 14, 114, 46, 4, CREAM, lw=4)
    c.rrect(54, 18, 110, 42, 2, None, lw=2, outline=RED)
    label(c, 82, 30, "TICKETS", 11)
    snowcap(c, 60, 104, 13, 6)
    c.rrect(16, 96, 84, 154, 5, GINGER, lw=5, sh=(0.14, 0.22))           # Pult
    c.rrect(26, 108, 74, 144, 3, GINGER_D, lw=3)
    for x in range(22, 84, 10):
        c.ell(x, 97, 5, 4, (255, 250, 240, 255), lw=2)
    c.poly([(10, 92), (90, 92), (84, 76), (16, 76)], WOOD, lw=5, sh=(0.2, 0.2))   # schraege Platte
    c.ell(30, 72, 12, 12, CREAM, lw=4)                                   # Fahrkartenrolle
    c.ell(30, 72, 4, 4, RED, lw=2)
    c.rrect(30, 78, 58, 86, 1, CREAM, lw=3)
    for x in (38, 46, 54):
        c.line([(x, 79), (x, 85)], (170, 160, 140, 255), 1.5)
    c.capsule((62, 82), (80, 60), 6, STEEL_L, lw=3)                      # Lochzange
    c.capsule((66, 84), (86, 68), 6, STEEL, lw=3)
    c.ell(63, 83, 5, 5, STEEL_D, lw=2)
    c.save("putawaypistols.png")


def main():
    out("polarwinter")
    polar_mail()
    polar_dinner()
    out("glacier")
    glacier_firebowl()
    glacier_weather()
    out("krampusmarket")
    krampus_mail()
    krampus_tickets()


if __name__ == "__main__":
    main()
