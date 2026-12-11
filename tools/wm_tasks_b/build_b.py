# build_b.py - Minispiel-Bilder Hollowmere Winter, Gruppe B (hearth, darksearch, seals, tuner, dome, scope, sweep, slidebox).
#
#   python build_b.py            Rohbilder (TOR Mod/_rework/winter/roh/MB/*.png, erzeugt mit h3.sh aus den Prompts hier) zerlegen,
#                                die Teile mit genauer Form selbst zeichnen und alles als Resources/wmanor/task_wm_<art>_<teil>.png
#                                in der Groesse ablegen, die der Baustein erwartet (100 px je Einheit).
#   python build_b.py blick      danach ein Kontaktblatt aller fertigen Bilder (roh/MB/kontakt_b.png)
#
# Prompts: sheet1..4.txt, scene_shaft.txt, scene_circle.txt (Aufruf: bash h3.sh MB <roh>/<name>.png <prompt> 1248 832 <seed>,
# Szenen 1024 1024; Seeds 11 bis 16 in der Reihenfolge oben). Selbst gezeichnet (Pillow): Streichholz, Kuppel mit Spalt,
# Sternkarte, Okularrand, Russring, Ersatzfach, Streichholzschachtel, Reibflaeche.

import math
import os
import random
import subprocess
import sys

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
ROH = os.path.join(TOR, "_rework", "winter", "roh", "MB")
CUT = os.path.join(ROH, "cut")
OUT = os.path.join(TOR, "UnknownsColdCase", "Resources", "wmanor")
SCHNITT = os.path.join(TOR, "_rework", "winter", "tools", "schnitt.py")

INK = (31, 26, 23, 255)

# Blaetter: Datei, Spalten, Zeilen, Namen der Zellen
SHEETS = [
    ("sheet1.png", 4, 2, "log,grate,basket,matchbox,bellows,flame,candle,fuse"),
    ("sheet2.png", 4, 2, "-,seal,ice_patch,ice_chunk,radio_knob,brass_knob,plate,lever"),
    ("sheet3.png", 4, 2, "comet,sleigh,brush,boot,wishlist,ash,bolt,figure"),
    ("sheet4.png", 3, 2, "fireplace,fusebox,radio,puzzlebox,-,antenna"),
]

# Ziel: (Datei im Ressourcenordner, Quelle in cut/, Breite, Hoehe, Anker)
TARGETS = [
    ("hearth_fireplace", "fireplace", 360, 370, "mitte"),
    ("hearth_grate", "grate", 200, 98, "unten"),
    ("hearth_log", "log", 100, 66, "mitte"),
    ("hearth_basket", "basket", 180, 120, "unten"),
    ("hearth_matchbox", "matchbox_d", 160, 80, "mitte"),
    ("hearth_strip", "strip", 140, 30, "mitte"),
    ("hearth_match", "match", 120, 20, "mitte"),
    ("hearth_bellows", "bellows", 190, 85, "unten"),
    ("hearth_flame", "flame", 55, 80, "unten"),
    ("darksearch_box", "fusebox", 340, 290, "mitte"),
    ("darksearch_fuse", "fuse", 40, 80, "mitte"),
    ("darksearch_fuse_sooty", "fuse_sooty", 40, 80, "mitte"),
    ("darksearch_spare_tray", "tray", 110, 35, "mitte"),
    ("darksearch_plate", "plate", 100, 190, "mitte"),
    ("darksearch_lever", "lever", 24, 85, "unten"),
    ("darksearch_candle", "candle", 34, 44, "mitte"),
    ("seals_circle", "circle", 400, 400, "mitte"),
    ("seals_seal", "seal", 64, 64, "mitte"),
    ("seals_ice", "ice_patch", 74, 74, "mitte"),
    ("tuner_antenna", "antenna", 100, 400, "mitte"),
    ("tuner_ice", "ice_chunk", 70, 60, "mitte"),
    ("tuner_radio", "radio", 450, 370, "mitte"),
    ("tuner_knob", "radio_knob", 105, 105, "mitte"),
    ("dome_dome", "dome", 500, 430, "mitte"),
    ("dome_card", "card", 150, 195, "mitte"),
    ("scope_ring", "ring", 390, 390, "mitte"),
    ("scope_comet", "comet", 130, 55, "mitte"),
    ("scope_sleigh", "sleigh", 110, 45, "mitte"),
    ("scope_knob", "brass_knob", 140, 140, "mitte"),
    ("sweep_shaft", "shaft", 370, 420, "mitte"),
    ("sweep_soot", "soot", 340, 340, "mitte"),
    ("sweep_brush", "brush", 120, 90, "mitte"),
    ("sweep_ash", "ash", 240, 90, "unten"),
    ("sweep_boot", "boot", 75, 75, "mitte"),
    ("sweep_wishlist", "wishlist", 60, 75, "mitte"),
    ("slidebox_box", "puzzlebox", 420, 270, "mitte"),
    ("slidebox_lid", "lid", 440, 55, "mitte"),
    ("slidebox_bolt", "bolt", 120, 38, "mitte"),
    ("slidebox_figure", "figure", 60, 100, "unten"),
]


def big(w, h, s=4):
    return Image.new("RGBA", (w * s, h * s), (0, 0, 0, 0)), s


def down(im, w, h):
    return im.resize((w, h), Image.LANCZOS)


def draw_match():
    im, s = big(120, 20)
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([2 * s, 6 * s, 100 * s, 14 * s], radius=3 * s, fill=(226, 196, 140, 255), outline=INK, width=2 * s)
    d.line([5 * s, 11 * s, 98 * s, 11 * s], fill=(190, 154, 98, 255), width=s)
    d.ellipse([92 * s, 1 * s, 118 * s, 19 * s], fill=(196, 48, 40, 255), outline=INK, width=2 * s)
    d.ellipse([98 * s, 4 * s, 107 * s, 9 * s], fill=(236, 110, 90, 255))
    return down(im, 120, 20)


def draw_matchbox():
    # Schachtel mit halb herausgezogener Lade (Streichholzkoepfe sichtbar) und Etikett mit Flamme;
    # das untere Viertel deckt im Spiel die Reibflaeche ab, dort steht nichts Wichtiges
    w, h = 160, 80
    im, s = big(w, h)
    d = ImageDraw.Draw(im)
    # Lade (hinten, rechts herausgezogen)
    d.rounded_rectangle([70 * s, 8 * s, 156 * s, 58 * s], radius=4 * s, fill=(214, 186, 132, 255), outline=INK, width=3 * s)
    d.rectangle([78 * s, 14 * s, 150 * s, 52 * s], fill=(180, 150, 100, 255))
    for i in range(7):
        y = 17 + i * 5
        d.line([96 * s, (y + 1) * s, 146 * s, (y + 1) * s], fill=(236, 214, 170, 255), width=2 * s)
        d.ellipse([88 * s, (y - 1) * s, 97 * s, (y + 4) * s], fill=(196, 48, 40, 255), outline=INK, width=s)
    # Huelle (vorne)
    d.rounded_rectangle([4 * s, 4 * s, 104 * s, 76 * s], radius=6 * s, fill=(178, 46, 38, 255), outline=INK, width=4 * s)
    d.line([10 * s, 11 * s, 98 * s, 11 * s], fill=(214, 86, 70, 255), width=3 * s)
    # Etikett
    d.rounded_rectangle([18 * s, 16 * s, 90 * s, 54 * s], radius=4 * s, fill=(240, 226, 190, 255), outline=INK, width=3 * s)
    cx, cy = 54, 36
    flame = [(cx, cy - 15), (cx + 9, cy - 1), (cx + 7, cy + 10), (cx, cy + 14), (cx - 7, cy + 10), (cx - 9, cy - 1)]
    d.polygon([(x * s, y * s) for x, y in flame], fill=(238, 128, 40, 255), outline=INK)
    inner = [(cx, cy - 5), (cx + 4, cy + 3), (cx, cy + 10), (cx - 4, cy + 3)]
    d.polygon([(x * s, y * s) for x, y in inner], fill=(252, 214, 90, 255))
    return down(im, w, h)


def draw_strip():
    # Reibflaeche: dunkles Sandpapier mit Koernung, genau so gross wie die Fangzone im Baustein
    w, h = 140, 30
    im, s = big(w, h)
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([2 * s, 2 * s, (w - 2) * s, (h - 2) * s], radius=4 * s, fill=(82, 52, 38, 255), outline=INK, width=3 * s)
    rnd = random.Random(77)
    for _ in range(260):
        x, y = rnd.uniform(6, w - 6), rnd.uniform(6, h - 6)
        c = rnd.choice([(58, 36, 26, 255), (112, 76, 56, 255), (130, 96, 72, 255)])
        r = rnd.uniform(0.6, 1.3)
        d.ellipse([(x - r) * s, (y - r) * s, (x + r) * s, (y + r) * s], fill=c)
    d.line([6 * s, 7 * s, (w - 6) * s, 7 * s], fill=(120, 86, 62, 255), width=s)
    return down(im, w, h)


def draw_dome():
    # Kuppelwand mit Spalt: Spalt x 150..350, y 20..380 (passt zu SlitX/SlitHalf/SkyLo/SkyHi im Baustein)
    w, h = 500, 430
    im, s = big(w, h)
    d = ImageDraw.Draw(im)
    wall, dark, rib = (58, 66, 92, 255), (44, 50, 72, 255), (84, 94, 124, 255)
    d.rounded_rectangle([3 * s, 3 * s, (w - 3) * s, (h - 3) * s], radius=34 * s, fill=wall, outline=INK, width=5 * s)
    # Rippen: gebogene Linien zur Mitte hin
    for side in (-1, 1):
        for k in range(1, 4):
            x0 = 250 + side * (100 + k * 34)
            pts = []
            for i in range(21):
                t = i / 20
                y = 8 + t * (h - 16)
                x = x0 + side * 18 * math.sin(t * math.pi)
                pts.append((x * s, y * s))
            d.line(pts, fill=dark, width=7 * s)
            d.line([(x + side * 3 * s, y) for x, y in pts], fill=rib, width=2 * s)
            for i in range(2, 20, 4):
                x, y = pts[i]
                d.ellipse([x - 4 * s, y - 4 * s, x + 4 * s, y + 4 * s], fill=(150, 150, 160, 255), outline=INK, width=s)
    # Fensterbank unten
    d.rectangle([150 * s, 380 * s, 350 * s, 412 * s], fill=(110, 76, 48, 255), outline=INK, width=4 * s)
    d.line([154 * s, 388 * s, 346 * s, 388 * s], fill=(140, 100, 64, 255), width=3 * s)
    # Laufschienen links und rechts des Spalts
    for x in (138, 350):
        d.rectangle([x * s, 14 * s, (x + 12) * s, 384 * s], fill=(150, 120, 70, 255), outline=INK, width=3 * s)
    # Spalt freischneiden (durchsichtig) und dunkel umranden
    d.rectangle([150 * s, 20 * s, 350 * s, 380 * s], fill=(0, 0, 0, 0))
    d.rectangle([148 * s, 18 * s, 352 * s, 382 * s], outline=INK, width=4 * s)
    return down(im, w, h)


def draw_card():
    w, h = 150, 195
    im, s = big(w, h)
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([3 * s, 3 * s, (w - 3) * s, (h - 3) * s], radius=10 * s, fill=(156, 120, 66, 255), outline=INK, width=4 * s)
    d.rounded_rectangle([11 * s, 11 * s, (w - 11) * s, (h - 11) * s], radius=6 * s, fill=(240, 228, 196, 255), outline=(120, 90, 50, 255), width=2 * s)
    rnd = random.Random(3)
    for _ in range(7):
        x, y, r = rnd.randint(22, w - 22), rnd.randint(22, h - 22), rnd.randint(3, 6)
        d.ellipse([(x - r) * s, (y - r) * s, (x + r) * s, (y + r) * s], fill=(232, 218, 184, 255))
    return down(im, w, h)


def draw_ring():
    n = 390
    im, s = big(n, n)
    d = ImageDraw.Draw(im)
    c = n / 2 * s
    def circ(r, **kw):
        d.ellipse([c - r * s, c - r * s, c + r * s, c + r * s], **kw)
    circ(194, fill=INK)
    circ(191, fill=(150, 112, 48, 255))
    circ(187, fill=(214, 176, 92, 255))
    circ(181, fill=INK)
    circ(178, fill=(0, 0, 0, 0))
    for i in range(24):
        a = i / 24 * math.tau
        x0, y0 = c + math.cos(a) * 182 * s, c + math.sin(a) * 182 * s
        x1, y1 = c + math.cos(a) * 190 * s, c + math.sin(a) * 190 * s
        d.line([x0, y0, x1, y1], fill=(120, 90, 40, 255), width=2 * s)
    return down(im, n, n)


def draw_soot():
    # Russring fuer den Blick von unten in den Schacht: Klumpen entlang eines quadratischen Rings
    w = h = 360
    im, s = big(w, h)
    d = ImageDraw.Draw(im)
    rnd = random.Random(9)
    blobs = []
    for i in range(64):
        t = rnd.uniform(0, 4)
        side, u = int(t), t - int(t)
        m = 42 + rnd.uniform(-8, 12)
        x, y = [(m + u * (w - 2 * m), m), (w - m, m + u * (h - 2 * m)), (w - m - u * (w - 2 * m), h - m), (m, h - m - u * (h - 2 * m))][side]
        blobs.append((x, y, rnd.uniform(10, 20)))
    for x, y, r in blobs:
        d.ellipse([(x - r - 2) * s, (y - r - 2) * s, (x + r + 2) * s, (y + r + 2) * s], fill=(14, 12, 12, 255))
    for x, y, r in blobs:
        d.ellipse([(x - r) * s, (y - r) * s, (x + r) * s, (y + r) * s], fill=(46, 40, 38, 255))
        d.ellipse([(x - r * 0.5) * s, (y - r * 0.7) * s, (x + r * 0.2) * s, (y - r * 0.1) * s], fill=(70, 62, 58, 255))
    return down(im, w, h)


def draw_tray():
    w, h = 110, 35
    im, s = big(w, h)
    d = ImageDraw.Draw(im)
    d.polygon([(4 * s, 6 * s), ((w - 4) * s, 6 * s), ((w - 12) * s, (h - 4) * s), (12 * s, (h - 4) * s)], fill=(132, 88, 52, 255), outline=INK)
    d.line([(4 * s, 6 * s), ((w - 4) * s, 6 * s), ((w - 12) * s, (h - 4) * s), (12 * s, (h - 4) * s), (4 * s, 6 * s)], fill=INK, width=3 * s)
    d.line([10 * s, 14 * s, (w - 10) * s, 14 * s], fill=(100, 66, 38, 255), width=2 * s)
    return down(im, w, h)


def sooty(path):
    """Verrusste Sicherung aus der sauberen: gleiche Form, Koerper fast schwarz, Kappen stumpf, ein paar Russflecken."""
    im = Image.open(path).convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            lum = (r * 3 + g * 6 + b) / 10
            if lum > 60:
                k = 0.28 if (r > 180 and g > 180 and b > 160) else 0.45
                px[x, y] = (int(r * k + 18), int(g * k + 15), int(b * k + 14), a)
    d = ImageDraw.Draw(im)
    rnd = random.Random(5)
    w, h = im.size
    for _ in range(7):
        x, y, r = rnd.uniform(0.25, 0.75) * w, rnd.uniform(0.3, 0.7) * h, rnd.uniform(0.06, 0.12) * w
        d.ellipse([x - r, y - r, x + r, y + r], fill=(10, 9, 9, 255))
    for _ in range(3):
        x = rnd.uniform(0.3, 0.7) * w
        y0 = rnd.uniform(0.3, 0.5) * h
        d.line([x, y0, x + rnd.uniform(-0.15, 0.15) * w, y0 + 0.2 * h], fill=(90, 80, 74, 255), width=max(1, w // 30))
    # nur innerhalb der Form lassen
    alpha = Image.open(path).convert("RGBA").getchannel("A")
    im.putalpha(alpha)
    return im


def lid_from_box(path):
    """Deckel: oberer Rand der Kiste (Holz, Einlage, Messingecken) als flacher Streifen, unten dunkel abgeschlossen."""
    box = Image.open(path).convert("RGBA")
    box = box.resize((440, round(box.height * 440 / box.width)), Image.LANCZOS)
    lid = box.crop((0, 0, 440, 52)).copy()
    d = ImageDraw.Draw(lid)
    d.rectangle([2, 46, 437, 51], fill=INK)
    return lid


def crop_aspect(path, w, h):
    im = Image.open(path).convert("RGBA")
    k = w / h
    if im.width / im.height > k:
        nw = int(im.height * k)
        im = im.crop(((im.width - nw) // 2, 0, (im.width - nw) // 2 + nw, im.height))
    else:
        nh = int(im.width / k)
        im = im.crop((0, (im.height - nh) // 2, im.width, (im.height - nh) // 2 + nh))
    return im


def framed(im, w, h, radius=26, border=5):
    """Szene in eine Leinwand w x h mit runden Ecken und dunklem Rand (wie die Szenenbilder der Karte)."""
    im = im.resize((w, h), Image.LANCZOS)
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, w - 1, h - 1], radius=radius, fill=255)
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(im, (0, 0), mask)
    ImageDraw.Draw(out).rounded_rectangle([1, 1, w - 2, h - 2], radius=radius, outline=INK, width=border)
    return out


def round_scene(path, n):
    im = Image.open(path).convert("RGBA").resize((n, n), Image.LANCZOS)
    mask = Image.new("L", (n * 4, n * 4), 0)
    ImageDraw.Draw(mask).ellipse([8, 8, n * 4 - 8, n * 4 - 8], fill=255)
    mask = mask.resize((n, n), Image.LANCZOS)
    out = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    out.paste(im, (0, 0), mask)
    ring = Image.new("RGBA", (n * 4, n * 4), (0, 0, 0, 0))
    ImageDraw.Draw(ring).ellipse([8, 8, n * 4 - 8, n * 4 - 8], outline=INK, width=20)
    out.alpha_composite(ring.resize((n, n), Image.LANCZOS))
    return out


def run(*args):
    r = subprocess.run([sys.executable, SCHNITT, *args], capture_output=True, text=True)
    print(r.stdout.strip() or r.stderr.strip())


def main():
    os.makedirs(CUT, exist_ok=True)
    for f, cols, rows, names in SHEETS:
        p = os.path.join(ROH, f)
        if os.path.exists(p):
            run("blatt", p, str(cols), str(rows), CUT, names)
        else:
            print(f"fehlt: {f}")
    draw_match().save(os.path.join(CUT, "match.png"))
    draw_matchbox().save(os.path.join(CUT, "matchbox_d.png"))
    draw_strip().save(os.path.join(CUT, "strip.png"))
    if os.path.exists(os.path.join(CUT, "puzzlebox.png")):
        lid_from_box(os.path.join(CUT, "puzzlebox.png")).save(os.path.join(CUT, "lid.png"))
    if os.path.exists(os.path.join(CUT, "fuse.png")):
        sooty(os.path.join(CUT, "fuse.png")).save(os.path.join(CUT, "fuse_sooty.png"))
    draw_dome().save(os.path.join(CUT, "dome.png"))
    draw_card().save(os.path.join(CUT, "card.png"))
    draw_ring().save(os.path.join(CUT, "ring.png"))
    draw_soot().save(os.path.join(CUT, "soot.png"))
    draw_tray().save(os.path.join(CUT, "tray.png"))
    shaft = os.path.join(ROH, "scene_shaft.png")
    if os.path.exists(shaft):
        framed(crop_aspect(shaft, 370, 420), 370, 420).save(os.path.join(CUT, "shaft.png"))
    circle = os.path.join(ROH, "scene_circle.png")
    if os.path.exists(circle):
        round_scene(circle, 400).save(os.path.join(CUT, "circle.png"))
    for name, src, w, h, anchor in TARGETS:
        p = os.path.join(CUT, src + ".png")
        if not os.path.exists(p):
            print(f"fehlt: {src}.png (task_wm_{name}.png nicht erzeugt)")
            continue
        dst = os.path.join(OUT, f"task_wm_{name}.png")
        # Selbst gezeichnete Teile, Szenen und die Kiste (auf die volle Breite gedehnt, die Riegel brauchen die Flaeche)
        if src in ("match", "matchbox_d", "strip", "dome", "card", "ring", "soot", "tray", "shaft", "circle", "puzzlebox"):
            Image.open(p).convert("RGBA").resize((w, h), Image.LANCZOS).save(dst)
            print(f"task_wm_{name}.png {w}x{h}")
        else:
            run("pass", p, dst, str(w), str(h), anchor)


def blick():
    files = [os.path.join(OUT, f"task_wm_{n}.png") for n, *_ in TARGETS]
    run("blick", os.path.join(ROH, "kontakt_b.png"), *[f for f in files if os.path.exists(f)])


if __name__ == "__main__":
    blick() if len(sys.argv) > 1 and sys.argv[1] == "blick" else main()
