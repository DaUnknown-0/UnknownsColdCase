# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# measure.py - Laufweg zwischen den Gondel-Bahnsteigen der Glacier Lodge (Raster 0,1 m, Dijkstra 8er-Nachbarschaft,
# Waende/opaque als Linien, glass als Flaechen, Spielerbreite ueber Aufdicken der Hindernisse um 0,25 m).
# Aufruf: python measure.py [ax ay bx by]   (Standard: Bahnsteige aus GlacierGondola.cs)
import heapq, json, math, os, sys
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
MAP = os.path.join(HERE, "..", "..", "Resources", "maps", "glacier", "map.json")
CELL = 0.1
RADIUS = 0.25          # halbe Figurbreite am Fuss
SPEED = 2.5            # Laufgeschwindigkeit bei Spielertempo 1,0 (PlayerPhysics.Speed)


def main(a, b):
    m = json.load(open(MAP, encoding="utf-8"))
    x0, y0, x1, y1 = m["minX"] - 1, m["minY"] - 1, m["maxX"] + 1, m["maxY"] + 1
    W, H = int((x1 - x0) / CELL) + 1, int((y1 - y0) / CELL) + 1
    img = Image.new("L", (W, H), 0)
    dr = ImageDraw.Draw(img)
    px = lambda p: ((p[0] - x0) / CELL, (y1 - p[1]) / CELL)
    for ring in m["walls"]:
        if len(ring) >= 2:
            dr.line([px(p) for p in ring] + [px(ring[0])], fill=255, width=1)
    for ring in m["opaque"]:
        if len(ring) >= 3:
            dr.polygon([px(p) for p in ring], fill=255)
    for ring in m["glass"]:
        if len(ring) >= 3:
            dr.polygon([px(p) for p in ring], fill=255)
    k = int(round(RADIUS / CELL)) * 2 + 1
    img = img.filter(ImageFilter.MaxFilter(k))
    blocked = img.tobytes()
    cell = lambda p: (int(round((p[0] - x0) / CELL)), int(round((y1 - p[1]) / CELL)))
    s, t = cell(a), cell(b)
    for name, c in (("A", s), ("B", t)):
        if blocked[c[1] * W + c[0]]:
            print(f"!! {name} blocked")
    INF = 1e18
    dist = {s: 0.0}
    prev = {}
    pq = [(0.0, s)]
    N = [(1, 0, 1.0), (-1, 0, 1.0), (0, 1, 1.0), (0, -1, 1.0), (1, 1, 1.4142), (1, -1, 1.4142), (-1, 1, 1.4142), (-1, -1, 1.4142)]
    while pq:
        d, (x, y) = heapq.heappop(pq)
        if (x, y) == t:
            break
        if d > dist.get((x, y), INF):
            continue
        for dx, dy, c in N:
            nx, ny = x + dx, y + dy
            if nx < 0 or ny < 0 or nx >= W or ny >= H or blocked[ny * W + nx]:
                continue
            if dx and dy and (blocked[y * W + nx] or blocked[ny * W + x]):
                continue
            nd = d + c
            if nd < dist.get((nx, ny), INF):
                dist[(nx, ny)] = nd
                prev[(nx, ny)] = (x, y)
                heapq.heappush(pq, (nd, (nx, ny)))
    if t not in dist:
        print("!! no path")
        return
    # Rasterweg glaetten: Laenge der Sehnen ueber 1-m-Stuecke (8er-Raster ueberschaetzt sonst um bis zu 8 %)
    path = [t]
    while path[-1] != s:
        path.append(prev[path[-1]])
    path.reverse()
    pts = [(x0 + p[0] * CELL, y1 - p[1] * CELL) for p in path]
    step = 10
    smooth = sum(math.dist(pts[i], pts[min(i + step, len(pts) - 1)]) for i in range(0, len(pts) - 1, step))
    raw = dist[t] * CELL
    print(f"walk A{a} -> B{b}: grid {raw:.1f} m, smoothed {smooth:.1f} m, {smooth / SPEED:.1f} s at {SPEED} m/s")
    out = os.path.join(HERE, "_walk.png")
    vis = Image.merge("RGB", (img, img, img)).point(lambda v: 60 if v else 230)
    d2 = ImageDraw.Draw(vis)
    d2.line([px(p) for p in pts], fill=(220, 40, 40), width=3)
    vis.save(out)
    print(out)


if __name__ == "__main__":
    v = [float(x) for x in sys.argv[1:5]] if len(sys.argv) >= 5 else [-18.2, -7.9, 18.5, 12.2]
    main((v[0], v[1]), (v[2], v[3]))
