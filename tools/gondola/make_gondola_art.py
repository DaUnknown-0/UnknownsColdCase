# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# make_gondola_art.py - alle Bilder der fahrenden Gondel auf Glacier Lodge (GlacierGondola.cs), erzeugt aus vorhandener
# Kartengrafik und mit Pillow (kein Bildmodell noetig):
#   gondola_cabin.png        Kabine aus dem Requisit "gondel" (glacier_props_0.png), Seilstueck links/rechts entfernt
#   gondola_cabin_front.png  untere Kabinenwand allein: liegt VOR dem Fahrgast, damit er in der Kabine steht
#   gondola_patch_0/1.png    Bodenflicken ueber den zwei ins Bodenbild gemalten Kabinen am Talseil: derselbe Boden,
#                            mit dem Kartengenerator ohne Kabinen neu gerechnet (nur im Speicher, nichts wird
#                            ueberschrieben) und mit weichem Rand
#   gondola_clouds.png       Wolkenbank am Nordrand, in der die Kabinen verschwinden
#   gondola_button.png       Symbol fuer den Use-Knopf (256 px)
#   gondola_platform.png     Bodenplatte des Bahnsteigs
#   gondola_sign_up.png / gondola_sign_down.png  Schilder am Bahnsteig (Schrift mit Pillow gesetzt)
#
# Aufruf (aus TOR Mod): python UnknownsColdCase/tools/gondola/make_gondola_art.py [--no-patch]
# --no-patch ueberspringt den Bodenlauf (dauert ein paar Minuten).

import io, json, math, os, sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
RES = os.path.join(TOOLS, "..", "Resources", "maps", "glacier")
OUT = RES
INK = (34, 38, 52, 255)
PROP_PPM = 120.0

# Bodenflicken: Weltrechteck je gemalter Kabine (x0, y0, x1, y1), gleiche Zahlen in GlacierGondola.Patches
CABLE_X = -16.5
CABIN_W, CABIN_H = 1.67, 1.9                      # winter_art KINDS["gondel"] (1,9 m hoch), Seitenverhaeltnis 204:232
PATCHES = [(CABLE_X - 1.05, y - 0.3, CABLE_X + 1.05, y + CABIN_H + 0.25) for y in (2.9, 7.1)]
FEATHER = 0.14


def props_atlas():
    return Image.open(os.path.join(RES, "glacier_props_0.png")).convert("RGBA")


def prop_crop(kind):
    m = json.load(open(os.path.join(RES, "map.json"), encoding="utf-8"))
    p = next(p for p in m["props"] if p["kind"] == kind)
    a = props_atlas()
    H = a.height                                   # Unity-Rect: Ursprung unten links
    return a.crop((p["x"], H - p["y"] - p["h"], p["x"] + p["w"], H - p["y"]))


def cabin():
    """Kabine ohne das schraege Seilstueck: alles oberhalb des Daches ausserhalb der Laufrollen wird durchsichtig."""
    im = prop_crop("gondel")
    w, h = im.size
    px = im.load()
    roof = int(h * 0.33)                           # Dachschnee beginnt bei etwa einem Drittel
    keep0, keep1 = int(w * 0.36), int(w * 0.71)     # Laufrollen und Gehaenge
    for y in range(roof):
        for x in range(w):
            if x < keep0 or x > keep1:
                px[x, y] = (0, 0, 0, 0)
    # duennes Seil durch die Rollen bleibt als kurzer Stummel: oben zwei feine Seilenden senkrecht ergaenzen
    d = ImageDraw.Draw(im)
    cx = (keep0 + keep1) // 2
    for off in (-int(w * 0.035), int(w * 0.035)):
        d.line([(cx + off, 0), (cx + off, int(h * 0.06))], fill=INK, width=3)
    return im


def cabin_front(im):
    """Untere Wand ab der Fensterbank: die Zeile, ab der in der Bildmitte kein Fensterblau mehr kommt."""
    w, h = im.size
    px = im.load()
    sill = int(h * 0.80)
    for y in range(int(h * 0.55), h):
        r, g, b, a = px[w // 2 - int(w * 0.18), y]
        if a > 200 and r > 150 and g < 90 and b < 90:      # rotes Blech unter dem Fenster
            sill = y
            break
    front = Image.new("RGBA", im.size, (0, 0, 0, 0))
    front.paste(im.crop((0, sill, w, h)), (0, sill))
    print(f"  cabin {w}x{h}, sill at row {sill} ({(h - sill) / PROP_PPM:.2f} m above the bottom)")
    return front, sill


def floor_without_cabins():
    sys.path.insert(0, TOOLS)
    import gen_winter_map as G
    import winter_floor as WF
    G.setup("glacier")
    tmp = os.path.join(HERE, "..", "..", "..", "_rework", "winter", "roh", "GG", "_tmp")
    os.makedirs(tmp, exist_ok=True)
    from pathlib import Path
    G.OUT = Path(tmp)                                   # nichts im Ressourcenordner anfassen
    G.PREVIEW = Path(tmp)
    orig = WF.gondola_cable

    def no_cabins(C, A_, ppm):
        cab = dict(A_.ctx.layout.CABLE)
        saved = A_.ctx.layout.CABLE
        try:
            A_.ctx.layout.CABLE = dict(cab, cabins=[])
            orig(C, A_, ppm)
        finally:
            A_.ctx.layout.CABLE = saved
    WF.gondola_cable = no_cabins
    walk, outdoor, shells, doors = G.build()
    rms = G.rooms(walk)
    obst = G.obstacles()
    consoles = G.place_consoles(walk, rms, doors, obst)
    ctx = G.Ctx(walk, outdoor, shells, doors, rms, consoles)
    img = WF.render(ctx, G.ART_PPM)
    return img, G.ART_PPM, G.BX0, G.BY1


def current_floor(ppm):
    m = json.load(open(os.path.join(RES, "map.json"), encoding="utf-8"))
    W, H = int(round((m["maxX"] - m["minX"]) * ppm)), int(round((m["maxY"] - m["minY"]) * ppm))
    img = Image.new("RGB", (W, H))
    for t in m["floorTiles"]:
        im = Image.open(os.path.join(RES, f"glacier_floor_{t['index']}.jpg")).convert("RGB")
        x = round((t["x"] - m["minX"]) * ppm)
        y = round((m["maxY"] - (t["y"] + t["h"] / ppm)) * ppm)
        img.paste(im, (x, y))
    return img


def patches():
    clean, ppm, bx0, by1 = floor_without_cabins()
    clean = clean.convert("RGB")
    now = current_floor(ppm)
    for i, (x0, y0, x1, y1) in enumerate(PATCHES):
        box = (round((x0 - bx0) * ppm), round((by1 - y1) * ppm), round((x1 - bx0) * ppm), round((by1 - y0) * ppm))
        a, b = clean.crop(box), now.crop(box)
        # Abgleich am Rand (dort darf sich nichts unterscheiden): sonst passt der Flicken nicht zum Boden
        diff = ImageChops.difference(a, b).convert("L")
        w, h = diff.size
        e = int(FEATHER * ppm)
        ring = [diff.getpixel((x, y)) for y in range(h) for x in range(w) if x < e or y < e or x >= w - e or y >= h - e]
        mid = [diff.getpixel((x, y)) for y in range(h // 3, 2 * h // 3) for x in range(w // 3, 2 * w // 3)]
        print(f"  patch {i}: {w}x{h} px, edge diff {sum(ring) / len(ring):.1f}, centre diff {sum(mid) / len(mid):.1f} (cabin gone)")
        alpha = Image.new("L", (w, h), 0)
        ImageDraw.Draw(alpha).rectangle([e, e, w - 1 - e, h - 1 - e], fill=255)
        alpha = alpha.filter(ImageFilter.GaussianBlur(e / 2))
        out = a.convert("RGBA")
        out.putalpha(alpha)
        # Seite durch 4 teilbar (DXT), Ausrichtung bleibt die linke obere Ecke
        W4, H4 = (w + 3) // 4 * 4, (h + 3) // 4 * 4
        canvas = Image.new("RGBA", (W4, H4), (0, 0, 0, 0))
        canvas.paste(out, (0, 0))
        canvas.save(os.path.join(OUT, f"gondola_patch_{i}.png"), optimize=True)
        print(f"  patch {i}: world {x0:.2f},{y0:.2f}..{x0 + W4 / ppm:.3f},{y1:.2f} top-left anchored, {ppm} px/m")


def clouds():
    """Wolkenbank 10 x 3,4 m bei 100 px/m: Unterkante weich und gewellt, oben flaechig (deckt den Kartenrand)."""
    W, H = 1000, 340
    ss = 2
    im = Image.new("RGBA", (W * ss, H * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    import random
    rnd = random.Random(7)
    puffs = []
    x = -40
    while x < W + 60:
        r = rnd.uniform(70, 120)
        puffs.append((x, rnd.uniform(150, 200), r))
        x += r * rnd.uniform(0.9, 1.3)
    for _ in range(9):
        puffs.append((rnd.uniform(0, W), rnd.uniform(60, 120), rnd.uniform(80, 130)))
    S = lambda v: v * ss
    # Kontur, Schattenstufe, Licht: drei Lagen derselben Kreise
    for (cx, cy, r) in puffs:
        d.ellipse([S(cx - r - 5), S(cy - r - 5), S(cx + r + 5), S(cy + r + 5)], fill=(92, 110, 140, 255))
    d.rectangle([0, 0, S(W), S(130)], fill=(92, 110, 140, 255))
    for (cx, cy, r) in puffs:
        d.ellipse([S(cx - r), S(cy - r), S(cx + r), S(cy + r)], fill=(206, 220, 238, 255))
    d.rectangle([0, 0, S(W), S(125)], fill=(206, 220, 238, 255))
    for (cx, cy, r) in puffs:
        if cy < 140:                               # obere Reihe: voll hell, verschmilzt mit der Flaeche
            d.ellipse([S(cx - r * 0.97), S(cy - r * 0.97), S(cx + r * 0.97), S(cy + r * 0.97)], fill=(246, 250, 255, 255))
        else:                                      # Unterkante: Licht oben links, Schattenstufe bleibt unten rechts
            d.ellipse([S(cx - r * 0.86), S(cy - r * 1.02), S(cx + r * 0.8), S(cy + r * 0.62)], fill=(246, 250, 255, 255))
    d.rectangle([0, 0, S(W), S(118)], fill=(246, 250, 255, 255))
    im = im.resize((W, H), Image.LANCZOS)
    # seitlich ausblenden, damit die Bank nicht als Kasten endet
    a = im.getchannel("A")
    fade = Image.new("L", (W, H), 255)
    fd = ImageDraw.Draw(fade)
    for x in range(120):
        v = int(255 * (x / 120) ** 0.8)
        fd.line([(x, 0), (x, H)], fill=v)
        fd.line([(W - 1 - x, 0), (W - 1 - x, H)], fill=v)
    im.putalpha(ImageChops.multiply(a, fade))
    im.save(os.path.join(OUT, "gondola_clouds.png"), optimize=True)
    print(f"  clouds {W}x{H}")


def button(cab):
    """256 px wie die Atlas-Knoepfe: Kabine mittig, dunkle Kontur, zwei Seillinien."""
    S = 256
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for off in (-9, 9):
        d.line([(S // 2 + off, 0), (S // 2 + off, 70)], fill=INK, width=9)
        d.line([(S // 2 + off, 0), (S // 2 + off, 70)], fill=(150, 156, 172, 255), width=3)
    c = cab.copy()
    h = 222
    w = int(c.width * h / c.height)
    c = c.resize((w, h), Image.LANCZOS)
    a = c.getchannel("A").filter(ImageFilter.MaxFilter(9))
    sil = Image.new("RGBA", c.size, INK)
    sil.putalpha(a)
    im.alpha_composite(sil, ((S - w) // 2, S - h - 6))
    im.alpha_composite(c, ((S - w) // 2, S - h - 6))
    im.save(os.path.join(OUT, "gondola_button.png"), optimize=True)


def font(size):
    for f in ("arialbd.ttf", "DejaVuSans-Bold.ttf"):
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            pass
    return ImageFont.load_default()


def platform():
    """Bodenplatte 1,5 x 1,1 m (100 px/m): Gummimatte mit gelbem Rand und Fussabdruck-Pfeil zur Kabine."""
    W, H = 150, 110
    ss = 3
    im = Image.new("RGBA", (W * ss, H * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    S = lambda v: int(v * ss)
    d.rounded_rectangle([S(2), S(2), S(W - 2), S(H - 2)], S(12), fill=INK)
    d.rounded_rectangle([S(6), S(6), S(W - 6), S(H - 6)], S(9), fill=(236, 186, 40, 255))
    # Warnstreifen im gelben Rand (vor der Matte gezeichnet, die sie innen wieder abdeckt)
    for x in range(-H, W + H, 16):
        d.line([(S(x), S(H - 6)), (S(x + H - 12), S(6))], fill=(40, 40, 48, 255), width=S(5))
    d.rounded_rectangle([S(2), S(2), S(W - 2), S(H - 2)], S(12), outline=INK, width=S(4))
    d.rounded_rectangle([S(16), S(16), S(W - 16), S(H - 16)], S(6), fill=(70, 78, 96, 255))
    d.rounded_rectangle([S(16), S(16), S(W - 16), S(H / 2)], S(6), fill=(84, 92, 112, 255))
    d.rounded_rectangle([S(16), S(16), S(W - 16), S(H - 16)], S(6), outline=INK, width=S(2))
    im = im.resize((W, H), Image.LANCZOS)
    im.save(os.path.join(OUT, "gondola_platform.png"), optimize=True)


def sign(text, arrow_up, name):
    """Schild auf einem Pfosten, 0,9 x 1,5 m (100 px/m), Pivot unten Mitte."""
    W, H = 96, 150
    ss = 3
    im = Image.new("RGBA", (W * ss, H * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    S = lambda v: int(v * ss)
    d.rectangle([S(W / 2 - 5), S(60), S(W / 2 + 5), S(H - 2)], fill=INK)
    d.rectangle([S(W / 2 - 3), S(60), S(W / 2 + 3), S(H - 4)], fill=(120, 96, 70, 255))
    d.rounded_rectangle([S(3), S(4), S(W - 3), S(74)], S(8), fill=INK)
    d.rounded_rectangle([S(7), S(8), S(W - 7), S(70)], S(6), fill=(196, 48, 44, 255))
    d.rounded_rectangle([S(7), S(40), S(W - 7), S(70)], S(6), fill=(168, 38, 36, 255))
    d.rectangle([S(7), S(40), S(W - 7), S(50)], fill=(168, 38, 36, 255))
    # Schneekappe
    d.rounded_rectangle([S(1), S(0), S(W - 1), S(12)], S(6), fill=INK)
    d.rounded_rectangle([S(4), S(2), S(W - 4), S(10)], S(4), fill=(244, 248, 255, 255))
    f = font(S(15))
    tw = d.textlength(text, font=f)
    d.text((S(W / 2) - tw / 2, S(16)), text, font=f, fill=(255, 255, 255, 255), stroke_width=S(1.2), stroke_fill=INK)
    # Pfeil
    cx, cy = S(W / 2), S(55)
    a = S(10)
    pts = [(cx, cy - a), (cx + a, cy + 2), (cx + S(4), cy + 2), (cx + S(4), cy + a), (cx - S(4), cy + a), (cx - S(4), cy + 2), (cx - a, cy + 2)]
    if not arrow_up:
        pts = [(x, 2 * cy - y) for x, y in pts]
    d.polygon(pts, fill=(255, 255, 255, 255), outline=INK)
    im = im.resize((W, H), Image.LANCZOS)
    im.save(os.path.join(OUT, name), optimize=True)


def main(argv):
    print("gondola art ->", os.path.abspath(OUT))
    cab = cabin()
    cab.save(os.path.join(OUT, "gondola_cabin.png"), optimize=True)
    front, _sill = cabin_front(cab)
    front.save(os.path.join(OUT, "gondola_cabin_front.png"), optimize=True)
    clouds()
    button(cab)
    platform()
    sign("SUMMIT", True, "gondola_sign_up.png")
    sign("VALLEY", False, "gondola_sign_down.png")
    if "--no-patch" not in argv:
        print("floor without the painted cabins (generator in memory)...")
        patches()
    print("done")


if __name__ == "__main__":
    main(sys.argv[1:])
