# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# gen_winter_map.py - Winterkarten als Graybox im Atlas-Dateiformat (Atlas docs/MAP_FORMAT.md): schreibt map.json,
# Bodenkacheln, Objekt-Atlas, Minimap, Logo und Symbol nach Resources/maps/<key>/. WinterMaps.cs bettet den Ordner ein
# und laesst Atlas die Datei lesen (AtlasMapFile.Read).
#
#   python tools/gen_winter_map.py glacier          Glacier Lodge (glacier_layout.py)
#   python tools/gen_winter_map.py krampusmarket    Krampus Market (krampusmarket_layout.py)
#   --fast                                          Boden mit 24 px/m (Probelauf)
#   --collision-only                                nur Kollision, Raeume, Flure und Vent-Plaetze in map.json neu (Grafik,
#                                                   Konsolenplaetze und alles andere bleiben wie im letzten Volllauf)
#   --minimap-only                                  nur Minimap-Bild und mapLabels in map.json neu (Raumnamen weichen den
#                                                   Vent-Symbolen aus, die TOR auf die Karte zeichnet)
#
# Kopie von Unknown's Halloweens gen_graveyard.py (Stand 05.11.2026), erweitert um Polygon-, Kreis- und Ringflaechen,
# Wege mit eigener Breite und Felsen (nur Optik). Grafik (seit 06.11. "komplettes Design"): winter_floor.py (Boden, Waende,
# Licht), winter_art.py (Objekte und Konsolen aus den GPT-Boegen), winter_mats.py (Materialien). Eine Karte ohne L.ART bleibt
# Graybox (Boden mit Raumnamen, graue Bloecke, Konsolen der Skeld).

import importlib
import json
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont
from shapely.geometry import Point, LineString, Polygon, box
from shapely.affinity import translate, scale as shp_scale
from shapely.ops import unary_union

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parent
sys.path.insert(0, str(PROJECT.parent / "UnknownsAtlas" / "tools"))
sys.path.insert(0, str(HERE))
import map_labels  # noqa: E402  (aus Atlas)
import museum_art as A  # noqa: E402  (pack, shape_bounds)
import keep_foreign  # noqa: E402  Signatur-Tasks (map.json "foreignTasks", Assets/TaskRework/signature_tasks.py) ueberleben den Lauf
import hashlib  # noqa: E402
from PIL import ImageFilter  # noqa: E402

L = None
KEY = OUT = PREVIEW = None
FLOOR_PPM = 64            # Graybox: 64 px/m reicht, haelt die DLL klein
ART_PPM = 112             # mit Grafik (Ravenhollow: 128; 112 haelt die DLL kleiner)
PROP_PPM = 120
BX0 = BY0 = BX1 = BY1 = 0.0


def setup(key):
    global L, KEY, OUT, PREVIEW, BX0, BY0, BX1, BY1
    L = importlib.import_module(f"{key}_layout")
    KEY = L.KEY
    OUT = PROJECT / "Resources" / "maps" / KEY
    PREVIEW = HERE / f"_{KEY}"
    BX0, BY0, BX1, BY1 = L.BOUNDS


def shape_geom(s):
    if s[0] == "rect":
        return box(*s[1:5])
    if s[0] == "circle":
        return Point(s[1], s[2]).buffer(s[3], 24)
    if s[0] == "ellipse":
        return shp_scale(Point(s[1], s[2]).buffer(1, 24), s[3], s[4])
    if s[0] == "poly":
        return Polygon(s[1]).buffer(0)
    if s[0] == "ring":                                   # ("ring", cx, cy, r_innen, r_aussen)
        return Point(s[1], s[2]).buffer(s[4], 48).difference(Point(s[1], s[2]).buffer(s[3], 48))
    raise ValueError(s)


def opening_rect(inner, side, a, b):
    x0, y0, x1, y1 = inner
    t = L.WALL
    if side == "N":
        return box(a, y1 - 0.01, b, y1 + t + 0.01)
    if side == "S":
        return box(a, y0 - t - 0.01, b, y0 + 0.01)
    if side == "E":
        return box(x1 - 0.01, a, x1 + t + 0.01, b)
    return box(x0 - t - 0.01, a, x0 + 0.01, b)


def clearing(shape):
    if shape[0] == "rect":
        x0, y0, x1, y1 = shape[1:5]
        c = min(L.CORNER, (x1 - x0) / 2 - 0.05, (y1 - y0) / 2 - 0.05)
        return box(x0 + c, y0 + c, x1 - c, y1 - c).buffer(c, 16)
    return shape_geom(shape)


def path_geom(p):
    w, pts = p
    return LineString(pts).buffer(w / 2, 16)


def build():
    outdoor = [clearing(shape) for _k, _n, _s, shape in L.CLEARINGS]
    outdoor += [path_geom(p) for p in L.PATHS]
    outdoor += [shape_geom(s) for s in getattr(L, "WALK_EXTRA", [])]
    outdoor = unary_union(outdoor).intersection(box(BX0, BY0, BX1, BY1))
    shells, inners, openings, doors = [], [], [], []
    for key, _n, _s, inner, dl in L.BUILDINGS:
        x0, y0, x1, y1 = inner
        shells.append(box(x0 - L.WALL, y0 - L.WALL, x1 + L.WALL, y1 + L.WALL))
        inners.append(box(*inner))
        for side, a, b, kind in dl:
            o = opening_rect(inner, side, a, b)
            openings.append(o)
            doors.append((key, side, a, b, kind, o))
    walk = outdoor.difference(unary_union(shells))
    walk = unary_union([walk] + inners + openings).buffer(0)
    return walk, outdoor, shells, doors


def rooms(walk):
    out = {}
    for key, name, sysname, inner, _d in L.BUILDINGS:
        out[key] = (name, sysname, box(*inner))
    for key, name, sysname, shape in L.CLEARINGS:
        g = clearing(shape).intersection(walk)
        g = g.difference(unary_union([box(*b[3]).buffer(L.WALL) for b in L.BUILDINGS]))
        if g.geom_type != "Polygon":
            g = max(g.geoms, key=lambda p: p.area)
        out[key] = (name, sysname, g)
    return out


def geom_parts(g):
    if g.is_empty:
        return []
    if g.geom_type == "Polygon":
        return [g]
    return [p for p in getattr(g, "geoms", []) if p.geom_type == "Polygon"]


def rings_of(g):
    out = []
    for p in geom_parts(g):
        out.append(list(p.exterior.coords)[:-1])
        for h in p.interiors:
            out.append(list(h.coords)[:-1])
    return out


def hit_shape(s, kind):
    return getattr(L, "HITBOX", {}).get((kind, s), s)


def blockers():
    """Glas-Sperren ohne eigenes Bild (Budenreihen auf dem Krampus-Markt: eine Flaeche ueber mehrere Buden samt Luecken)."""
    return [shape_geom(s) for s in getattr(L, "BLOCKERS", [])]


def obstacles():
    return [shape_geom(hit_shape(s, k)) for k, s, m in L.PROPS if m in ("opaque", "glass")] + blockers()


def place_consoles(walk, rms, doors, obst):
    placed = {}
    free = walk.difference(unary_union(obst).buffer(0.5)).buffer(0) if obst else walk
    edge = walk.boundary
    taken = [Point(p) for p in list(L.FIXED.values()) + [L.EMERGENCY, L.SURVEILLANCE, L.ADMIN_TABLE, L.FREEPLAY, L.SPAWN]]
    taken += [Point(p) for p in L.VENTS.values()] + [Point(p) for p in L.CAMERAS]
    door_pts = [o.centroid for *_r, o in doors]
    for key, (name, sysname, g) in rms.items():
        keys = [k for k in L.SKELD_CONSOLES.get(sysname, []) if k not in L.FIXED]
        cands = []
        for part in geom_parts(g.buffer(-0.55)):
            line = part.exterior
            n = max(16, int(line.length / 0.3))
            for i in range(n):
                p = line.interpolate(i / n, normalized=True)
                if edge.distance(p) > 0.75 or not free.contains(p):
                    continue
                if min([p.distance(q) for q in door_pts] + [99]) < 1.6:
                    continue
                cands.append(p)
        chosen = []
        for k in keys:
            best, score = None, -1e9
            for need in (1.3, 1.0, 0.8):
                for p in cands:
                    dd = min([p.distance(q) for q in chosen + taken] + [99])
                    if dd < need:
                        continue
                    sc = min(dd, 4.0) + 0.1 * (p.y - g.centroid.y)
                    if sc > score:
                        best, score = p, sc
                if best is not None:
                    break
            if best is None:
                best = g.representative_point()
                print(f"WARN no spot for {k} in {name}")
            chosen.append(best)
            placed[k] = (round(best.x, 2), round(best.y, 2))
        taken.extend(chosen)
    placed.update(L.FIXED)
    placed.update(getattr(L, "TASK_REWORK", {}))     # Task-Umzuege 12/2026: zuletzt, die Verteilung oben bleibt unveraendert
    return placed


def check_reach(walk, rms, doors, obst, consoles):
    """Begehbarkeit pruefen: Spielerkreis (0,3 m) gegen Waende und Hindernisse; alle Raeume, Konsolen und Vents in
    einer Zusammenhangskomponente, kein Hindernis direkt vor einer Tuer. Rueckgabe: Zahl der Probleme."""
    free = walk.buffer(-0.28)
    if obst:
        free = free.difference(unary_union(obst).buffer(0.28))
    free = free.buffer(0)
    comps = sorted(geom_parts(free), key=lambda g: -g.area)
    main = comps[0]
    bad = 0
    for k, (_n, _s, g) in rms.items():
        if g.intersection(main).area < 1.0:
            print(f"WARN room {k} not reachable")
            bad += 1
    pts = [(k, Point(p)) for k, p in consoles.items()] + [(f"vent {v}", Point(p)) for v, p in L.VENTS.items()]
    pts += [("emergency", Point(L.EMERGENCY)), ("spawn", Point(L.SPAWN)), ("surveillance", Point(L.SURVEILLANCE)),
            ("admin", Point(L.ADMIN_TABLE)), ("freeplay", Point(L.FREEPLAY))]
    for name, pt in pts:
        if main.distance(pt) > 0.75:
            print(f"WARN not reachable: {name} ({main.distance(pt):.2f} m from the main area)")
            bad += 1
    for key, side, a, b, kind, o in doors:
        through = o.buffer(0.05).intersection(free)
        if through.is_empty or through.area < 0.2:
            print(f"WARN door/gap {key}-{side} blocked")
            bad += 1
    small = [round(g.area, 1) for g in comps[1:] if g.area > 0.5]
    print(f"reach check: {len(comps)} free component(s){' ' + str(small) if small else ''}, {bad} problem(s)")
    return bad


def P(x, y, s):
    return ((x - BX0) * s, (BY1 - y) * s)


def font(size):
    try:
        return ImageFont.truetype("arialbd.ttf", size)
    except OSError:
        return ImageFont.load_default()


class Ctx:
    def __init__(self, walk, outdoor, shells, doors, rms, consoles):
        self.walk, self.outdoor, self.shells, self.doors, self.rooms = walk, outdoor, shells, doors, rms
        self.consoles = consoles
        self.bounds = L.BOUNDS
        self.layout = L


# ------------------------------------------------------------------ Boden (Graybox, winterlich eingefaerbt)

def render_floor(ctx, ppm):
    img = None
    if getattr(L, "ART", None):
        import winter_floor as WF
        img = WF.render(ctx, ppm)
    if img is None:
        img = graybox_floor(ctx, ppm)
    OUT.mkdir(parents=True, exist_ok=True)
    PREVIEW.mkdir(exist_ok=True)
    img.save(PREVIEW / "preview_floor.jpg", quality=88)
    ww, hh = img.size
    for old in OUT.glob(f"{KEY}_floor_*.jpg"):
        old.unlink()
    cols, rows = math.ceil(ww / 1024), math.ceil(hh / 1024)
    tw, th = (ww // cols) // 4 * 4, (hh // rows) // 4 * 4
    tiles, i = [], 0
    for r in range(rows):
        for c in range(cols):
            x0, y0 = c * tw, r * th
            x1 = ww if c == cols - 1 else x0 + tw
            y1 = hh if r == rows - 1 else y0 + th
            w4, h4 = (x1 - x0) // 4 * 4, (y1 - y0) // 4 * 4
            img.crop((x0, y0, x0 + w4, y0 + h4)).save(OUT / f"{KEY}_floor_{i}.jpg", quality=86)
            tiles.append((i, BX0 + x0 / ppm, BY1 - (y0 + h4) / ppm, w4, h4))
            i += 1
    print(f"floor {ww}x{hh} in {len(tiles)} tile(s)")
    return tiles


def poly_fill(d, g, s, fill):
    """Flaeche mit Loechern fuellen (Ringstrasse): ueber eine Maske, ein Loch darf das Bild darunter nicht ueberdecken."""
    img = d._image
    mask = Image.new("L", img.size, 0)
    md = ImageDraw.Draw(mask)
    for p in geom_parts(g):
        md.polygon([P(*q, s) for q in p.exterior.coords], fill=255)
        for h in p.interiors:
            md.polygon([P(*q, s) for q in h.coords], fill=0)
    img.paste(Image.new("RGB", img.size, fill[:3]), (0, 0), mask)


def graybox_floor(ctx, s):
    C = L.COLORS
    ww, hh = int((BX1 - BX0) * s), int((BY1 - BY0) * s)
    img = Image.new("RGB", (ww, hh), C["void"])
    d = ImageDraw.Draw(img, "RGBA")
    for shp in getattr(L, "ROCKS", []):
        poly_fill(d, shape_geom(shp), s, C["rock"])
    for shp in getattr(L, "DECO_AREAS", []):                      # z. B. Budenring, Gondelseil
        poly_fill(d, shape_geom(shp[1]), s, shp[2])
    for sh in ctx.shells:
        d.polygon([P(*q, s) for q in sh.exterior.coords], fill=C["wall"])
    outdoor_walk = ctx.walk.difference(unary_union([box(*b[3]) for b in L.BUILDINGS]))
    poly_fill(d, outdoor_walk, s, C["snow"])
    for key, _n, _s, inner, _d in L.BUILDINGS:
        g = box(*inner)
        d.polygon([P(*q, s) for q in g.exterior.coords], fill=C["indoor"])
        # Graybox-Raster 1 m, damit man Groessen abschaetzen kann
        x0, y0, x1, y1 = inner
        for gx in range(math.ceil(x0), math.floor(x1) + 1):
            d.line([P(gx, y0, s), P(gx, y1, s)], fill=C["grid"], width=1)
        for gy in range(math.ceil(y0), math.floor(y1) + 1):
            d.line([P(x0, gy, s), P(x1, gy, s)], fill=C["grid"], width=1)
    for key, shape in getattr(L, "ICE", []):
        poly_fill(d, clearing(shape).intersection(ctx.walk), s, C["ice"])
    for *_r, kind, o in ctx.doors:
        g = o.intersection(ctx.walk)
        poly_fill(d, g, s, C["door"] if kind == "door" else C["indoor"])
    f = font(max(12, int(s * 0.55)))
    for key, (name, _sys, g) in ctx.rooms.items():
        c = g.representative_point()
        d.text(P(c.x, c.y, s), name.upper(), font=f, fill=C["label"], anchor="mm")
    return img


# ------------------------------------------------------------------ Objekte (graue Bloecke)

def graybox_prop(kind, shp):
    x0, y0, x1, y1 = A.shape_bounds(shp)
    pad = 0.06
    lift = 0.35 if kind not in getattr(L, "FLAT_KINDS", ()) else 0.0
    w, h = max(2, int((x1 - x0 + 2 * pad) * PROP_PPM)), max(2, int((y1 - y0 + 2 * pad + lift) * PROP_PPM))
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    col = L.PROP_COLORS.get(kind, (150, 150, 158))
    p = pad * PROP_PPM
    if shp[0] in ("circle", "ellipse"):
        d.ellipse([p, p, w - p, h - p], fill=col + (255,), outline=(20, 24, 32, 255), width=3)
    else:
        d.rectangle([p, p, w - p, h - p], fill=col + (255,), outline=(20, 24, 32, 255), width=3)
    return im, x0 - pad, y0 - pad, y0


def render_props(ctx):
    if not L.PROPS:
        return []
    images, meta = [], []
    WA = None
    if getattr(L, "ART", None):
        import winter_art as WA
    for i, (kind, shp, _mode) in enumerate(L.PROPS):
        if WA is not None and WA.has(kind):
            im, wx, wy, base = WA.draw(kind, shp, i, PROP_PPM, height=getattr(L, "PROP_HEIGHT", {}).get(i), flip=i in getattr(L, "PROP_FLIP", ()))
        else:
            im, wx, wy, base = graybox_prop(kind, shp)
        images.append((i, im))
        fx0, _, fx1, _ = A.shape_bounds(shp)
        meta.append((kind, wx, wy, base, fx0, fx1))
    atlases, placed = A.pack(images, max_w=2048, max_h=2048)
    for old in OUT.glob(f"{KEY}_props_*.png"):
        old.unlink()
    for k, atlas in enumerate(atlases):
        atlas.save(OUT / f"{KEY}_props_{k}.png", optimize=True)
    out = []
    for i in range(len(images)):
        kind, wx, wy, base, fx0, fx1 = meta[i]
        page, x, y, ww, hh = placed[i]
        out.append({"kind": kind, "atlas": page, "x": x, "y": atlases[page].height - y - hh, "w": ww, "h": hh,
                    "worldX": round(wx, 4), "worldY": round(wy, 4), "baseY": round(base, 4),
                    "footX0": round(fx0, 4), "footX1": round(fx1, 4)})
    print(f"props {len(out)} in {len(atlases)} atlas(es)")
    return out


# ------------------------------------------------------------------ Konsolen, Vents, Tueren, Kameras

def render_consoles(ctx, slots):
    if not getattr(L, "ART", None):
        return []
    import winter_art as WA
    sprites = WA.render_all(ctx, PROP_PPM, slots, L.ART)
    names, by_content = {}, {}
    for key in sorted(sprites):
        img, ax, ay = sprites[key]
        h = (img.size, round(ax, 2), round(ay, 2), hashlib.md5(img.tobytes()).hexdigest())
        by_content.setdefault(h, []).append(key)
    uniq = list(by_content.items())
    images = []
    for i, (h, keys) in enumerate(uniq):
        img, ax, ay = sprites[keys[0]]
        images.append((i, img))
    atlases, placed = A.pack(images, max_w=2048, max_h=2048)
    for old in OUT.glob(f"{KEY}_consoles_*.png"):
        old.unlink()
    for k, atlas in enumerate(atlases):
        atlas.save(OUT / f"{KEY}_consoles_{k}.png", optimize=True)
    out = []
    for i, (h, keys) in enumerate(uniq):
        page, x, y, w, hh = placed[i]
        _img, ax, ay = sprites[keys[0]]
        for key in keys:
            out.append({"key": key, "atlas": page, "x": x, "y": atlases[page].height - y - hh, "w": w, "h": hh,
                        "pivotX": round(ax / w, 4), "pivotY": round(ay / hh, 4)})
    out.sort(key=lambda e: e["key"])
    print(f"console sprites {len(out)} ({len(uniq)} unique) in {len(atlases)} atlas(es)")
    return out


# ------------------------------------------------------------------ Minimap, Logo, Symbol

MAP_LABELS = []
# TOR zeichnet mit "Show Vents On Map" an jedem Vent ein Symbol auf die Karte. Gemessen im Spiel (11.12.): rund 1,65 x 1,15 m
# auf der Glacier-Karte. Fuenf von zwoelf Vents lagen genau auf dem Raumnamen ("Lift [Vent]rol"). Halbe Groesse mit Rand:
VENT_ICON = (0.95, 0.72)


def label_spot(d, f, name, cx, cy, area, s, vents):
    """Platz fuer den Raumnamen: die Raummitte, wenn dort kein Vent-Symbol liegt, sonst die naechste freie Stelle im Raum
    (lieber nach oben oder unten als zur Seite). Rechnet wie map_labels.place, auch den Umbruch auf zwei Zeilen."""
    def rect_at(x, y):
        rect = map_labels._world_rect(x, y, map_labels._bbox(d, f, name), s)
        if not map_labels._fits(rect, area) and " " in name:
            words = name.split(" ")
            best = None
            for i in range(1, len(words)):
                bb = map_labels._bbox(d, f, " ".join(words[:i]) + "\n" + " ".join(words[i:]))
                if best is None or bb[2] - bb[0] < best[0]:
                    best = (bb[2] - bb[0], bb)
            rect = map_labels._world_rect(x, y, best[1], s)
        return rect

    def free(rect):
        x, y, hw, hh = rect
        r = box(x - hw, y - hh, x + hw, y + hh)
        return not any(r.intersects(v) for v in vents)

    if free(rect_at(cx, cy)):
        return cx, cy, False
    best = None
    for iy in range(-20, 21):
        for ix in range(-16, 17):
            x, y = cx + ix * 0.25, cy + iy * 0.2
            rect = rect_at(x, y)
            if not free(rect) or not map_labels._fits(rect, area):
                continue
            cost = abs(iy) * 0.2 + abs(ix) * 0.25 * 1.5
            if best is None or cost < best[0]:
                best = (cost, x, y)
    if best is None:
        return cx, cy, False
    return best[1], best[2], True


def minimap(ctx):
    s = 24
    ww, hh = int((BX1 - BX0) * s), int((BY1 - BY0) * s)
    img = Image.new("RGBA", (ww, hh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    Pt = lambda x, y: ((x - BX0) * s, (BY1 - y) * s)
    for p in geom_parts(ctx.walk):
        d.polygon([Pt(*q) for q in p.exterior.coords], fill=(214, 228, 240, 235))
        for h in p.interiors:
            d.polygon([Pt(*q) for q in h.coords], fill=(0, 0, 0, 0))
    for p in geom_parts(ctx.walk):
        for ring in [p.exterior] + list(p.interiors):
            d.line([Pt(*q) for q in ring.coords], fill=(22, 30, 44, 255), width=4, joint="curve")
    f = font(16)
    MAP_LABELS.clear()
    vents = [box(x - VENT_ICON[0], y - VENT_ICON[1], x + VENT_ICON[0], y + VENT_ICON[1]) for x, y in L.VENTS.values()]
    moved = []
    for key, (name, _s, g) in ctx.rooms.items():
        c = g.representative_point()
        x, y, shifted = label_spot(d, f, name, c.x, c.y, g.buffer(-0.2), s, vents)
        if shifted:
            moved.append(f"{name} ({x - c.x:+.2f}, {y - c.y:+.2f})")
        map_labels.place(d, f, name, x, y, g.buffer(-0.2), s, Pt, (22, 30, 44, 255), MAP_LABELS)
    covered = [name for (name, _s2, _g2), (x, y, hw, hh) in zip(ctx.rooms.values(), MAP_LABELS)
               if any(box(x - hw, y - hh, x + hw, y + hh).intersects(v) for v in vents)]
    print(f"minimap: {len(MAP_LABELS)} label(s), moved off a vent: {', '.join(moved) or 'none'}; still under a vent: {', '.join(covered) or 'none'}")
    img.save(OUT / f"{KEY}_minimap.png", optimize=True)


def button_and_icon():
    if getattr(L, "ART", None):                                    # volle Grafik: Knopf und Symbol im Atlas-Stil
        import winter_brand
        winter_brand.render(str(OUT), KEY, L.ART)
        return
    b = Image.new("RGBA", (1000, 250), (0, 0, 0, 0))
    d = ImageDraw.Draw(b)
    d.rounded_rectangle([10, 30, 990, 220], 40, fill=(16, 28, 44, 235), outline=(150, 210, 255), width=8)
    text = L.DISPLAY_NAME.upper()
    size = 110
    while size > 40 and d.textlength(text, font=font(size)) > 900:
        size -= 4
    d.text((500, 125), text, font=font(size), fill=(214, 238, 255), anchor="mm")
    b.save(OUT / f"button_{KEY}.png", optimize=True)
    i = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    d = ImageDraw.Draw(i)
    d.ellipse([8, 8, 248, 248], fill=(16, 28, 44, 255), outline=(150, 210, 255), width=8)
    d.text((128, 128), L.ICON_TEXT, font=font(96), fill=(214, 238, 255), anchor="mm")
    i.save(OUT / f"icon_{KEY}.png", optimize=True)


# ------------------------------------------------------------------ map.json

def v2(p):
    return [round(p[0], 4), round(p[1], 4)]


def door_group(key):
    return next(b[2] for b in L.BUILDINGS if b[0] == key)


DOOR_SYSTEMS = ("Cafeteria", "Storage", "Electrical", "LowerEngine", "UpperEngine", "Security", "MedBay")


def door_slots(doors):
    vert, hori = [], []
    for key, side, a0, b0, kind, o in doors:
        if kind != "door":
            continue
        if door_group(key) not in DOOR_SYSTEMS:
            raise SystemExit(f"door on {key} ({door_group(key)}): the Skeld has no door system there, use a gap")
        c = o.centroid
        slot = {"label": f"{key}-{side}", "x": round(c.x, 3), "y": round(c.y, 3), "length": round(b0 - a0, 2),
                "group": door_group(key), "seeThrough": False}
        (vert if side in "EW" else hori).append(slot)
    return vert, hori


SKELD_DOORS = (7, 6)                     # senkrecht / waagerecht, so viele Tueren bringt die Skeld mit


def park_doors(vert, hori):
    """Ueberzaehlige Skeld-Tueren weit ausserhalb der Karte parken. Atlas laesst Tueren ohne Platz an ihrer Skeld-Stelle
    stehen: offen als duenne Glasleisten mitten auf der Karte, bei Tuer-Sabotage als Sperre quer ueber einem Weg."""
    group = (vert + hori)[0]["group"] if vert or hori else "Cafeteria"
    out = []
    for lst, n, tag in ((vert, SKELD_DOORS[0], "V"), (hori, SKELD_DOORS[1], "H")):
        lst = list(lst)
        for k in range(n - len(lst)):
            lst.append({"label": f"parked-{tag}{k}", "x": round(BX1 + 40.0 + k * 4.0, 3), "y": round(BY1 + 40.0 + (4.0 if tag == "H" else 0.0), 3),
                        "length": 1.0, "group": group, "seeThrough": False})
        out.append(lst)
    return out


def split_holes(g):
    """map.json kennt nur Aussenringe: eine Flaeche mit Loch (Ringstrasse um den Platz) wird durch das Loch in zwei Haelften
    geteilt, sonst laege der Flur auch ueber dem Platz."""
    out = []
    for p in geom_parts(g):
        if not p.interiors:
            out.append(p)
            continue
        c = Polygon(p.interiors[0]).centroid
        x0, y0, x1, y1 = p.bounds
        for half in (box(x0 - 1, y0 - 1, c.x, y1 + 1), box(c.x, y0 - 1, x1 + 1, y1 + 1)):
            out.extend(split_holes(p.intersection(half).buffer(0)))
    return out


def collision_fields(ctx):
    """Alles, was sich aus Begehbarkeit und Hindernissen ergibt: Waende, Sichtkanten, OPAQUE/GLASS, Flure, Raeume."""
    walk, rms = ctx.walk, ctx.rooms
    full = box(BX0 - 5, BY0 - 5, BX1 + 5, BY1 + 5)
    solid = full.difference(walk)
    move = walk.difference(translate(solid, 0, -0.3)).buffer(0)
    # Sicht-/Lichtkanten nur an Gebaeuden und am Kartenrand; draussen sperren Raender nur den Weg (wie Ravenhollow)
    open_air = box(BX0, BY0, BX1, BY1).difference(unary_union(ctx.shells))
    shadow = unary_union([open_air, walk, translate(walk, 0, 0.45)]).buffer(0)
    opaque = [shape_geom(hit_shape(s, k)) for k, s, m in L.PROPS if m == "opaque"]
    glass = [shape_geom(hit_shape(s, k)) for k, s, m in L.PROPS if m == "glass"] + blockers()
    edges = unary_union([LineString(r + [r[0]]) for r in rings_of(walk)])
    room_u = unary_union([g for _n, _s, g in rms.values()])
    halls = [g for g in split_holes(walk.difference(room_u).buffer(0)) if g.area > 1.0]
    street = []                                                   # Strassenring als Raum (sonst heissen Aufgaben dort "Weapons")
    if getattr(L, "STREET_ROOM", None):
        ring = unary_union([shape_geom(("ring",) + tuple(w[1:])) for w in getattr(L, "WALK_EXTRA", []) if w[0] == "ring"])
        street = [h for h in halls if h.intersection(ring).area > 0.4 * h.area]
        halls = [h for h in halls if h not in street]
    return {
        "walls": [[v2(q) for q in r] for r in rings_of(move)],
        "shadowWalls": [[v2(q) for q in r] for r in rings_of(shadow)],
        "opaque": [[v2(q) for q in list(p.exterior.coords)[:-1]] for p in opaque],
        "opaqueCastsShadow": [p.distance(edges) > 0.08 for p in opaque],
        "glass": [[v2(q) for q in list(p.exterior.coords)[:-1]] for p in glass],
        "hallways": [[v2(q) for q in list(h.exterior.coords)[:-1]] for h in halls],
        "rooms": [{"key": k, "name": n, "room": s_, "area": [v2(q) for q in list(g.exterior.coords)[:-1]]}
                  for k, (n, s_, g) in rms.items()] +
                 [{"key": f"street{i}", "name": L.STREET_ROOM[0], "room": L.STREET_ROOM[1], "area": [v2(q) for q in list(g.exterior.coords)[:-1]]}
                  for i, g in enumerate(street)],
    }


def keep_task_plan(path, data):
    """Minispiel-Zuordnung einer vorhandenen Kartendatei behalten: customTasks, taskArt, taskText und die Namen der
    Tasks mit eigenem Minispiel. Sonst schaltete jeder Generatorlauf die Minispiele der Karte wieder ab."""
    if not path.exists():
        return
    old = json.loads(path.read_text(encoding="utf-8"))
    for k in ("customTasks", "taskArt", "taskText", "taskFx"):
        if old.get(k):
            data[k] = old[k]
    names = dict(data.get("taskNames") or {})
    for t in old.get("customTasks") or {}:
        if t in (old.get("taskNames") or {}):
            names[t] = old["taskNames"][t]
    data["taskNames"] = names


def emit(ctx, tiles, ppm, props, console_sprites=None):
    rms, consoles = ctx.rooms, ctx.consoles
    vert, hori = park_doors(*door_slots(ctx.doors))
    buttons = {}
    for key, (name, sysname, g) in rms.items():
        if sysname in ("Cafeteria", "Storage", "UpperEngine", "LowerEngine", "Security", "MedBay",
                       "Electrical", "Reactor", "LifeSupp", "Comms") and sysname not in buttons:
            c = g.representative_point()
            buttons[sysname] = v2((c.x, c.y + 0.8))
    data = {
        "format": 1, "key": KEY, "displayName": L.DISPLAY_NAME, "resourcePrefix": KEY, "builtInEffects": False,
        "minX": BX0, "minY": BY0, "maxX": BX1, "maxY": BY1,
        **collision_fields(ctx),
        "floorPixelsPerMeter": ppm,
        "floorTiles": [{"index": i, "x": round(wx, 4), "y": round(wy, 4), "w": w, "h": h} for i, wx, wy, w, h in tiles],
        "propPixelsPerMeter": PROP_PPM, "props": props, "consoleSprites": console_sprites or [],
        "noFadeKinds": [],
        "consoles": {k: v2(p) for k, p in sorted(consoles.items())},
        "emergencyButton": v2(L.EMERGENCY), "surveillanceConsole": v2(L.SURVEILLANCE), "adminTable": v2(L.ADMIN_TABLE),
        "freeplayLaptop": v2(L.FREEPLAY), "spawn": v2(L.SPAWN), "spawnRadius": L.SPAWN_RADIUS,
        "vents": {str(k): v2(p) for k, p in L.VENTS.items()},
        "ventNetworks": L.VENT_NETS, "ventBridges": L.VENT_BRIDGES,
        "verticalDoors": vert, "horizontalDoors": hori,
        "cameras": [v2(p) for p in L.CAMERAS], "cameraViews": {},
        "mapButtons": buttons,
        "mapLabels": [{"x": round(x, 3), "y": round(y, 3), "halfW": round(hw, 3), "halfH": round(hh, 3)} for x, y, hw, hh in MAP_LABELS],
        "cameraColor": [0.06, 0.08, 0.12],
        "minLight": 1.0, "maxLight": 5.0,
        "viewSpots": [v2(p) for p in L.VIEW_SPOTS],
        "taskNames": L.TASK_NAMES,
        "customTasks": {}, "taskArt": {}, "taskText": {},
    }
    keep_task_plan(OUT / "map.json", data)
    keep_foreign.restore(_FOREIGN, data)
    (OUT / "map.json").write_text(json.dumps(data, indent=1), encoding="utf-8")
    print(f"map.json: rooms {len(rms)}, doors {len(vert)}V/{len(hori)}H, consoles {len(consoles)}, vents {len(L.VENTS)}, "
          f"hallways {len(data['hallways'])}, props {len(props)}")


def collision_only(walk, outdoor, shells, doors, rms, obst):
    """map.json des letzten Volllaufs behalten, nur Kollision/Raeume/Flure neu. Die Konsolen bleiben auf ihren Plaetzen
    (eine neue Hindernisform darf sie nicht verschieben, sonst passt der Boden nicht mehr dazu)."""
    data = json.loads((OUT / "map.json").read_text(encoding="utf-8"))
    consoles = {k: tuple(v) for k, v in data["consoles"].items()}
    bad = check_reach(walk, rms, doors, obst, consoles)
    ctx = Ctx(walk, outdoor, shells, doors, rms, consoles)
    before = {k: len(data[k]) for k in ("walls", "opaque", "glass", "hallways", "rooms")}
    data.update(collision_fields(ctx))
    data["vents"] = {str(k): v2(p) for k, p in L.VENTS.items()}   # Vents sind Laufzeit-Sprites, kein Teil des Bodens
    (OUT / "map.json").write_text(json.dumps(data, indent=1), encoding="utf-8")
    print("map.json (nur Kollision): " + ", ".join(f"{k} {before[k]}->{len(data[k])}" for k in before))
    return bad


def preview(ctx):
    s = 40
    im = Image.open(PREVIEW / "preview_floor.jpg").convert("RGB")
    im = im.resize((int((BX1 - BX0) * s), int((BY1 - BY0) * s)), Image.LANCZOS)
    d = ImageDraw.Draw(im)
    for _k, shp, m in L.PROPS:
        g = shape_geom(shp)
        d.polygon([P(*q, s) for q in g.exterior.coords], outline=(255, 80, 80) if m == "opaque" else (80, 200, 255))
    for k, p in ctx.consoles.items():
        x, y = P(*p, s)
        d.ellipse([x - 5, y - 5, x + 5, y + 5], fill=(255, 230, 0), outline=(0, 0, 0))
    for v, p in L.VENTS.items():
        x, y = P(*p, s)
        d.rectangle([x - 8, y - 5, x + 8, y + 5], fill=(60, 200, 90), outline=(0, 0, 0))
        d.text((x, y), str(v), fill=(0, 0, 0), anchor="mm", font=font(10))
    for p in L.CAMERAS:
        x, y = P(*p, s)
        d.ellipse([x - 6, y - 6, x + 6, y + 6], fill=(220, 60, 60), outline=(0, 0, 0))
    for name, p in (("E", L.EMERGENCY), ("S", L.SPAWN), ("SEC", L.SURVEILLANCE), ("ADM", L.ADMIN_TABLE), ("FP", L.FREEPLAY)):
        x, y = P(*p, s)
        d.rectangle([x - 9, y - 9, x + 9, y + 9], fill=(255, 140, 0), outline=(0, 0, 0))
        d.text((x, y), name, fill=(0, 0, 0), anchor="mm", font=font(9))
    for key, side, a0, b0, kind, o in ctx.doors:
        if kind == "door":
            d.polygon([P(*q, s) for q in o.exterior.coords], outline=(60, 120, 255), width=3)
    im.save(PREVIEW / "preview.png")
    print(PREVIEW / "preview.png", im.size)


_FOREIGN = None        # Schnappschuss der Signatur-Tasks (keep_foreign), aus main


def main(argv):
    global _FOREIGN
    names = [a for a in argv if not a.startswith("--")]
    if not names:
        raise SystemExit("usage: gen_winter_map.py <glacier|krampusmarket> [--fast]")
    setup(names[0])
    _FOREIGN = keep_foreign.snapshot_or_none(OUT / "map.json", OUT)
    ppm = 24 if "--fast" in argv else (ART_PPM if getattr(L, "ART", None) else FLOOR_PPM)
    walk, outdoor, shells, doors = build()
    rms = rooms(walk)
    obst = obstacles()
    if "--collision-only" in argv:
        if collision_only(walk, outdoor, shells, doors, rms, obst):
            print("!! reach problem(s)")
        return
    if "--minimap-only" in argv:
        # nur das Minimap-Bild und die Beschriftungsrechtecke in map.json; alles andere bleibt wie im letzten Volllauf
        minimap(Ctx(walk, outdoor, shells, doors, rms, {}))
        # Der Block wird im Text ersetzt, nicht die ganze Datei neu geschrieben: von Hand gesetzte Zeilen (taskFx) bleiben so.
        import re
        labels = [{"x": round(x, 3), "y": round(y, 3), "halfW": round(hw, 3), "halfH": round(hh, 3)} for x, y, hw, hh in MAP_LABELS]
        block = '"mapLabels": ' + json.dumps(labels, indent=1).replace("\n", "\n ")
        text = (OUT / "map.json").read_text(encoding="utf-8")
        text, n = re.subn(r'"mapLabels": \[.*?\n \]', lambda _m: block, text, count=1, flags=re.S)
        if n != 1:
            raise SystemExit("mapLabels block not found in map.json")
        json.loads(text)
        (OUT / "map.json").write_text(text, encoding="utf-8")
        print("map.json (nur mapLabels) und Minimap neu")
        return
    consoles = place_consoles(walk, rms, doors, obst)
    bad = check_reach(walk, rms, doors, obst, consoles)
    ctx = Ctx(walk, outdoor, shells, doors, rms, consoles)
    PREVIEW.mkdir(exist_ok=True)
    (PREVIEW / "consoles.json").write_text(json.dumps({k: list(v) for k, v in consoles.items()}, indent=1), encoding="utf-8")
    tiles = render_floor(ctx, ppm)
    props = render_props(ctx)
    vert, hori = door_slots(doors)
    cons = render_consoles(ctx, vert + hori)
    minimap(ctx)
    button_and_icon()
    emit(ctx, tiles, ppm, props, cons)
    preview(ctx)
    if bad:
        print(f"!! {bad} reach problem(s)")


if __name__ == "__main__":
    main(sys.argv[1:])
