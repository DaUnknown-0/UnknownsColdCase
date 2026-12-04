# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
"""
Draws the pictures of the Christmas Cookies (Resources/cookies): thirteen cookie kinds (256 px, floor shadow baked
in), the eater's card (640x200) and the menu icon (128 px). Vector drawing with skia-python at four times the size,
scaled down with Pillow. Run:  python tools/cookie_art.py [contact sheet path]
The file names follow CookieFx.KindFile: cookie_<kind name in lower case, non letters as _>.png
"""
import math, os, sys, random
import skia
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.join(HERE, "..", "Resources", "cookies")
S = 1024                      # working size of a cookie picture
LINE = skia.Color(43, 24, 12)             # dark brown outline
KINDS = ["Cinnamon Star", "Vanilla Crescent", "Gingerbread Man", "Speculoos", "Linzer Eye", "Gingerbread Heart",
         "Fir Tree Cookie", "Coconut Macaroon", "Domino Cube", "Nut Corner", "Checkerboard Cookie", "Candy Cane",
         "Burnt Cookie"]


def rgb(h, a=255):
    h = h.lstrip("#")
    return skia.Color(int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def fill(color):
    return skia.Paint(AntiAlias=True, Color=color, Style=skia.Paint.kFill_Style)


def stroke(color, w, cap=skia.Paint.kRound_Cap):
    return skia.Paint(AntiAlias=True, Color=color, Style=skia.Paint.kStroke_Style, StrokeWidth=w,
                      StrokeJoin=skia.Paint.kRound_Join, StrokeCap=cap)


def fat(path, r):
    """The path grown by r/2 on every side with round corners."""
    if r <= 0:
        return path
    dst = skia.Path()
    stroke(0, r).getFillPath(path, dst)
    return skia.Op(path, dst, skia.PathOp.kUnion_PathOp)


def poly(pts, close=True):
    p = skia.Path()
    p.moveTo(*pts[0])
    for q in pts[1:]:
        p.lineTo(*q)
    if close:
        p.close()
    return p


def circle(cx, cy, r):
    p = skia.Path()
    p.addCircle(cx, cy, r)
    return p


def oval(cx, cy, rx, ry):
    p = skia.Path()
    p.addOval(skia.Rect.MakeLTRB(cx - rx, cy - ry, cx + rx, cy + ry))
    return p


def rrect(cx, cy, w, h, r):
    p = skia.Path()
    p.addRRect(skia.RRect.MakeRectXY(skia.Rect.MakeLTRB(cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), r, r))
    return p


def shadow(c, cx=512, cy=922, rx=250, ry=44, a=95):
    p = fill(skia.Color(0, 0, 0, a))
    p.setMaskFilter(skia.MaskFilter.MakeBlur(skia.kNormal_BlurStyle, 22))
    c.drawPath(oval(cx, cy, rx, ry), p)


def body(c, path, base, dark, line_w=34, lift=(-14, -18), light=None):
    """Outline, a darker rim at the lower right and the base colour: the cel look of the game's props."""
    c.drawPath(path, stroke(LINE, line_w * 2))
    c.drawPath(path, fill(dark))
    c.save()
    c.clipPath(path, True)
    c.translate(*lift)
    c.drawPath(path, fill(base))
    c.restore()
    if light is not None:
        c.save()
        c.clipPath(path, True)
        c.translate(lift[0] * 2.2, lift[1] * 2.2)
        c.drawPath(path, stroke(light, 14))
        c.restore()


def inside(c, path, draw):
    c.save()
    c.clipPath(path, True)
    draw()
    c.restore()


def gloss(c, x, y, rx, ry, rot=-30, a=150):
    c.save()
    c.translate(x, y)
    c.rotate(rot)
    c.drawPath(oval(0, 0, rx, ry), fill(skia.Color(255, 255, 255, a)))
    c.restore()


def star_path(cx, cy, R, r, n=6, rot=-90):
    pts = []
    for i in range(n * 2):
        a = math.radians(rot + i * 180 / n)
        rad = R if i % 2 == 0 else r
        pts.append((cx + rad * math.cos(a), cy + rad * math.sin(a)))
    return poly(pts)


def speckle(c, path, n, color, rmin, rmax, seed):
    rnd = random.Random(seed)
    b = path.getBounds()
    def go():
        for _ in range(n):
            x = rnd.uniform(b.left(), b.right()); y = rnd.uniform(b.top(), b.bottom())
            c.drawCircle(x, y, rnd.uniform(rmin, rmax), fill(color))
    inside(c, path, go)


# ------------------------------------------------------------------ the thirteen kinds
def cinnamon_star(c):
    dough = fat(star_path(512, 440, 300, 168), 70)
    body(c, dough, rgb("#b5723a"), rgb("#8a5026"))
    ice = fat(star_path(506, 430, 232, 138), 62)
    c.drawPath(ice, fill(rgb("#e4dccf")))
    inside(c, ice, lambda: (c.translate(-10, -12), c.drawPath(ice, fill(rgb("#fffaf2")))))
    gloss(c, 420, 330, 46, 20, -35, 235)
    gloss(c, 470, 300, 14, 10, -35, 235)


def vanilla_crescent(c):
    big = circle(512, 470, 300)
    cut = circle(512, 640, 250)
    cres = skia.Op(big, cut, skia.PathOp.kDifference_PathOp)
    cres = fat(cres, 90)
    body(c, cres, rgb("#f4e0aa"), rgb("#d2b06c"))
    speckle(c, cres, 420, skia.Color(255, 255, 255, 235), 5, 13, 3)
    def sugar():
        p = fill(skia.Color(255, 255, 255, 120))
        p.setMaskFilter(skia.MaskFilter.MakeBlur(skia.kNormal_BlurStyle, 26))
        c.drawPath(oval(450, 250, 250, 90), p)
    inside(c, cres, sugar)


def gingerbread_man(c):
    p = skia.Path()
    p.addCircle(512, 250, 128)
    p.addRRect(skia.RRect.MakeRectXY(skia.Rect.MakeLTRB(412, 340, 612, 640), 70, 70))
    arms = poly([(250, 400), (774, 400), (774, 480), (250, 480)])
    legl = poly([(420, 560), (500, 560), (450, 800), (350, 800)])
    legr = poly([(524, 560), (604, 560), (674, 800), (574, 800)])
    man = p
    for q in (fat(arms, 80), fat(legl, 70), fat(legr, 70)):
        man = skia.Op(man, q, skia.PathOp.kUnion_PathOp)
    body(c, man, rgb("#a9632f"), rgb("#7c431c"))
    white = rgb("#fff8ee")
    # icing: cuffs, face, buttons
    for (x0, y0, x1, y1) in ((262, 392, 262, 488), (762, 392, 762, 488)):
        zig = skia.Path(); zig.moveTo(x0, y0)
        for i in range(1, 5):
            zig.lineTo(x0 + (18 if i % 2 else -18), y0 + (y1 - y0) * i / 4)
        c.drawPath(zig, stroke(white, 20))
    for (x0, x1, y) in ((352, 452, 742), (572, 676, 742)):
        zig = skia.Path(); zig.moveTo(x0, y)
        for i in range(1, 5):
            zig.lineTo(x0 + (x1 - x0) * i / 4, y + (16 if i % 2 else -16))
        c.drawPath(zig, stroke(white, 20))
    c.drawCircle(468, 232, 20, fill(LINE)); c.drawCircle(556, 232, 20, fill(LINE))
    c.drawCircle(462, 226, 7, fill(white)); c.drawCircle(550, 226, 7, fill(white))
    smile = skia.Path(); smile.moveTo(452, 282); smile.quadTo(512, 340, 572, 282)
    c.drawPath(smile, stroke(white, 18))
    for y, col in ((420, "#e23b3b"), (500, "#3fae5a"), (580, "#e23b3b")):
        c.drawCircle(512, y, 30, fill(LINE)); c.drawCircle(512, y, 21, fill(rgb(col)))
        c.drawCircle(504, y - 8, 7, fill(skia.Color(255, 255, 255, 190)))
    gloss(c, 440, 170, 40, 16, -35, 70)


def speculoos(c):
    r = rrect(512, 450, 470, 600, 70)
    # scalloped edge
    sc = r
    for i in range(6):
        x = 512 - 470 / 2 + 40 + i * (470 - 80) / 5
        for y in (150, 750):
            sc = skia.Op(sc, circle(x, y, 44), skia.PathOp.kUnion_PathOp)
    for i in range(7):
        y = 150 + 40 + i * (600 - 80) / 6
        for x in (277, 747):
            sc = skia.Op(sc, circle(x, y, 44), skia.PathOp.kUnion_PathOp)
    body(c, sc, rgb("#c98d52"), rgb("#9c6532"))
    emb = rgb("#8f5a2a")
    hi = rgb("#e4b27a")
    # embossed windmill: tower, cap, four sails
    def mill(dx, dy, col, w):
        tower = poly([(470 + dx, 700 + dy), (554 + dx, 700 + dy), (540 + dx, 470 + dy), (484 + dx, 470 + dy)])
        c.drawPath(tower, stroke(col, w))
        cap = poly([(474 + dx, 470 + dy), (550 + dx, 470 + dy), (512 + dx, 410 + dy)])
        c.drawPath(cap, stroke(col, w))
        for k in range(4):
            a = math.radians(45 + 90 * k)
            x1, y1 = 512 + dx + 210 * math.cos(a), 430 + dy + 210 * math.sin(a)
            c.drawLine(512 + dx, 430 + dy, x1, y1, stroke(col, w))
            n = (-math.sin(a), math.cos(a))
            sail = poly([(512 + dx + 70 * math.cos(a), 430 + dy + 70 * math.sin(a)), (x1, y1),
                         (x1 + 62 * n[0], y1 + 62 * n[1]),
                         (512 + dx + 70 * math.cos(a) + 62 * n[0], 430 + dy + 70 * math.sin(a) + 62 * n[1])])
            c.drawPath(sail, stroke(col, w))
        c.drawRect(skia.Rect.MakeLTRB(494 + dx, 620 + dy, 530 + dx, 700 + dy), stroke(col, w))
    mill(6, 7, hi, 14)
    mill(0, 0, emb, 14)
    gloss(c, 350, 230, 60, 18, -35, 60)


def linzer_eye(c):
    sc = circle(512, 450, 270)
    for i in range(14):
        a = 2 * math.pi * i / 14
        sc = skia.Op(sc, circle(512 + 280 * math.cos(a), 450 + 280 * math.sin(a), 68), skia.PathOp.kUnion_PathOp)
    body(c, sc, rgb("#e9c98a"), rgb("#bf9450"))
    def sugar():
        p = fill(skia.Color(255, 255, 255, 215))
        p.setMaskFilter(skia.MaskFilter.MakeBlur(skia.kNormal_BlurStyle, 30))
        c.drawPath(circle(480, 410, 270), p)
    inside(c, sc, sugar)
    speckle(c, sc, 260, skia.Color(255, 255, 255, 240), 5, 12, 9)
    hole = circle(512, 450, 128)
    c.drawPath(hole, stroke(LINE, 44))
    c.drawPath(hole, fill(rgb("#8f1024")))
    inside(c, hole, lambda: c.drawPath(circle(500, 436, 124), fill(rgb("#d4213d"))))
    gloss(c, 462, 396, 44, 22, -35, 215)
    gloss(c, 520, 374, 12, 9, -35, 215)


def heart_path(cx, cy, s):
    p = skia.Path()
    p.moveTo(cx, cy + 1.05 * s)
    p.cubicTo(cx - 1.5 * s, cy + 0.1 * s, cx - 1.15 * s, cy - 1.05 * s, cx, cy - 0.38 * s)
    p.cubicTo(cx + 1.15 * s, cy - 1.05 * s, cx + 1.5 * s, cy + 0.1 * s, cx, cy + 1.05 * s)
    p.close()
    return p


def gingerbread_heart(c):
    h = fat(heart_path(512, 450, 290), 60)
    body(c, h, rgb("#9a5527"), rgb("#6f3916"))
    # icing: a wavy border, a little heart and dots
    inner = heart_path(512, 452, 232)
    meas = skia.PathMeasure(inner, True)
    L = meas.getLength()
    wav = skia.Path()
    n = 44
    for i in range(n + 1):
        pos, tan = meas.getPosTan(L * i / n)
        off = 15 if i % 2 else -15
        x, y = pos.x() - tan.y() * off, pos.y() + tan.x() * off
        if i == 0: wav.moveTo(x, y)
        else: wav.lineTo(x, y)
    wav.close()
    c.drawPath(wav, stroke(rgb("#fff8ee"), 22))
    small = fat(heart_path(512, 440, 82), 20)
    c.drawPath(small, fill(rgb("#e8436a")))
    gloss(c, 474, 400, 26, 12, -35, 200)
    for i, (x, y) in enumerate(((372, 372), (652, 372), (430, 590), (594, 590), (512, 640))):
        c.drawCircle(x, y, 19, fill(rgb("#ffd34d" if i % 2 else "#7fd0ff")))
    gloss(c, 330, 300, 46, 16, -40, 60)


def fir_tree(c):
    tiers = [poly([(512, 110), (662, 360), (362, 360)]), poly([(512, 250), (722, 540), (302, 540)]),
             poly([(512, 410), (782, 730), (242, 730)])]
    trunk = poly([(462, 730), (562, 730), (562, 810), (462, 810)])
    tree = fat(trunk, 30)
    for t in tiers:
        tree = skia.Op(tree, fat(t, 60), skia.PathOp.kUnion_PathOp)
    body(c, tree, rgb("#ecc878"), rgb("#c1964a"))
    ice = skia.Path()
    for t, k in zip(tiers, (0.74, 0.8, 0.84)):
        b = t.getBounds()
        m = skia.Matrix()
        m.setScale(k, k, b.centerX(), b.centerY() + 26)
        q = skia.Path(); t.transform(m, q)
        ice = skia.Op(ice, fat(q, 44), skia.PathOp.kUnion_PathOp)
    c.drawPath(ice, fill(rgb("#35874a")))
    inside(c, ice, lambda: (c.translate(-10, -12), c.drawPath(ice, fill(rgb("#4fb564")))))
    rnd = random.Random(5)
    cols = ["#ff5a5a", "#ffd34d", "#7fd0ff", "#ffffff", "#ff9bd0"]
    for (x, y) in ((512, 300), (450, 470), (580, 450), (512, 560), (400, 650), (620, 660), (510, 690), (700, 690), (330, 690)):
        c.drawCircle(x, y, 22, fill(LINE))
        c.drawCircle(x, y, 15, fill(rgb(rnd.choice(cols))))
    st = fat(star_path(512, 120, 74, 34, 5), 16)
    c.drawPath(st, stroke(LINE, 40))
    c.drawPath(st, fill(rgb("#ffd34d")))
    gloss(c, 498, 104, 16, 8, -30, 220)


def macaroon(c):
    wafer = oval(512, 700, 300, 70)
    c.drawPath(wafer, stroke(LINE, 68))
    c.drawPath(wafer, fill(rgb("#f6ead2")))
    rnd = random.Random(8)
    heap = oval(512, 560, 262, 190)
    lumps = []
    for i in range(46):
        a = rnd.uniform(0, math.pi * 2); d = rnd.uniform(0, 1) ** 0.6
        x = 512 + 250 * d * math.cos(a); y = 520 + 250 * d * math.sin(a) * 0.9
        if y > 690: y = 690 - rnd.uniform(0, 40)
        lumps.append((x, y, rnd.uniform(46, 78)))
        heap = skia.Op(heap, circle(x, y, lumps[-1][2]), skia.PathOp.kUnion_PathOp)
    # the wafer shows below
    keep = skia.Path(); keep.addRect(skia.Rect.MakeLTRB(0, 0, 1024, 742))
    heap = skia.Op(heap, keep, skia.PathOp.kIntersect_PathOp)
    body(c, heap, rgb("#fbf3e2"), rgb("#d9c7a2"))
    def flakes():
        for (x, y, r) in sorted(lumps, key=lambda t: t[1]):
            c.drawCircle(x + 8, y + 10, r * 0.72, fill(rgb("#e3d2ae", 150)))
            c.drawCircle(x - 4, y - 6, r * 0.7, fill(rgb("#fffaf0")))
        for (x, y, r) in lumps[::3]:
            if y < 470:
                c.drawCircle(x, y - r * 0.2, r * 0.42, fill(rgb("#dba75c", 205)))
    inside(c, heap, flakes)
    dip = skia.Path(); dip.addRect(skia.Rect.MakeLTRB(0, 668, 1024, 800))
    choc = skia.Op(skia.Op(heap, wafer, skia.PathOp.kUnion_PathOp), dip, skia.PathOp.kIntersect_PathOp)
    c.drawPath(choc, fill(rgb("#4a2a18")))
    inside(c, choc, lambda: c.drawPath(oval(430, 690, 150, 14), fill(rgb("#7a4a2c"))))
    c.drawPath(skia.Op(heap, wafer, skia.PathOp.kUnion_PathOp), stroke(LINE, 14))


def domino_cube(c):
    # a cube seen from the front and above, the front cut open: gingerbread, jelly, marzipan
    top = poly([(292, 330), (432, 190), (772, 190), (632, 330)])
    front = poly([(292, 330), (632, 330), (632, 700), (292, 700)])
    side = poly([(632, 330), (772, 190), (772, 560), (632, 700)])
    cube = skia.Op(skia.Op(fat(top, 30), fat(front, 30), skia.PathOp.kUnion_PathOp), fat(side, 30), skia.PathOp.kUnion_PathOp)
    c.drawPath(cube, stroke(LINE, 68))
    c.drawPath(cube, fill(rgb("#3d2212")))
    c.drawPath(fat(top, 24), fill(rgb("#6b4024")))
    c.drawPath(fat(side, 24), fill(rgb("#3d2212")))
    f = rrect(462, 515, 340, 370, 26)
    c.drawPath(f, fill(rgb("#55301a")))
    def layers():
        c.drawRect(skia.Rect.MakeLTRB(300, 350, 624, 458), fill(rgb("#f1dfa6")))      # marzipan
        c.drawRect(skia.Rect.MakeLTRB(300, 458, 624, 566), fill(rgb("#c9243f")))      # jelly
        c.drawRect(skia.Rect.MakeLTRB(300, 566, 624, 680), fill(rgb("#a8652f")))      # gingerbread
        c.drawRect(skia.Rect.MakeLTRB(300, 458, 624, 478), fill(rgb("#e8506a")))
        rnd = random.Random(2)
        for _ in range(40):
            c.drawCircle(rnd.uniform(310, 614), rnd.uniform(580, 670), rnd.uniform(4, 9), fill(rgb("#7c431c")))
    inside(c, rrect(462, 515, 316, 334, 14), layers)
    c.drawPath(rrect(462, 515, 316, 334, 14), stroke(rgb("#3d2212"), 12))
    edge = skia.Path(); edge.moveTo(292, 330); edge.lineTo(632, 330); edge.lineTo(772, 190)
    c.drawPath(edge, stroke(rgb("#8a5a36"), 12))
    c.drawLine(632, 330, 632, 700, stroke(rgb("#2a160a"), 10))
    gloss(c, 470, 250, 90, 16, -22, 110)


def nut_corner(c):
    tri = fat(poly([(512, 150), (822, 700), (202, 700)]), 80)
    body(c, tri, rgb("#d9953f"), rgb("#a86a22"))
    rnd = random.Random(12)
    def nuts():
        for _ in range(95):
            x, y = rnd.uniform(200, 824), rnd.uniform(140, 740)
            c.save(); c.translate(x, y); c.rotate(rnd.uniform(0, 180))
            c.drawPath(oval(0, 0, rnd.uniform(18, 30), rnd.uniform(10, 16)), fill(rgb(rnd.choice(["#f1c987", "#c27a34", "#e8b066", "#8f5622"]))))
            c.restore()
    inside(c, tri, nuts)
    # two corners dipped in chocolate
    for cx in (202, 822):
        dipc = skia.Op(tri, circle(cx, 730, 190), skia.PathOp.kIntersect_PathOp)
        c.drawPath(dipc, fill(rgb("#3d2212")))
        inside(c, dipc, lambda: (c.translate(-12, -14), c.drawPath(dipc, fill(rgb("#5a3520")))))
    top = skia.Op(tri, circle(512, 110, 150), skia.PathOp.kIntersect_PathOp)
    c.drawPath(top, fill(rgb("#3d2212")))
    inside(c, top, lambda: (c.translate(-10, -12), c.drawPath(top, fill(rgb("#5a3520")))))
    c.drawPath(tri, stroke(LINE, 12))
    gloss(c, 232, 640, 30, 11, -35, 120)
    gloss(c, 492, 110, 26, 10, -35, 120)


def checkerboard(c):
    sq = rrect(512, 450, 560, 560, 60)
    body(c, sq, rgb("#f1dba2"), rgb("#c9a865"))
    cell = 520 / 4
    def cells():
        for i in range(4):
            for j in range(4):
                if (i + j) % 2 == 0:
                    x, y = 252 + i * cell, 190 + j * cell
                    c.drawRect(skia.Rect.MakeLTRB(x, y, x + cell, y + cell), fill(rgb("#6a4024")))
                    c.drawRect(skia.Rect.MakeLTRB(x, y, x + cell, y + 14), fill(rgb("#855634")))
    inside(c, rrect(512, 450, 520, 520, 40), cells)
    c.drawPath(rrect(512, 450, 520, 520, 40), stroke(rgb("#c9a865"), 12))
    gloss(c, 330, 250, 60, 18, -35, 90)


def candy_cane(c):
    p = skia.Path()
    p.moveTo(420, 790)
    p.lineTo(420, 360)
    p.cubicTo(420, 130, 720, 130, 720, 360)
    p.lineTo(720, 420)
    cane = skia.Path()
    stroke(0, 132).getFillPath(p, cane)
    c.drawPath(cane, stroke(LINE, 68))
    c.drawPath(cane, fill(rgb("#e9e2d6")))
    inside(c, cane, lambda: (c.translate(-12, -10), c.drawPath(cane, fill(rgb("#fffaf2")))))
    meas = skia.PathMeasure(p, False)
    L = meas.getLength()
    def stripes():
        n = 9
        for i in range(n):
            pos, tan = meas.getPosTan(L * (i + 0.5) / n)
            c.save(); c.translate(pos.x(), pos.y())
            c.rotate(math.degrees(math.atan2(tan.y(), tan.x())) + 58)
            c.drawRect(skia.Rect.MakeLTRB(-150, -26, 150, 26), fill(rgb("#d92b3a")))
            c.drawRect(skia.Rect.MakeLTRB(-150, 34, 150, 44), fill(rgb("#3fae5a")))
            c.restore()
    inside(c, cane, stripes)
    hl = skia.Path(); hl.moveTo(392, 740); hl.lineTo(392, 370); hl.cubicTo(392, 250, 470, 200, 540, 190)
    inside(c, cane, lambda: c.drawPath(hl, stroke(skia.Color(255, 255, 255, 150), 20)))
    c.drawPath(cane, stroke(LINE, 10))


def burnt_cookie(c):
    rnd = random.Random(21)
    pts = []
    for i in range(22):
        a = 2 * math.pi * i / 22
        r = 270 + rnd.uniform(-26, 22)
        pts.append((512 + r * math.cos(a), 470 + r * 0.92 * math.sin(a)))
    ck = fat(poly(pts), 60)
    # smoke behind
    for (x, y, r, a) in ((430, 190, 70, 120), (470, 110, 54, 95), (560, 170, 62, 110), (610, 90, 44, 80), (520, 40, 34, 60)):
        p = fill(skia.Color(190, 190, 200, a))
        p.setMaskFilter(skia.MaskFilter.MakeBlur(skia.kNormal_BlurStyle, 16))
        c.drawCircle(x, y, r, p)
    c.drawPath(ck, stroke(skia.Color(10, 8, 8), 68))
    c.drawPath(ck, fill(rgb("#141011")))
    inside(c, ck, lambda: (c.translate(-14, -18), c.drawPath(ck, fill(rgb("#2b2425")))))
    def cracks():
        for (x0, y0, x1, y1, x2, y2) in ((330, 360, 450, 430, 420, 560), (600, 300, 560, 440, 680, 520), (430, 640, 540, 600, 640, 680)):
            cr = skia.Path(); cr.moveTo(x0, y0); cr.lineTo(x1, y1); cr.lineTo(x2, y2)
            c.drawPath(cr, stroke(rgb("#ff7a1a"), 20))
            c.drawPath(cr, stroke(rgb("#ffd34d"), 7))
        for _ in range(26):
            c.drawCircle(rnd.uniform(270, 760), rnd.uniform(240, 700), rnd.uniform(8, 20), fill(rgb("#0b0909")))
    inside(c, ck, cracks)
    gloss(c, 380, 300, 54, 18, -35, 46)


DRAW = [cinnamon_star, vanilla_crescent, gingerbread_man, speculoos, linzer_eye, gingerbread_heart, fir_tree, macaroon,
        domino_cube, nut_corner, checkerboard, candy_cane, burnt_cookie]


def kind_file(name):
    return "cookie_" + "".join(ch if ch.isalnum() else "_" for ch in name.lower()) + ".png"


def render(draw, size=S, with_shadow=True):
    surf = skia.Surface(size, size)
    c = surf.getCanvas()
    c.clear(skia.Color(0, 0, 0, 0))
    if with_shadow:
        shadow(c)
    draw(c)
    img = surf.makeImageSnapshot()
    arr = img.toarray(colorType=skia.kRGBA_8888_ColorType, alphaType=skia.kUnpremul_AlphaType)
    return Image.fromarray(arr, "RGBA")


# ------------------------------------------------------------------ the card and the menu icon
def card():
    k = 2
    W, H = 640 * k, 200 * k
    surf = skia.Surface(W, H)
    c = surf.getCanvas()
    c.clear(skia.Color(0, 0, 0, 0))
    c.scale(k, k)
    outer = skia.RRect.MakeRectXY(skia.Rect.MakeLTRB(8, 8, 632, 192), 20, 20)
    c.drawRRect(outer, fill(rgb("#22140c")))
    frame = skia.RRect.MakeRectXY(skia.Rect.MakeLTRB(13, 13, 627, 187), 16, 16)
    c.drawRRect(frame, fill(rgb("#a9632f")))
    inner = skia.RRect.MakeRectXY(skia.Rect.MakeLTRB(19, 19, 621, 181), 12, 12)
    c.drawRRect(inner, fill(rgb("#122033")))
    # icing along the top and bottom of the frame
    ice = skia.Path()
    ice.addRect(skia.Rect.MakeLTRB(19, 13, 621, 19))
    for i in range(31):
        ice.addCircle(26 + i * 19.6, 19, 6.2)
    c.save(); c.clipRRect(frame, True); c.drawPath(ice, fill(rgb("#fff8ee"))); c.restore()
    c.save(); c.clipRRect(frame, True); c.translate(0, 200); c.scale(1, -1); c.drawPath(ice, fill(rgb("#fff8ee"))); c.restore()
    # the two fields
    left = skia.RRect.MakeRectXY(skia.Rect.MakeLTRB(30, 30, 190, 170), 12, 12)
    right = skia.RRect.MakeRectXY(skia.Rect.MakeLTRB(210, 30, 610, 170), 12, 12)
    c.drawRRect(left, fill(rgb("#0c1626")))
    c.drawRRect(skia.RRect.MakeRectXY(skia.Rect.MakeLTRB(33, 33, 187, 167), 10, 10), fill(rgb("#24405e")))
    c.drawRRect(right, fill(rgb("#0c1626")))
    c.drawRRect(skia.RRect.MakeRectXY(skia.Rect.MakeLTRB(213, 33, 607, 167), 10, 10), fill(rgb("#172b44")))
    c.drawLine(228, 76, 596, 76, stroke(rgb("#f1dba2"), 2))
    # snowflakes in the right field's corners
    def flake(x, y, r, a):
        p = stroke(skia.Color(190, 225, 255, a), 2.2)
        for i in range(3):
            ang = math.radians(60 * i)
            dx, dy = r * math.cos(ang), r * math.sin(ang)
            c.drawLine(x - dx, y - dy, x + dx, y + dy, p)
            for s in (-1, 1):
                bx, by = x + s * dx * 0.62, y + s * dy * 0.62
                for t in (-1, 1):
                    a2 = ang + t * math.radians(55)
                    c.drawLine(bx, by, bx + s * r * 0.3 * math.cos(a2), by + s * r * 0.3 * math.sin(a2), p)
    flake(580, 54, 15, 150); flake(240, 150, 10, 110); flake(548, 148, 8, 90); flake(170, 48, 9, 120)
    img = surf.makeImageSnapshot()
    arr = img.toarray(colorType=skia.kRGBA_8888_ColorType, alphaType=skia.kUnpremul_AlphaType)
    return Image.fromarray(arr, "RGBA").resize((640, 200), Image.LANCZOS)


def menu_icon(c):
    # a round tin, lid leaning behind it, cookies looking out
    lid = oval(600, 330, 300, 250)
    c.drawPath(lid, stroke(LINE, 68)); c.drawPath(lid, fill(rgb("#a51d2d")))
    c.drawPath(oval(588, 318, 240, 195), fill(rgb("#d92b3a")))
    st = fat(star_path(588, 318, 120, 56, 6), 20)
    c.drawPath(st, fill(rgb("#ffd34d")))
    # cookies
    c.save(); c.translate(-30, 150); c.scale(0.56, 0.56); c.rotate(-14, 512, 440); cinnamon_star(c); c.restore()
    c.save(); c.translate(250, 170); c.scale(0.55, 0.55); c.rotate(16, 512, 440); gingerbread_heart(c); c.restore()
    tin = skia.Path()
    tin.moveTo(150, 560); tin.lineTo(150, 800); tin.cubicTo(150, 930, 874, 930, 874, 800); tin.lineTo(874, 560)
    tin.cubicTo(874, 660, 150, 660, 150, 560); tin.close()
    c.drawPath(tin, stroke(LINE, 68)); c.drawPath(tin, fill(rgb("#a51d2d")))
    inside(c, tin, lambda: (c.translate(-18, -14), c.drawPath(tin, fill(rgb("#d92b3a")))))
    band = skia.Path(); band.moveTo(150, 700); band.cubicTo(150, 820, 874, 820, 874, 700)
    inside(c, tin, lambda: c.drawPath(band, stroke(rgb("#fff8ee"), 46)))
    inside(c, tin, lambda: [c.drawCircle(230 + i * 94, 772 + 40 * math.sin(math.pi * i / 6), 15, fill(rgb("#3fae5a"))) for i in range(7)])
    rim = skia.Path(); rim.moveTo(150, 560); rim.cubicTo(150, 660, 874, 660, 874, 560)
    c.drawPath(rim, stroke(LINE, 30)); c.drawPath(rim, stroke(rgb("#f0b23a"), 14))
    gloss(c, 240, 700, 26, 70, 8, 90)


# ------------------------------------------------------------------ St. Nicholas boots (WinterBoots.cs)
def boot_shape():
    p = skia.Path()
    p.moveTo(360, 300)
    p.lineTo(600, 300)
    p.lineTo(600, 560)
    p.cubicTo(700, 570, 800, 620, 800, 720)
    p.cubicTo(800, 780, 780, 800, 730, 800)
    p.lineTo(400, 800)
    p.cubicTo(360, 800, 350, 780, 350, 740)
    p.close()
    return fat(p, 50)


def boot(c, full):
    if full:
        # what looks out of the boot: a parcel and a candy cane
        c.save(); c.translate(250, -40); c.scale(0.5, 0.5); c.rotate(14, 512, 440); candy_cane(c); c.restore()
        box = rrect(430, 250, 170, 170, 20)
        c.drawPath(box, stroke(LINE, 60)); c.drawPath(box, fill(rgb("#2f8f4a")))
        inside(c, box, lambda: (c.translate(-10, -12), c.drawPath(box, fill(rgb("#43b262")))))
        c.drawRect(skia.Rect.MakeLTRB(412, 165, 448, 335), fill(rgb("#ffd34d")))
        bow = skia.Path(); bow.addOval(skia.Rect.MakeLTRB(372, 120, 432, 172)); bow.addOval(skia.Rect.MakeLTRB(428, 120, 488, 172))
        c.drawPath(bow, stroke(LINE, 40)); c.drawPath(bow, fill(rgb("#ffd34d")))
    else:
        hole = oval(480, 300, 150, 44)
        c.drawPath(hole, stroke(LINE, 60)); c.drawPath(hole, fill(rgb("#3a0d14")))
    b = boot_shape()
    body(c, b, rgb("#d92b3a"), rgb("#9c1a28"))
    sole = skia.Path(); sole.addRect(skia.Rect.MakeLTRB(300, 790, 860, 860))
    inside(c, b, lambda: c.drawPath(sole, fill(rgb("#3a2418"))))
    gloss(c, 420, 480, 26, 90, 4, 80)
    gloss(c, 690, 660, 50, 16, 18, 80)
    cuff = rrect(480, 330, 330, 120, 60)
    c.drawPath(cuff, stroke(LINE, 60)); c.drawPath(cuff, fill(rgb("#d9d4cc")))
    inside(c, cuff, lambda: (c.translate(-10, -12), c.drawPath(cuff, fill(rgb("#fffaf2")))))
    for x in (380, 450, 520, 590):
        c.drawPath(oval(x, 352, 14, 8), fill(rgb("#d9d4cc")))


def boot_full(c): boot(c, True)
def boot_empty(c): boot(c, False)


def boot_gift(c):
    box = rrect(512, 520, 460, 400, 40)
    body(c, box, rgb("#d92b3a"), rgb("#9c1a28"))
    inside(c, box, lambda: (c.drawRect(skia.Rect.MakeLTRB(462, 300, 562, 740), fill(rgb("#ffd34d"))),
                            c.drawRect(skia.Rect.MakeLTRB(262, 470, 762, 560), fill(rgb("#ffd34d")))))
    lid = rrect(512, 330, 520, 120, 36)
    body(c, lid, rgb("#e8455a"), rgb("#b02236"))
    inside(c, lid, lambda: c.drawRect(skia.Rect.MakeLTRB(462, 260, 562, 400), fill(rgb("#ffd34d"))))
    bow = skia.Path(); bow.addOval(skia.Rect.MakeLTRB(372, 150, 512, 270)); bow.addOval(skia.Rect.MakeLTRB(512, 150, 652, 270))
    c.drawPath(bow, stroke(LINE, 60)); c.drawPath(bow, fill(rgb("#ffd34d")))
    c.drawCircle(512, 238, 44, fill(LINE)); c.drawCircle(512, 238, 30, fill(rgb("#f0b23a")))
    gloss(c, 340, 420, 24, 70, 6, 90)


def boot_rod(c):
    # the rod: a bundle of birch twigs, tied with a red ribbon
    rnd = random.Random(4)
    twigs = []
    for i in range(9):
        t = skia.Path()
        x0 = 440 + i * 18; t.moveTo(x0, 800)
        x1 = 300 + i * 52 + rnd.uniform(-20, 20)
        t.cubicTo(x0 + rnd.uniform(-10, 10), 600, x1 + rnd.uniform(-30, 30), 380, x1, 130 + rnd.uniform(-20, 50))
        twigs.append(t)
    for t in twigs: c.drawPath(t, stroke(LINE, 52))
    for i, t in enumerate(twigs): c.drawPath(t, stroke(rgb("#8a5a36" if i % 2 else "#6f4426"), 24))
    for i, t in enumerate(twigs): 
        c.save(); c.translate(-5, 0); c.drawPath(t, stroke(rgb("#b88654", 150), 6)); c.restore()
    band = rrect(512, 640, 250, 84, 30)
    c.drawPath(band, stroke(LINE, 56)); c.drawPath(band, fill(rgb("#d92b3a")))
    bow = skia.Path(); bow.addOval(skia.Rect.MakeLTRB(600, 590, 720, 670)); bow.addOval(skia.Rect.MakeLTRB(610, 650, 700, 760))
    c.drawPath(bow, stroke(LINE, 50)); c.drawPath(bow, fill(rgb("#e8455a")))
    gloss(c, 440, 626, 40, 10, 0, 110)


def krampus_sack(c):
    # the Krampus' sack: burlap, tied at the top, a patch, somebody inside
    p = skia.Path()
    p.moveTo(420, 300)
    p.cubicTo(250, 420, 200, 640, 260, 780)
    p.cubicTo(300, 860, 724, 860, 764, 780)
    p.cubicTo(824, 640, 774, 420, 604, 300)
    p.close()
    sack = fat(p, 40)
    top = fat(poly([(400, 150), (512, 210), (624, 150), (590, 290), (434, 290)]), 50)
    c.drawPath(top, stroke(LINE, 68)); c.drawPath(top, fill(rgb("#8a6238")))
    inside(c, top, lambda: (c.translate(-10, -12), c.drawPath(top, fill(rgb("#b08552")))))
    body(c, sack, rgb("#b08552"), rgb("#7d5730"))
    def weave():
        for i in range(-4, 16):
            c.drawLine(120 + i * 60, 880, 420 + i * 60, 280, stroke(rgb("#8a6238", 70), 6))
        for (x0, y0, x1, y1) in ((330, 520, 300, 650), (700, 500, 716, 620), (480, 760, 560, 770)):
            f = skia.Path(); f.moveTo(x0, y0); f.quadTo((x0 + x1) / 2 + 30, (y0 + y1) / 2, x1, y1)
            c.drawPath(f, stroke(rgb("#6d4a27", 150), 12))
    inside(c, sack, weave)
    patch = rrect(600, 640, 130, 120, 16)
    c.save(); c.rotate(-12, 600, 640)
    c.drawPath(patch, stroke(LINE, 34)); c.drawPath(patch, fill(rgb("#a23a3a")))
    for (dx, dy) in ((-50, -44), (50, -44), (-50, 44), (50, 44)):
        c.drawLine(600 + dx - 10, 640 + dy, 600 + dx + 10, 640 + dy, stroke(rgb("#f1dba2"), 8))
    c.restore()
    rope = rrect(512, 300, 250, 56, 28)
    c.drawPath(rope, stroke(LINE, 50)); c.drawPath(rope, fill(rgb("#e9d9a6")))
    for i in range(6):
        c.drawLine(410 + i * 40, 320, 430 + i * 40, 280, stroke(rgb("#b9a56a"), 8))
    knot = skia.Path(); knot.moveTo(640, 300); knot.quadTo(720, 320, 700, 400)
    c.drawPath(knot, stroke(LINE, 44)); c.drawPath(knot, stroke(rgb("#e9d9a6"), 22))
    # two eyes look out of a hole
    hole = oval(430, 560, 78, 58)
    c.drawPath(hole, stroke(LINE, 30)); c.drawPath(hole, fill(rgb("#1c120b")))
    for x in (404, 458):
        c.drawPath(oval(x, 560, 17, 22), fill(rgb("#ffffff"))); c.drawCircle(x + 4, 564, 8, fill(rgb("#1c120b")))
    gloss(c, 330, 440, 26, 80, 20, 70)


def krampus_sack_icon(c): krampus_sack(c)


BOOT = [("boot_full", boot_full), ("boot_empty", boot_empty), ("boot_gift", boot_gift), ("boot_rod", boot_rod), ("krampus_sack", krampus_sack)]


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    thumbs = []
    for name, draw in zip(KINDS, DRAW):
        img = render(draw).resize((256, 256), Image.LANCZOS)
        img.save(os.path.join(OUT_DIR, kind_file(name)))
        thumbs.append(img)
    boots = []
    for name, draw in BOOT:
        img = render(draw).resize((256, 256), Image.LANCZOS)
        img.save(os.path.join(OUT_DIR, name + ".png"))
        boots.append(img)
    render(krampus_sack_icon, with_shadow=False).resize((256, 256), Image.LANCZOS).save(os.path.join(OUT_DIR, "krampus_sack_icon.png"))
    cd = card(); cd.save(os.path.join(OUT_DIR, "cookie_card.png"))
    mi = render(menu_icon, with_shadow=False).resize((128, 128), Image.LANCZOS)
    mi.save(os.path.join(OUT_DIR, "cookie_menu_icon.png"))
    if len(sys.argv) > 1:
        sheet = Image.new("RGBA", (256 * 5, 256 * 3 + 220), (120, 132, 150, 255))
        for i, t in enumerate(thumbs):
            sheet.alpha_composite(t, ((i % 5) * 256, (i // 5) * 256))
        sheet.alpha_composite(mi.resize((256, 256), Image.LANCZOS), (3 * 256, 2 * 256))
        sheet.alpha_composite(cd, (20, 256 * 3 + 10))
        for i, t in enumerate(boots):
            sheet.alpha_composite(t.resize((150, 150), Image.LANCZOS), (660 + i * 122, 256 * 3 + 30))
        sheet.save(sys.argv[1])
    print("ok", len(thumbs))


if __name__ == "__main__":
    main()
