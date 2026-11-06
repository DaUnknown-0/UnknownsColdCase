# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# winter_brand.py - Freeplay-Logo (1000 x 250) und rundes Lobby-Symbol (256 x 256) fuer die Winterkarten, im Format der
# Atlas-Knoepfe (wie graveyard_brand.py): Pille mit Bildscheibe links und Schriftzug mit Verlauf und doppelter Kontur.
#   glacier: sonniger Wintertag, Gipfel, Gondel am Seil, Blockhuette, Tannen
#   krampus: Altstadt bei Nacht, Fachwerkhaeuser, Marktbude mit Lichterkette, Christbaum; Symbol = Krampus-Kopf
#
# SCHNITTSTELLE (gen_winter_map.button_and_icon): render(out_dir, key, art, preview_dir=None)

import math
import os
import sys

ATLAS_TOOLS = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "UnknownsAtlas", "tools"))
if ATLAS_TOOLS not in sys.path:
    sys.path.insert(0, ATLAS_TOOLS)

from PIL import Image, ImageDraw, ImageFilter      # noqa: E402

import gen_buttons as GB                            # noqa: E402
import gen_icons as GI                              # noqa: E402

INK = (16, 20, 30)
SNOW, SNOW_SH = (246, 250, 255), (178, 200, 230)
PINE, PINE_D, TRUNK = (46, 104, 70), (30, 72, 52), (96, 60, 36)
LOG, LOG_D, ROOF = (160, 104, 60), (112, 70, 40), (120, 56, 44)
WINDOW = (255, 210, 120)


def _disc(w, h, stops):
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).ellipse((0, 0, w - 1, h - 1), fill=255)
    img.paste(GB.gradient_v((w, h), stops), (0, 0), mask)
    return img, mask


def _clip(layer, mask):
    layer.putalpha(Image.composite(layer.split()[3], Image.new("L", layer.size, 0), mask))
    return layer


def _pine(d, cx, base, height, width, ol, line, snow=True):
    d.rectangle((cx - width * 0.07, base - height * 0.16, cx + width * 0.07, base), fill=TRUNK + (255,), outline=ol, width=line)
    for k, (lift, wid) in enumerate([(0.0, 1.0), (0.3, 0.78), (0.56, 0.54)]):
        y0 = base - height * 0.1 - lift * height
        y1 = y0 - height * 0.44
        hw = width * wid / 2
        d.polygon([(cx - hw, y0), (cx + hw, y0), (cx, y1)], fill=(PINE if k % 2 == 0 else PINE_D) + (255,), outline=ol, width=line)
        if snow:
            d.polygon([(cx - hw * 0.8, y0 - line), (cx + hw * 0.5, y0 - line), (cx + hw * 0.2, y0 - (y0 - y1) * 0.22),
                       (cx - hw * 0.5, y0 - (y0 - y1) * 0.18)], fill=SNOW + (255,))


# ------------------------------------------------------------------ Glacier Lodge

def scene_glacier(box):
    w, h = GB.s(box[0]), GB.s(box[1])
    line = max(2, int(0.016 * w))
    ol = INK + (255,)
    img, mask = _disc(w, h, [(0.0, (92, 160, 226)), (0.6, (172, 214, 246)), (1.0, (226, 240, 252))])
    d = ImageDraw.Draw(img)
    sx, sy, sr = 0.76 * w, 0.22 * h, 0.08 * w                                          # Sonne
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((sx - sr * 2.2, sy - sr * 2.2, sx + sr * 2.2, sy + sr * 2.2), fill=(255, 246, 200, 120))
    img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(line * 4)))
    d = ImageDraw.Draw(img)
    d.ellipse((sx - sr, sy - sr, sx + sr, sy + sr), fill=(255, 238, 150, 255), outline=ol, width=line)
    mts = Image.new("RGBA", (w, h), (0, 0, 0, 0))                                      # Gipfel
    md = ImageDraw.Draw(mts)
    for (px, py, hw), col in (((0.32, 0.2, 0.38), (128, 146, 178)), ((0.72, 0.34, 0.34), (110, 128, 162))):
        peak = (px * w, py * h)
        l, r = (peak[0] - hw * w, 0.86 * h), (peak[0] + hw * w, 0.86 * h)
        md.polygon([l, peak, r], fill=col + (255,), outline=ol, width=line)
        cap = [(peak[0] - hw * w * 0.36, peak[1] + (0.86 * h - peak[1]) * 0.36), peak,
               (peak[0] + hw * w * 0.36, peak[1] + (0.86 * h - peak[1]) * 0.36)]
        zig = [(cap[2][0] - k * (cap[2][0] - cap[0][0]) / 6, cap[2][1] + (0.03 * h if k % 2 else 0)) for k in range(7)]
        md.polygon([peak] + zig, fill=SNOW + (255,), outline=ol, width=line)
        md.line([peak, (peak[0] + hw * w * 0.22, peak[1] + (0.86 * h - peak[1]) * 0.24)], fill=SNOW_SH + (255,), width=line)
    img.alpha_composite(_clip(mts, mask))
    d = ImageDraw.Draw(img)
    cab = Image.new("RGBA", (w, h), (0, 0, 0, 0))                                      # Seil und Gondel
    cd = ImageDraw.Draw(cab)
    cd.line([(0.0, 0.3 * h), (w, 0.62 * h)], fill=(40, 44, 56, 255), width=max(2, line))
    gx, gy = 0.42 * w, 0.3 * h + 0.42 * 0.32 * h
    cd.line([(gx, gy), (gx, gy + 0.08 * h)], fill=ol, width=line)
    cd.rounded_rectangle((gx - 0.085 * w, gy + 0.08 * h, gx + 0.085 * w, gy + 0.24 * h), radius=line * 3, fill=(214, 52, 48, 255), outline=ol, width=line)
    cd.rectangle((gx - 0.06 * w, gy + 0.11 * h, gx + 0.06 * w, gy + 0.17 * h), fill=(170, 220, 250, 255), outline=ol, width=max(1, line // 2))
    cd.line([(gx, gy + 0.11 * h), (gx, gy + 0.17 * h)], fill=ol, width=max(1, line // 2))
    img.alpha_composite(_clip(cab, mask))
    ground = Image.new("RGBA", (w, h), (0, 0, 0, 0))                                   # Schneehang
    gd = ImageDraw.Draw(ground)
    gd.ellipse((-0.3 * w, 0.72 * h, 1.3 * w, 1.6 * h), fill=SNOW + (255,), outline=ol, width=line)
    gd.ellipse((0.3 * w, 0.84 * h, 1.2 * w, 1.4 * h), fill=(220, 232, 248, 255))
    img.alpha_composite(_clip(ground, mask))
    d = ImageDraw.Draw(img)
    cx, cb, hw, hh = 0.56 * w, 0.92 * h, 0.17 * w, 0.17 * h                            # Blockhuette
    d.rectangle((cx - hw, cb - hh, cx + hw, cb), fill=LOG + (255,), outline=ol, width=line)
    for k in range(3):
        yy = cb - hh + (k + 1) * hh / 4
        d.line([(cx - hw + line, yy), (cx + hw - line, yy)], fill=LOG_D + (255,), width=max(1, line // 2))
    roof = [(cx - hw - 0.04 * w, cb - hh), (cx + hw + 0.04 * w, cb - hh), (cx, cb - hh - 0.15 * h)]
    d.polygon(roof, fill=SNOW + (255,), outline=ol, width=line)
    d.line([(cx - hw - 0.03 * w, cb - hh + line), (cx + hw + 0.03 * w, cb - hh + line)], fill=SNOW_SH + (255,), width=line)
    d.rectangle((cx + 0.07 * w, cb - hh - 0.13 * h, cx + 0.11 * w, cb - hh - 0.05 * h), fill=(120, 110, 108, 255), outline=ol, width=line)
    for k, (dx, dy, r) in enumerate([(0.0, 0.18, 0.018), (0.025, 0.23, 0.023), (0.06, 0.27, 0.028)]):
        x, y, rr = cx + 0.09 * w + dx * w, cb - hh - dy * h, r * w
        d.ellipse((x - rr, y - rr, x + rr, y + rr), fill=(250, 250, 255, 170))
    wx0, wy0, wx1, wy1 = cx - 0.11 * w, cb - hh * 0.78, cx - 0.02 * w, cb - hh * 0.36
    d.rectangle((wx0, wy0, wx1, wy1), fill=WINDOW + (255,), outline=ol, width=line)
    d.line([((wx0 + wx1) / 2, wy0), ((wx0 + wx1) / 2, wy1)], fill=ol, width=max(1, line // 2))
    d.rectangle((cx + 0.04 * w, cb - hh * 0.72, cx + 0.12 * w, cb), fill=LOG_D + (255,), outline=ol, width=line)
    _pine(d, 0.2 * w, 0.92 * h, 0.46 * h, 0.22 * w, ol, line)
    _pine(d, 0.86 * w, 0.88 * h, 0.34 * h, 0.17 * w, ol, line)
    return img


def icon_glacier():
    c = GI.Icon()
    c.glow(196, 60, 34, (255, 240, 170, 140), 10)
    c.d.ellipse([172 * GI.S, 36 * GI.S, 220 * GI.S, 84 * GI.S], fill=(255, 232, 140, 255), outline=GI.INK, width=7 * GI.S)
    c.poly([(16, 214), (110, 40), (204, 214)], (124, 142, 176, 255), sh=(0.12, 0.25))           # Gipfel
    c.poly([(110, 40), (148, 110), (132, 100), (118, 116), (104, 98), (88, 114), (76, 104)], (246, 250, 255, 255), sh=(0.0, 0.12))
    c.line([(110, 40), (130, 78)], (190, 208, 236, 255), 5)
    c.line([(0, 70), (256, 150)], (40, 44, 56, 255), 6)                                         # Seil
    c.line([(150, 117), (150, 140)], GI.INK, 6)
    c.rect(118, 140, 182, 196, (214, 52, 48, 255), sh=(0.14, 0.24))                              # Gondel
    c.rect(128, 150, 172, 172, (170, 220, 250, 255), lw=5 * GI.S, sh=None)
    c.line([(150, 150), (150, 172)], GI.INK, 4)
    c.d.ellipse([-30 * GI.S, 204 * GI.S, 286 * GI.S, 330 * GI.S], fill=(246, 250, 255, 255), outline=GI.INK, width=GI.LW)
    c.d.ellipse([110 * GI.S, 226 * GI.S, 260 * GI.S, 300 * GI.S], fill=(214, 228, 246, 255))
    return c.img.resize((256, 256), Image.LANCZOS)


# ------------------------------------------------------------------ Krampus Market

def scene_krampus(box):
    w, h = GB.s(box[0]), GB.s(box[1])
    line = max(2, int(0.016 * w))
    ol = INK + (255,)
    img, mask = _disc(w, h, [(0.0, (14, 18, 44)), (0.6, (34, 40, 86)), (1.0, (60, 56, 96))])
    d = ImageDraw.Draw(img)
    for fx, fy, r in ((0.2, 0.2, 0.012), (0.34, 0.1, 0.009), (0.5, 0.16, 0.012), (0.12, 0.38, 0.009), (0.86, 0.42, 0.01), (0.62, 0.08, 0.008)):
        d.ellipse((fx * w - r * w, fy * h - r * w, fx * w + r * w, fy * h + r * w), fill=(255, 250, 220, 255))
    mx, my, mr = 0.76 * w, 0.2 * h, 0.08 * w
    d.ellipse((mx - mr, my - mr, mx + mr, my + mr), fill=(250, 236, 180, 255))
    d.ellipse((mx - mr * 0.55, my - mr * 1.05, mx + mr * 1.3, my + mr * 0.7), fill=(14, 18, 44, 255))
    town = Image.new("RGBA", (w, h), (0, 0, 0, 0))                                     # Fachwerkhaeuser
    td = ImageDraw.Draw(town)
    for hx, hb, hw, hh in ((0.18, 0.74, 0.16, 0.3), (0.5, 0.7, 0.14, 0.36), (0.82, 0.74, 0.16, 0.28)):
        x0, x1, y0, y1 = (hx - hw) * w, (hx + hw) * w, (hb - hh) * h, hb * h
        td.rectangle((x0, y0, x1, y1), fill=(222, 206, 176, 255), outline=ol, width=line)
        td.line([(x0, y0), (x1, y1)], fill=(70, 42, 28, 255), width=line)
        td.line([(x1, y0), (x0, y1)], fill=(70, 42, 28, 255), width=line)
        td.polygon([(x0 - 0.02 * w, y0), (x1 + 0.02 * w, y0), ((x0 + x1) / 2, y0 - 0.16 * h)], fill=ROOF + (255,), outline=ol, width=line)
        td.polygon([(x0 - 0.01 * w, y0 - 0.005 * h), ((x0 + x1) / 2, y0 - 0.15 * h), ((x0 + x1) / 2 + 0.03 * w, y0 - 0.11 * h),
                    (x0 + 0.03 * w, y0 - 0.005 * h)], fill=SNOW + (255,))
        for k in (0.3, 0.7):
            wx = x0 + (x1 - x0) * k
            td.rectangle((wx - 0.025 * w, y0 + 0.06 * h, wx + 0.025 * w, y0 + 0.13 * h), fill=WINDOW + (255,), outline=ol, width=max(1, line // 2))
    img.alpha_composite(_clip(town, mask))
    ground = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(ground)
    gd.ellipse((-0.3 * w, 0.76 * h, 1.3 * w, 1.6 * h), fill=(200, 210, 240, 255), outline=ol, width=line)
    img.alpha_composite(_clip(ground, mask))
    d = ImageDraw.Draw(img)
    sx, sb, sw, sh_ = 0.6 * w, 0.95 * h, 0.2 * w, 0.2 * h                              # Marktbude
    d.rectangle((sx - sw, sb - sh_, sx + sw, sb), fill=(150, 96, 58, 255), outline=ol, width=line)
    d.rectangle((sx - sw * 0.8, sb - sh_ * 0.8, sx + sw * 0.8, sb - sh_ * 0.35), fill=(60, 34, 24, 255), outline=ol, width=max(1, line // 2))
    d.ellipse((sx - 0.05 * w, sb - sh_ * 0.68, sx + 0.05 * w, sb - sh_ * 0.4), fill=(200, 120, 60, 255), outline=ol, width=max(1, line // 2))
    d.polygon([(sx - sw - 0.04 * w, sb - sh_), (sx + sw + 0.04 * w, sb - sh_), (sx, sb - sh_ - 0.15 * h)], fill=(190, 40, 46, 255), outline=ol, width=line)
    d.polygon([(sx - sw - 0.03 * w, sb - sh_ - 0.005 * h), (sx, sb - sh_ - 0.14 * h), (sx + 0.04 * w, sb - sh_ - 0.1 * h),
               (sx - sw + 0.02 * w, sb - sh_ - 0.005 * h)], fill=SNOW + (255,))
    for k in range(9):                                                                  # Lichterkette
        t = k / 8
        x = sx - sw + t * 2 * sw
        y = sb - sh_ + 0.02 * h + math.sin(t * math.pi) * 0.025 * h
        col = [(255, 80, 70), (255, 220, 90), (90, 200, 120)][k % 3]
        d.ellipse((x - 0.012 * w, y - 0.012 * w, x + 0.012 * w, y + 0.012 * w), fill=col + (255,))
    tx, tb = 0.2 * w, 0.95 * h                                                          # Christbaum
    _pine(d, tx, tb, 0.5 * h, 0.24 * w, ol, line, snow=False)
    for bx, by, col in ((-0.05, 0.2, (255, 70, 60)), (0.04, 0.27, (255, 210, 80)), (-0.02, 0.36, (90, 160, 255)), (0.05, 0.14, (255, 210, 80))):
        x, y = tx + bx * w, tb - by * h
        d.ellipse((x - 0.014 * w, y - 0.014 * w, x + 0.014 * w, y + 0.014 * w), fill=col + (255,), outline=ol, width=max(1, line // 2))
    st = [(tx + 0.035 * w * math.cos(a), tb - 0.5 * h - 0.035 * w * math.sin(a) * (1 if k % 2 == 0 else 0.45)) for k, a in
          enumerate([math.pi / 2 + k * math.pi / 5 for k in range(10)])]
    d.polygon([(tx + (x - tx) * (1 if k % 2 == 0 else 0.45), tb - 0.5 * h + (y - (tb - 0.5 * h)) * (1 if k % 2 == 0 else 0.45))
               for k, (x, y) in enumerate(st)], fill=(255, 220, 90, 255), outline=ol)
    flakes = Image.new("RGBA", (w, h), (0, 0, 0, 0))                                   # Schneeflocken
    fd = ImageDraw.Draw(flakes)
    for k in range(26):
        x, y = ((k * 0.383) % 1) * w, ((k * 0.617 + 0.1) % 0.75) * h
        r = (0.006 + (k % 3) * 0.003) * w
        fd.ellipse((x - r, y - r, x + r, y + r), fill=(255, 255, 255, 200))
    img.alpha_composite(_clip(flakes, mask))
    return img


def icon_krampus():
    """Krampus-Kopf: zottiges dunkles Fell, zwei geschwungene Hoerner, gluehende Augen, lange rote Zunge."""
    c = GI.Icon()
    c.glow(128, 140, 96, (200, 40, 40, 80), 16)
    horn = (226, 206, 170, 255)
    left = [(98, 96), (70, 80), (46, 58), (30, 28), (32, 6), (48, 30), (66, 52), (92, 66), (116, 78)]          # Hoerner
    c.poly(left, horn, sh=(0.14, 0.24))
    c.poly([(256 - x, y) for x, y in left], horn, sh=(0.14, 0.24))
    for k in range(4):
        x, y = 40 + k * 14, 34 + k * 13
        c.line([(x - 8, y + 6), (x + 6, y - 6)], (150, 130, 100, 255), 4)
        c.line([(256 - x + 8, y + 6), (256 - x - 6, y - 6)], (150, 130, 100, 255), 4)
    fur = [(128, 62)] + [(128 + r * math.sin(a), 136 - r * math.cos(a) * 0.95) for a, r in
                         [(k * math.pi / 12, 86 + (10 if k % 2 else 0)) for k in range(1, 24)]]
    c.poly(fur, (70, 44, 32, 255), sh=(0.12, 0.3))                                                  # Fell
    c.poly([(92, 104), (164, 104), (176, 150), (150, 196), (106, 196), (80, 150)], (110, 70, 52, 255), sh=(0.14, 0.24))  # Gesicht
    c.poly([(94, 118), (124, 128), (116, 140), (96, 134)], (250, 214, 90, 255), lw=6 * GI.S, sh=None)   # Augen
    c.poly([(162, 118), (132, 128), (140, 140), (160, 134)], (250, 214, 90, 255), lw=6 * GI.S, sh=None)
    c.d.ellipse([106 * GI.S, 126 * GI.S, 114 * GI.S, 134 * GI.S], fill=(200, 30, 30, 255))
    c.d.ellipse([142 * GI.S, 126 * GI.S, 150 * GI.S, 134 * GI.S], fill=(200, 30, 30, 255))
    c.poly([(108, 172), (148, 172), (138, 184), (118, 184)], (40, 18, 18, 255), lw=6 * GI.S, sh=None)   # Maul
    c.poly([(120, 180), (136, 180), (140, 214), (130, 238), (122, 222), (118, 200)], (220, 60, 80, 255), sh=(0.16, 0.2))  # Zunge
    c.line([(128, 184), (128, 222)], (160, 30, 50, 255), 3)
    c.poly([(112, 172), (116, 182), (120, 172)], (250, 246, 230, 255), lw=4 * GI.S, sh=None)            # Zaehne
    c.poly([(136, 172), (140, 182), (144, 172)], (250, 246, 230, 255), lw=4 * GI.S, sh=None)
    return c.img.resize((256, 256), Image.LANCZOS)


SETS = {
    "glacier": ("GLACIER", scene_glacier, [(0.0, (250, 254, 255)), (0.3, (176, 220, 250)), (0.72, (176, 220, 250)), (1.0, (60, 120, 190))],
                (176, 220, 250), icon_glacier),
    "krampus": ("MARKET", scene_krampus, [(0.0, (255, 240, 200)), (0.3, (240, 120, 100)), (0.72, (220, 60, 60)), (1.0, (110, 20, 30))],
                (240, 120, 100), icon_krampus),
}


def render(out_dir, key, art, preview_dir=None):
    text, scene, stops, mid, icon_fn = SETS[art]
    b = GB.render_button(text, scene, stops, mid, hi_col=(255, 255, 255), dark_col=INK)
    i = icon_fn()
    b.save(os.path.join(out_dir, f"button_{key}.png"), optimize=True)
    i.save(os.path.join(out_dir, f"icon_{key}.png"), optimize=True)
    if preview_dir:
        os.makedirs(preview_dir, exist_ok=True)
        s = Image.new("RGBA", (b.width + i.width + 30, max(b.height, i.height) + 20), (40, 52, 70, 255))
        s.alpha_composite(b, (10, 10))
        s.alpha_composite(i, (b.width + 20, 10))
        s.save(os.path.join(preview_dir, "brand_preview.png"))
    return b, i
