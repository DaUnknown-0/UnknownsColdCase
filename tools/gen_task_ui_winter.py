# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_task_ui_winter.py - Titelschilder der Minispiele fuer die Winterkarten.
#
# Die gemeinsame Rueckmeldung (Schild, Punkte, Leiste, Stempel) zeichnet Unknown's Atlas (tools/gen_task_ui.py);
# TaskArt der Karte leitet "task_ui_plaque.png" auf das Schild hier um. Kontrakt wie dort: 480 x 72, helles
# Schriftfeld x 46..434, y 12..60.
#
#   python tools/gen_task_ui_winter.py   ->  task_ui_plaque_<karte>.png in Resources/maps/<karte> bzw. Resources/wmanor

import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ATLAS = HERE.parent.parent / "UnknownsAtlas"
sys.path.insert(0, str(ATLAS / "tools"))
import gen_tasks as G                                           # noqa: E402
import gen_task_ui as UI                                        # noqa: E402

RES = HERE.parent / "Resources"
PINE = (132, 92, 54, 255)
ICE = (232, 242, 250, 255)
FROST = (150, 196, 228, 255)
STEEL_L = (150, 160, 174, 255)
GINGER = (150, 92, 48, 255)
ICING = (255, 250, 240, 255)
SNOW, SNOW_D = (250, 252, 255, 255), (196, 214, 232, 255)
CANDY_R, CANDY_G = (214, 54, 62, 255), (58, 160, 92, 255)
WALNUT = (104, 72, 46, 255)
MAHOGANY = (118, 62, 38, 255)
BRASS, BRASS_L = (196, 160, 82, 255), (236, 206, 122, 255)
PARCH = (226, 214, 180, 255)


def snow_cap(c, x0=40, x1=None, seed=0):
    """Schneehaube auf der Oberkante: ueberlappende Buckel, unten eine blaugraue Schattenlinie."""
    x1 = UI.PW - 40 if x1 is None else x1
    x, k = x0, seed
    blobs = []
    while x < x1:
        w = 22 + (k * 7) % 15
        h = 5 + (k * 5) % 4
        blobs.append((x + w / 2, 8, w / 2 + 3, h))
        x += w - 4
        k += 1
    for cx, cy, rx, ry in blobs:
        c.ell(cx, cy + 1.5, rx, ry, SNOW_D, lw=3)
    for cx, cy, rx, ry in blobs:
        c.ell(cx, cy, rx - 1.5, ry - 1.5, SNOW, lw=0)


def frost(c):
    snow_cap(c)
    for x in (62, UI.PW - 62):                                           # Eiskristall neben dem Schriftfeld
        for a in (0, 60, 120):
            r = math.radians(a)
            c.line([(x - math.cos(r) * 7, 36 - math.sin(r) * 7), (x + math.cos(r) * 7, 36 + math.sin(r) * 7)], FROST, 1.6)


def icing(c):
    """Zuckerguss: Bogenkante oben und unten, dazu rote und gruene Zuckerperlen."""
    for y, sign in ((9, 1), (UI.PH - 11, -1)):
        for i, x in enumerate(range(52, UI.PW - 44, 22)):
            c.ell(x, y, 9, 5, ICING, lw=0)
            if i % 2 == 0:
                c.ell(x, y + sign * 0.5, 2.6, 2.6, CANDY_R if i % 4 == 0 else CANDY_G, lw=1)


def holly(c):
    snow_cap(c, 60, UI.PW - 60, seed=3)
    for x in (48, UI.PW - 48):
        for dx, rot in ((-7, 150), (7, 30)):
            r = math.radians(rot)
            c.capsule((x, 12), (x + math.cos(r) * 11, 12 - math.sin(r) * 6), 6, CANDY_G, lw=2)
        for dx, dy in ((-2, 2), (3, 3), (0, -2)):
            c.ell(x + dx, 13 + dy, 2.6, 2.6, CANDY_R, lw=1)


def main():
    G.OUT = RES / "maps" / "glacier"
    UI.plaque("task_ui_plaque_glacier.png", PINE, ICE, STEEL_L, grain=True, deco=frost)
    G.OUT = RES / "maps" / "krampusmarket"
    UI.plaque("task_ui_plaque_krampus.png", GINGER, ICING, ICING, deco=icing)
    G.OUT = RES / "maps" / "polarwinter"
    UI.plaque("task_ui_plaque_polarwinter.png", MAHOGANY, (246, 236, 208, 255), BRASS_L, line=BRASS, grain=True, deco=holly)
    G.OUT = RES / "wmanor"
    UI.plaque("task_ui_plaque_wmanor.png", WALNUT, PARCH, BRASS_L, line=BRASS, grain=True, deco=lambda c: snow_cap(c, seed=5))


if __name__ == "__main__":
    main()
