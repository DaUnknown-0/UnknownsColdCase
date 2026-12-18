# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# winter_floor.py - das ganze Bodenbild einer Winterkarte (Weltlage, y nach oben), Aufbau wie Ravenhollow (graveyard_floor.py):
#   1. Umgebung: Schneefeld mit Tannen und Felsen (Glacier) bzw. verschneite Daecher der Altstadt (Krampus Market)
#   2. Boeden: Trittschnee auf den Wegen, Piste, Eisflaechen, Material je Gebaeude, Bodendeko (Teppiche, Markierungen)
#   3. Umgebungsschatten, verschneite Wandkronen mit Schlagschatten, Stirnseiten der Nordwaende, Fassaden
#   4. Licht (Kamin, Ofen, Laternen), Farbgrading (Tag: Sonne und blaue Schatten, Nacht: Mondlicht), Tuschekante, Papierkorn
# Die Karte waehlt ihren Stil ueber das Layout (L.ART = "glacier" | "krampus").

import math
import random
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageOps
from shapely import affinity
from shapely.geometry import LineString, Point, Polygon, box
from shapely.ops import unary_union
from shapely.prepared import prep

import winter_mats as M          # setzt die Pfade zu den Zeichenwerkzeugen der Nachbar-Repos
import winter_art as WA
import graveyard_floor as GF
import handdraw as HD
from graveyard_floor import Canvas, parts, face_depth, paste_face, glow

INK = (20, 26, 38, 255)
NORTH_FACE = GF.NORTH_FACE

STYLES = {
    "glacier": dict(
        night=False,
        room_mat={"lodge": ("dielen", 3, {"base": (150, 106, 66)}), "bar": ("dielen", 4, {"base": (112, 76, 50)}),
                  "sauna": ("zeder", 5, {}), "patrol": ("dielen", 6, {"base": (136, 112, 88)}), "booth": ("riffelblech", 7, {}),
                  "generator": ("beton", 8, {}), "valley": ("riffelblech", 9, {}), "summit": ("riffelblech", 10, {}),
                  "weather": ("beton", 11, {}), "rescue": ("fliesen", 12, {}), "rental": ("dielen", 13, {"base": (162, 122, 80)})},
        wall_style={"lodge": "blockhaus", "bar": "blockhaus", "sauna": "blockhaus", "patrol": "blockhaus", "rental": "blockhaus",
                    "rescue": "blockhaus", "booth": "beton", "generator": "beton", "valley": "beton", "summit": "beton", "weather": "beton"},
        wall_items={"lodge": [("geweih", 0.18), ("fenster", 0.4), ("bild", 0.62), ("fenster", 0.86)], "bar": [("fenster", 0.25), ("laterne", 0.75)],
                    "patrol": [("ski", 0.15), ("bild", 0.5), ("fenster", 0.8)], "rental": [("ski", 0.12), ("ski", 0.28), ("ski", 0.44), ("fenster", 0.75)],
                    "rescue": [("bild", 0.4), ("fenster", 0.75)], "sauna": [("laterne", 0.5)]},
        clearing_mat={"avalanche": "trittschnee", "rink": "eis", "snowyard": "piste"},
        rock_face=None,             # seit 11.12.: gemalte Felsen (rock_field_painted) bilden die Kante selbst
    ),
    "krampus": dict(
        night=True,
        path_mat="kopfstein",
        room_mat={"church": ("schachbrett", 80, {}), "townhall": ("dielen", 81, {"base": (128, 76, 50)}),
                  "clock": ("dielen", 82, {"base": (104, 76, 54)}), "post": ("dielen", 83, {"base": (150, 112, 74)}),
                  "tavern": ("dielen", 84, {"base": (116, 76, 48)}), "toys": ("dielen", 85, {"base": (168, 126, 84)}),
                  "substation": ("beton", 86, {}), "station": ("fliesen", 87, {}), "watch": ("dielen", 88, {"base": (124, 90, 62)}),
                  "pharmacy": ("schachbrett", 89, {}), "bakery": ("terrakotta", 90, {})},
        wall_style={"church": "putz", "townhall": "putz", "clock": "putz", "post": "putz", "tavern": "putz", "toys": "putz",
                    "substation": "beton", "station": "putz", "watch": "putz", "pharmacy": "putz", "bakery": "putz"},
        facade_style="fachwerk",
        outdoor_face=("fachwerk", 0.95),
        wall_items={},
        clearing_mat={"square": "kopfstein", "canal": "eis"},
    ),
}


def shape_geom(s):
    if s[0] == "rect":
        return box(*s[1:5])
    if s[0] == "circle":
        return Point(s[1], s[2]).buffer(s[3], 24)
    if s[0] == "poly":
        return Polygon(s[1]).buffer(0)
    if s[0] == "ring":
        return Point(s[1], s[2]).buffer(s[4], 48).difference(Point(s[1], s[2]).buffer(s[3], 48))
    return GF.shape_geom(s)


class Areas:
    def __init__(self, ctx):
        L = ctx.layout
        self.ctx = ctx
        bx0, by0, bx1, by1 = ctx.bounds
        self.all = box(bx0, by0, bx1, by1)
        self.walk = ctx.walk
        self.shells = unary_union(ctx.shells)
        self.inner = {b[0]: box(*b[3]) for b in L.BUILDINGS}
        self.house = unary_union(list(self.inner.values()))
        self.outdoor = self.walk.difference(self.shells.buffer(0.01)).difference(self.house).buffer(0)
        self.clear = {}
        for key, _n, _s, shape in L.CLEARINGS:
            g = (box(*shape[1:5]) if shape[0] == "rect" else shape_geom(shape)).intersection(self.outdoor)
            self.clear[key] = g.buffer(0)
        self.rocks = unary_union([shape_geom(s) for s in getattr(L, "ROCKS", [])]) if getattr(L, "ROCKS", []) else Polygon()
        self.void = self.all.difference(self.walk).difference(self.shells).buffer(0)
        band = [shape_geom(d[1]) for d in getattr(L, "DECO_AREAS", []) if d[0] == "stalls"]
        rows = [shape_geom(s) for s in getattr(L, "BLOCKERS", [])]
        if band and rows:            # Budenring begehbar (08.11.): Pflaster mit Schnee nur unter den Budenreihen
            self.band = unary_union(band).intersection(unary_union(rows).buffer(0.2)).buffer(0)
        else:
            self.band = unary_union(band).intersection(self.void) if band else Polygon()
        self.window_lights = []
        avoid = [Point(p).buffer(0.75) for p in list(ctx.consoles.values()) + list(L.VENTS.values()) + list(L.CAMERAS) +
                 [L.EMERGENCY, L.SURVEILLANCE, L.ADMIN_TABLE, L.FREEPLAY]]
        for _key, _side, _a, _b, _kind, o in ctx.doors:
            avoid.append(o.buffer(0.9))
        for _k, s, _m in L.PROPS:
            avoid.append(shape_geom(s).buffer(0.25))
        self.avoid = prep(unary_union(avoid))

    def room_at(self, x, y):
        for key, g in self.inner.items():
            if g.contains(Point(x, y)):
                return key
        for key, g in self.clear.items():
            if g.contains(Point(x, y)):
                return key
        return None


# ------------------------------------------------------------------ Glacier: Umgebung

def surroundings_glacier(C, A_, ppm, rnd):
    C.fill_tile(M.tile("schnee", ppm, 21), A_.all, tone=0.9)
    # grosse, weiche Schneemulden (Gelaende), damit das Feld nicht flach wirkt
    def terrain(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for _ in range(60):
            x, y = rnd.uniform(C.bx0, C.bx1), rnd.uniform(C.by0, C.by1)
            rx, ry = rnd.uniform(1.5, 4.0), rnd.uniform(0.8, 2.0)
            d.ellipse([P(x - rx, y + ry), P(x + rx, y - ry)], fill=(110, 140, 200, 40))
            d.ellipse([P(x - rx * 0.8, y + ry * 1.1), P(x + rx * 0.6, y + ry * 0.2)], fill=(255, 255, 255, 50))
    C.overlay(terrain, blur=0.6)
    if not A_.rocks.is_empty:
        if WA.has("fels_0"):                                                       # gemalte Felsen (11.12.)
            rock_field_painted(C, A_, A_.rocks.intersection(A_.all), rnd, ppm)
        else:
            rock_field(C, A_.rocks.intersection(A_.all), rnd, night=False, walk=A_.walk.union(A_.shells))
    # Tannen (Stamm im Schnee, Krone darf ueber Mauern ragen, die spaeter darueber gezeichnet werden) und Felsbrocken
    free = prep(A_.void.difference(A_.rocks.buffer(0.2)).difference(cable_keepout(A_.ctx.layout, ppm))
                .difference(prop_keepout(A_.ctx.layout, ppm)).buffer(-0.15))
    placed = []
    for _ in range(20000):
        if len(placed) >= 170:
            break
        x, y = rnd.uniform(C.bx0 - 0.5, C.bx1 + 0.5), rnd.uniform(C.by0 - 0.5, C.by1 + 0.5)
        big = rnd.random() < 0.5
        foot = box(x - 0.45, y - 0.2, x + 0.45, y + 0.5)
        if not free.contains(foot):
            continue
        if any(math.hypot(x - px, y - py) < (1.25 if big else 0.95) for px, py, _b in placed):
            continue
        placed.append((x, y, big))
    placed.sort(key=lambda t: -t[1])
    for x, y, big in placed:
        im = WA.sprite("tanne" if big else "tanne_klein", ppm, height=rnd.uniform(2.6, 3.4) if big else rnd.uniform(1.5, 2.0), flip=rnd.random() < 0.5)
        if im is None:
            continue
        sh = Image.new("RGBA", (im.width * 2, im.height // 3), (0, 0, 0, 0))            # Schlagschatten nach Suedosten
        ImageDraw.Draw(sh).ellipse([im.width * 0.3, sh.height * 0.1, im.width * 1.6, sh.height * 0.9], fill=(60, 90, 160, 80))
        C.paste_sprite(sh.filter(ImageFilter.GaussianBlur(ppm * 0.1)), x - im.width / 2 / ppm + 0.1, y - 0.45)
        C.paste_sprite(im, x - im.width / 2 / ppm, y - 0.1)
    print(f"  surroundings: {len(placed)} pines")


def rock_field(C, rock, rnd, night=False, walk=None):
    """Felsmassiv von oben: Voronoi-Zellen als Grate mit Facetten (Licht aus NW), viele schneebedeckt, dunkle Spalten."""
    from shapely import voronoi_polygons
    from shapely.geometry import MultiPoint
    prock = prep(rock.buffer(0.8))
    x0, y0, x1, y1 = rock.bounds
    pts = []
    for _ in range(int(rock.area * 10) + 50):
        x, y = rnd.uniform(x0 - 0.5, x1 + 0.5), rnd.uniform(y0 - 0.5, y1 + 0.5)
        if not prock.contains(Point(x, y)):
            continue
        if any(abs(x - a) < 1.0 and abs(y - b) < 1.0 and math.hypot(x - a, y - b) < 1.0 for a, b in pts):
            continue
        pts.append((x, y))
    if len(pts) < 3:
        return
    cells = voronoi_polygons(MultiPoint(pts), extend_to=rock.buffer(3).envelope)
    edge = rock.boundary
    clip = rock.buffer(0.55)                                                         # Randzellen duerfen ueberstehen, aber nie auf Wege
    if walk is not None:
        clip = clip.difference(walk.buffer(0.12))

    def jag(cs):
        """Ecken -> je Kante [a, Zwischenpunkte...] (zackige Spaltkante, Grate bleiben an den Ecken)."""
        out = []
        for i in range(len(cs)):
            a_, b_ = cs[i], cs[(i + 1) % len(cs)]
            dx, dy = b_[0] - a_[0], b_[1] - a_[1]
            ln = math.hypot(dx, dy)
            e = [a_]
            if ln > 0.35:
                for t in (0.33, 0.66):
                    o = rnd.uniform(-0.07, 0.07) * ln
                    e.append((a_[0] + dx * t - dy / ln * o, a_[1] + dy * t + dx / ln * o))
            out.append(e)
        return out
    L = (-0.55, 0.83)
    lerp = lambda c0, c1, t: tuple(int(u + (v - u) * max(0, min(1, t))) for u, v in zip(c0, c1))
    SNOW_D, SNOW_L = (176, 192, 222), (246, 249, 255)
    ROCK_D, ROCK_L = (58, 62, 78), (150, 156, 170)
    facets, rims = [], []
    for cell in cells.geoms:
        if not prock.contains(cell.centroid) and not cell.intersects(rock):
            continue
        cell = cell.intersection(clip if rock.contains(cell.centroid) or cell.intersection(rock).area > 0.4 * cell.area else rock)
        for poly in parts(cell):
            poly = poly.buffer(-0.035, join_style=2)
            for pp in parts(poly):
                if pp.area < 0.05:
                    continue
                c = pp.centroid
                sz = math.sqrt(pp.area)
                pk = (c.x + rnd.uniform(-0.25, 0.25) * sz, c.y + rnd.uniform(-0.25, 0.25) * sz)
                near = edge.distance(c) < 1.2
                snowy = rnd.random() < (0.85 if near else 0.6)
                corners = list(pp.exterior.coords)[:-1]
                edges = jag(corners)
                cs = [q for e in edges for q in e]
                if not Polygon(cs).is_valid:
                    edges = [[q] for q in corners]
                    cs = corners
                for i, e in enumerate(edges):
                    a_, b_ = corners[i], corners[(i + 1) % len(corners)]
                    mx, my = (a_[0] + b_[0]) / 2 - pk[0], (a_[1] + b_[1]) / 2 - pk[1]
                    n = math.hypot(mx, my) or 1
                    sh = (mx * L[0] + my * L[1]) / n          # -1 Schatten .. 1 Licht
                    if snowy and sh > -0.35:
                        col = lerp(SNOW_D, SNOW_L, (sh + 0.35) / 1.2)
                    else:
                        col = lerp(ROCK_D, ROCK_L, (sh + 1) / 2)
                    jit = rnd.uniform(-0.04, 0.04)
                    col = tuple(int(max(0, min(255, v * (1 + jit)))) for v in col)
                    facets.append(([pk] + e + [b_], col))
                rims.append((pk, cs, corners, snowy))

    def fn(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for p in parts(rock):
            d.polygon([P(*q) for q in p.exterior.coords], fill=(30, 33, 44, 255))
        for pk, cs, _c, snowy in rims:
            d.polygon([P(*q) for q in cs], fill=(30, 33, 44, 255))
        for tri, col in facets:
            d.polygon([P(*q) for q in tri], fill=col + (255,))
        for pk, cs, corners, snowy in rims:
            for q in corners:                                                        # Grate vom Gipfel zu den Ecken
                d.line([P(*pk), P(*q)], fill=(200, 212, 236, 255) if snowy else (40, 44, 58, 255), width=C.px(0.018))
            d.line([P(*q) for q in cs + cs[:1]], fill=(26, 28, 38, 255), width=C.px(0.022), joint="curve")
    C.overlay(fn)


def clip_overlay(C, fn, g, blur=0.0):
    """fn(draw, ox, oy) auf eigener Ebene, nur innerhalb von g sichtbar (Weltgeometrie), optional weich."""
    if g.is_empty:
        return
    r = C.bbox_px(g, 0.1)
    if r[2] <= r[0] or r[3] <= r[1]:
        return
    layer = Image.new("RGBA", (r[2] - r[0], r[3] - r[1]), (0, 0, 0, 0))
    fn(ImageDraw.Draw(layer, "RGBA"), r[0], r[1])
    if blur:
        layer = layer.filter(ImageFilter.GaussianBlur(max(1, blur * C.ppm)))
    layer.putalpha(ImageChops.multiply(layer.getchannel("A"), C.mask(g, r)))
    base = C.img.crop(r).convert("RGBA")
    base.alpha_composite(layer)
    C.img.paste(base.convert("RGB"), r[:2])


def rock_field_painted(C, A_, rock, rnd, ppm):
    """Gemalter, verschneiter Fels (Glacier, 11.12.): Schnee im Schatten mit Felsflecken als Grund, darauf dicht gestaffelte
    Felsbrocken aus dem H3-Bogen (Norden zuerst, die suedlichen decken), am Rand zu den Wegen Latschen und kleine Tannen.
    Kein Bild ragt auf einen Weg: ein Brocken, dessen Bild den Weg beruehrt, wird kleiner versucht oder entfaellt."""
    walk = A_.walk.union(A_.shells)
    pkeep = prep(walk.buffer(0.1))
    pr = prep(rock)
    ground = rock.buffer(0.35).difference(walk.buffer(0.12)).buffer(0)
    C.fill_tile(M.tile("schnee", ppm, 24), ground, tone=0.84)
    x0, y0, x1, y1 = rock.bounds
    blobs = []
    for _ in range(int(rock.area * 0.9)):
        x, y = rnd.uniform(x0, x1), rnd.uniform(y0, y1)
        if not pr.contains(Point(x, y)):
            continue
        r = rnd.uniform(0.3, 0.8)
        pts = [(x + math.cos(a) * r * rnd.uniform(0.8, 1.15), y + math.sin(a) * r * 0.65 * rnd.uniform(0.8, 1.15))
               for a in [k * math.tau / 10 for k in range(10)]]
        blobs.append(pts)

    def grund(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for pts in blobs:
            d.polygon([P(*q) for q in pts], fill=(96, 104, 126, 255), outline=(36, 40, 56, 255), width=C.px(0.025))
            cx = sum(q[0] for q in pts) / len(pts)
            cy = sum(q[1] for q in pts) / len(pts)
            top = [(cx + (q[0] - cx) * 0.85, cy + (q[1] - cy) * 0.7 + 0.06) for q in pts if q[1] >= cy - 0.05]
            if len(top) >= 3:
                d.polygon([P(*q) for q in top], fill=(236, 242, 252, 255))
    clip_overlay(C, grund, ground)
    pool = [k for k, w in (("fels_0", 3), ("fels_3", 2), ("fels_2", 2), ("fels_1", 2), ("fels_4", 2), ("fels_6", 2),
                           ("fels_7", 1)) for _ in range(w) if WA.has(k)]
    small = [k for k in ("fels_4", "fels_6", "latsche") if WA.has(k)]
    cands, y, row = [], y1 + 0.6, 0
    while y > y0 - 0.6:
        x = x0 - 0.6 + (row % 2) * 0.7
        while x < x1 + 0.6:
            cands.append((x + rnd.uniform(-0.3, 0.3), y + rnd.uniform(-0.2, 0.2), rnd.choice(pool),
                          rnd.uniform(0.6, 0.9), rnd.random() < 0.5))
            x += rnd.uniform(0.95, 1.3)
        y -= 0.65
        row += 1
    plants = []
    edge = rock.boundary.intersection(walk.buffer(0.7))
    for _ in range(int(edge.length / 0.7)):
        p = edge.interpolate(rnd.uniform(0, edge.length))
        k = "latsche" if rnd.random() < 0.75 else "tanne_klein"
        plants.append((p.x + rnd.uniform(-0.2, 0.2), p.y + rnd.uniform(0.05, 0.35), k,
                       rnd.uniform(0.7, 1.1) if k == "latsche" else rnd.uniform(0.6, 0.8), rnd.random() < 0.5))
    for _ in range(int(rock.area / 14)):                                              # einzelne Tannen auf dem Fels
        x, y = rnd.uniform(x0, x1), rnd.uniform(y0, y1)
        plants.append((x, y, "tanne_klein", rnd.uniform(0.7, 0.95), rnd.random() < 0.5))
    n = 0
    for x, y, kind, sc, fl in sorted(cands + plants, key=lambda t: -t[1]):
        if not pr.contains(Point(x, y)):
            continue
        for k, s in ((kind, sc), (rnd.choice(small) if small else kind, 0.75), (small[-1] if small else kind, 0.55)):
            if not WA.has(k):
                continue
            im = WA.sprite(k, ppm, height=WA.KINDS[k][2] * s, flip=fl)
            w, h = im.width / ppm, im.height / ppm
            if pkeep.intersects(box(x - w / 2, y - 0.05, x + w / 2, y + h)):
                continue
            sh = Image.new("RGBA", (im.width * 2, max(2, im.height // 3)), (0, 0, 0, 0))
            ImageDraw.Draw(sh).ellipse([im.width * 0.3, sh.height * 0.15, im.width * 1.55, sh.height * 0.9], fill=(50, 70, 130, 70))
            C.paste_sprite(sh.filter(ImageFilter.GaussianBlur(ppm * 0.1)), x - w / 2 + 0.15, y - 0.35)
            C.paste_sprite(im, x - w / 2, y - 0.05)
            n += 1
            break
    print(f"  rocks painted: {n} sprites")


def prop_keepout(L, ppm):
    """Bildflaechen der neuen Requisiten (GK_PROPS) samt Rand: dort waechst keine Tanne (sonst steht ein Baum im Bild)."""
    out = []
    for kind, s, _m in getattr(L, "GK_PROPS", []):
        if kind not in WA.KINDS:
            continue
        x0, y0, x1, y1 = WA.shape_bounds(s)
        h = WA.KINDS[kind][2]
        im = WA.sprite(kind, ppm) if WA.has(kind) else None
        w = max(im.width / ppm if im is not None else 0, x1 - x0)
        cx = (x0 + x1) / 2
        out.append(box(cx - w / 2 - 0.15, y0 - 0.5, cx + w / 2 + 0.15, y0 + h))
    return unary_union(out) if out else Polygon()


def gondola_cable(C, A_, ppm):
    """Gondelseil aus der Talstation: zwei Seile mit Schatten, Stuetzen und Kabinen (Positionen aus L.CABLE)."""
    cab = getattr(A_.ctx.layout, "CABLE", None)
    if not cab:
        return
    lines = [LineString(l) for l in cab["lines"]]
    stuff = [(y, "liftstuetze", x, y) for x, y in cab["pylons"]] + [(y, "gondel", x, y) for x, y in cab["cabins"]]
    print(f"  cable: {len(cab['pylons'])} pylons, {len(cab['cabins'])} cabins")
    segs = lines

    def fn(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for seg in segs:
            cs = list(seg.coords)
            if len(cs) < 2:
                continue
            d.line([P(x + 0.55, y - 0.25) for x, y in cs], fill=(70, 100, 170, 60), width=C.px(0.06))      # Schatten
            for off in (-0.13, 0.13):
                d.line([P(x + off, y) for x, y in cs], fill=(34, 36, 46, 255), width=max(2, C.px(0.04)))
                d.line([P(x + off - 0.012, y) for x, y in cs], fill=(120, 126, 140, 255), width=1)
    for _y, kind, x, y in sorted(stuff, key=lambda t: -t[0]):                         # Stuetzen und Kabinen, Seil darueber
        if kind != "liftstuetze":
            continue
        im = WA.sprite(kind, C.ppm)
        if im is None:
            continue
        sh = Image.new("RGBA", (im.width * 2, max(2, im.height // 5)), (0, 0, 0, 0))
        ImageDraw.Draw(sh).ellipse([im.width * 0.3, sh.height * 0.1, im.width * 1.5, sh.height * 0.9], fill=(60, 90, 160, 90))
        C.paste_sprite(sh.filter(ImageFilter.GaussianBlur(ppm * 0.08)), x - im.width / 2 / C.ppm + 0.2, y - 0.3)
        C.paste_sprite(im, x - im.width / 2 / C.ppm, y)
    C.overlay(fn)
    for _y, kind, x, y in sorted(stuff, key=lambda t: -t[0]):
        if kind == "gondel":
            im = WA.sprite(kind, C.ppm)
            if im is not None:
                C.paste_sprite(im, x - im.width / 2 / C.ppm, y)


def cable_keepout(L, ppm):
    """Flaechen der Stuetzen und Kabinen (Welt), damit dort keine Tannen wachsen."""
    cab = getattr(L, "CABLE", None)
    if not cab:
        return Polygon()
    out = []
    for kind, pts in (("liftstuetze", cab["pylons"]), ("gondel", cab["cabins"])):
        im = WA.sprite(kind, ppm)
        if im is None:
            continue
        w, h = im.width / ppm, im.height / ppm
        for x, y in pts:
            out.append(box(x - w / 2, y - 0.3, x + w / 2, y + h))
    return unary_union(out)


# ------------------------------------------------------------------ Krampus Market: Altstadtdaecher

ROOF_TILE = (112, 50, 42)
ROOF_SNOW = (176, 186, 220)
ROOF_SNOW_SH = (120, 130, 176)


def surroundings_krampus(C, A_, ppm, rnd):
    """Zwischen den Gassen: verschneite Satteldaecher der Altstadt mit Kaminen, Rauch und erleuchteten Gauben."""
    C.fill_tile(M.tile("kopfstein", ppm, 21, night=True), A_.all, tone=0.5)          # dunkle Hinterhoefe zwischen den Daechern
    if not A_.band.is_empty:                                                          # Budenring: Pflaster mit Schnee
        C.fill_tile(M.tile("kopfstein", ppm, 22, night=True), A_.band.buffer(0.05), tone=0.8)
        C.fill_tile(M.tile("schnee", ppm, 23, night=True), A_.band.buffer(-0.25), tone=0.95, feather=0.2)
    area = A_.void.difference(A_.band.buffer(0.3)).buffer(-0.28)
    x0, y0, x1, y1 = C.bx0, C.by0, C.bx1, C.by1
    roofs = []
    y = y0 - rnd.uniform(0, 1.5)
    while y < y1:
        h = rnd.uniform(2.6, 3.6)
        x = x0 - rnd.uniform(0, 2)
        while x < x1:
            w = rnd.uniform(2.8, 4.6)
            cell = box(x + 0.12, y + 0.12, x + w - 0.12, y + h - 0.12).intersection(area)
            for p in parts(cell):
                if p.area > 1.6 and min(p.bounds[2] - p.bounds[0], p.bounds[3] - p.bounds[1]) > 1.0:
                    roofs.append(p)
            x += w
        y += h
    smoke, lit = [], []
    plan = []
    for i, p in enumerate(roofs):                                                     # Zufall vorab, damit die Ebenen passen
        bx0, by0, bx1, by1 = p.bounds
        ry = (by0 + by1) / 2
        item = {"tone": rnd.uniform(0.85, 1.12), "chimney": None, "dormers": []}
        if rnd.random() < 0.75:
            cx = rnd.uniform(bx0 + 0.5, max(bx0 + 0.6, bx1 - 0.8))
            cy = ry + rnd.uniform(0.1, 0.5)
            if p.buffer(-0.1).contains(box(cx, cy, cx + 0.36, cy + 0.42)):
                item["chimney"] = (cx, cy)
                smoke.append((cx + 0.18, cy + 0.55))
        for _ in range(rnd.randint(0, 2)):
            gx = rnd.uniform(bx0 + 0.4, max(bx0 + 0.5, bx1 - 0.7))
            gy = rnd.uniform(by0 + 0.3, max(by0 + 0.35, ry - 0.6))
            if p.buffer(-0.1).contains(box(gx - 0.06, gy, gx + 0.48, gy + 0.46)):
                item["dormers"].append((gx, gy))
                lit.append((gx + 0.21, gy + 0.18, 1.0, (255, 190, 100), 0.35))
        plan.append(item)

    def fn(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        ol = (26, 18, 20, 255)
        for i, p in enumerate(roofs):
            it = plan[i]
            bx0, by0, bx1, by1 = p.bounds
            ry = (by0 + by1) / 2                                                     # First in Ost-West-Richtung
            ring = list(p.exterior.coords)
            d.polygon([P(*q) for q in ring], fill=tuple(int(c * it["tone"]) for c in ROOF_TILE) + (255,))
            for k in range(int((by1 - by0) / 0.16)):                                  # Ziegelreihen an der Traufe
                yy = by0 + k * 0.16
                d.line([P(bx0, yy), P(bx1, yy)], fill=(70, 30, 26, 255), width=1)
            for sp in parts(p.buffer(-0.3, join_style=2)):
                north = sp.intersection(box(bx0 - 1, ry, bx1 + 1, by1 + 1))
                south = sp.intersection(box(bx0 - 1, by0 - 1, bx1 + 1, ry))
                for part, col in ((north, ROOF_SNOW), (south, ROOF_SNOW_SH)):
                    for q in parts(part):
                        pts = HD.wobble(list(q.exterior.coords), amp=0.02, seed=i * 13 + 5, step=0.12, closed=True)
                        d.polygon([P(*c) for c in pts], fill=col + (255,))
                d.line([P(bx0 + 0.2, ry), P(bx1 - 0.2, ry)], fill=(90, 96, 140, 255), width=C.px(0.05))
            if it["chimney"]:
                cx, cy = it["chimney"]
                d.rectangle([P(cx, cy + 0.42), P(cx + 0.36, cy)], fill=(96, 50, 40, 255), outline=ol, width=C.px(0.025))
                d.rectangle([P(cx - 0.03, cy + 0.46), P(cx + 0.39, cy + 0.36)], fill=ROOF_SNOW + (255,), outline=ol, width=C.px(0.02))
            for gx, gy in it["dormers"]:                                              # erleuchtete Gauben auf der Suedseite
                d.rectangle([P(gx - 0.06, gy + 0.46), P(gx + 0.48, gy)], fill=ROOF_SNOW_SH + (255,), outline=ol, width=C.px(0.02))
                d.rectangle([P(gx + 0.05, gy + 0.3), P(gx + 0.37, gy + 0.06)], fill=(255, 206, 120, 255), outline=(40, 26, 20, 255), width=C.px(0.02))
                d.line([P(gx + 0.21, gy + 0.3), P(gx + 0.21, gy + 0.06)], fill=(40, 26, 20, 255), width=C.px(0.015))
            d.line([P(*q) for q in ring], fill=(18, 16, 24, 255), width=C.px(0.035), joint="curve")
    C.overlay(fn)

    def sm(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for j, (sx, sy) in enumerate(smoke):
            for k in range(5):
                r = 0.16 + k * 0.08
                cx, cy = sx + k * 0.16 + 0.04 * math.sin(j * 3 + k), sy + k * 0.22
                d.ellipse([P(cx - r, cy + r), P(cx + r, cy - r)], fill=(190, 196, 220, max(10, 70 - k * 12)))
    C.overlay(sm, blur=0.08)
    A_.window_lights = lit
    print(f"  surroundings: {len(roofs)} roofs, {len(smoke)} chimneys, {len(lit)} lit dormers")


def decor_krampus(C, A_, ppm, rnd):
    """Pflasterkreise auf dem Platz, Laeufer in Kirche, Rathaus und Taverne, Fussmatten an Tueren."""
    L = A_.ctx.layout
    if A_.clear.get("square") is not None:
        def fn(d, ox, oy):
            P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
            for r, w in ((1.5, 0.22), (3.1, 0.16), (4.4, 0.12)):
                d.ellipse([P(-r, r), P(r, -r)], outline=(150, 150, 172, 255), width=C.px(w))
                d.ellipse([P(-r - w / 2, r + w / 2), P(r + w / 2, -r - w / 2)], outline=(40, 40, 56, 255), width=C.px(0.025))
                d.ellipse([P(-r + w / 2, r - w / 2), P(r - w / 2, -r + w / 2)], outline=(40, 40, 56, 255), width=C.px(0.025))
            for k in range(16):                                                       # Strahlen zwischen den Kreisen
                a = k * math.tau / 16
                d.line([P(math.cos(a) * 1.6, math.sin(a) * 1.6), P(math.cos(a) * 3.0, math.sin(a) * 3.0)], fill=(130, 130, 152, 255), width=C.px(0.08))
        C.overlay(fn)
    R_ = getattr(L, "R", None)
    if R_ is not None:
        for key, rect, col in (("church", R_(3.75, 1.9, 1.9, 5.6), (150, 30, 40)), ("townhall", R_(17.4, 1.6, 5.0, 2.2), (40, 70, 120)),
                               ("tavern", R_(34.6, 12.6, 3.4, 4.2), (120, 50, 34))):
            g = box(*rect).intersection(A_.inner.get(key, Polygon()))
            if g.is_empty:
                continue
            C.fill_tile(M.tile("teppich", ppm, 60 + len(key), base=col), g)

            def fr(d, ox, oy, g=g):
                P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
                gx0, gy0, gx1, gy1 = g.bounds
                d.rectangle([P(gx0, gy1), P(gx1, gy0)], outline=(220, 186, 100, 255), width=C.px(0.05))
            C.overlay(fr)
    st_ = A_.inner.get("station")
    if st_ is not None:                                                               # Bahnsteigkante mit gelber Linie
        sx0, sy0, sx1, _ = st_.bounds

        def bk(d, ox, oy):
            P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
            d.rectangle([P(sx0, sy0 + 0.75), P(sx1, sy0)], fill=(150, 150, 160, 255))
            d.rectangle([P(sx0, sy0 + 0.75), P(sx1, sy0 + 0.6)], fill=(232, 196, 50, 255))
            for k in range(int((sx1 - sx0) / 0.5) + 1):
                xx = sx0 + k * 0.5
                d.line([P(xx, sy0), P(xx, sy0 + 0.6)], fill=(110, 110, 122, 255), width=C.px(0.02))
            d.line([P(sx0, sy0 + 0.75), P(sx1, sy0 + 0.75)], fill=(40, 40, 50, 255), width=C.px(0.03))
        C.overlay(bk)
    for key, side, a, b, kind, o in A_.ctx.doors:
        c = o.centroid
        if not A_.house.contains(Point(c.x, c.y)):
            continue
        w = (b - a) * 0.6
        mat = box(c.x - w / 2, c.y - 0.25, c.x + w / 2, c.y + 0.25) if side in "NS" else box(c.x - 0.25, c.y - w / 2, c.x + 0.25, c.y + w / 2)
        C.fill_tile(M.tile("teppich", ppm, 72, base=(90, 60, 40)), mat.intersection(A_.walk), tone=0.8)


# ------------------------------------------------------------------ Boeden

def snowbanks(C, A_, night):
    """Aufgehaeufter Schnee am Rand der Wege und Plaetze (aussen): helle Kante, blauer Schatten ins Feld."""
    out = A_.outdoor.buffer(0.02)

    def fn(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for p in parts(out.buffer(0.35).difference(out).difference(A_.shells.buffer(0.05))):
            d.polygon([P(*q) for q in p.exterior.coords], fill=(255, 255, 255, 120) if not night else (170, 180, 220, 90))
        for p in parts(affinity.translate(out.buffer(0.55), 0.1, -0.15).difference(out.buffer(0.3)).difference(A_.shells)):
            d.polygon([P(*q) for q in p.exterior.coords], fill=(90, 120, 190, 70) if not night else (20, 24, 50, 90))
    C.overlay(fn, blur=0.12)


def floors(C, A_, ppm, st):
    night = st["night"]
    L = A_.ctx.layout
    paths = A_.outdoor.difference(unary_union(list(A_.clear.values()))).buffer(0)
    C.fill_tile(M.tile(st.get("path_mat", "trittschnee"), ppm, 31, night=night), paths.buffer(0.03))
    piste = [p for p in L.PATHS if len(p[1]) > 12]
    if piste:
        g = unary_union([LineString(p[1]).buffer(p[0] / 2, 16) for p in piste]).intersection(A_.outdoor)
        C.fill_tile(M.tile("piste", ppm, 32, night=night), g, feather=0.15)
    for key, g in A_.clear.items():
        mat = st["clearing_mat"].get(key, "trittschnee")
        C.fill_tile(M.tile(mat, ppm, 33 + len(key), night=night), g)
        if mat == "eis":                                                             # Bande um die Eisflaeche
            def fn(d, ox, oy, g=g):
                P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
                for p in parts(g.buffer(-0.12)):
                    d.line([P(*q) for q in p.exterior.coords], fill=(240, 246, 252, 255), width=C.px(0.12), joint="curve")
                    d.line([P(*q) for q in p.exterior.coords], fill=(200, 40, 50, 255), width=C.px(0.035), joint="curve")
            C.overlay(fn)
    for key, inner in A_.inner.items():
        mat, seed, kw = st["room_mat"].get(key, ("dielen", 50, {}))
        C.fill_tile(M.tile(mat, ppm, seed, **kw), inner)
    for key, side, a, b, kind, o in A_.ctx.doors:
        C.fill_tile(M.tile(st.get("path_mat", "trittschnee"), ppm, 41), o.buffer(0.02), tone=0.92)


def decor_glacier(C, A_, ppm, rnd):
    """Teppich in der Huette, Fussmatten, gelbe Sicherheitslinien in den Stationen, Fussspuren im Schnee."""
    lodge = A_.inner.get("lodge")
    if lodge is not None:
        x0, y0, x1, y1 = lodge.bounds
        rug = box(x0 + 3.2, y0 + 3.4, x1 - 3.4, y1 - 3.0)
        C.fill_tile(M.tile("teppich", ppm, 61, base=(140, 36, 40)), rug)

        def fn(d, ox, oy):
            P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
            rx0, ry0, rx1, ry1 = rug.bounds
            d.rectangle([P(rx0, ry1), P(rx1, ry0)], outline=(230, 200, 120, 255), width=C.px(0.06))
            d.rectangle([P(rx0 + 0.12, ry1 - 0.12), P(rx1 - 0.12, ry0 + 0.12)], outline=(230, 200, 120, 200), width=C.px(0.02))
        C.overlay(fn)
    for key in ("valley", "summit", "booth", "generator"):
        g = A_.inner.get(key)
        if g is None:
            continue
        x0, y0, x1, y1 = g.bounds

        def fn(d, ox, oy, x0=x0, y0=y0, x1=x1, y1=y1):
            P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
            m = 0.45
            q = [P(x0 + m, y0 + m), P(x1 - m, y0 + m), P(x1 - m, y1 - m), P(x0 + m, y1 - m), P(x0 + m, y0 + m)]
            for k in range(len(q) - 1):
                (ax, ay), (bx, by) = q[k], q[k + 1]
                n = max(1, int(math.hypot(bx - ax, by - ay) / C.px(0.3)))
                for j in range(n):
                    if j % 2:
                        continue
                    t0, t1 = j / n, (j + 1) / n
                    d.line([(ax + (bx - ax) * t0, ay + (by - ay) * t0), (ax + (bx - ax) * t1, ay + (by - ay) * t1)], fill=(236, 196, 40, 230), width=C.px(0.07))
        C.overlay(fn)
    for key, side, a, b, kind, o in A_.ctx.doors:                                    # Fussmatten an Tueren
        c = o.centroid
        if not A_.house.contains(Point(c.x, c.y)):
            continue
        w = (b - a) * 0.6
        horiz = side in "NS"
        mat = box(c.x - w / 2, c.y - 0.25, c.x + w / 2, c.y + 0.25) if horiz else box(c.x - 0.25, c.y - w / 2, c.x + 0.25, c.y + w / 2)
        C.fill_tile(M.tile("riffelblech", ppm, 71), mat.intersection(A_.walk), tone=0.7)
    decor_glacier_gk(C, A_, ppm, random.Random(23))


def decor_glacier_gk(C, A_, ppm, rnd):
    """Grafik-Durchgang 11.12.: Fussspuren und Skispuren im Schnee, Bande mit Werbeflaechen (ohne Schrift) um die Eisbahn,
    Messfeld der Wetterstation, Kabel auf dem Boden der Generatorhuette, Warnstreifen um die Seilraeder. Eigener Zufall,
    damit der Rest des Bodens (Tannen, Felsen) nicht davon abhaengt."""
    L = A_.ctx.layout
    clear_u = unary_union(list(A_.clear.values())) if A_.clear else Polygon()
    paths = A_.outdoor.difference(clear_u).buffer(0)
    lines = [LineString(p[1]) for p in L.PATHS if len(p[1]) <= 12 and p[0] >= 1.6]

    def spuren(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for ln in lines:                                                             # Fussspuren, leicht versetzt
            off = rnd.uniform(-0.35, 0.35)
            n = int(ln.length / 0.34)
            for i in range(n):
                p = ln.interpolate(i * 0.34 + rnd.uniform(-0.03, 0.03))
                q = ln.interpolate(min(ln.length, i * 0.34 + 0.1))
                dx, dy = q.x - p.x, q.y - p.y
                ll = math.hypot(dx, dy) or 1
                nx, ny = -dy / ll, dx / ll
                side = 0.09 if i % 2 else -0.09
                cx, cy = p.x + nx * (off + side), p.y + ny * (off + side)
                d.ellipse([P(cx - 0.055, cy + 0.075), P(cx + 0.055, cy - 0.075)], fill=(120, 146, 196, 70))
        for ln in lines[:4]:                                                         # Skispuren (zwei parallele Linien)
            off = rnd.uniform(-0.55, 0.55)
            for side in (-0.08, 0.08):
                pts = []
                for i in range(int(ln.length / 0.25) + 1):
                    p = ln.interpolate(i * 0.25)
                    q = ln.interpolate(min(ln.length, i * 0.25 + 0.05))
                    dx, dy = q.x - p.x, q.y - p.y
                    ll = math.hypot(dx, dy) or 1
                    w = off + side + 0.12 * math.sin(i * 0.35)
                    pts.append(P(p.x - dy / ll * w, p.y + dx / ll * w))
                if len(pts) > 1:
                    d.line(pts, fill=(110, 140, 196, 80), width=C.px(0.025))
    clip_overlay(C, spuren, paths.buffer(-0.15))
    pad = A_.clear.get("avalanche")
    if pad is not None and not pad.is_empty:                                         # Bogenspuren auf der Lawinenplattform
        px0, py0, px1, py1 = pad.bounds

        def bogen(d, ox, oy):
            P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
            for k in range(3):
                x = px0 + 1.2 + k * 2.2 + rnd.uniform(-0.3, 0.3)
                for side in (-0.08, 0.08):
                    pts = [P(x + side + 0.45 * math.sin(t * 0.9 + k), py1 - 0.2 - t * 0.3) for t in range(int((py1 - py0) / 0.3))]
                    d.line(pts, fill=(110, 140, 196, 70), width=C.px(0.025))
        clip_overlay(C, bogen, pad.buffer(-0.2))
    rink = A_.clear.get("rink")
    if rink is not None and not rink.is_empty:                                       # Bande mit Werbeflaechen
        band = rink.difference(rink.buffer(-0.22)).buffer(0)
        rx0, ry0, rx1, ry1 = rink.bounds
        cols = [(40, 110, 200), (236, 190, 40), (60, 160, 90), (226, 110, 40), (200, 50, 60)]

        def bande(d, ox, oy):
            P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
            for p in parts(band):
                d.polygon([P(*q) for q in p.exterior.coords], fill=(238, 242, 248, 255))
                for hole in p.interiors:
                    d.polygon([P(*q) for q in hole.coords], fill=(0, 0, 0, 0))
            for yy, y_in in ((ry1, ry1 - 0.2), (ry0 + 0.2, ry0)):
                x = rx0 + 1.6
                k = 0
                while x + 1.0 < rx1 - 1.4:
                    d.rectangle([P(x, max(yy, y_in) - 0.03), P(x + 0.95, min(yy, y_in) + 0.03)], fill=cols[k % len(cols)] + (255,),
                                outline=(30, 34, 46, 255), width=max(1, C.px(0.012)))
                    x += 1.25
                    k += 1
            for p in parts(rink.buffer(-0.22)):
                d.line([P(*q) for q in p.exterior.coords], fill=(200, 40, 50, 255), width=C.px(0.04), joint="curve")
            for p in parts(rink):
                d.line([P(*q) for q in p.exterior.coords], fill=(30, 34, 46, 255), width=C.px(0.03), joint="curve")
        clip_overlay(C, bande, rink.buffer(0.02))
    wx = A_.inner.get("weather")
    if wx is not None:                                                               # Messfeld: helleres Feld, niedrige Pfosten mit Seil
        field = box(7.0, 9.55, 10.35, 12.75).intersection(wx)
        C.fill_tile(M.tile("trittschnee", ppm, 25), field, tone=0.97)

        def mess(d, ox, oy):
            P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
            ring = list(field.exterior.coords)
            d.line([P(*q) for q in ring], fill=(200, 60, 50, 255), width=C.px(0.025))
            for i in range(len(ring) - 1):
                (ax, ay), (bx, by) = ring[i], ring[i + 1]
                n = max(1, int(math.hypot(bx - ax, by - ay) / 0.7))
                for j in range(n):
                    x, y = ax + (bx - ax) * j / n, ay + (by - ay) * j / n
                    d.rectangle([P(x - 0.035, y + 0.16), P(x + 0.035, y)], fill=(250, 250, 250, 255), outline=(30, 34, 46, 255), width=1)
                    d.rectangle([P(x - 0.035, y + 0.16), P(x + 0.035, y + 0.1)], fill=(200, 60, 50, 255))
        C.overlay(mess)
    gen = A_.inner.get("generator")
    if gen is not None:                                                              # Kabel vom Aggregat zu Kasten, Stecktafel und Trommel
        cables = [[(19.2, -1.55), (19.6, -2.0), (20.1, -2.9), (20.4, -3.7)],
                  [(18.9, -1.5), (18.0, -1.6), (17.2, -1.4), (16.3, -1.25)],
                  [(19.0, -1.55), (18.4, -2.1), (17.9, -2.45)]]

        def kabel(d, ox, oy):
            P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
            for cpts in cables:
                pts = [P(*q) for q in cpts]
                d.line(pts, fill=(24, 26, 32, 255), width=C.px(0.07), joint="curve")
                d.line(pts, fill=(90, 96, 110, 255), width=max(1, C.px(0.018)), joint="curve")
            d.ellipse([P(18.2, -3.2), P(18.9, -3.55)], fill=(40, 40, 50, 60))         # Oelfleck
        clip_overlay(C, kabel, gen)
    for kd, s, _m in L.PROPS:                                                        # Warnstreifen um die Seilraeder
        if kd != "seilrad":
            continue
        _c, cx, cy, _r = s
        ring = box(cx - 1.55, cy - 1.1, cx + 1.55, cy + 0.85).difference(box(cx - 1.3, cy - 0.85, cx + 1.3, cy + 0.6))

        def warn(d, ox, oy, cx=cx, cy=cy):
            P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
            d.rectangle([P(cx - 1.6, cy + 0.9), P(cx + 1.6, cy - 1.15)], fill=(236, 196, 40, 255))
            for k in range(-12, 13):
                x = cx + k * 0.25
                d.polygon([P(x, cy + 0.9), P(x + 0.12, cy + 0.9), P(x + 0.12 - 2.05, cy - 1.15), P(x - 2.05, cy - 1.15)], fill=(30, 30, 36, 255))
        clip_overlay(C, warn, ring.intersection(A_.walk))


# ------------------------------------------------------------------ Schatten, Waende

def ambient(C, A_, night):
    s = 8
    small = Image.new("L", (int((C.bx1 - C.bx0) * s), int((C.by1 - C.by0) * s)), 255)
    d = ImageDraw.Draw(small)
    Pt = lambda x, y: ((x - C.bx0) * s, (C.by1 - y) * s)
    for p in parts(A_.walk):
        d.polygon([Pt(*q) for q in p.exterior.coords], fill=0)
        for h in p.interiors:
            d.polygon([Pt(*q) for q in h.coords], fill=255)
    small = small.filter(ImageFilter.GaussianBlur(0.3 * s)).resize(C.img.size, Image.BICUBIC)
    amount = ImageChops.multiply(small, C.mask(A_.walk)).point(lambda v: int(v * (0.5 if not night else 0.6)))
    C.img = Image.composite(Image.new("RGB", C.img.size, (40, 56, 96) if not night else (8, 10, 20)), C.img, amount)


def wall_tops(C, A_, ppm, night):
    """Verschneite Wandkronen der Gebaeude mit Schlagschatten nach Suedosten (Sonne) bzw. weich (Nacht)."""
    masses = {}
    for key, inner in A_.inner.items():
        x0, y0, x1, y1 = inner.bounds
        m = box(x0 - 0.5, y0 - 0.5, x1 + 0.5, y1 + NORTH_FACE + 0.5).difference(inner)
        masses[key] = m.difference(A_.walk).buffer(0)
    faces_g = unary_union([box(g.bounds[0], g.bounds[1], g.bounds[2], g.bounds[3] + NORTH_FACE) for g in A_.inner.values()])
    tops = unary_union(list(masses.values())).difference(faces_g).buffer(0)
    off = (0.55, -0.45) if not night else (0.2, -0.15)

    def sh(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for g in masses.values():
            for q in parts(affinity.translate(g, *off).difference(g)):
                d.polygon([P(*c) for c in q.exterior.coords], fill=(40, 60, 120, 90) if not night else (0, 0, 10, 110))
    C.overlay(sh, blur=0.12)
    C.fill_tile(M.tile("schnee", ppm, 51, night=night), tops, tone=1.04)

    def fn(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for p in parts(tops):
            for ring in [p.exterior] + list(p.interiors):
                pts = HD.wobble(list(ring.coords), amp=0.006, seed=int(p.area * 10), step=0.1, closed=True)
                d.line([P(*q) for q in pts], fill=(150, 170, 210, 255) if not night else (70, 80, 120, 255), width=C.px(0.05), joint="curve")
    C.overlay(fn)
    return masses


def faces(C, A_, ppm, st):
    night = st["night"]
    walk = A_.walk
    solid = box(-40, -40, 40, 40).difference(walk)
    psolid = prep(solid)
    shadows = []
    n = 0
    for p in parts(walk):
        for ring in [list(p.exterior.coords)] + [list(h.coords) for h in p.interiors]:
            for i in range(len(ring) - 1):
                (x0, y0), (x1, y1) = ring[i], ring[i + 1]
                if abs(y1 - y0) > 1e-6 or abs(x1 - x0) < 0.05:
                    continue
                y = y0
                xa, xb = min(x0, x1), max(x0, x1)
                mx = (xa + xb) / 2
                if not (psolid.contains(Point(mx, y + 0.05)) and walk.contains(Point(mx, y - 0.05))):
                    continue
                room = A_.room_at(mx, y - 0.3)
                in_house = A_.house.contains(Point(mx, y - 0.05))
                north_shell = A_.shells.contains(Point(mx, y + 0.1))
                kw = {"night": night}
                if in_house:
                    style = st["wall_style"].get(room, "blockhaus")
                    hmax = NORTH_FACE
                    if style == "blockhaus":
                        kw["items"] = st["wall_items"].get(room)
                    if style in ("putz", "fachwerk") and night:                      # innen brennt Licht
                        kw["night"] = False
                elif north_shell:
                    key = next((k for k, g in A_.inner.items() if g.buffer(0.6).contains(Point(mx, y + 0.2))), None)
                    style = st.get("facade_style") or st["wall_style"].get(key, "blockhaus")
                    hmax = 0.5
                    if style == "blockhaus":
                        kw["items"] = [("fenster", 0.5)]
                elif A_.band.buffer(0.1).contains(Point(mx, y + 0.1)):
                    continue                                                         # Budenring: die Buden stehen davor
                elif A_.rocks.buffer(0.4).contains(Point(mx, y + 0.3)):
                    if st.get("rock_face", ("felswand", 0.9)) is None:
                        continue
                    style, hmax = st.get("rock_face", ("felswand", 0.9))
                else:
                    style, hmax = st.get("outdoor_face", ("schneewall", 0.55))
                fh = NORTH_FACE if in_house else (0.5 if north_shell else face_depth(psolid, xa, xb, y, hmax))
                if fh < 0.15:
                    continue
                seed = int(abs(xa) * 7 + abs(y) * 3)
                img = M.wall_front(xb - xa, fh, style, ppm, seed, **kw)
                paste_face(C, img, solid, xa, xb, y, fh)
                shadows.append(box(xa, y - 0.3, xb, y).intersection(walk))
                n += 1
    # Suedfassaden der Gebaeude ueber dem Schnee
    for key, inner in A_.inner.items():
        x0, y0, x1, y1 = inner.bounds
        yb = y0 - 0.5
        segs = box(x0 - 0.5, yb - 0.01, x1 + 0.5, yb + 0.01).difference(walk.buffer(0.02))
        for s_ in parts(segs.buffer(0)):
            sx0, _, sx1, _ = s_.bounds
            if sx1 - sx0 < 0.4:
                continue
            style = st.get("facade_style") or st["wall_style"].get(key, "blockhaus")
            kw = {"night": night}
            if style == "blockhaus":
                kw["items"] = [("fenster", 0.5)] if sx1 - sx0 > 2 else None
            img = M.wall_front(sx1 - sx0, 0.5, style, ppm, int(abs(sx0) * 11 + abs(yb)), **kw)
            paste_face(C, img, A_.shells, sx0, sx1, yb, 0.5)

    def fn(d, ox, oy):
        P = lambda x, y: (C.P(x, y)[0] - ox, C.P(x, y)[1] - oy)
        for g in shadows:
            for q in parts(g):
                d.polygon([P(*c) for c in q.exterior.coords], fill=(30, 40, 80, 70) if not night else (0, 0, 10, 100))
    C.overlay(fn, blur=0.1)
    return n


# ------------------------------------------------------------------ Licht, Grading

def lights(C, A_, night):
    L = A_.ctx.layout
    out = []
    for kd, s, _m in L.PROPS:
        x0, y0, x1, y1 = WA.shape_bounds(s)
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        if kd == "kamin":
            out.append((cx, y0 - 0.8, 3.0, (255, 140, 60), 0.55))
        elif kd == "saunaofen":
            out.append((cx, cy - 0.4, 1.8, (255, 150, 70), 0.45))
        elif kd == "bank" and night:
            out.append((x1, cy, 2.2, (255, 200, 120), 0.5))
        elif kd == "laterne":
            out.append((cx, cy + 0.3, 3.2, (255, 196, 110), 0.6))
        elif kd == "laterne_gl":                                                      # Glacier, Tag: schwacher Schein
            out.append((cx, cy + 0.3, 2.0, (255, 200, 120), 0.3))
        elif kd.startswith("bude") or kd == "maronistand":
            out.append((cx, cy, 2.6, (255, 170, 90), 0.5))
        elif kd == "baum":
            out.append((cx, cy + 0.6, 4.2, (255, 214, 140), 0.45))
        elif kd in ("ofen", "kessel"):
            out.append((cx, y0 - 0.6, 2.4, (255, 140, 60), 0.5))
        elif kd == "karussell":
            out.append((cx, cy, 3.0, (255, 200, 130), 0.4))
    out += A_.window_lights
    glow(C, out)


def grade(C, night):
    img = C.img
    if not night:
        r, g, b = img.split()
        img = Image.merge("RGB", (r.point(lambda v: min(255, int(v * 1.02 + 2))), g.point(lambda v: min(255, int(v * 1.0 + 2))), b.point(lambda v: min(255, int(v * 1.0 + 6)))))
        img = ImageOps.autocontrast(img, cutoff=0.2)
        img = Image.blend(img, ImageOps.grayscale(img).convert("RGB"), 0.04)
    else:
        img = Image.blend(img, ImageOps.grayscale(img).convert("RGB"), 0.1)
        r, g, b = img.split()
        img = Image.merge("RGB", (r.point(lambda v: int(v * 0.84)), g.point(lambda v: int(v * 0.9)), b.point(lambda v: min(255, int(v * 1.0 + 6)))))
    C.img = img


def ink(C, walk):
    d = C.draw()
    for k, p in enumerate(parts(walk)):
        for j, ring in enumerate([p.exterior] + list(p.interiors)):
            pts = HD.wobble(list(ring.coords), amp=0.008, seed=900 + k * 50 + j, step=0.1, closed=True)
            HD.ink(d, C.Ps(pts), INK, max(2, C.px(0.045)), seed=k * 50 + j, var=0.2, closed=True)


def render(ctx, ppm):
    L = ctx.layout
    art = getattr(L, "ART", None)
    st = STYLES.get(art)
    if st is None:
        return None
    rnd = random.Random(17)
    C = Canvas(ctx.bounds, ppm)
    A_ = Areas(ctx)
    print("  surroundings")
    if art == "glacier":
        surroundings_glacier(C, A_, ppm, rnd)
    elif art == "krampus":
        surroundings_krampus(C, A_, ppm, rnd)
    snowbanks(C, A_, st["night"])
    print("  floors")
    floors(C, A_, ppm, st)
    if art == "glacier":
        decor_glacier(C, A_, ppm, rnd)
    elif art == "krampus":
        decor_krampus(C, A_, ppm, rnd)
    ambient(C, A_, st["night"])
    print("  walls")
    wall_tops(C, A_, ppm, st["night"])
    n = faces(C, A_, ppm, st)
    print("  light")
    lights(C, A_, st["night"])
    grade(C, st["night"])
    ink(C, ctx.walk)
    if art == "glacier":
        gondola_cable(C, A_, ppm)                                                    # ueber allem (haengt in der Luft)
    C.img = HD.paper_grain(C.img, 0.02, seed=4)
    print(f"{art} floor: {C.img.size}, {n} wall faces")
    return C.img
