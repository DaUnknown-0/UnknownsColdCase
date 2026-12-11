# make_images_mf2.py - Feinschliff 11.12. (MF, zweiter Durchgang): gezeichnete Teile fuer die Gruppen A und B und zwei Reste
# aus C (Hollowmere Winter).
#
#   python make_images_mf2.py            alles
#   python make_images_mf2.py <teil>     nur ein Teil: candle, fusebox, meter, matchbox, chute, halo, scene
#
# Ziel: UnknownsColdCase/Resources/wmanor/task_wm_<art>_<teil>.png (100 px je Einheit). Bilder, die hier nur ueberarbeitet
# werden (Abwurf, Mikrofon, Grammophon), werden beim ersten Lauf nach _rework/winter/roh/MF/orig/ gesichert und immer von
# dort aus neu gebaut; der Lauf ist damit wiederholbar. Lagen, die der Baustein kennen muss, stehen als Konstanten hier und
# im Kommentar der jeweiligen AtlasManor<A|B|C>_<Art>.cs.

import os
import random
import shutil
import sys

from PIL import Image, ImageDraw, ImageFilter

import make_images_mf as MF

S = MF.S
INK = MF.INK
RAW = MF.RAW
ORIG = os.path.join(RAW, "orig")
wm = MF.wm
K = 4                                   # Ueberabtastung beim Zeichnen


def orig(name):
    """Pfad der gesicherten Ursprungsfassung (legt sie beim ersten Aufruf an)."""
    os.makedirs(ORIG, exist_ok=True)
    o = os.path.join(ORIG, f"task_wm_{name}.png")
    if not os.path.exists(o):
        shutil.copyfile(wm(name), o)
    return o


def canvas(w, h):
    im = Image.new("RGBA", (w * K, h * K), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def done(im, w, h, name):
    im = im.resize((w, h), Image.LANCZOS)
    im.save(wm(name))
    return [wm(name)]


def kk(*v):
    return tuple(int(round(x * K)) for x in v)


# ------------------------------------------------------------------ matchlight: Kerze

def candle():
    # 80 x 125, Kerzenkoerper bis an den oberen Rand: Oberseite als Ellipse (Mitte 10 px unter der Oberkante, dort sitzt der
    # Docht; WmMatchlightMechanic laesst ihn 0,10 unter der Bildoberkante beginnen), Wachsrand mit drei Laeufern,
    # rechts eine dunklere Schattenstufe, links ein Lichtstreif.
    w, h = 80, 125
    im, d = canvas(w, h)
    red, dark, light = (200, 34, 44, 255), (150, 22, 34, 255), (232, 82, 90, 255)
    top, rim = (226, 70, 80, 255), (176, 28, 40, 255)
    x0, x1, ty, by = 9, 71, 10, 116
    d.rectangle(kk(x0, ty, x1, by), fill=red)
    d.ellipse(kk(x0, by - 7, x1, by + 7), fill=red)
    d.rectangle(kk(52, ty, x1, by), fill=dark)
    d.ellipse(kk(52, by - 7, x1, by + 7), fill=dark)
    d.rectangle(kk(x0, by - 4, 52, by), fill=red)
    d.rectangle(kk(16, ty + 6, 21, by - 10), fill=light)
    # Laeufer vom Wachsrand
    for cx, ln in ((24, 22), (44, 12), (60, 30)):
        d.rounded_rectangle(kk(cx - 4, ty, cx + 4, ty + ln), 4 * K, fill=top, outline=INK + (255,), width=2 * K)
        d.ellipse(kk(cx - 5, ty + ln - 6, cx + 5, ty + ln + 3), fill=top, outline=INK + (255,), width=2 * K)
        d.rectangle(kk(cx - 2, ty, cx + 2, ty + ln - 2), fill=top)
    # Oberseite: Wachsrand und Mulde
    d.ellipse(kk(x0, ty - 8, x1, ty + 8), fill=top, outline=INK + (255,), width=3 * K)
    d.ellipse(kk(x0 + 9, ty - 4, x1 - 9, ty + 5), fill=rim)
    # Kontur des Koerpers
    d.line(kk(x0, ty, x0, by), fill=INK + (255,), width=3 * K)
    d.line(kk(x1, ty, x1, by), fill=INK + (255,), width=3 * K)
    d.arc(kk(x0, by - 7, x1, by + 7), 0, 180, fill=INK + (255,), width=3 * K)
    return done(im, w, h, "matchlight_candle")


# ------------------------------------------------------------------ darksearch: Sicherungskasten mit Sockeln

# Sockelmitten wie MbDarkSearchMechanic.SocketPos (BoxAt-Mitte, x -1,0 / 0 / 1,0, y +0,6 / -0,65), Bild 340 x 290 px
SOCKETS = [(70 + 100 * c, 85 if r == 0 else 210) for r in range(2) for c in range(3)]


def fusebox():
    w, h = 340, 290
    im, d = canvas(w, h)
    wood, wood_d = (124, 74, 40, 255), (96, 54, 28, 255)
    d.rounded_rectangle(kk(4, 4, w - 4, h - 4), 16 * K, fill=wood, outline=INK + (255,), width=5 * K)
    d.rounded_rectangle(kk(10, h - 40, w - 10, h - 9), 10 * K, fill=wood_d)
    # Rueckwand: dunkler Schiefer mit Schattenstufe unten und vier Nieten
    d.rounded_rectangle(kk(22, 20, w - 22, h - 22), 10 * K, fill=(70, 76, 84, 255), outline=INK + (255,), width=4 * K)
    d.rounded_rectangle(kk(26, h - 60, w - 26, h - 26), 8 * K, fill=(56, 61, 68, 255))
    for x, y in ((36, 34), (w - 36, 34), (36, h - 36), (w - 36, h - 36)):
        d.ellipse(kk(x - 5, y - 5, x + 5, y + 5), fill=(180, 150, 90, 255), outline=INK + (255,), width=2 * K)
    # Trennleiste zwischen den Reihen
    d.rounded_rectangle(kk(40, 143, w - 40, 152), 4 * K, fill=(48, 52, 58, 255))
    # Porzellansockel: weiss, abgerundet, Schattenstufe rechts, Messingklemmen oben und unten
    for x, y in SOCKETS:
        d.rounded_rectangle(kk(x - 27, y - 47, x + 27, y + 47), 10 * K, fill=(238, 234, 222, 255), outline=INK + (255,), width=3 * K)
        d.rounded_rectangle(kk(x + 10, y - 43, x + 24, y + 43), 7 * K, fill=(206, 200, 186, 255))
        d.rounded_rectangle(kk(x - 13, y - 38, x + 13, y + 38), 6 * K, fill=(40, 38, 40, 255))
        for cy in (y - 34, y + 34):
            d.rounded_rectangle(kk(x - 16, cy - 6, x + 16, cy + 6), 4 * K, fill=(196, 156, 70, 255), outline=INK + (255,), width=2 * K)
    return done(im, w, h, "darksearch_box")


# ------------------------------------------------------------------ tapedeck: VU-Meter

# wie TapeDeckMechanic: GLo, GHi, Red; Skala von 145 Grad (v = 0) bis 35 Grad (v = 1) um den Drehpunkt (120 | 90)
GLO, GHI, RED = 0.42, 0.68, 0.86
PIV = (120, 90)
A0, SWEEP = 145, 110


def meter():
    import math
    w, h = 240, 100
    im, d = canvas(w, h)
    d.rounded_rectangle(kk(3, 3, w - 3, h - 3), 16 * K, fill=(112, 70, 40, 255), outline=INK + (255,), width=4 * K)
    d.rounded_rectangle(kk(8, h - 22, w - 8, h - 8), 8 * K, fill=(88, 52, 28, 255))
    d.rounded_rectangle(kk(14, 10, w - 14, h - 14), 10 * K, fill=(244, 236, 212, 255), outline=INK + (255,), width=3 * K)

    def ang(v):
        return math.radians(A0 - SWEEP * v)

    def band(v0, v1, r0, r1, col):
        pts = []
        n = 24
        for i in range(n + 1):
            a = ang(v0 + (v1 - v0) * i / n)
            pts.append((PIV[0] + r1 * math.cos(a), PIV[1] - r1 * math.sin(a)))
        for i in range(n, -1, -1):
            a = ang(v0 + (v1 - v0) * i / n)
            pts.append((PIV[0] + r0 * math.cos(a), PIV[1] - r0 * math.sin(a)))
        d.polygon([kk(*p) for p in pts], fill=col, outline=INK + (255,), width=2 * K)

    band(0.0, GLO, 66, 71, (150, 150, 160, 255))
    band(GLO, GHI, 62, 74, (86, 186, 92, 255))
    band(GHI, RED, 66, 71, (200, 190, 160, 255))
    band(RED, 1.0, 62, 74, (214, 64, 50, 255))
    for i in range(11):
        a = ang(i / 10)
        r0 = 48 if i % 5 == 0 else 52
        d.line(kk(PIV[0] + r0 * math.cos(a), PIV[1] - r0 * math.sin(a), PIV[0] + 58 * math.cos(a), PIV[1] - 58 * math.sin(a)),
               fill=INK + (255,), width=2 * K)
    # Glas: schmaler heller Streif oben (ueberblendet, nicht ersetzt, sonst wird die Skala dort durchsichtig)
    gl = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ImageDraw.Draw(gl).rounded_rectangle(kk(24, 14, w - 24, 19), 3 * K, fill=(255, 255, 255, 110))
    im.alpha_composite(gl)
    return done(im, w, h, "tapedeck_meter")


# ------------------------------------------------------------------ hearth: Streichholzschachtel und Reibflaeche

def matchbox():
    # Schachtel wie bei matchlight (blau, Etikett mit Flamme), 160 x 80 mit offener Lade rechts (Streichhoelzer sichtbar)
    w, h = 160, 80
    im, d = canvas(w, h)
    d.rounded_rectangle(kk(98, 18, 154, 70), 5 * K, fill=(214, 186, 140, 255), outline=INK + (255,), width=3 * K)
    d.rectangle(kk(102, 22, 150, 30), fill=(190, 160, 116, 255))
    for i in range(6):
        y = 34 + i * 6
        d.line(kk(104, y, 146, y), fill=(240, 226, 196, 255), width=3 * K)
        d.ellipse(kk(141, y - 3, 148, y + 3), fill=(200, 50, 40, 255), outline=INK + (255,), width=1 * K)
    body = (6, 10, 110, 72)
    d.rounded_rectangle(kk(*body), 7 * K, fill=(44, 92, 150, 255))
    d.rectangle(kk(10, 60, 106, 68), fill=(32, 66, 112, 255))
    d.rounded_rectangle(kk(24, 22, 92, 56), 5 * K, fill=(246, 238, 214, 255), outline=INK + (255,), width=2 * K)
    fl = [(58, 26), (66, 38), (64, 47), (58, 51), (52, 47), (50, 38)]
    d.polygon([kk(*p) for p in fl], fill=(232, 96, 40, 255), outline=INK + (255,))
    d.polygon([kk(58, 37), kk(61, 43), kk(58, 49), kk(55, 43)], fill=(255, 210, 80, 255))
    d.rounded_rectangle(kk(*body), 7 * K, outline=INK + (255,), width=4 * K)
    out = done(im, w, h, "hearth_matchbox")
    # Reibflaeche 140 x 30: braun, koernig, abgerundet
    w, h = 140, 30
    im, d = canvas(w, h)
    d.rounded_rectangle(kk(3, 3, w - 3, h - 3), 8 * K, fill=(104, 64, 40, 255))
    rnd = random.Random(5)
    for _ in range(360):
        x, y, r = rnd.uniform(8, w - 8), rnd.uniform(7, h - 7), rnd.uniform(0.4, 1.0)
        c = rnd.choice([(70, 42, 26, 255), (134, 88, 56, 255), (58, 34, 22, 255)])
        d.ellipse(kk(x - r, y - r, x + r, y + r), fill=c)
    d.rounded_rectangle(kk(3, 3, w - 3, h - 3), 8 * K, outline=INK + (255,), width=3 * K)
    return out + done(im, w, h, "hearth_strip")


# ------------------------------------------------------------------ sack: Abwurf gerahmt

def chute():
    # Steingrund des H3-Bilds bleibt, wird aber zum abgerundeten Mauerstueck mit Kontur und leichter Abdunklung zum Rand
    src = Image.open(orig("sack_chute")).convert("RGBA")
    w, h = src.size
    m = MF.rounded_mask(w, h, 22, inset=3)
    a = Image.composite(src.getchannel("A"), Image.new("L", (w, h), 0), m)
    src.putalpha(a)
    vig = Image.new("L", (w, h), 0)
    ImageDraw.Draw(vig).rounded_rectangle((0, 0, w - 1, h - 1), 22, outline=110, width=14)
    vig = vig.filter(ImageFilter.GaussianBlur(7))
    dark = Image.new("RGBA", (w, h), (30, 30, 40, 255))
    dark.putalpha(Image.composite(vig, Image.new("L", (w, h), 0), m))
    src.alpha_composite(dark)
    ring = Image.new("RGBA", (w * 2, h * 2), (0, 0, 0, 0))
    ImageDraw.Draw(ring).rounded_rectangle((6, 6, w * 2 - 7, h * 2 - 7), 44, outline=INK + (255,), width=9)
    src.alpha_composite(ring.resize((w, h), Image.LANCZOS))
    src.save(wm("sack_chute"))
    return [wm("sack_chute")]


# ------------------------------------------------------------------ tapedeck: dunkle Saeume

def clean_halo(name, peel=3, ring=2):
    """Fleckigen dunklen Saum entfernen: Umriss um peel px schrumpfen, dann eine saubere Kontur von ring px darumlegen."""
    src = Image.open(orig(name)).convert("RGBA")
    w, h = src.size
    a = src.getchannel("A").point(lambda v: 255 if v > 128 else 0)
    core = a.filter(ImageFilter.MinFilter(peel * 2 + 1))
    outer = core.filter(ImageFilter.MaxFilter(ring * 2 + 1))
    out = Image.new("RGBA", (w, h), INK + (0,))
    out.putalpha(outer)
    body = src.copy()
    body.putalpha(core)
    out.alpha_composite(body)
    # weiche Kante: Alpha leicht glaetten
    big = out.resize((w * 2, h * 2), Image.NEAREST).filter(ImageFilter.SMOOTH_MORE).resize((w, h), Image.LANCZOS)
    big.save(wm(name))
    return [wm(name)]


def halo():
    return clean_halo("tapedeck_mic") + clean_halo("tapedeck_player")


# ------------------------------------------------------------------ sack: Szene (H3 scene_backyard)

def scene():
    return MF.scene("scene_backyard", "sack_scene", 0.5, 0.7)


PARTS = {"candle": candle, "fusebox": fusebox, "meter": meter, "matchbox": matchbox, "chute": chute, "halo": halo, "scene": scene}


def run(what=None):
    made = []
    for k, f in PARTS.items():
        if what in (None, k):
            made += f()
    if made:
        S.blick(os.path.join(RAW, "kontakt_mf2.png"), made)
    return made


if __name__ == "__main__":
    for p in run(sys.argv[1] if len(sys.argv) > 1 else None):
        print(p)
