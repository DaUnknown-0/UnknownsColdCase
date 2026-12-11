# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# raster.py - Ausschnitt des Gesamtfotos der Karte mit 1-m-Raster, Konsolen (rot), Vents (cyan), Kameras (gelb),
# Tueren (gruen) und Raumgrenzen (weiss), zum Platzieren der Winterdeko.
#   python raster.py <foto.png> <ziel.png> <x0> <y0> <x1> <y1> [px_je_m]
# Das Foto ist das Gesamtbild eines Testlaufs (40 px/m, Kartenrand MinX/MaxY oben links).

import sys

from PIL import Image, ImageDraw

import geo


def main():
    src, dst = sys.argv[1], sys.argv[2]
    x0, y0, x1, y1 = (float(v) for v in sys.argv[3:7])
    ppm = float(sys.argv[7]) if len(sys.argv) > 7 else 80.0
    M = geo.Map()
    minx, miny, maxx, maxy = M.bounds
    im = Image.open(src).convert("RGB")
    k = im.width / (maxx - minx)
    crop = im.crop((int((x0 - minx) * k), int((maxy - y1) * k), int((x1 - minx) * k), int((maxy - y0) * k)))
    crop = crop.resize((int((x1 - x0) * ppm), int((y1 - y0) * ppm)), Image.LANCZOS)
    d = ImageDraw.Draw(crop)

    def P(x, y):
        return (x - x0) * ppm, (y1 - y) * ppm

    for r in M.rooms.values():
        pts = [P(*p) for p in r["poly"]]
        d.line(pts + [pts[0]], fill=(255, 255, 255), width=1)
    gx = int(x0)
    while gx <= x1:
        d.line([P(gx, y0), P(gx, y1)], fill=(0, 255, 255) if gx % 5 == 0 else (90, 90, 90), width=1)
        d.text((P(gx, y1)[0] + 2, 2), str(gx), fill=(255, 255, 0))
        gx += 1
    gy = int(y0)
    while gy <= y1:
        d.line([P(x0, gy), P(x1, gy)], fill=(0, 255, 255) if gy % 5 == 0 else (90, 90, 90), width=1)
        d.text((2, P(x0, gy)[1] + 2), str(gy), fill=(255, 255, 0))
        gy += 1
    for (x, y) in M.consoles.values():
        a, b = P(x, y)
        d.ellipse([a - 5, b - 5, a + 5, b + 5], outline=(255, 0, 0), width=2)
        rr = 0.8 * ppm
        d.ellipse([a - rr, b - rr, a + rr, b + rr], outline=(255, 60, 60), width=1)
    for (x, y) in M.vents:
        a, b = P(x, y)
        d.rectangle([a - 6, b - 6, a + 6, b + 6], outline=(0, 255, 255), width=2)
    for (x, y) in M.cameras:
        a, b = P(x, y)
        d.rectangle([a - 5, b - 5, a + 5, b + 5], outline=(255, 255, 0), width=2)
    for (x, y, l) in M.vdoors:
        d.line([P(x, y - l / 2), P(x, y + l / 2)], fill=(0, 255, 0), width=3)
    for (x, y, l) in M.hdoors:
        d.line([P(x - l / 2, y), P(x + l / 2, y)], fill=(0, 255, 0), width=3)
    crop.save(dst)
    print(dst, crop.size)


if __name__ == "__main__":
    main()
