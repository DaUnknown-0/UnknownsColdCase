# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# winter_deco.py - mehr Winter- und Weihnachtsdeko fuer Hollowmere im Winter (Auftrag 10.12.: jeder Raum bekommt Deko,
# dazu der Aussenbereich). Dritter Weg neben tools/winter_xmas.py und tools/winter_hats.py, deren Ausgaben bleiben unberuehrt.
#
# Ablauf:
#   1. Rohblaetter vom lokalen Modell (_rework/winter/roh/MD/<blatt>.png, Prompts in tools/wm_deco/p_<blatt>.txt) zerlegen,
#      freistellen und auf Objekt-Massstab bringen (160 px/m, weicher Bodenschatten wie in winter_xmas.py).
#   2. Prozedurale Stuecke mit Pillow: Schneekappen auf den Moebeln im Freien (aus deren eigener Silhouette), zugefrorenes
#      Brunnenbecken, Lichterkette am Gelaender der Freitreppe, Fussspuren im Schnee.
#   3. Platzierungsliste aus tools/wm_deco/plan.py pruefen (Konsolen, Vents, Kameras, Tueren, gesperrte Zonen,
#      Ueberdeckung, abgeschnittene Laufwege) und als Liste ausgeben; Uebersichtsbild nach _rework/winter/roh/MD/plan.png.
#   4. Atlas Resources/wmanor/villa_props_<n>.png (n = naechster freier Index nach Data, Xmas und Hats; ein zweiter,
#      wenn einer ueber 2048 px kaeme) und WinterManor/WinterManorDeco.g.cs schreiben.
#
# Laeuft beliebig oft; fasst nur die eigenen Ausgaben an (Liste in tools/wm_deco/outputs.txt).
#   python tools/winter_deco.py            alles
#   python tools/winter_deco.py --check    nur pruefen und Uebersichtsbild, nichts im Projekt schreiben

import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

HERE = Path(__file__).resolve().parent
CC = HERE.parent
TOR = CC.parent
DECO = HERE / "wm_deco"
sys.path.insert(0, str(DECO))
sys.path.insert(0, str(TOR / "Assets" / "TaskRework"))
import geo  # noqa: E402
import plan  # noqa: E402

ROH = TOR / "_rework" / "winter" / "roh" / "MD"
OUT = CC / "Resources" / "wmanor"
OUT_CS = CC / "WinterManor" / "WinterManorDeco.g.cs"
MANIFEST = DECO / "outputs.txt"
PHOTO = TOR / "UnknownsAtlas" / "tools" / "hive" / "_out" / "winter_ws_summon6" / "wintermanor_shots" / "wintermanor_20261211_043346.png"
PPM = 160
MIN_GAP = 0.8                     # Konsolen, Vents, Kameras, Geheimgaenge
MIN_GAP_WALL = 0.5     # Wandstuecke versperren nichts, duerfen aber Konsole, Kamera, Vent nicht ueberdecken
SUMMON = (0.0, 10.0, 1.9 + 3.0, 1.2 + 3.0)   # Mitte, Halbachsen der Ellipse samt Platz fuer die Wesen
LECTERN = ((-13.6, -2.6), 1.5)
DOOR_DEPTH = 1.0                  # Tueren: so weit vor und hinter der Oeffnung bleibt alles frei
DOOR_OK = {"deko_fussmatte", "deko_spuren"}   # flach, man laeuft darueber: duerfen in der Tuer liegen
OVERLAP_MAX = 0.015               # m^2 sichtbare Ueberdeckung, ab der ein Stueck als "ueber einem anderen" gilt

_atlas_cache = {}


def atlas_img(n):
    if n not in _atlas_cache:
        _atlas_cache[n] = Image.open(OUT / f"villa_props_{n}.png").convert("RGBA")
    return _atlas_cache[n]


def prop_sprite(p):
    a = atlas_img(p["atlas"])
    return a.crop((p["x"], a.height - p["y"] - p["h"], p["x"] + p["w"], a.height - p["y"]))


def trim(im, thr=8):
    box = im.getchannel("A").point(lambda v: 255 if v > thr else 0).getbbox()
    return (im.crop(box), box) if box else (im, (0, 0, im.width, im.height))


# ----------------------------------------------------------------------------------------------------------------------
# 1. Rohblaetter
# ----------------------------------------------------------------------------------------------------------------------

def load_cells():
    import gpt_redraw as G
    cut = ROH / "cut"
    cut.mkdir(parents=True, exist_ok=True)
    cells = {}
    for name, (cols, rows) in plan.SHEETS.items():
        src = ROH / f"{name}.png"
        if not src.exists():
            continue
        for i, c in enumerate(G.cut_local(str(src), cols, rows)):
            if c is None:
                continue
            c, _ = trim(c)
            cells[(name, i)] = c
            c.save(cut / f"{name}_{i}.png")
    # Einzelbilder fuer misslungene Zellen: roh/MD/fix_<motiv>.png ersetzt die Zelle
    for f in ROH.glob("fix_*.png"):
        im, _ = G.key_bg(Image.open(f))
        im, _ = trim(im)
        cells[("fix", f.stem[4:])] = im
    # Abgeleitete Zellen (Quelle "x" in plan.MOTIFS): einzelne Struempfe aus dem Strumpf-Trio (Blatt c, Zelle 5)
    trio = cells.get(("c", 5))
    if trio is not None:
        w, h = trio.size
        for name, (a, b) in (("strumpf_l", (0.0, 0.36)), ("strumpf_r", (0.66, 1.0))):
            part, _ = trim(trio.crop((int(a * w), int(0.22 * h), int(b * w), h)))
            cells[("x", name)] = part
    return cells


def tiled(cell, height, width, overlap):
    """Band aus wiederholten Kacheln (Girlande, Eiszapfen): Kachel auf Hoehe skaliert, Stoesse ueberlappen, Gesamtbreite exakt."""
    h = max(1, int(round(height * PPM)))
    tw = max(1, int(round(cell.width * h / cell.height)))
    tile = cell.resize((tw, h), Image.LANCZOS)
    W = max(1, int(round(width * PPM)))
    step = max(1, int(tw * (1 - overlap)))
    n = max(1, int(round((W - tw) / step)) + 1)
    raw = Image.new("RGBA", (step * (n - 1) + tw, h), (0, 0, 0, 0))
    for i in range(n):
        raw.alpha_composite(tile, (i * step, 0))
    return raw.resize((W, h), Image.LANCZOS)


def with_snow(im):
    """Schneekappe auf das Bild selbst legen (Holzstapel von draussen)."""
    cap = snow_cap(im)
    if cap is None:
        return im
    out = im.copy()
    out.alpha_composite(cap)
    return out


def scaled(cell, height=None, width=None):
    if width is not None:
        w = max(1, int(round(width * PPM)))
        h = max(1, int(round(cell.height * w / cell.width)))
    else:
        h = max(1, int(round(height * PPM)))
        w = max(1, int(round(cell.width * h / cell.height)))
    return cell.resize((w, h), Image.LANCZOS)


def with_shadow(im):
    """Weicher Bodenschatten wie in winter_xmas.py; Rueckgabe Bild und Rand (links, rechts, unten)."""
    w, h = im.size
    pad = int(0.12 * PPM)
    canvas = Image.new("RGBA", (w + 2 * pad, h + pad), (0, 0, 0, 0))
    sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([pad + w * 0.06, h - 0.16 * PPM, pad + w * 0.97, h + 0.07 * PPM], fill=(0, 0, 0, 105))
    canvas.alpha_composite(sh.filter(ImageFilter.GaussianBlur(0.06 * PPM)))
    canvas.alpha_composite(im, (pad, 0))
    return canvas, pad


# ----------------------------------------------------------------------------------------------------------------------
# 2. Prozedurale Stuecke
# ----------------------------------------------------------------------------------------------------------------------

SNOW = np.array([238, 244, 251], float)
SNOW_SHADE = np.array([196, 212, 234], float)
OUTLINE = np.array([38, 40, 54], float)


def snow_cap(src):
    """Schneekappe aus der Silhouette: je Spalte ab der obersten deckenden Zeile eine Schneelage, Rand dunkel."""
    a = np.asarray(src.getchannel("A")) > 140
    h, w = a.shape
    T = 0.08 * PPM
    top = np.full(w, -1)
    thick = np.zeros(w)
    for x in range(w):
        ys = np.flatnonzero(a[:, x])
        if len(ys) == 0:
            continue
        r0 = ys[0]
        run = 0
        while r0 + run < h and a[r0 + run, x]:
            run += 1
        if run < 7:
            continue
        top[x] = r0
        thick[x] = min(run - 2, T * (0.8 + 0.25 * math.sin(x * 0.11) + 0.15 * math.sin(x * 0.37 + 1.3)))
    ok = top >= 0
    if not ok.any():
        return None
    # glaetten, damit die Unterkante weich verlaeuft
    k = np.ones(9) / 9
    th = np.convolve(np.where(ok, thick, 0), k, "same") / np.maximum(np.convolve(ok.astype(float), k, "same"), 1e-6)
    m = np.zeros_like(a)
    shade = np.zeros_like(a)
    for x in np.flatnonzero(ok):
        r0 = top[x]
        t = max(4, int(round(th[x])))
        bump = 2 + int(1.5 + 1.5 * math.sin(x * 0.23))
        y0 = max(0, r0 - bump)
        y1 = min(h, r0 + t)
        m[y0:y1, x] = True
        shade[max(y0, y1 - max(2, t // 3)):y1, x] = True
    # nur dort unter der Silhouette, wo das Moebel deckt (oben darf sie etwas ueberstehen)
    above = np.zeros_like(a)
    for x in np.flatnonzero(ok):
        above[:top[x], x] = True
    m &= a | above
    m = ndimage.binary_opening(m, iterations=1)
    if m.sum() < 30:
        return None
    rim = ndimage.binary_dilation(m, iterations=2) & ~m
    rgb = np.zeros((h, w, 3))
    rgb[m] = SNOW
    rgb[m & shade] = SNOW_SHADE
    rgb[rim] = OUTLINE
    alpha = np.where(m | rim, 255, 0).astype(np.uint8)
    out = Image.fromarray(np.dstack([rgb.astype(np.uint8), alpha]), "RGBA")
    return out


def frozen_basin(src):
    """Rotes Wasser des Brunnens -> Eis (hell, blaeulich, Glanzstreifen)."""
    arr = np.asarray(src.convert("RGBA")).astype(float)
    r, g, b, al = arr[..., 0], arr[..., 1], arr[..., 2], arr[..., 3]
    m = (al > 100) & (r > 90) & (r > g * 1.6) & (r > b * 1.6)
    m = ndimage.binary_opening(m, iterations=1)
    lab, n = ndimage.label(m)
    if n == 0:
        return None
    sizes = ndimage.sum(m, lab, range(1, n + 1))
    m = lab == (int(np.argmax(sizes)) + 1)
    m = ndimage.binary_fill_holes(m)
    v = np.clip((r - 90) / 150, 0, 1)
    dark = np.array([120, 168, 206], float)
    light = np.array([226, 243, 252], float)
    rgb = dark[None, None] * (1 - v[..., None]) + light[None, None] * v[..., None]
    out = Image.fromarray(np.dstack([rgb.astype(np.uint8), np.where(m, 255, 0).astype(np.uint8)]), "RGBA")
    # Glanzstreifen und ein paar Spruenge, auf das Eis beschnitten
    ys, xs = np.where(m)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    deco = Image.new("RGBA", out.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(deco)
    cx, cy, W, H = (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0
    for k, (fx, fw) in enumerate(((-0.22, 0.10), (0.02, 0.05), (0.18, 0.03))):
        d.line([(cx + (fx - 0.12) * W, cy + 0.35 * H), (cx + (fx + 0.12) * W, cy - 0.35 * H)],
               fill=(255, 255, 255, 150 - 30 * k), width=max(2, int(fw * W * 0.4)))
    for (ax, ay, bx, by, ex, ey) in ((-0.05, -0.05, 0.12, 0.1, 0.25, 0.05), (-0.05, -0.05, -0.2, 0.12, -0.32, 0.2),
                                     (-0.05, -0.05, 0.02, -0.25, 0.1, -0.36)):
        d.line([(cx + ax * W, cy + ay * H), (cx + bx * W, cy + by * H), (cx + ex * W, cy + ey * H)],
               fill=(70, 110, 150, 170), width=2)
    dm = np.asarray(deco).copy()
    dm[..., 3] = np.where(m, dm[..., 3], 0)
    out.alpha_composite(Image.fromarray(dm, "RGBA"))
    return out


# Gelaender der Freitreppe im Bild der Treppe (736 x 677 px, oben links), oberhalb Zeile 255 liegt es ueber der
# Schattenkante der Halle und bliebe dunkel: dort endet die Kette.
RAIL_LEFT = [(152, 402), (170, 382), (188, 360), (204, 336), (218, 310), (229, 284), (236, 258)]


def stair_lights(size):
    w, h = size
    glow = Image.new("RGBA", size, (0, 0, 0, 0))
    top = Image.new("RGBA", size, (0, 0, 0, 0))
    gd, td = ImageDraw.Draw(glow), ImageDraw.Draw(top)
    colors = [(232, 52, 40), (255, 204, 70), (70, 196, 90), (80, 150, 245)]
    for side in (0, 1):
        pts = [(x if side == 0 else w - 1 - x, y - 4) for x, y in RAIL_LEFT]
        # Draht mit kleinem Durchhang zwischen den Stuetzpunkten
        wire = []
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            for t in np.linspace(0, 1, 8, endpoint=False):
                wire.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t + 3 * math.sin(math.pi * t)))
        wire.append(pts[-1])
        td.line(wire, fill=(28, 48, 30, 255), width=2)
        # Birnen alle 16 px entlang des Drahts
        dist = np.cumsum([0] + [math.dist(a, b) for a, b in zip(wire, wire[1:])])
        k = 0
        for s in np.arange(4, dist[-1], 16):
            i = int(np.searchsorted(dist, s)) - 1
            i = max(0, min(i, len(wire) - 2))
            t = (s - dist[i]) / max(1e-6, dist[i + 1] - dist[i])
            x = wire[i][0] + (wire[i + 1][0] - wire[i][0]) * t
            y = wire[i][1] + (wire[i + 1][1] - wire[i][1]) * t + 3
            c = colors[k % 4]
            k += 1
            gd.ellipse([x - 9, y - 9, x + 9, y + 9], fill=c + (120,))
            td.ellipse([x - 4, y - 5, x + 4, y + 5], fill=c + (255,), outline=(30, 26, 30, 255), width=1)
            td.ellipse([x - 2, y - 3, x, y - 1], fill=(255, 255, 230, 220))
    out = glow.filter(ImageFilter.GaussianBlur(4))
    out.alpha_composite(top)
    return out


def footprints(points):
    """Stiefelspuren entlang eines Wegs; Bild in Weltlage (links unten) und Groesse in px."""
    xs = [p[0] for p in points]
    ys = [p[1] for p in points]
    x0, y0, x1, y1 = min(xs) - 0.3, min(ys) - 0.3, max(xs) + 0.3, max(ys) + 0.3
    W, H = int((x1 - x0) * PPM), int((y1 - y0) * PPM)
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    def px(x, y):
        return (x - x0) * PPM, (y1 - y) * PPM

    s, step, side = 0.0, 0.34, 1
    for (ax, ay), (bx, by) in zip(points, points[1:]):
        L = math.dist((ax, ay), (bx, by))
        ux, uy = (bx - ax) / L, (by - ay) / L
        ang = math.degrees(math.atan2(uy, ux))
        while s < L:
            cx, cy = ax + ux * s - uy * 0.09 * side, ay + uy * s + ux * 0.09 * side
            stamp = Image.new("RGBA", (60, 60), (0, 0, 0, 0))
            d = ImageDraw.Draw(stamp)
            d.ellipse([8, 19, 36, 41], fill=(104, 124, 162, 215))       # Sohle
            d.ellipse([39, 20, 53, 40], fill=(104, 124, 162, 215))      # Absatz
            d.ellipse([12, 23, 33, 37], fill=(80, 98, 138, 170))
            d.ellipse([42, 24, 50, 36], fill=(80, 98, 138, 170))
            stamp = stamp.rotate(ang, Image.BICUBIC).filter(ImageFilter.GaussianBlur(0.8))
            u, v = px(cx, cy)
            im.alpha_composite(stamp, (int(u - 30), int(v - 30)))
            s += step
            side = -side
        s -= L
    return im, (x0, y0)


# ----------------------------------------------------------------------------------------------------------------------
# Stuecke bauen
# ----------------------------------------------------------------------------------------------------------------------

class Piece:
    """Eine Platzierung: Bild (Schluessel), Weltlage, Standlinie, Grundflaeche, Sperre."""

    def __init__(self, motif, room, kind, img_key, img, wx, wy, base, f0, f1, glass=None, host=None, note=""):
        self.motif, self.room, self.kind = motif, room, kind
        self.img_key, self.img = img_key, img
        self.wx, self.wy, self.base, self.f0, self.f1 = wx, wy, base, f0, f1
        self.glass, self.host, self.note = glass, host, note
        self.host_base = None

    @property
    def sprite_rect(self):
        return (self.wx, self.wy, self.wx + self.img.width / PPM, self.wy + self.img.height / PPM)

    @property
    def foot_rect(self):
        if self.glass:
            return self.glass
        if self.kind in ("floor",):
            return (self.f0, self.base, self.f1, self.base + 0.3)
        return self.sprite_rect


def sort_line(M, base, f0, f1, extra_glass=()):
    """wie AtlasMuseumBuilder.PropSortLine: passt eine achsenparallele Sperre genau unter die Grundflaeche, gilt ihre Hinterkante."""
    tol = 0.02
    for poly in list(M.opaque) + list(M.glass) + list(extra_glass):
        if len(poly) != 4:
            continue
        x0, y0, x1, y1 = geo.bbox(poly)
        if abs(y0 - base) < tol and abs(x0 - f0) < tol and abs(x1 - f1) < tol:
            return y1
    return base


def build_pieces(M, cells):
    pieces, missing = [], []
    cache = {}

    def motif_img(m, height=None, width=None, tile=None):
        src, cell, hm, kind, _ = plan.MOTIFS[m]
        c = cells.get(("fix", m)) or cells.get((src, cell))
        if c is None:
            return None
        key = (m, height or hm, width, tile)
        if key not in cache:
            if tile is not None:
                im = tiled(c, height or hm, width, tile)
            else:
                im = scaled(c, height=height or hm, width=width)
            if m in plan.SNOWY:
                im = with_snow(im)
            pad = 0
            if kind == "floor":
                im, pad = with_shadow(im)
            cache[key] = (im, pad)
        return cache[key]

    for m, room, x, y, kw in plan.PLACES:
        src, cell, hm, kind, gw = plan.MOTIFS[m]
        host = kw.get("host")
        if src == "proc":
            pieces.extend(proc_pieces(M, m, room, x, y, kw))
            continue
        tile = kw.get("tile")
        got = motif_img(m, height=kw.get("h"), width=kw.get("w"), tile=tile)
        if got is None:
            # Platzhalter fuer die Pruefung, solange das Blatt fehlt
            w = kw.get("w") or hm * 0.9
            ph = Image.new("RGBA", (int(w * PPM), int((hm if not kw.get("w") else hm) * PPM)), (255, 0, 0, 120))
            got = (ph, 0)
            missing.append(m)
        im, pad = got
        key = f"{m}@{kw.get('w') or hm}" + (f"x{kw.get('h') or hm}t" if tile is not None else "") +             (f"h{kw['h']}" if kw.get("h") and tile is None else "")
        wm = (im.width - 2 * pad) / PPM
        if kind == "floor" and "lift" in kw:
            # Bodenstueck auf einem Moebel (Wirt): Unterkante lift ueber der Standlinie, Schatten liegt auf dem Moebel
            pieces.append(Piece(m, room, "top", key, im, x - im.width / 2 / PPM, y + kw["lift"] - pad / PPM, y,
                                x - wm / 2, x + wm / 2, None, host))
        elif kind == "floor":
            glass = None
            f0, f1 = x - wm / 2, x + wm / 2
            if gw > 0:
                f0, f1 = x - gw / 2, x + gw / 2
                glass = (f0, y, f1, y + plan.SPERRTIEFE_MOTIV.get(m, plan.SPERRTIEFE))
            pieces.append(Piece(m, room, kind, key, im, x - im.width / 2 / PPM, y - pad / PPM, y, f0, f1, glass, host))
        elif kind == "flat":
            # y = Vorderkante; Standlinie an der Hinterkante, damit jeder darauf Stehende davor sortiert wird
            top = y + im.height / PPM
            pieces.append(Piece(m, room, kind, key, im, x - im.width / 2 / PPM, y, top + 0.02, x - wm / 2, x + wm / 2))
        else:   # wall, top
            lift = kw.get("lift", 0.0)
            pieces.append(Piece(m, room, kind, key, im, x - im.width / 2 / PPM, y + lift, y, x - wm / 2, x + wm / 2,
                                None, host))
    pieces.extend(snow_pieces(M))
    return pieces, sorted(set(missing))


def host_prop(M, kind, near=None):
    cands = [p for p in M.props if p["kind"] == kind]
    if near is not None:
        cands.sort(key=lambda p: abs((p["f0"] + p["f1"]) / 2 - near[0]) + abs(p["base"] - near[1]))
    return cands[0] if cands else None


def proc_pieces(M, m, room, x, y, kw):
    out = []
    if m == "deko_lichter_treppe":
        p = host_prop(M, "freitreppe")
        im = stair_lights((p["w"], p["h"]))
        im, box = trim(im)
        sl = sort_line(M, p["base"], p["f0"], p["f1"])
        out.append(Piece(m, room, "top", m, im, p["wx"] + box[0] / PPM, p["wy"] + (p["h"] - box[3]) / PPM,
                         sl - 0.004, p["f0"] + 0.05, p["f1"] - 0.05, None, "freitreppe"))
        out[-1].host_base = p["base"]
    elif m == "deko_eis_brunnen":
        p = host_prop(M, "brunnen")
        im = frozen_basin(prop_sprite(p))
        if im is not None:
            im, box = trim(im)
            sl = sort_line(M, p["base"], p["f0"], p["f1"])
            out.append(Piece(m, room, "top", m, im, p["wx"] + box[0] / PPM, p["wy"] + (p["h"] - box[3]) / PPM,
                             sl - 0.004, p["f0"] + 0.05, p["f1"] - 0.05, None, "brunnen"))
            out[-1].host_base = p["base"]
    elif m == "deko_spuren":
        name = kw["trail"]
        im, (x0, y0) = footprints(plan.TRAILS[name])
        full_h = im.height
        im, box = trim(im)
        # Weltlage links unten nach dem Beschnitt
        wx, wy = x0 + box[0] / PPM, y0 + (full_h - box[3]) / PPM
        top = wy + im.height / PPM
        out.append(Piece(m, room, "flat", f"{m}_{name}", im, wx, wy, top + 0.02, wx, wx + im.width / PPM, note=name))
    return out


def snow_pieces(M):
    out, made = [], {}
    for i, p in enumerate(M.props):
        if p["src"] != "data" or p["kind"] not in plan.SNOW_KINDS:
            continue
        room = M.room_at((p["f0"] + p["f1"]) / 2, p["base"] + 0.05)
        if room not in plan.SNOW_ROOMS:
            continue
        key = (p["atlas"], p["x"], p["y"])
        if key not in made:
            cap = snow_cap(prop_sprite(p))
            made[key] = None if cap is None else trim(cap)
        if made[key] is None:
            continue
        im, box = made[key]
        sl = sort_line(M, p["base"], p["f0"], p["f1"])
        f0, f1 = p["f0"] + 0.05, p["f1"] - 0.05
        out.append(Piece("deko_schnee", room, "top", f"deko_schnee_{p['kind']}_{key[0]}_{key[1]}", im,
                         p["wx"] + box[0] / PPM, p["wy"] + (p["h"] - box[3]) / PPM, sl - 0.004, f0, f1, None, p["kind"],
                         note=f"{p['kind']} #{i}"))
        out[-1].host_base = p["base"]
    return out


# ----------------------------------------------------------------------------------------------------------------------
# 3. Pruefung
# ----------------------------------------------------------------------------------------------------------------------

G = 0.1    # Raster der Laufwegpruefung (m)


def raster_blockers(M, extra):
    minx, miny, maxx, maxy = M.bounds
    W, H = int((maxx - minx) / G) + 1, int((maxy - miny) / G) + 1

    def P(x, y):
        return (x - minx) / G, (maxy - y) / G

    img = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(img)
    for ring in M.walls:
        pts = [P(*q) for q in ring]
        d.line(pts + [pts[0]], fill=255, width=2)
    for poly in list(M.glass) + list(M.opaque):
        d.polygon([P(*q) for q in poly], fill=255)
    for (x0, y0, x1, y1) in extra:
        d.polygon([P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)], fill=255)
    return np.asarray(img) > 0, P


def reach(blocked, P, r):
    free = ndimage.distance_transform_edt(~blocked) * G > r
    lab, _ = ndimage.label(free)
    sx, sy = P(0.0, 0.8)
    k = lab[int(sy), int(sx)]
    return lab == k if k else np.zeros_like(free)


def alpha_mask(im, scale=0.5):
    small = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.BILINEAR)
    return np.asarray(small.getchannel("A")) > 110


def overlap_area(a_rect, a_mask, b_rect, b_mask, ppm=80.0):
    """sichtbare Ueberdeckung zweier Bilder in m^2 (Rechtecke in Welt, Masken mit ppm px/m, oben links = max y)."""
    x0, y0 = max(a_rect[0], b_rect[0]), max(a_rect[1], b_rect[1])
    x1, y1 = min(a_rect[2], b_rect[2]), min(a_rect[3], b_rect[3])
    if x0 >= x1 or y0 >= y1:
        return 0.0

    def sub(rect, mask):
        c0 = int((x0 - rect[0]) * ppm)
        c1 = int((x1 - rect[0]) * ppm)
        r0 = int((rect[3] - y1) * ppm)
        r1 = int((rect[3] - y0) * ppm)
        return mask[max(0, r0):max(0, r1), max(0, c0):max(0, c1)]

    sa, sb = sub(a_rect, a_mask), sub(b_rect, b_mask)
    h, w = min(sa.shape[0], sb.shape[0]), min(sa.shape[1], sb.shape[1])
    return float((sa[:h, :w] & sb[:h, :w]).sum()) / ppm / ppm


def wall_openings(M):
    """Durchgaenge ohne Tuer: Luecke 0,5 bis 3,0 m zwischen zwei Wandstuecken auf derselben Linie (ohne Tuer darin);
    Zone je 1 m davor und dahinter. Breitere Luecken sind Flure (Windfang der Halle) und gelten nicht."""
    from collections import defaultdict
    H, V = defaultdict(list), defaultdict(list)
    for w in M.walls:
        for a, b in zip(w, w[1:]):
            if abs(a[1] - b[1]) < 0.01 and abs(a[0] - b[0]) > 0.05:
                H[round(a[1], 2)].append((min(a[0], b[0]), max(a[0], b[0])))
            if abs(a[0] - b[0]) < 0.01 and abs(a[1] - b[1]) > 0.05:
                V[round(a[0], 2)].append((min(a[1], b[1]), max(a[1], b[1])))
    out = []
    for horiz, D in ((True, H), (False, V)):
        for k, segs in D.items():
            segs.sort()
            end = segs[0][1]
            for s in segs[1:]:
                door = any(abs(dy - k) < 0.6 and end < dx < s[0] for dx, dy, _ in M.hdoors) if horiz else                     any(abs(dx - k) < 0.6 and end < dy < s[0] for dx, dy, _ in M.vdoors)
                if 0.5 <= s[0] - end <= 3.0 and not door:
                    out.append((end, k - DOOR_DEPTH, s[0], k + DOOR_DEPTH) if horiz else
                               (k - DOOR_DEPTH, end, k + DOOR_DEPTH, s[0]))
                end = max(end, s[1])
    return out


def check(M, pieces):
    issues = []
    consoles = list(M.consoles.items())
    spots = [("vent", v) for v in M.vents] + [("camera", c) for c in M.cameras]
    for e, x in M.secrets:
        spots += [("secret", e), ("secret", x)]
    zones = []
    for (x, y, l) in M.vdoors:
        zones.append(("door", (x - DOOR_DEPTH, y - l / 2, x + DOOR_DEPTH, y + l / 2)))
    for (x, y, l) in M.hdoors:
        zones.append(("door", (x - l / 2, y - DOOR_DEPTH, x + l / 2, y + DOOR_DEPTH)))
    for poly in M.hallways:
        x0, y0, x1, y1 = geo.bbox(poly)
        zones.append(("hallway", (x0 - 0.6, y0 - 0.6, x1 + 0.6, y1 + 0.6)))
    for z in wall_openings(M):
        zones.append(("opening", z))
    ex_masks = []
    for p in M.props:
        if p["kind"] == "unsichtbar":
            continue
        ex_masks.append((p, (p["wx"], p["wy"], p["right"], p["top"]), alpha_mask(prop_sprite(p))))
    new_masks = [alpha_mask(q.img) for q in pieces]
    for i, q in enumerate(pieces):
        tag = f"#{i:02d} {q.motif} ({q.room}{', ' + q.note if q.note else ''})"
        fr = q.foot_rect
        # Raum
        if q.motif != "deko_schnee" and q.room:
            if q.kind == "wall":
                probe = ((q.f0 + q.f1) / 2, q.base - 0.05)
            elif q.kind == "flat":
                probe = ((fr[0] + fr[2]) / 2, (fr[1] + fr[3]) / 2)
            else:
                probe = ((q.f0 + q.f1) / 2, q.base + 0.05)
            r = M.room_at(*probe)
            if r != q.room and not (q.kind == "top") and not (q.kind == "wall" and r is None):
                issues.append(f"{tag}: liegt in Raum {r}, nicht {q.room}")
        rect_for_gap = fr if q.kind in ("floor", "flat") else q.sprite_rect
        if q.motif != "deko_schnee":
            hung = q.kind in ("wall", "top")
            for k, c in consoles:
                if hung and M.room_at(*c) != q.room:
                    continue
                dd = geo.rect_point_dist(rect_for_gap, c)
                if dd < (MIN_GAP_WALL if q.kind == "wall" else MIN_GAP):
                    issues.append(f"{tag}: {dd:.2f} m an Konsole {k}")
            for k, c in spots:
                if hung and M.room_at(*c) != q.room:
                    continue
                dd = geo.rect_point_dist(rect_for_gap, c)
                if dd < (MIN_GAP_WALL if q.kind == "wall" else MIN_GAP):
                    issues.append(f"{tag}: {dd:.2f} m an {k} {c}")
            if q.kind in ("floor", "top") or (q.kind == "flat" and q.motif not in DOOR_OK):
                for k, z in zones:
                    if q.kind == "top" and q.host:
                        continue
                    if geo.rects_overlap(fr, z):
                        issues.append(f"{tag}: steht in {k} {tuple(round(v, 2) for v in z)}")
            # Beschwoerungskreis: Bodenstuecke ganz ausserhalb; Wand/Moebel hinten (ab y 12,9) erlaubt
            cx, cy, ax, ay = SUMMON
            if q.room == "seance" and not (q.kind in ("wall", "top") and q.base >= 12.9):
                for (px_, py_) in [(fr[0], fr[1]), (fr[2], fr[1]), (fr[0], fr[3]), (fr[2], fr[3]),
                                   ((fr[0] + fr[2]) / 2, fr[1]), ((fr[0] + fr[2]) / 2, fr[3])]:
                    if ((px_ - cx) / ax) ** 2 + ((py_ - cy) / ay) ** 2 < 1:
                        issues.append(f"{tag}: im Freiraum des Beschwoerungskreises")
                        break
            (lx, ly), lr = LECTERN
            if geo.rect_point_dist(rect_for_gap, (lx, ly)) < lr:
                issues.append(f"{tag}: im Umkreis des Buchpults")
            # Sperre in Moebel oder Wand?
            if q.glass:
                for poly in list(M.glass) + list(M.opaque):
                    if geo.rects_overlap(q.glass, geo.bbox(poly), 0.01):
                        issues.append(f"{tag}: Sperre schneidet ein Moebel {tuple(round(v, 2) for v in geo.bbox(poly))}")
        # Ueberdeckung mit vorhandenen Moebeln (ausser dem Wirt)
        sr = q.sprite_rect
        for p, prect, pm in ex_masks:
            if q.host and p["kind"] == q.host:
                continue
            if not geo.rects_overlap(sr, prect):
                continue
            a = overlap_area(sr, new_masks[i], prect, pm)
            if a > OVERLAP_MAX:
                front = "davor" if q.base < p["base"] else "dahinter"
                if q.kind == "flat" and front == "dahinter":
                    continue        # Spuren und Matten liegen unter dem, was darauf steht
                if q.kind == "wall" and p["base"] < q.base - 0.02:
                    continue        # haengt an der Wand, das Moebel davor wird darueber gezeichnet
                if q.host_base is not None and (q.base < p["base"]) == (q.host_base < p["base"]):
                    continue        # sortiert gegen das Moebel wie sein Wirt
                issues.append(f"{tag}: ueberdeckt {p['kind']} ({p['src']}) {a:.3f} m^2, {front}")
    # neue Stuecke untereinander
    for i, q in enumerate(pieces):
        for j in range(i + 1, len(pieces)):
            o = pieces[j]
            if q.motif == "deko_schnee" and o.motif == "deko_schnee":
                continue
            if (q.kind == "flat" and q.base > o.base) or (o.kind == "flat" and o.base > q.base):
                continue        # flach darunter
            if (q.kind == "wall" and o.kind != "wall" and o.base < q.base - 0.1) or                     (o.kind == "wall" and q.kind != "wall" and q.base < o.base - 0.1):
                continue        # Wandstueck hinter einem neuen Stueck davor
            if not geo.rects_overlap(q.sprite_rect, o.sprite_rect):
                continue
            a = overlap_area(q.sprite_rect, new_masks[i], o.sprite_rect, new_masks[j])
            if a > OVERLAP_MAX:
                issues.append(f"#{i:02d} {q.motif} und #{j:02d} {o.motif}: uebereinander {a:.3f} m^2")
    # Laufwege: was vorher erreichbar war, bleibt erreichbar (ausser unter und dicht an den neuen Sperren)
    new_glass = [q.glass for q in pieces if q.glass]
    if new_glass:
        b0, P = raster_blockers(M, [])
        b1, _ = raster_blockers(M, new_glass)
        near = np.zeros_like(b0)
        for (x0, y0, x1, y1) in new_glass:
            a0, c0 = P(x0, y1)
            a1, c1 = P(x1, y0)
            near[int(c0):int(c1) + 1, int(a0):int(a1) + 1] = True
        for r in (0.3, 0.6):
            nr = ndimage.binary_dilation(near, iterations=int((r + 0.25) / G))
            cut = reach(b0, P, r) & ~reach(b1, P, r) & ~nr
            lab, n = ndimage.label(cut)
            for k in range(1, n + 1):
                ys, xs = np.where(lab == k)
                if len(ys) < 4:
                    continue
                wx = M.bounds[0] + xs.mean() * G
                wy = M.bounds[3] - ys.mean() * G
                issues.append(f"Laufweg (Breite {2 * r:.1f} m) abgeschnitten bei ({wx:.1f}|{wy:.1f}), {len(ys) * G * G:.2f} m^2")
    return issues


# ----------------------------------------------------------------------------------------------------------------------
# 4. Ausgabe
# ----------------------------------------------------------------------------------------------------------------------

def pack(images, width=2048, limit=2048):
    """Regal-Packen (hoechste zuerst) in einen oder mehrere Atlanten: Schluessel -> (Atlas-Nr., x, y oben)."""
    order = sorted(images.items(), key=lambda kv: (-kv[1].height, -kv[1].width))
    atlases, pos = [], {}
    x = y = row = 0
    cur = []
    for k, im in order:
        if x + im.width > width:
            x, y, row = 0, y + row + 4, 0
        if y + im.height > limit:
            atlases.append((cur, y + row if row else y))
            cur, x, y, row = [], 0, 0, 0
        pos[k] = (len(atlases), x, y)
        cur.append(k)
        x += im.width + 4
        row = max(row, im.height)
    atlases.append((cur, y + row))
    out = []
    for keys, h in atlases:
        side = int(2 ** math.ceil(math.log2(max(h, 1))))
        out.append(Image.new("RGBA", (width, side), (0, 0, 0, 0)))
    for k, (ai, x, y) in pos.items():
        out[ai].alpha_composite(images[k], (x, y))
    return out, pos


def first_free_index():
    idx = []
    for name in ("WinterManorData.g.cs", "WinterManorXmas.g.cs", "WinterManorHats.g.cs"):
        t = (CC / "WinterManor" / name).read_text(encoding="utf-8")
        b = t[t.index("Props ="):t.index("};", t.index("Props ="))]
        idx += [int(v) for v in __import__("re").findall(r'\("[a-z_0-9]+", (\d+),', b)]
    return max(idx) + 1


def overview(M, pieces, path, zoom_dir=None):
    """Alle neuen Stuecke lagerichtig auf dem Gesamtfoto (40 px/m), Sperren rot, Nummern gelb."""
    base = Image.open(PHOTO).convert("RGBA")
    minx, miny, maxx, maxy = M.bounds
    k = 2   # Arbeitsbild mit 80 px/m
    big = base.resize((base.width * k, base.height * k), Image.LANCZOS)
    ppm = base.width / (maxx - minx) * k
    for q in sorted(pieces, key=lambda q: -q.base):
        im = q.img.resize((max(1, int(q.img.width * ppm / PPM)), max(1, int(q.img.height * ppm / PPM))), Image.LANCZOS)
        x0, y0, x1, y1 = q.sprite_rect
        big.alpha_composite(im, (int((x0 - minx) * ppm), int((maxy - y1) * ppm)))
    d = ImageDraw.Draw(big)
    for i, q in enumerate(pieces):
        if q.glass:
            x0, y0, x1, y1 = q.glass
            d.rectangle([(x0 - minx) * ppm, (maxy - y1) * ppm, (x1 - minx) * ppm, (maxy - y0) * ppm], outline=(255, 0, 0, 255), width=2)
        if q.motif != "deko_schnee":
            x0, y0, x1, y1 = q.sprite_rect
            d.text(((x0 - minx) * ppm, (maxy - y0) * ppm - 10), str(i), fill=(255, 255, 0, 255))
    big.convert("RGB").resize(base.size, Image.LANCZOS).save(path)
    if zoom_dir:
        regions = {"nw": (-17, 0, -5.5, 14), "n": (-6, 0, 17, 14), "mw": (-17, -10.2, -1, 1.5), "me": (-1, -10.2, 17, 1.5),
                   "s": (-17, -22, 7.5, -9.5), "e": (7, -22, 33, 12)}
        for name, (x0, y0, x1, y1) in regions.items():
            big.crop((int((x0 - minx) * ppm), int((maxy - y1) * ppm), int((x1 - minx) * ppm), int((maxy - y0) * ppm))) \
               .convert("RGB").save(Path(zoom_dir) / f"plan_{name}.png")


def contact(pieces, path):
    """Kontaktblatt aller fertigen Bilder (Schachbrett zeigt die Transparenz), Motivname darunter."""
    seen = {}
    for q in pieces:
        seen.setdefault(q.img_key, q.img)
    cell = 260
    cols = 8
    rows = (len(seen) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell, rows * (cell + 16)), (40, 40, 48))
    d = ImageDraw.Draw(sheet)
    for i, (k, im) in enumerate(sorted(seen.items())):
        x, y = (i % cols) * cell, (i // cols) * (cell + 16)
        bg = Image.new("RGBA", (cell - 6, cell - 6), (0, 0, 0, 0))
        bd = ImageDraw.Draw(bg)
        for yy in range(0, cell, 16):
            for xx in range(0, cell, 16):
                bd.rectangle([xx, yy, xx + 15, yy + 15], fill=(150, 150, 160, 255) if (xx + yy) // 16 % 2 else (110, 110, 120, 255))
        s = min(1.0, (cell - 10) / max(im.width, im.height))
        sm = im.resize((max(1, int(im.width * s)), max(1, int(im.height * s))), Image.LANCZOS)
        bg.alpha_composite(sm, ((bg.width - sm.width) // 2, (bg.height - sm.height) // 2))
        sheet.paste(bg.convert("RGB"), (x + 3, y + 3))
        d.text((x + 4, y + cell - 2), k.replace("deko_", "")[:40], fill=(255, 255, 160))
    sheet.save(path)


def write_cs(pieces, pos, n0, atlases):
    L = ["// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0",
         "// Licensed under GPL-3.0-or-later. See LICENSE for details.",
         "//",
         "// AUTOMATISCH ERZEUGT von tools/winter_deco.py - NICHT VON HAND AENDERN.",
         f"// Winter- und Weihnachtsdeko fuer Hollowmere im Winter (innen und aussen): Atlas villa_props_{n0}"
         f"{'' if len(atlases) == 1 else '..' + str(n0 + len(atlases) - 1)}.png, Eintraege wie WinterManorData.Props.",
         "// Platzierung und Pruefung: tools/wm_deco/plan.py.",
         "",
         "using UnityEngine;",
         "",
         "namespace UnknownsColdCase;",
         "",
         "internal static class WinterManorDeco",
         "{",
         "    public static readonly (string Kind, int Atlas, int X, int Y, int W, int H, float WorldX, float WorldY, float BaseY, float FootX0, float FootX1)[] Props =",
         "    {"]
    for q in pieces:
        ai, x, top = pos[q.img_key]
        at = atlases[ai]
        y = at.height - top - q.img.height
        kind = q.motif if q.motif != "deko_schnee" else f"deko_schnee_{q.host}"
        L.append(f'        ("{kind}", {n0 + ai}, {x}, {y}, {q.img.width}, {q.img.height}, {q.wx:.3f}f, {q.wy:.3f}f, '
                 f'{q.base:.3f}f, {q.f0:.3f}f, {q.f1:.3f}f),   // {q.room or "-"}{" " + q.note if q.note else ""}')
    L += ["    };", "",
          "    // Sperren am Fuss der grossen Stuecke (genau unter der Grundflaeche: Atlas sortiert sie dann an der Hinterkante)",
          "    public static readonly Vector2[][] Glass =", "    {"]
    for q in pieces:
        if q.glass:
            x0, y0, x1, y1 = q.glass
            L.append(f"        new Vector2[] {{ new({x0:.3f}f, {y0:.3f}f), new({x1:.3f}f, {y0:.3f}f), new({x1:.3f}f, {y1:.3f}f), "
                     f"new({x0:.3f}f, {y1:.3f}f) }},   // {q.motif}")
    L += ["    };", "}", ""]
    OUT_CS.write_text("\n".join(L), encoding="utf-8")


def main():
    only_check = "--check" in sys.argv
    M = geo.Map()
    cells = load_cells()
    pieces, missing = build_pieces(M, cells)
    issues = check(M, pieces)
    rooms = {}
    for q in pieces:
        rooms.setdefault(q.room or "-", []).append(q.motif)
    print(f"{len(pieces)} Platzierungen, {len({q.img_key for q in pieces})} Bilder, "
          f"{len({q.motif for q in pieces if q.motif != 'deko_schnee'})} Motive + Schneekappen")
    for r, ms in sorted(rooms.items()):
        print(f"  {r}: {len(ms)}")
    if missing:
        print("Platzhalter (Blatt fehlt): " + ", ".join(missing))
    print(f"Auffaelligkeiten: {len(issues)}")
    for s in issues:
        print("  " + s)
    overview(M, pieces, ROH / "plan.png", ROH)
    contact(pieces, ROH / "blick_motive.png")
    print(f"Uebersicht: {ROH / 'plan.png'}")
    if only_check:
        return
    if missing:
        print("Blaetter fehlen: nichts geschrieben")
        return
    images, same = {}, {}
    for q in pieces:
        # gleiche Bilder (z. B. Schneekappen der zehn Laternen) teilen sich einen Platz im Atlas
        h = (q.img.size, q.img.tobytes())
        q.img_key = same.setdefault(h, q.img_key)
        images.setdefault(q.img_key, q.img)
    atlases, pos = pack(images)
    n0 = first_free_index()
    old = set(MANIFEST.read_text(encoding="utf-8").split()) if MANIFEST.exists() else set()
    new = set()
    for i, at in enumerate(atlases):
        f = OUT / f"villa_props_{n0 + i}.png"
        if f.exists() and f.name not in old:
            raise SystemExit(f"{f.name} gehoert nicht zu winter_deco.py: nichts geschrieben")
        at.save(f, optimize=True)
        new.add(f.name)
        print(f"{f.name} {at.size} {f.stat().st_size // 1024} KB")
    for name in old - new:
        if name.startswith("villa_props_"):
            (OUT / name).unlink(missing_ok=True)
    MANIFEST.write_text("\n".join(sorted(new)) + "\n", encoding="utf-8")
    write_cs(pieces, pos, n0, atlases)
    print(f"-> {OUT_CS.name}")


if __name__ == "__main__":
    main()
