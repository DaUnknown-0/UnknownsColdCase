# make_images.py - Bilder fuer den Baustein "crows" (Shoo the Crows, Hollowmere Winter) aus den H3-Rohbildern.
#
#   python make_images.py            alles: Blatt zerlegen, Teile einpassen, Szene, Kontaktblatt, Messwerte
#   python make_images.py mass       nur die Messwerte (Landeplaetze, Glockenarm, Mauerkante) ausgeben
#
# Rohbilder: _rework/winter/roh/CR/sheet.png, scene.png und bell.png (gen_raw.sh, Prompts in prompts/).
# Ziel: UnknownsColdCase/Resources/wmanor/task_wm_crows_<teil>.png, 100 px je Einheit. Die Lagen, die der Baustein kennen
# muss (Perches, BellHang), stehen als Konstanten in UnknownsAtlas/src/AtlasManorD_Crows.cs; "mass" liefert die Werte dafuer.

import math
import os
import sys

from PIL import Image, ImageDraw, ImageEnhance

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(TOR, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

RAW = os.path.join(TOR, "_rework", "winter", "roh", "CR")
CUT = os.path.join(RAW, "cut")
WM = os.path.join(TOR, "UnknownsColdCase", "Resources", "wmanor")
INK = (34, 26, 23)
SW, SH = 644, 400

# Blatt (4 x 2) -> Teile; Leinwand (px) und Anker je Teil
NAMES = ["glide", "flare", "sit", "flap", "bell", "post", "feeder", "scarecrow"]
CROWS = ["glide", "flare", "sit", "flap"]
CROW_W, CROW_H = 120, 120                   # Leinwand aller Kraehenbilder; Massstab gemeinsam (groesstes Motiv passt)
CROW_ANCHOR = {"glide": "mitte", "flare": "unten", "sit": "unten", "flap": "mitte"}
CANVAS = {
    "bell": (56, 60, "mitte"), "post": (160, 245, "unten"), "feeder": (100, 230, "unten"), "scarecrow": (200, 270, "unten"),
}
SCENE_KEEP, SCENE_BRIGHT = 0.6, 0.95             # Mauerkrone danach bei Tafel-y -0,52 (Landeplaetze 5 und 6)


def wm(name):
    return os.path.join(WM, f"task_wm_crows_{name}.png")


def sheet():
    src = os.path.join(RAW, "sheet.png")
    if not os.path.exists(src):
        print(f"FEHLT: {src}")
        return []
    os.makedirs(CUT, exist_ok=True)
    m = 8
    im = Image.open(src)
    tmp = os.path.join(CUT, "_sheet_crop.png")
    im.crop((m, m, im.width - m, im.height - m)).save(tmp)
    # Zelle 5 (Glocke) geriet als Kugel: die Glocke kommt aus dem Einzelbild bell.png, sonst zeichnet draw_bell sie
    S.blatt(tmp, 4, 2, CUT, ["-" if n == "bell" else n for n in NAMES])
    bell = os.path.join(RAW, "bell.png")
    if os.path.exists(bell):
        S.einzeln(bell, os.path.join(CUT, "bell.png"))
    else:
        draw_bell(os.path.join(CUT, "bell.png"))
    made = []
    # Kraehen: ein gemeinsamer Massstab (sonst schrumpft die Kraehe, sobald sie die Fluegel hebt), ohne Magenta-Schimmer
    crows = [n for n in CROWS if os.path.exists(os.path.join(CUT, n + ".png"))]
    if crows:
        ims = {n: S.trim(Image.open(os.path.join(CUT, n + ".png")).convert("RGBA")) for n in crows}
        k = min(min(CROW_W / im.width, CROW_H / im.height) for im in ims.values())
        for n, im in ims.items():
            im = demagenta(im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS))
            out = Image.new("RGBA", (CROW_W, CROW_H), (0, 0, 0, 0))
            y = CROW_H - im.height if CROW_ANCHOR[n] == "unten" else (CROW_H - im.height) // 2
            out.alpha_composite(im, ((CROW_W - im.width) // 2, y))
            out.save(wm(n))
            print(f"task_wm_crows_{n}.png {CROW_W}x{CROW_H} (Motiv {im.width}x{im.height})")
            made.append(wm(n))
    for n in NAMES:
        if n in CROWS:
            continue
        p = os.path.join(CUT, n + ".png")
        if not os.path.exists(p):
            print(f"FEHLT: {p}")
            continue
        w, h, a = CANVAS[n]
        S.passend(p, wm(n), w, h, a)
        made.append(wm(n))
    return made


def draw_bell(dst):
    """Gartenglocke mit Pillow (H3 lieferte eine Kugel, zwei Einzelversuche scheiterten am Speicher): Oese, Krone, nach unten
    ausgestellter Koerper, Lippe, dunkle Oeffnung mit Kloeppel; Kontur, Messing mit einer Schattenstufe rechts, Glanzstreifen."""
    W, H, k = 56, 60, 8
    w, h = W * k, H * k
    cx = w / 2
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # Profil: (y, halbe Breite) als Anteil von Hoehe bzw. Breite
    prof = [(0.17, 0.14), (0.22, 0.19), (0.32, 0.215), (0.46, 0.245), (0.6, 0.29), (0.71, 0.345), (0.79, 0.41), (0.855, 0.465)]
    def hw(y):
        for (y0, a), (y1, b) in zip(prof, prof[1:]):
            if y0 <= y <= y1:
                return (a + (b - a) * (y - y0) / (y1 - y0)) * w
        return prof[0][1] * w if y < prof[0][0] else prof[-1][1] * w
    ys = [prof[0][0] + i * (prof[-1][0] - prof[0][0]) / 40 for i in range(41)]
    right = [(cx + hw(y), y * h) for y in ys]
    left = [(cx - hw(y), y * h) for y in ys]
    dome = [(cx + math.cos(math.pi * t / 16) * prof[0][1] * w, (prof[0][0] - 0.05 * math.sin(math.pi * t / 16)) * h) for t in range(17)]
    lip = [(cx - math.cos(math.pi * t / 20) * prof[-1][1] * w, (prof[-1][0] + 0.04 * math.sin(math.pi * t / 20)) * h) for t in range(21)]
    body = dome + left + lip + right[::-1]                             # Krone rechts nach links, links runter, Lippe, rechts hoch
    ink, gold, shade, hi = INK + (255,), (226, 172, 58, 255), (178, 124, 36, 255), (252, 228, 150, 255)
    # Oese (Eisen)
    d.ellipse((cx - 0.12 * w, 0.0 * h + 4, cx + 0.12 * w, 0.2 * h), outline=ink, width=int(0.075 * w))
    d.ellipse((cx - 0.12 * w + 10, 0.0 * h + 14, cx + 0.12 * w - 10, 0.2 * h - 10), outline=(78, 78, 84, 255), width=int(0.035 * w))
    d.polygon(body, fill=gold)
    shade_poly = [(cx + 0.38 * hw(y), y * h) for y in ys] + [(cx + hw(y), y * h) for y in reversed(ys)]
    d.polygon(shade_poly, fill=shade)
    hi_poly = [(cx - 0.62 * hw(y), y * h) for y in ys[6:30]] + [(cx - 0.45 * hw(y), y * h) for y in reversed(ys[6:30])]
    d.polygon(hi_poly, fill=hi)
    # Oeffnung und Kloeppel
    mw, my = prof[-1][1] * w * 0.9, prof[-1][0] * h + 0.02 * h
    d.ellipse((cx - mw, my - 0.03 * h, cx + mw, my + 0.035 * h), fill=(70, 46, 22, 255))
    d.ellipse((cx - 0.075 * w, 0.875 * h, cx + 0.075 * w, 0.875 * h + 0.15 * w), fill=(150, 108, 40, 255), outline=ink, width=int(0.035 * w))
    d.line(body + [body[0]], fill=ink, width=int(0.06 * w), joint="curve")
    im = im.resize((W, H), Image.LANCZOS)
    im.save(dst)
    print(f"bell.png {W}x{H} (gezeichnet)")


def demagenta(im):
    """Pixel mit Magenta-Stich (Saum, Krallen) auf ihr Grau setzen: Rot und Blau deutlich ueber Gruen."""
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a and r > g + 25 and b > g + 25:
                v = (g + min(r, b)) // 2
                px[x, y] = (v, v, min(255, v + 6), a)
    return im


def rounded_mask(w, h, r):
    m = Image.new("L", (w * 2, h * 2), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, w * 2 - 1, h * 2 - 1), r * 2, fill=255)
    return m.resize((w, h), Image.LANCZOS)


def scene():
    src = os.path.join(RAW, "scene.png")
    if not os.path.exists(src):
        print(f"FEHLT: {src}")
        return []
    im = Image.open(src).convert("RGB")
    m = 10
    im = im.crop((m, m, im.width - m, im.height - m))
    h = round(im.width * SH / SW)
    y0 = round((im.height - h) * SCENE_KEEP)
    im = im.crop((0, y0, im.width, y0 + h)).resize((SW, SH), Image.LANCZOS)
    im = ImageEnhance.Color(im).enhance(0.8)
    im = ImageEnhance.Contrast(im).enhance(0.9)
    im = ImageEnhance.Brightness(im).enhance(SCENE_BRIGHT)
    vig = Image.new("L", (SW, SH), 0)
    vp = vig.load()
    for y in range(SH):
        for x in range(SW):
            dx = (x - SW / 2) / (SW / 2)
            dy = (y - SH / 2) / (SH / 2)
            vp[x, y] = int(255 * min(1.0, 0.8 + 0.2 * (1 - min(1.0, (dx * dx * 0.7 + dy * dy * 0.9)))))
    im = Image.composite(im, Image.new("RGB", (SW, SH), (0, 0, 0)), vig)
    out = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    out.paste(im, (0, 0), rounded_mask(SW, SH, 18))
    d = ImageDraw.Draw(out)
    d.rounded_rectangle((1, 1, SW - 2, SH - 2), 18, outline=INK + (255,), width=5)
    d.rounded_rectangle((6, 6, SW - 7, SH - 7), 14, outline=(255, 235, 200, 40), width=1)
    out.save(wm("scene"), optimize=True)
    print(f"task_wm_crows_scene.png {SW}x{SH}")
    return [wm("scene")]


def solid_rows(im, x0, x1, thr=128):
    """Je Zeile (von oben) der Anteil deckender Pixel zwischen x0 und x1."""
    a = im.getchannel("A").load()
    return [sum(1 for x in range(x0, x1) if a[x, y] > thr) / max(1, x1 - x0) for y in range(im.height)]


def mass():
    """Messwerte fuer die Konstanten im Baustein (Einheiten relativ zum Fusspunkt des Bildes, Unterkante Mitte)."""
    def load(n):
        p = wm(n)
        return Image.open(p).convert("RGBA") if os.path.exists(p) else None

    sc = load("scarecrow")
    if sc:
        a = sc.getchannel("A")
        bb = a.point(lambda v: 255 if v > 128 else 0).getbbox()
        w, h = sc.size
        px = a.load()
        top = next(y for y in range(h) if any(px[x, y] > 128 for x in range(w)))
        cols = [x for x in range(w) if px[x, top] > 128]
        hat_x = (min(cols) + max(cols)) / 2
        print(f"scarecrow {w}x{h} bbox {bb}: Hut oben ({(hat_x - w / 2) / 100:.2f}|{(h - top) / 100:.2f})")
        for side, xs in (("links", range(bb[0], bb[0] + 12)), ("rechts", range(bb[2] - 12, bb[2]))):
            ys = [y for y in range(h) for x in xs if px[x, y] > 128]
            if ys:
                cx = sum(xs) / len(xs)
                print(f"  Arm {side}: Oberkante ({(cx - w / 2) / 100:.2f}|{(h - min(ys)) / 100:.2f})")
    fd = load("feeder")
    if fd:
        px = fd.getchannel("A").load()
        w, h = fd.size
        top = next(y for y in range(h) if any(px[x, y] > 128 for x in range(w)))
        print(f"feeder {w}x{h}: Dach oben ({0:.2f}|{(h - top) / 100:.2f})")
    po = load("post")
    if po:
        px = po.getchannel("A").load()
        w, h = po.size
        bb = po.getchannel("A").point(lambda v: 255 if v > 128 else 0).getbbox()
        ys = [y for y in range(h) for x in range(bb[0], bb[0] + 6) if px[x, y] > 128]
        print(f"post {w}x{h} bbox {bb}: Armspitze links ({(bb[0] + 3 - w / 2) / 100:.2f}|{(h - max(ys)) / 100:.2f} bis {(h - min(ys)) / 100:.2f})")
    be = load("bell")
    if be:
        bb = be.getchannel("A").point(lambda v: 255 if v > 128 else 0).getbbox()
        print(f"bell {be.size} bbox {bb}")
    scn = load("scene")
    if scn:
        # Mauerkrone: hellste breite Zeile (Schnee) zwischen 25 % und 75 % der Hoehe
        g = scn.convert("L").load()
        best = max(range(SH // 4, SH * 3 // 4), key=lambda y: sum(g[x, y] for x in range(40, SW - 40)))
        print(f"scene: hellste Zeile y={best} px von oben -> Tafel y={(SH / 2 - best) / 100 - 0.03:.2f}")


def kontakt(paths):
    if not paths:
        return
    dst = os.path.join(RAW, "kontakt_crows.png")
    S.blick(dst, paths)


def main():
    what = sys.argv[1] if len(sys.argv) > 1 else "alles"
    if what == "mass":
        mass()
        return
    made = sheet() + scene()
    kontakt(made)
    mass()


if __name__ == "__main__":
    main()
