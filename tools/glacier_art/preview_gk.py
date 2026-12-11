# preview_gk.py - Probebild von Glacier Lodge ohne Schreibzugriff auf Resources: Boden, Requisiten und Konsolen wie im
# Generator, aber nur im Speicher gerechnet und als ein Bild gespeichert. Zum Ausprobieren von Plaetzen und Felsen.
#
#   python preview_gk.py <ausgabe.png> [ppm] [x0 y0 x1 y1]
#
# Gibt ausserdem die Erreichbarkeitspruefung des Generators aus (check_reach) und warnt bei Requisiten in Sperrzonen
# (Gondel-Bahnsteige, Seilstrecke, Eisflaeche).

import sys
from pathlib import Path

from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import gen_winter_map as G  # noqa: E402


SHELLS = None
ZONES = [(-18.2, -7.9), (18.5, 12.2), (-16.5, -7.55), (17, 12.63)]


def check_props(L, G, WA, walk, rms):
    """Neue Requisiten pruefen: Fuss passend zur Art (glass im Begehbaren, deco im Schnee daneben), Bild nicht in den
    Gondel-Sperrzonen (1,5 m um Bahnsteige und Parkplaetze, Seilstrecke), nicht auf der Eisflaeche, nicht ueber Konsolen."""
    from shapely.geometry import LineString, Point, box
    zones = [Point(p).buffer(1.5) for p in ZONES]
    zones += [LineString([(-16.5, -10.8), (-16.5, 16)]).buffer(1.5), LineString([(17, 9.2), (17, 16)]).buffer(1.5)]
    rink = rms["rink"][2]
    cons = {k: Point(v) for k, v in (dict(L.TASK_REWORK)).items()}
    bad = 0
    for kind, s, mode in L.GK_PROPS:
        x0, y0, x1, y1 = WA.shape_bounds(s)
        foot = box(x0, y0, x1, y1)
        im = WA.sprite(kind, G.PROP_PPM) if WA.has(kind) else None
        w = max((im.width / G.PROP_PPM) if im is not None else 0, x1 - x0)
        h = (im.height / G.PROP_PPM) if im is not None else WA.KINDS[kind][2]
        cx = (x0 + x1) / 2
        pic = box(cx - w / 2, y0, cx + w / 2, y0 + h)
        msg = []
        if mode == "glass" and not walk.buffer(0.01).contains(foot):
            msg.append("Fuss nicht ganz begehbar")
        if mode == "deco" and walk.intersection(foot).area > 0.02:
            msg.append(f"Fuss {walk.intersection(foot).area:.2f} m2 auf dem Weg")
        if mode == "deco" and SHELLS.intersection(foot).area > 0.02:
            msg.append("Fuss in einer Gebaeudewand")
        if any(z.intersects(pic) for z in zones):
            msg.append("Bild in Gondel-Sperrzone")
        if rink.intersection(pic).area > 0.01:
            msg.append("Bild auf der Eisbahn")
        near = [k for k, p in cons.items() if pic.buffer(0.1).contains(p) or foot.buffer(0.35).contains(p)]
        if near:
            msg.append("Konsole im Bild/Fuss: " + ", ".join(near))
        if msg:
            bad += 1
            print(f"PROP {kind} {s[1:]}: " + "; ".join(msg) + f"  (Bild {w:.2f} x {h:.2f} m)")
    print(f"Requisiten-Pruefung: {bad} Auffaelligkeit(en) bei {len(L.GK_PROPS)} neuen Requisiten")


def main(argv):
    out = argv[0]
    ppm = float(argv[1]) if len(argv) > 1 else 30
    G.setup("glacier")
    L = G.L
    walk, outdoor, shells, doors = G.build()
    rms = G.rooms(walk)
    obst = G.obstacles()
    consoles = G.place_consoles(walk, rms, doors, obst)
    G.check_reach(walk, rms, doors, obst, consoles)
    ctx = G.Ctx(walk, outdoor, shells, doors, rms, consoles)
    import winter_floor as WF
    import winter_art as WA
    global SHELLS
    from shapely.ops import unary_union
    SHELLS = unary_union(shells)
    check_props(L, G, WA, walk, rms)
    floor = WF.render(ctx, int(ppm)).convert("RGBA")
    bx0, by0, bx1, by1 = L.BOUNDS
    items = []
    for i, (kind, shp, _m) in enumerate(L.PROPS):
        if not WA.has(kind):
            print("WARN kein Bild fuer", kind)
            continue
        im, wx, wy, base = WA.draw(kind, shp, i, G.PROP_PPM, height=getattr(L, "PROP_HEIGHT", {}).get(i),
                                   flip=i in getattr(L, "PROP_FLIP", ()))
        items.append((base, im, wx, wy))
    for key, (x, y) in consoles.items():
        r = WA.console_for(key, G.PROP_PPM, L.ART) if hasattr(WA, "console_for") else WA.console(key, G.PROP_PPM, L.ART)
        if r is None:
            if key.split("/")[1] == "MedScanner":
                r = WA.medscanner(G.PROP_PPM)
            else:
                continue
        im, ax, ay = r
        items.append((y, im, x - ax / G.PROP_PPM, y - ay / G.PROP_PPM))
    k = ppm / G.PROP_PPM
    for base, im, wx, wy in sorted(items, key=lambda t: -t[0]):
        sm = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
        px, py = (wx - bx0) * ppm, (by1 - wy) * ppm - sm.height
        floor.alpha_composite(sm, (int(round(px)), int(round(py))))
    d = ImageDraw.Draw(floor)
    for zx, zy in ((-18.2, -7.9), (18.5, 12.2), (-16.5, -7.55), (17, 12.63)):
        d.ellipse([((zx - 1.5) - bx0) * ppm, (by1 - zy - 1.5) * ppm, ((zx + 1.5) - bx0) * ppm, (by1 - zy + 1.5) * ppm],
                  outline=(255, 0, 255), width=2)
    if len(argv) >= 6:
        x0, y0, x1, y1 = (float(v) for v in argv[2:6])
        floor = floor.crop((int((x0 - bx0) * ppm), int((by1 - y1) * ppm), int((x1 - bx0) * ppm), int((by1 - y0) * ppm)))
    floor.convert("RGB").save(out)
    print(out, floor.size)


if __name__ == "__main__":
    main(sys.argv[1:])
