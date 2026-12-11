# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# geo.py - liest die Kartendaten von Hollowmere im Winter (WinterManorData.g.cs, WinterManorXmas.g.cs, WinterManorHats.g.cs)
# fuer die Winterdeko (tools/winter_deco.py): Raeume, Waende, Sperren, Moebel, Konsolen, Vents, Kameras, Tueren.
# Nur lesen, nie schreiben.

import re
from pathlib import Path

HERE = Path(__file__).resolve().parent
CC = HERE.parent.parent
WM = CC / "WinterManor"

NUM = r"(-?[0-9.]+)f"
VEC = r"new\(" + NUM + r", " + NUM + r"\)"


def _block(text, start):
    """Text von 'start' bis zum schliessenden '};' dieses Blocks."""
    i = text.index(start)
    return text[i:text.index("};", i)]


def _polys(block):
    out = []
    for line in block.splitlines():
        if "new Vector2[]" not in line:
            continue
        pts = [(float(a), float(b)) for a, b in re.findall(VEC, line)]
        if pts:
            out.append(pts)
    return out


PROP_RE = re.compile(r'\("([a-z_0-9]+)", (\d+), (\d+), (\d+), (\d+), (\d+), ' + ", ".join([NUM] * 5) + r"\)")


def _props(block, source):
    out = []
    for m in PROP_RE.finditer(block):
        k, a, x, y, w, h = m.group(1), *[int(v) for v in m.groups()[1:6]]
        wx, wy, by, f0, f1 = [float(v) for v in m.groups()[6:]]
        out.append(dict(kind=k, atlas=a, x=x, y=y, w=w, h=h, wx=wx, wy=wy, base=by, f0=f0, f1=f1, src=source,
                        top=wy + h / 160.0, right=wx + w / 160.0))
    return out


class Map:
    def __init__(self):
        d = (WM / "WinterManorData.g.cs").read_text(encoding="utf-8")
        x = (WM / "WinterManorXmas.g.cs").read_text(encoding="utf-8")
        h = (WM / "WinterManorHats.g.cs").read_text(encoding="utf-8")
        self.walls = _polys(_block(d, "Walls ="))
        self.glass = _polys(_block(d, "Vector2[][] Glass =")) + _polys(_block(x, "Glass ="))
        self.opaque = _polys(_block(d, "Opaque ="))
        self.hallways = _polys(_block(d, "Hallways ="))
        self.rooms = {}
        for m in re.finditer(r'\("([a-z]+)", "([^"]+)", SystemTypes\.\w+, new Vector2\[\] \{([^}]*)\}\)', _block(d, "Rooms =")):
            pts = [(float(a), float(b)) for a, b in re.findall(VEC, m.group(3))]
            self.rooms[m.group(1)] = dict(name=m.group(2), poly=pts)
        self.props = _props(_block(d, "Props ="), "data") + _props(_block(x, "Props ="), "xmas") + _props(_block(h, "Props ="), "hats")
        self.consoles = {k: (float(a), float(b)) for k, a, b in
                         re.findall(r'\["([^"]+)"\] = ' + VEC, _block(d, "Dictionary<string, Vector2> Consoles ="))}
        m = re.search(r"BakeConsoleAt = " + VEC, x)
        self.consoles["BakeTable"] = (float(m.group(1)), float(m.group(2)))
        for name in ("EmergencyButton", "SurveillanceConsole", "AdminTable", "FreeplayLaptop"):
            m = re.search(name + r" = " + VEC, d)
            self.consoles[name] = (float(m.group(1)), float(m.group(2)))
        self.vents = [(float(a), float(b)) for a, b in re.findall(VEC, _block(d, "Dictionary<int, Vector2> Vents ="))]
        self.cameras = [(float(a), float(b)) for a, b in re.findall(VEC, _block(d, "Vector2[] Cameras ="))]
        self.vdoors = [(float(a), float(b), float(c)) for a, b, c in
                       re.findall(r'new\("[^"]+", ' + NUM + ", " + NUM + r", ([0-9.]+)f", _block(d, "VerticalDoors ="))]
        self.hdoors = [(float(a), float(b), float(c)) for a, b, c in
                       re.findall(r'new\("[^"]+", ' + NUM + ", " + NUM + r", ([0-9.]+)f", _block(d, "HorizontalDoors ="))]
        self.secrets = [((float(a), float(b)), (float(c), float(e))) for a, b, c, e in
                        re.findall(r'"[a-z_]+", ' + VEC + ", " + VEC, _block(d, "Secrets ="))]
        m = re.search(r"MinX = " + NUM + r", MinY = " + NUM + r", MaxX = " + NUM + r", MaxY = " + NUM, d)
        self.bounds = tuple(float(v) for v in m.groups())

    def room_at(self, x, y):
        for k, r in self.rooms.items():
            if point_in_poly(x, y, r["poly"]):
                return k
        return None


def point_in_poly(x, y, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        x1, y1 = poly[i]
        x2, y2 = poly[(i + 1) % n]
        if (y1 > y) != (y2 > y) and x < (x2 - x1) * (y - y1) / (y2 - y1) + x1:
            inside = not inside
    return inside


def rect_dist(a, b):
    """Abstand zweier Rechtecke (x0, y0, x1, y1); 0, wenn sie sich beruehren oder schneiden."""
    dx = max(b[0] - a[2], a[0] - b[2], 0.0)
    dy = max(b[1] - a[3], a[1] - b[3], 0.0)
    return (dx * dx + dy * dy) ** 0.5


def rect_point_dist(r, p):
    return rect_dist(r, (p[0], p[1], p[0], p[1]))


def rects_overlap(a, b, eps=0.0):
    return a[0] < b[2] - eps and b[0] < a[2] - eps and a[1] < b[3] - eps and b[1] < a[3] - eps


def bbox(poly):
    xs = [p[0] for p in poly]
    ys = [p[1] for p in poly]
    return min(xs), min(ys), max(xs), max(ys)
