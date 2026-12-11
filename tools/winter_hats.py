# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# winter_hats.py - Weihnachtsmuetzen fuer die Figuren in Hollowmere im Winter (User 09.12.: Baer, ein Engel, Pflanze, Maskenregal).
#
# Die Muetzen werden hier gezeichnet (keine Vorlage noetig), als eigene kleine Objekte ueber die Koepfe gelegt und in einen
# eigenen Atlas gepackt (Resources/wmanor/villa_props_<n>.png, n = Index hinter der Weihnachtsdeko). Die Bilder der Figuren
# bleiben unveraendert. Jede Muetze sortiert 3 cm vor ihrer Figur und teilt deren Grundflaeche, damit sie mit ihr ausblendet.
#
#   python tools/winter_hats.py                  Atlas und WinterManor/WinterManorHats.g.cs schreiben
#   python tools/winter_hats.py --preview a.png  nur ein Kontrollblatt (Figuren mit Muetze, doppelte Groesse)

import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

HERE = Path(__file__).resolve().parent
CC = HERE.parent
OUT = CC / "Resources" / "wmanor"
OUT_CS = CC / "WinterManor" / "WinterManorHats.g.cs"
DATA_CS = CC / "WinterManor" / "WinterManorData.g.cs"
XMAS_CS = CC / "WinterManor" / "WinterManorXmas.g.cs"
PPM = 160
SS = 4                                                                              # Ueberabtastung beim Zeichnen

LINE = (30, 16, 22)
RED, RED_DARK, RED_LIGHT = (204, 30, 40), (150, 18, 34), (236, 78, 74)
FUR, FUR_DARK = (247, 249, 253), (204, 214, 232)

# Figur (Art, wievielte dieser Art in WinterManorData.Props), Sitz der Muetze im Bild der Figur (Mitte der Krempe, Pixel ab
# links oben; None = Scheitel selbst suchen), Krempenbreite in Pixeln, Neigung in Grad (im Uhrzeigersinn), Zipfel nach links.
HATS = [
    ("baer", 0, (104, 21), 84, 10, False),
    # Von den acht Engeln nur die Figur auf dem runden Sockel (User 09.12.: "Nur der Engel, den ich geschickt hatte"); sie steht zweimal.
    ("weeping_angel", 4, None, 64, 5, False),
    ("weeping_angel", 6, None, 64, -6, True),
    ("riesenpflanze", 0, (283, 236), 84, 14, False),
    ("riesenpflanze", 0, (218, 362), 70, -16, True),
    ("maskenregal", 0, (88, 12), 50, -6, True),
    ("maskenregal", 0, (171, 19), 48, 7, False),
    ("maskenregal", 0, (254, 26), 44, 0, False),
]


def bez(p0, p1, p2, p3, n=28):
    t = np.linspace(0, 1, n)[:, None]
    p0, p1, p2, p3 = (np.asarray(p, np.float32) for p in (p0, p1, p2, p3))
    return (1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t ** 2 * p2 + t ** 3 * p3


def disk(r):
    r = max(1, int(round(r)))
    y, x = np.ogrid[-r:r + 1, -r:r + 1]
    return x * x + y * y <= r * r


def hat(w, angle=0.0, left=False):
    """Eine Weihnachtsmuetze mit Krempenbreite w. Rueckgabe: Bild (RGBA, zugeschnitten) und der Sitzpunkt darin."""
    u = w * SS                                                                      # eine Krempenbreite in Zeichenpixeln
    size = int(2.8 * u)
    ox, oy = 1.4 * u, 1.6 * u
    T = lambda pts: [(ox + x * u, oy + y * u) for x, y in pts]

    def mask(draw):
        im = Image.new("L", (size, size), 0)
        draw(ImageDraw.Draw(im))
        return np.asarray(im) > 127

    body_pts = np.concatenate([
        bez((-0.46, 0.0), (-0.44, -0.50), (-0.12, -0.98), (0.30, -0.90)),             # linke Flanke bis zum Knick
        bez((0.30, -0.90), (0.60, -0.85), (0.80, -0.62), (0.80, -0.30)),              # Zipfel, Oberseite
        bez((0.70, -0.30), (0.66, -0.50), (0.56, -0.62), (0.42, -0.60)),              # Zipfel, Unterseite
        bez((0.42, -0.60), (0.47, -0.42), (0.47, -0.20), (0.46, 0.0)),                # rechte Flanke
    ])
    body = mask(lambda d: d.polygon(T(body_pts), fill=255))

    def fur(d):                                                                     # Krempe: Wulst mit weichen Buckeln
        d.rounded_rectangle(T([(-0.55, -0.12), (0.55, 0.13)]), radius=0.125 * u, fill=255)
        for k in range(6):
            cx = -0.44 + k * 0.176
            d.ellipse(T([(cx - 0.11, -0.165), (cx + 0.11, 0.02)]), fill=255)
            d.ellipse(T([(cx - 0.02, -0.01), (cx + 0.2, 0.165)]), fill=255)
    band = mask(fur)

    def bobble(d):
        c = (0.76, -0.22)
        d.ellipse(T([(c[0] - 0.15, c[1] - 0.15), (c[0] + 0.15, c[1] + 0.15)]), fill=255)
        for a in range(0, 360, 60):
            bx, by = c[0] + 0.1 * np.cos(np.radians(a)), c[1] + 0.1 * np.sin(np.radians(a))
            d.ellipse(T([(bx - 0.075, by - 0.075), (bx + 0.075, by + 0.075)]), fill=255)
    pom = mask(bobble)

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    x, y = (xx - ox) / u, (yy - oy) / u
    out = np.zeros((size, size, 4), np.float32)

    def paint(m, col):
        out[m, :3] = col
        out[m, 3] = 255

    edge = disk(max(2.0, 0.032 * w) * SS)                                           # Konturstaerke wie die Objekte der Karte
    grow = lambda m: ndimage.binary_dilation(m, structure=edge)

    paint(grow(body), LINE)
    paint(body, RED)
    shade = (x > 0.13 + 0.33 * -y) & ((x < 0.30) | (y > -0.80 + 0.45 * (x - 0.30)))    # rechte Flanke und Unterseite des Zipfels
    paint(body & shade, RED_DARK)
    glint = mask(lambda d: d.line(T(bez((-0.31, -0.22), (-0.28, -0.42), (-0.20, -0.60), (-0.08, -0.72))), fill=255, width=int(0.055 * u)))
    paint(body & glint, RED_LIGHT)
    paint(grow(pom), LINE)
    paint(pom, FUR)
    paint(pom & (x - 0.76 + (y + 0.22) > 0.07), FUR_DARK)
    paint(grow(band), LINE)
    paint(band, FUR)
    paint(band & (y > 0.045 + 0.03 * np.sin(x * 17.0)), FUR_DARK)

    im = Image.fromarray(out.astype(np.uint8), "RGBA")
    if left:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
        ox = size - ox
    im = im.rotate(-angle, resample=Image.BICUBIC, center=(ox, oy))
    small = im.resize((size // SS, size // SS), Image.LANCZOS)
    box = small.getbbox()
    return small.crop(box), (ox / SS - box[0], oy / SS - box[1])


def rows_of(path):
    text = path.read_text(encoding="utf-8")
    block = text[text.index("Props ="):text.index("};", text.index("Props ="))]
    pat = r'\("([a-z_0-9]+)", (\d+), (\d+), (\d+), (\d+), (\d+), ([-\d.]+)f, ([-\d.]+)f, ([-\d.]+)f, ([-\d.]+)f, ([-\d.]+)f\)'
    return [(k, int(a), int(x), int(y), int(w), int(h), float(wx), float(wy), float(by), float(f0), float(f1))
            for k, a, x, y, w, h, wx, wy, by, f0, f1 in re.findall(pat, block)]


_atlas = {}


def host_sprite(row):
    _k, a, x, y, w, h = row[:6]
    if a not in _atlas:
        _atlas[a] = Image.open(OUT / f"villa_props_{a}.png").convert("RGBA")
    at = _atlas[a]
    top = at.height - y - h
    return at.crop((x, top, x + w, top + h))


def crown(sprite, w):
    """Scheitel einer Figur: oberste deckende Zeile im mittleren Drittel, die Muetze sitzt knapp darunter."""
    al = np.asarray(sprite)[..., 3] > 128
    x0, x1 = sprite.width * 2 // 5, sprite.width * 3 // 5 + 1
    ys = np.where(al[:, x0:x1].any(axis=1))[0]
    top = int(ys[0])
    xs = np.where(al[top:top + 14, :].any(axis=0))[0]
    xs = xs[(xs > sprite.width // 4) & (xs < sprite.width * 3 // 4)]
    return (float(xs.mean()), top + 0.27 * w)


def place():
    data = rows_of(DATA_CS)
    res = []
    for kind, nth, seat, w, angle, left in HATS:
        row = [r for r in data if r[0] == kind][nth]
        sp = host_sprite(row)
        if seat is None:
            seat = crown(sp, w)
        im, anchor = hat(w, angle, left)
        res.append((row, sp, im, (int(round(seat[0] - anchor[0])), int(round(seat[1] - anchor[1])))))
    return data, res


def preview(path):
    _data, res = place()
    seen, tiles = {}, []
    for row, sp, im, (dx, dy) in res:
        key = id(row)
        if key not in seen:
            up = max(0, -min(q[3][1] for q in res if q[0] is row)) + 6
            canvas = Image.new("RGBA", (sp.width, sp.height + up), (70, 90, 120, 255))
            canvas.alpha_composite(sp, (0, up))
            seen[key] = (canvas, up)
            tiles.append(canvas)
        canvas, up = seen[key]
        canvas.alpha_composite(im, (dx, dy + up))
    tiles = [t.crop(t.getbbox()) for t in tiles]
    boxes = []
    for t, (row, sp, _im, _d) in zip(tiles, [next(q for q in res if id(q[0]) == k) for k in seen]):
        a = np.asarray(sp)[..., 3] > 30
        ys, xs = np.where(a)
        up = t.height - sp.height
        boxes.append(t.crop((max(0, xs.min() - 30), 0, min(t.width, xs.max() + 30), ys.max() + up + 6)))
    W = sum(b.width * 2 + 8 for b in boxes)
    sheet = Image.new("RGB", (W, max(b.height for b in boxes) * 2), (30, 30, 30))
    x = 0
    for b in boxes:
        sheet.paste(b.resize((b.width * 2, b.height * 2), Image.LANCZOS).convert("RGB"), (x, 0))
        x += b.width * 2 + 8
    sheet.save(path)
    print("preview", sheet.size, "->", path)


def main():
    data, res = place()
    n = max(r[1] for r in data + rows_of(XMAS_CS)) + 1
    x = y = rowh = 0
    pos = []
    for _row, _sp, im, _d in res:                                                   # Regal-Packen, 512 breit
        if x + im.width > 512:
            x, y, rowh = 0, y + rowh + 4, 0
        pos.append((x, y))
        x += im.width + 4
        rowh = max(rowh, im.height)
    atlas = Image.new("RGBA", (512, int(2 ** np.ceil(np.log2(y + rowh)))), (0, 0, 0, 0))
    for (_row, _sp, im, _d), p in zip(res, pos):
        atlas.alpha_composite(im, p)
    atlas.save(OUT / f"villa_props_{n}.png", optimize=True)
    L = ["// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0",
         "// Licensed under GPL-3.0-or-later. See LICENSE for details.",
         "//",
         "// AUTOMATISCH ERZEUGT von tools/winter_hats.py - NICHT VON HAND AENDERN.",
         f"// Weihnachtsmuetzen fuer Hollowmere im Winter: Atlas villa_props_{n}.png, Eintraege wie WinterManorData.Props.",
         "",
         "namespace UnknownsColdCase;",
         "",
         "internal static class WinterManorHats",
         "{",
         "    public static readonly (string Kind, int Atlas, int X, int Y, int W, int H, float WorldX, float WorldY, float BaseY, float FootX0, float FootX1)[] Props =",
         "    {"]
    for (row, sp, im, (dx, dy)), (ax, top) in zip(res, pos):
        _k, _a, _x, _y, _w, h, wx, wy, base, f0, f1 = row
        hx = wx + dx / PPM
        hy = wy + (h - dy - im.height) / PPM
        L.append(f'        ("xmas_muetze", {n}, {ax}, {atlas.height - top - im.height}, {im.width}, {im.height}, '
                 f'{hx:.3f}f, {hy:.3f}f, {base - 0.03:.3f}f, {f0:.3f}f, {f1:.3f}f),   // {row[0]}')
    L += ["    };", "}", ""]
    OUT_CS.write_text("\n".join(L), encoding="utf-8")
    print(f"atlas villa_props_{n}.png {atlas.size}, {len(res)} hats -> {OUT_CS.name}")


if __name__ == "__main__":
    if len(sys.argv) > 2 and sys.argv[1] == "--preview":
        preview(sys.argv[2])
    else:
        main()
