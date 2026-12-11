# Unknown's Cold Case: rote Reste am Laternenkopf der Glacier-Laterne entfernen (User 11.12.: rote Flecken links und rechts
# neben dem Glas). Der Freisteller hatte den warmen Schein des Rohbilds als rote Flaeche stehen lassen. Bereinigt das
# Quellbild tools/glacier_art/cut/laterne_gl.png und die vier Kopien im fertigen Atlas glacier_props_0.png (Lage aus
# map.json), damit kein Volllauf der Kartengeneratoren noetig ist. Aufruf: python glacier_lantern_fix.py
import colorsys
import json
import os
from collections import deque
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
CUT = os.path.join(HERE, "glacier_art", "cut", "laterne_gl.png")
MAPDIR = os.path.normpath(os.path.join(HERE, "..", "Resources", "maps", "glacier"))


def reddish(r, g, b):
    h, s, v = colorsys.rgb_to_hsv(r / 255.0, g / 255.0, b / 255.0)
    deg = h * 360.0
    if (deg >= 325.0 or deg <= 14.0) and s >= 0.28 and v >= 0.22:
        return True
    return r >= 40 and r > 1.6 * g and r > 1.25 * b            # dunkelroter Randsaum (Metall ist grau, Glas gelb)


def clean(im):
    """Rote Pixel durchsichtig, danach nur das groesste zusammenhaengende Stueck behalten (lose Randreste fallen weg)."""
    im = im.convert("RGBA")
    w, h = im.size
    px = im.load()
    removed = 0
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a and reddish(r, g, b):
                px[x, y] = (r, g, b, 0)
                removed += 1
    seen = [[False] * w for _ in range(h)]
    parts = []
    for y in range(h):
        for x in range(w):
            if seen[y][x] or px[x, y][3] < 40:
                continue
            part, todo = [], deque([(x, y)])
            seen[y][x] = True
            while todo:
                cx, cy = todo.popleft()
                part.append((cx, cy))
                for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                    if 0 <= nx < w and 0 <= ny < h and not seen[ny][nx] and px[nx, ny][3] >= 40:
                        seen[ny][nx] = True
                        todo.append((nx, ny))
            parts.append(part)
    parts.sort(key=len, reverse=True)
    keep = set(parts[0]) if parts else set()
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a and (x, y) not in keep:
                px[x, y] = (r, g, b, 0)
                removed += 1
    for _ in range(2):                                           # einzelne abstehende Randpixel weg
        loose = []
        for y in range(h):
            for x in range(w):
                if px[x, y][3] < 40:
                    continue
                near = sum(1 for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1))
                           if 0 <= nx < w and 0 <= ny < h and px[nx, ny][3] >= 40)
                if near <= 1:
                    loose.append((x, y))
        for x, y in loose:
            r, g, b, a = px[x, y]
            px[x, y] = (r, g, b, 0)
        removed += len(loose)
    holes = []                                                   # Loecher im Rahmen mit dem Mittel der Nachbarn fuellen
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            if px[x, y][3] >= 40:
                continue
            near = [px[nx, ny] for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1))]
            if all(n[3] >= 200 for n in near):
                holes.append((x, y, tuple(sum(n[k] for n in near) // 4 for k in range(3)) + (255,)))
    for x, y, c in holes:
        px[x, y] = c
    return im, removed


def main():
    im, n = clean(Image.open(CUT))
    im.save(CUT)
    print(f"{CUT}: {n} Pixel entfernt")
    data = json.load(open(os.path.join(MAPDIR, "map.json"), encoding="utf-8"))
    pages = {}
    for p in data["props"]:
        if p["kind"] != "laterne_gl":
            continue
        path = os.path.join(MAPDIR, f"glacier_props_{p['atlas']}.png")
        page = pages.setdefault(path, Image.open(path).convert("RGBA"))
        top = page.height - p["y"] - p["h"]                      # map.json zaehlt die Zeilen von unten (Unity)
        box = (p["x"], top, p["x"] + p["w"], top + p["h"])
        part, n = clean(page.crop(box))
        page.paste(part, box)
        print(f"{os.path.basename(path)} {box}: {n} Pixel entfernt")
    for path, page in pages.items():
        page.save(path)


if __name__ == "__main__":
    main()
