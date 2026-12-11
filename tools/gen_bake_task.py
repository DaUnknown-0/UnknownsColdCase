# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_bake_task.py - Bilder fuer das Minispiel "Bake Cookies" in Hollowmere im Winter (Atlas-Baustein "bake").
#
# Gebackene Stuecke sind vier der Christmas Cookies (Resources/cookies, ohne Bodenschatten), die rohen dieselbe Form aus
# hellem Teig. Dazu Teig auf dem Backbrett, Blech mit Backpapier und ein Ausstecher. Alles 100 px je Einheit des Minispiels.
#
#   python tools/gen_bake_task.py [kontrollblatt.png]

import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

CC = Path(__file__).resolve().parent.parent
SRC = CC / "Resources" / "cookies"
OUT = CC / "Resources" / "wmanor"
SS = 4
LINE = (43, 24, 12)
COOKIES = ["cinnamon_star", "gingerbread_man", "gingerbread_heart", "fir_tree_cookie"]
SIZE = 94                                                                           # laengste Seite eines Stuecks


def disk(r):
    r = max(1, int(round(r)))
    y, x = np.ogrid[-r:r + 1, -r:r + 1]
    return x * x + y * y <= r * r


def cookie(name):
    """Gebackenes Stueck (zugeschnitten, ohne Bodenschatten) und die rohe Fassung in gleicher Form."""
    im = Image.open(SRC / f"cookie_{name}.png").convert("RGBA")
    a = np.asarray(im).copy()
    solid = a[..., 3] > 200
    lab, n = ndimage.label(solid)
    big = 1 + int(np.argmax(ndimage.sum(solid, lab, range(1, n + 1))))             # der Keks, nicht sein Schatten
    keep = ndimage.binary_dilation(lab == big, structure=disk(2))
    a[~keep, 3] = 0
    ys, xs = np.where(keep)
    box = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
    done = Image.fromarray(a, "RGBA").crop(box)
    k = SIZE / max(done.size)
    size = (max(1, round(done.width * k)), max(1, round(done.height * k)))

    shape = (lab == big)[box[1]:box[3], box[0]:box[2]]
    inner = ndimage.binary_erosion(shape, structure=disk(7))
    h, w = shape.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    raw = np.zeros((h, w, 4), np.float32)
    raw[shape] = (*LINE, 255)
    light = np.clip(1.05 - 0.16 * (xx / w + yy / h), 0.86, 1.05)                   # heller oben links
    rim = inner & ~ndimage.binary_erosion(inner, structure=disk(5))                # dunklerer Rand: Teigdicke
    col = np.array((238, 216, 164), np.float32)[None, None, :] * light[..., None]
    col[rim] *= 0.9
    rng = np.random.default_rng(len(name))
    speck = ndimage.gaussian_filter(rng.standard_normal((h, w)).astype(np.float32), 1.1) > 0.55   # Mehl
    col[speck & inner & ~rim] = (250, 240, 214)
    raw[inner, :3] = col[inner]
    raw = Image.fromarray(np.clip(raw, 0, 255).astype(np.uint8), "RGBA")
    return done.resize(size, Image.LANCZOS), raw.resize(size, Image.LANCZOS)


def canvas(w, h):
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def finish(im):
    return im.resize((im.width // SS, im.height // SS), Image.LANCZOS)


def board():
    """Backbrett aus Holz mit ausgerolltem Teig (330 x 260)."""
    w, h = 330, 260
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    S = lambda *v: [x * SS for x in v]
    d.rounded_rectangle(S(4, 4, w - 4, h - 4), radius=22 * SS, fill=LINE)
    d.rounded_rectangle(S(10, 10, w - 10, h - 10), radius=17 * SS, fill=(176, 121, 68))
    d.rounded_rectangle(S(10, 10, w - 10, h - 22), radius=17 * SS, fill=(198, 142, 84))
    rng = np.random.default_rng(7)
    for k in range(9):                                                              # Maserung
        y = 22 + k * 24 + rng.integers(-4, 5)
        d.line(S(26, y, w - 26, y + rng.integers(-3, 4)), fill=(178, 124, 70), width=2 * SS)
    # Teig: unregelmaessige Platte
    t = np.linspace(0, 2 * np.pi, 90, endpoint=False)
    rx, ry = 143 + 6 * np.sin(3 * t + 0.4) + 4 * np.sin(7 * t), 107 + 5 * np.sin(4 * t + 1.1) + 3 * np.sin(9 * t)
    sup = 4.2                                                                       # Superellipse: fast rechteckige Platte
    cx = np.sign(np.cos(t)) * np.abs(np.cos(t)) ** (2 / sup)
    cy = np.sign(np.sin(t)) * np.abs(np.sin(t)) ** (2 / sup)
    pts = [((w / 2 + rx[i] * cx[i]) * SS, (h / 2 - 4 + ry[i] * cy[i]) * SS) for i in range(len(t))]
    d.polygon(pts, fill=LINE)
    inner = [((w / 2 + (rx[i] - 6) * cx[i]) * SS, (h / 2 - 4 + (ry[i] - 6) * cy[i]) * SS) for i in range(len(t))]
    d.polygon(inner, fill=(226, 203, 150))
    top = [((w / 2 + (rx[i] - 6) * cx[i]) * SS, (h / 2 - 9 + (ry[i] - 9) * cy[i]) * SS) for i in range(len(t))]
    d.polygon(top, fill=(240, 219, 168))
    for _ in range(70):                                                             # Mehlstaub
        x, y, r = rng.uniform(30, w - 30), rng.uniform(26, h - 36), rng.uniform(1.0, 2.6)
        d.ellipse(S(x - r, y - r, x + r, y + r), fill=(252, 244, 222, 190))
    return finish(im)


def tray():
    """Backblech mit Backpapier (250 x 230)."""
    w, h = 250, 230
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    S = lambda *v: [x * SS for x in v]
    d.rounded_rectangle(S(3, 3, w - 3, h - 3), radius=20 * SS, fill=LINE)
    d.rounded_rectangle(S(9, 9, w - 9, h - 9), radius=15 * SS, fill=(92, 98, 110))
    d.rounded_rectangle(S(9, 9, w - 9, h - 20), radius=15 * SS, fill=(124, 131, 145))
    d.rounded_rectangle(S(20, 19, w - 20, h - 27), radius=9 * SS, fill=(58, 62, 72))
    d.rounded_rectangle(S(25, 24, w - 25, h - 31), radius=6 * SS, fill=(233, 220, 190))          # Backpapier
    d.rounded_rectangle(S(25, 24, w - 25, h - 46), radius=6 * SS, fill=(242, 231, 204))
    d.line(S(34, 16, 92, 16), fill=(176, 183, 196), width=3 * SS)                               # Glanz am Rand
    return finish(im)


def cutter():
    """Stern-Ausstecher aus Blech (96 x 96), folgt beim Ausstechen der Maus."""
    n = 96
    im = canvas(n, n)
    d = ImageDraw.Draw(im)
    c, r1, r2 = n / 2, 42, 19
    pts = []
    for k in range(10):
        a = -np.pi / 2 + k * np.pi / 5
        r = r1 if k % 2 == 0 else r2
        pts.append(((c + r * np.cos(a)) * SS, (c + r * np.sin(a)) * SS))
    ring = pts + [pts[0], pts[1]]
    d.line(ring, fill=LINE, width=13 * SS, joint="curve")
    d.line(ring, fill=(196, 203, 214), width=7 * SS, joint="curve")
    d.line(ring[:5], fill=(236, 240, 246), width=3 * SS, joint="curve")
    out = finish(im)
    sh = Image.new("RGBA", out.size, (0, 0, 0, 0))                                  # leichter Schlagschatten
    sh.paste((0, 0, 0, 70), (3, 4), out.getchannel("A").filter(ImageFilter.GaussianBlur(1.5)))
    sh.alpha_composite(out)
    return sh


def main():
    made = {"task_villa_bake_board.png": board(), "task_villa_bake_tray.png": tray(), "task_villa_bake_cutter.png": cutter()}
    for i, name in enumerate(COOKIES):
        done, raw = cookie(name)
        sfx = "" if i == 0 else f"_{i}"
        made[f"task_villa_bake_raw{sfx}.png"] = raw
        made[f"task_villa_bake_done{sfx}.png"] = done
    for f, im in made.items():
        im.save(OUT / f, optimize=True)
        print(f, im.size)
    if len(sys.argv) > 1:                                                           # Kontrollblatt: beide Phasen des Minispiels
        sheet = Image.new("RGBA", (1460, 520), (52, 44, 40, 255))
        b, t = made["task_villa_bake_board.png"], made["task_villa_bake_tray.png"]
        P = lambda x, y, im, ox=0: (int(ox + 360 + x * 100 - im.width / 2), int(260 - y * 100 - im.height / 2))
        sheet.alpha_composite(b, P(-1.55, 0.1, b))
        sheet.alpha_composite(t, P(2.05, 0.1, t))
        spots = [(-0.72, 0.55), (0.72, 0.55), (-0.72, -0.55), (0.72, -0.55)]
        slots = [(-0.55, 0.48), (0.55, 0.48), (-0.55, -0.48), (0.55, -0.48)]
        for i in range(4):
            sfx = "" if i == 0 else f"_{i}"
            raw, done = made[f"task_villa_bake_raw{sfx}.png"], made[f"task_villa_bake_done{sfx}.png"]
            if i < 2:                                                               # zwei schon ausgestochen: Loch und Stueck auf dem Blech
                hole = Image.new("RGBA", raw.size, (0, 0, 0, 0))
                hole.paste((128, 102, 69, 230), (0, 0), raw.getchannel("A"))
                sheet.alpha_composite(hole, P(-1.55 + spots[i][0], 0.1 + spots[i][1], raw))
                sheet.alpha_composite(raw, P(2.05 + slots[i][0], 0.1 + slots[i][1], raw))
            else:
                faint = raw.copy()
                faint.putalpha(raw.getchannel("A").point(lambda v: int(v * 0.4)))
                sheet.alpha_composite(faint, P(-1.55 + spots[i][0], 0.1 + spots[i][1], raw))
            t2 = t.resize((int(t.width * 1.2), int(t.height * 1.2)), Image.LANCZOS)
            if i == 0:
                sheet.alpha_composite(t2, P(0, 0.3, t2, 730))
            d2 = done.resize((int(done.width * 1.2), int(done.height * 1.2)), Image.LANCZOS)
            sheet.alpha_composite(d2, P(slots[i][0] * 1.2, 0.3 + slots[i][1] * 1.2, d2, 730))
        cu = made["task_villa_bake_cutter.png"]
        sheet.alpha_composite(cu, P(-1.55 + spots[2][0] + 0.15, 0.1 + spots[2][1] + 0.1, cu))
        sheet.convert("RGB").save(sys.argv[1])


if __name__ == "__main__":
    main()
