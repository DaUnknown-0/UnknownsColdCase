# bilder_bauen.py - Rohbilder der Winter-Extras und Plaetzchen (lokales Modell H3, Magenta-Grund) in fertige Spielbilder
# verwandeln: Rand abschneiden, freistellen, zerlegen, einpassen, Masse schreiben, Kontaktblaetter, Bounding-Boxen messen.
#
#   python bilder_bauen.py
#
# Rohbilder:  TOR Mod/_rework/winter/roh/G16/*.png        (roh_erzeugen.sh)
# Altbilder:  TOR Mod/_rework/winter/roh/G16/alt/*.png    (Skia-Stand: liefern Bounding-Boxen und Bodenschatten)
# Ziele:      UnknownsColdCase/Resources/extras/*.png, UnknownsColdCase/Resources/cookies/*.png, masse.json neben diesem Skript
# Die Freistellung ist key_bg aus Assets/TaskRework/gpt_redraw.py (wie beim Beschwoerungskreis).

import json
import os
import sys

sys.dont_write_bytecode = True

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
MOD = os.path.normpath(os.path.join(HERE, "..", ".."))
ROOT = os.path.normpath(os.path.join(MOD, ".."))
sys.path.insert(0, os.path.join(ROOT, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

G = S.G
RAW = os.path.join(ROOT, "_rework", "winter", "roh", "G16")
ALT = os.path.join(RAW, "alt")
EXTRAS = os.path.join(MOD, "Resources", "extras")
COOKIES = os.path.join(MOD, "Resources", "cookies")

EDGE = 12   # das Modell malt oft einen hellen Rand von etwa 10 px
PAD = 4     # Liste A: Motiv bis 4 px an den Rand


def keyed(name):
    im = Image.open(os.path.join(RAW, name + ".png")).convert("RGB")
    im = im.crop((EDGE, EDGE, im.width - EDGE, im.height - EDGE))
    out, _ = G.key_bg(im)
    return out


def trim(im, thr=24):
    box = im.getchannel("A").point(lambda v: 255 if v > thr else 0).getbbox()
    return im.crop(box) if box else im


def cells(im, cols, rows):
    """Bestandteile eines freigestellten Blatts per Schwerpunkt den Zellen zuordnen (Kruemel bleiben beim Motiv)."""
    a = np.asarray(im.getchannel("A")) > 40
    lab, n = ndimage.label(a)
    areas = ndimage.sum(a, lab, index=np.arange(1, n + 1))
    big = areas.max()
    cw, ch = im.width / cols, im.height / rows
    masks = [np.zeros_like(a) for _ in range(cols * rows)]
    for i, (cy, cx) in enumerate(ndimage.center_of_mass(a, lab, np.arange(1, n + 1)), start=1):
        if areas[i - 1] < max(40, big * 0.002):
            continue
        k = min(rows - 1, int(cy // ch)) * cols + min(cols - 1, int(cx // cw))
        masks[k] |= lab == i
    out = []
    for m in masks:
        grown = ndimage.binary_dilation(m, iterations=3)
        px = np.asarray(im).copy()
        px[..., 3] = np.where(grown, px[..., 3], 0)
        out.append(trim(Image.fromarray(px, "RGBA")))
    return out


def single(name):
    return cells(keyed(name), 1, 1)[0]


def despill(im):
    """Reste von Magenta zwischen duennen Teilen (Zweige der Rute) wegnehmen."""
    px = np.asarray(im).astype(np.int16).copy()
    r, g, b = px[..., 0], px[..., 1], px[..., 2]
    m = (r - g > 38) & (b - g > 26)
    px[..., 3][m] = 0
    return Image.fromarray(px.astype(np.uint8), "RGBA")


def outline(im):
    """Das Modell mischt den Magenta-Grund in die dunkle Kontur (pflaumenfarben): wieder neutral dunkel."""
    px = np.asarray(im).astype(np.int16).copy()
    r, g, b = px[..., 0], px[..., 1], px[..., 2]
    m = (px[..., :3].max(-1) < 125) & (r - g > 12) & (b - g > 8)
    px[m, :3] = (36, 33, 40)
    return Image.fromarray(px.astype(np.uint8), "RGBA")


def twig_gaps(im):
    """Rosa Schatten zwischen den Zweigen oberhalb der Schleife dunkelbraun faerben."""
    px = np.asarray(im).astype(np.int16).copy()
    r, g, b = px[..., 0], px[..., 1], px[..., 2]
    top = np.arange(im.height)[:, None] < im.height * 0.58
    m = top & (r - g > 14) & (b - g > 5)
    px[m, :3] = (74, 52, 38)
    return Image.fromarray(px.astype(np.uint8), "RGBA")


def neutral(im):
    """Grau bis weiss ohne Farbstich (die Christbaumkugel faerbt der Code ein)."""
    px = np.asarray(im).astype(np.float32).copy()
    y = px[..., 0] * 0.299 + px[..., 1] * 0.587 + px[..., 2] * 0.114
    y = np.clip(y * 1.03, 0, 255)
    px[..., 0] = px[..., 1] = px[..., 2] = y
    return Image.fromarray(px.astype(np.uint8), "RGBA")


def clean(im):
    """Fast unsichtbare Pixel auf null setzen und voll transparente Pixel schwarz faerben."""
    px = np.asarray(im).copy()
    px[px[..., 3] < 6] = 0
    return Image.fromarray(px, "RGBA")


def to_height(im, height):
    im = trim(im)
    k = min(1.0, (height - 2 * PAD) / im.height)
    im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    im = trim(clean(im), 8)
    out = Image.new("RGBA", (im.width + 2 * PAD, im.height + 2 * PAD), (0, 0, 0, 0))
    out.paste(im, (PAD, PAD))
    return out


def save(im, folder, name):
    os.makedirs(folder, exist_ok=True)
    im.save(os.path.join(folder, name), optimize=True)
    return os.path.join(folder, name)


# ---------------------------------------------------------------- Liste A

def black_ice():
    im = single("black_ice")
    size = 256
    k = (size - 2 * PAD) / max(im.width, im.height)
    im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(im, ((size - im.width) // 2, (size - im.height) // 2))
    px = np.asarray(out).astype(np.float32).copy()
    inside = ndimage.binary_fill_holes(px[..., 3] > 128)
    d = ndimage.distance_transform_edt(inside)
    t = np.clip((d - 1.0) / 14.0, 0, 1)
    t = t * t * (3 - 2 * t)
    px[..., 3] = 255 * t * 0.94
    return clean(Image.fromarray(px.astype(np.uint8), "RGBA"))


def ice_block():
    """Kopie des Eisblocks vom Beschwoerungskreis; dort ist er deckend, hier wird die blaue Flaeche durchscheinend."""
    im = Image.open(os.path.join(MOD, "Resources", "wmanor", "summon_ice.png")).convert("RGBA")
    px = np.asarray(im).astype(np.float32).copy()
    rgb = px[..., :3]
    sat = (rgb.max(-1) - rgb.min(-1)) / 255.0
    fill = np.clip((sat - 0.07) / 0.16, 0, 1) * np.clip((rgb.max(-1) - 130) / 60, 0, 1)
    inner = ndimage.distance_transform_edt(np.pad(px[..., 3] > 128, 1))[1:-1, 1:-1] > 7
    f = np.where(inner, 0.90 - 0.42 * fill, 1.0)
    px[..., 3] *= f
    return to_height(Image.fromarray(px.astype(np.uint8), "RGBA"), 360)


def lobby_tree():
    im = single("lobby_tree")
    f = min(1.0, max(0.80, (1.6 / 2.2) * im.height / im.width))
    im = im.resize((round(im.width * f), im.height), Image.LANCZOS)
    return to_height(im, 560)


def snow_heap():
    """Das Modell malt den Haufen viel zu flach (etwa 2,6 zu 1): in der Hoehe strecken."""
    im = single("snow_heap")
    f = min(1.55, max(1.0, im.width / im.height / 1.7))
    im = im.resize((im.width, round(im.height * f)), Image.LANCZOS)
    return to_height(im, 220)


def snowman_masse(im):
    a = np.asarray(im.getchannel("A")) > 128
    cx = im.width // 2
    top = int(np.argmax(a[:, cx]))
    bottom = int(len(a) - 1 - np.argmax(a[::-1, cx]))
    h = bottom - top
    best, row = None, None
    for y in range(top + int(h * 0.30), top + int(h * 0.48)):
        line = a[y]
        if not line[cx]:
            continue
        l = cx
        while l > 0 and line[l - 1]:
            l -= 1
        r = cx
        while r < im.width - 1 and line[r + 1]:
            r += 1
        if best is None or r - l < best:
            best, row = r - l, y
    return {"hals_zeile": int(row), "kopf_oberkante": top}


SNOWMAN_FOOT = 16   # Zeilen unter den Fuessen fuer den Bodenschatten


def snowman_shadow(im):
    """Weicher Bodenschatten unter dem Schneemann, wie ihn das alte gemalte Bild hatte (Ellipse 0,40 x 0,075 Einheiten bei
    1,06 Einheiten Koerperhoehe, knapp ueber der Fusslinie). Das Bild waechst unten um SNOWMAN_FOOT Zeilen."""
    w, h = im.size
    out = Image.new("RGBA", (w, h + SNOWMAN_FOOT), (0, 0, 0, 0))
    unit = h / 1.06
    cx, cy = w / 2, h - 0.03 * unit
    rx, ry = 0.40 * unit, 0.075 * unit
    sh = Image.new("L", out.size, 0)
    ImageDraw.Draw(sh).ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=72)
    sh = sh.filter(ImageFilter.GaussianBlur(5))
    out.putalpha(sh)
    out.alpha_composite(im, (0, 0))
    return out


def liste_a():
    made = {}
    bauble, star, ball, splat = cells(keyed("small4"), 2, 2)
    imgs = {
        "mistletoe.png": to_height(single("mistletoe"), 320),
        "lobby_tree.png": lobby_tree(),
        "tree_bauble.png": to_height(neutral(bauble), 96),
        "tree_star.png": to_height(star, 128),
        "snow_heap.png": snow_heap(),
        "snowman.png": snowman_shadow(to_height(single("snowman"), 320)),
        "black_ice.png": black_ice(),
        "snowball.png": to_height(outline(ball), 64),
        "snow_splat.png": to_height(outline(splat), 160),
        "ice_block.png": ice_block(),
    }
    masse = {}
    for name, im in imgs.items():
        made[name] = save(im, EXTRAS, name)
        masse[name] = {"breite": im.width, "hoehe": im.height}
        if name == "snowman.png":
            masse[name].update(snowman_masse(im))
            masse[name]["fuss_zeile"] = im.height - SNOWMAN_FOOT
    # die Masse sind nur fuer den Code (WinterArt.cs), sie gehoeren nicht ins Asset-Paket
    with open(os.path.join(HERE, "masse.json"), "w", encoding="utf-8") as f:
        json.dump(masse, f, indent=2)
    return made


# ---------------------------------------------------------------- Liste B

def motif_box(im):
    return im.getchannel("A").point(lambda v: 255 if v > 128 else 0).getbbox()


def old(name):
    return Image.open(os.path.join(ALT, name)).convert("RGBA")


def shadow():
    """Der Bodenschatten ist in allen alten Bildern derselbe; beim Vanillekipferl liegt er frei."""
    px = np.asarray(old("cookie_vanilla_crescent.png")).copy()
    px[:200] = 0
    return Image.fromarray(px, "RGBA")


def best_fit(im, box, angles=(0,), stretch=0.06):
    """Drehung, leichte Streckung und Massstab so waehlen, dass die Motivbox moeglichst auf der alten liegt."""
    W, H = box[2] - box[0], box[3] - box[1]
    best = None
    for ang in angles:
        rot = im if ang == 0 else im.rotate(ang, Image.BICUBIC, expand=True)
        b = motif_box(rot)
        rot = rot.crop(b)
        w, h = rot.size
        s = min(1 + stretch, max(1 / (1 + stretch), (W / H) / (w / h)))
        k = (W + H) / (w * s + h)
        score = abs(k * w * s - W) / 2 + abs(ang) * 0.04
        if best is None or score < best[0]:
            best = (score, rot, k * s, k)
    _, rot, kx, ky = best
    return rot, kx, ky


def place(im, box, angles=(0,), stretch=0.06):
    rot, kx, ky = best_fit(im, box, angles, stretch)
    small = rot.resize((round(rot.width * kx), round(rot.height * ky)), Image.LANCZOS)
    out = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    x = round((box[0] + box[2] - small.width) / 2)
    y = round((box[1] + box[3] - small.height) / 2)
    out.paste(small, (x, y))
    return clean(out)


def with_shadow(motif, under=None):
    out = shadow()
    if under is not None:
        out.alpha_composite(under)
    out.alpha_composite(motif)
    return out


def smoke():
    """Drei duenne Rauchfahnen ueber dem verbrannten Plaetzchen (wie im alten Bild, nur dort oben)."""
    s = 4
    layer = Image.new("L", (256 * s, 256 * s), 0)
    d = ImageDraw.Draw(layer)
    for x0, y0, y1, ph in ((92, 40, 12, 0.0), (128, 34, 3, 1.6), (163, 41, 14, 3.0)):
        pts = []
        for i in range(40):
            t = i / 39
            y = y0 + (y1 - y0) * t
            pts.append(((x0 + 6.5 * np.sin(t * 5.2 + ph)) * s, y * s))
        for i in range(39):
            t = i / 39
            d.line([pts[i], pts[i + 1]], fill=int(150 * (1 - t) ** 0.8), width=int((6 - 3 * t) * s))
    a = layer.resize((256, 256), Image.LANCZOS).filter(ImageFilter.GaussianBlur(1.4))
    out = Image.new("RGBA", (256, 256), (120, 116, 118, 0))
    out.putalpha(a)
    return out


def filled_boot(boot, filling):
    """Fuellung in die Oeffnung des leeren Stiefels setzen: sichtbar ist nur, was ueber dem vorderen Pelzrand liegt."""
    extra = 260
    canvas = Image.new("RGBA", (boot.width, boot.height + extra), (0, 0, 0, 0))
    canvas.paste(boot, (0, extra))
    px = np.asarray(canvas)
    b = motif_box(canvas)
    dark = (px[..., 3] > 200) & (px[..., :3].max(-1) < 95)
    dark[b[1] + int((b[3] - b[1]) * 0.35):] = False
    dark = ndimage.binary_opening(dark, structure=np.ones((13, 13), bool))
    lab, n = ndimage.label(dark)
    hole = lab == (1 + int(np.argmax(ndimage.sum(dark, lab, index=np.arange(1, n + 1)))))
    ys, xs = np.where(hole)
    x0, x1 = xs.min(), xs.max()
    rim = np.full(canvas.width, int((ys.min() + ys.max()) / 2))
    for x in range(x0, x1 + 1):
        col = np.where(hole[:, x])[0]
        if len(col):
            rim[x] = col.max() + 1
    box = old("boot_full.png")
    ob, oe = motif_box(box), motif_box(old("boot_empty.png"))
    _, _, ky = best_fit(boot, oe)
    want_top = b[1] - (oe[1] - ob[1] - 2) / ky
    fill = trim(filling)
    w = int((x1 - x0) * 1.16)
    h = int(rim.max() + 70 - want_top)
    fill = fill.resize((w, h), Image.LANCZOS)
    layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    layer.paste(fill, (int((x0 + x1 - w) / 2), int(want_top)))
    lp = np.asarray(layer).copy()
    yy = np.arange(canvas.height)[:, None]
    lp[..., 3] = np.where(yy < rim[None, :], lp[..., 3], 0)
    out = canvas.copy()
    out.alpha_composite(Image.fromarray(lp, "RGBA"))
    return canvas, out, extra


def liste_b():
    made = {}
    star1, crescent, man, spec = cells(keyed("cookies1"), 2, 2)
    linzer, heart, fir, coco = cells(keyed("cookies2"), 2, 2)
    domino, nut, checker, cane = cells(keyed("cookies3"), 2, 2)
    turn = tuple(range(-30, 31, 2))
    cookies = {
        "cookie_cinnamon_star.png": (single("cookie_star"), (0,), 0.08),
        "cookie_vanilla_crescent.png": (crescent, (0,), 0.06),
        "cookie_gingerbread_man.png": (man, (0,), 0.08),
        "cookie_speculoos.png": (spec, (0,), 0.08),
        "cookie_linzer_eye.png": (linzer, (0,), 0.06),
        "cookie_gingerbread_heart.png": (heart, (0,), 0.06),
        "cookie_fir_tree_cookie.png": (fir, (0,), 0.11),
        "cookie_coconut_macaroon.png": (coco, (0,), 0.06),
        "cookie_domino_cube.png": (domino, (0,), 0.06),
        "cookie_nut_corner.png": (nut, turn, 0.10),
        "cookie_checkerboard_cookie.png": (checker, (0,), 0.06),
        "cookie_candy_cane.png": (cane, turn, 0.10),
        "cookie_burnt_cookie.png": (single("cookie_burnt"), (0,), 0.06),
    }
    for name, (im, angles, stretch) in cookies.items():
        motif = place(im, motif_box(old(name)), angles, stretch)
        under = smoke() if name == "cookie_burnt_cookie.png" else None
        made[name] = save(with_shadow(motif, under), COOKIES, name)

    gift, rod = cells(keyed("boot_gift_rod"), 2, 1)
    made["boot_gift.png"] = save(with_shadow(place(gift, motif_box(old("boot_gift.png")), (0,), 0.08)), COOKIES, "boot_gift.png")
    made["boot_rod.png"] = save(with_shadow(place(twig_gaps(despill(rod)), motif_box(old("boot_rod.png")), turn, 0.12)), COOKIES, "boot_rod.png")

    boot = single("boot_empty")
    empty_c, full_c, extra = filled_boot(boot, single("boot_filling"))
    # beide Stiefel mit demselben Massstab und demselben Versatz, damit sie beim Umschalten nicht springen
    oe = motif_box(old("boot_empty.png"))
    eb = motif_box(empty_c)
    rot, kx, ky = best_fit(empty_c, oe)
    ox = (oe[0] + oe[2]) / 2 - (eb[0] + eb[2]) / 2 * kx
    oy = (oe[1] + oe[3]) / 2 - (eb[1] + eb[3]) / 2 * ky
    for name, src in (("boot_empty.png", empty_c), ("boot_full.png", full_c)):
        small = src.resize((round(src.width * kx), round(src.height * ky)), Image.LANCZOS)
        out = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
        out.paste(small, (round(ox), round(oy)), None)
        made[name] = save(with_shadow(clean(out)), COOKIES, name)

    sack = single("krampus_sack")
    made["krampus_sack.png"] = save(with_shadow(place(sack, motif_box(old("krampus_sack.png")), (0,), 0.11)), COOKIES, "krampus_sack.png")
    made["krampus_sack_icon.png"] = save(place(sack, motif_box(old("krampus_sack_icon.png")), (0,), 0.11), COOKIES, "krampus_sack_icon.png")
    return made


# ---------------------------------------------------------------- Kontaktblaetter und Messung

def blick_extras(made):
    cell, pad, cols = 300, 20, 2
    names = sorted(made)
    rows = (len(names) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell * 2, rows * (cell + pad)), (58, 58, 64))
    d = ImageDraw.Draw(sheet)
    for i, n in enumerate(names):
        x, y = (i % cols) * cell * 2, (i // cols) * (cell + pad)
        im = Image.open(made[n]).convert("RGBA")
        size = im.size
        im.thumbnail((cell - 12, cell - 12), Image.LANCZOS)
        for j, bg in enumerate(((128, 128, 128), (28, 28, 34))):
            d.rectangle([x + j * cell, y, x + j * cell + cell - 3, y + cell - 1], fill=bg)
            sheet.paste(im, (x + j * cell + (cell - im.width) // 2, y + (cell - im.height) // 2), im)
        d.text((x + 6, y + cell + 4), f"{n}  {size[0]} x {size[1]}", fill=(240, 240, 240))
    sheet.save(os.path.join(RAW, "blick_extras.png"), optimize=True)


def blick_cookies(made):
    cell, pad, cols = 176, 18, 4
    names = sorted(made)
    rows = (len(names) + cols - 1) // cols
    gap = 10
    pair = cell * 2 + gap
    sheet = Image.new("RGB", (cols * pair, rows * (cell + pad)), (48, 48, 54))
    d = ImageDraw.Draw(sheet)
    for i, n in enumerate(names):
        x, y = (i % cols) * pair, (i // cols) * (cell + pad)
        for j, im in enumerate((old(n), Image.open(made[n]).convert("RGBA"))):
            im = im.resize((cell, cell), Image.LANCZOS)
            d.rectangle([x + j * cell, y, x + j * cell + cell - 1, y + cell - 1], fill=(128, 128, 128) if j else (104, 104, 110))
            sheet.paste(im, (x + j * cell, y), im)
        d.text((x + 4, y + cell + 3), f"{n}  (alt | neu)", fill=(240, 240, 240))
    sheet.save(os.path.join(RAW, "blick_cookies.png"), optimize=True)


def messen(made):
    worst = 0
    print("Bounding-Boxen (Alpha > 128), alt -> neu, groesste Abweichung einer Kante:")
    for n in sorted(made):
        a, b = motif_box(old(n)), motif_box(Image.open(made[n]).convert("RGBA"))
        dev = max(abs(p - q) for p, q in zip(a, b))
        worst = max(worst, dev)
        print(f"  {n:32s} {str(a):22s} -> {str(b):22s} {dev:3d} px {'ok' if dev <= 12 else 'ZU GROSS'}")
    print(f"groesste Abweichung insgesamt: {worst} px")


if __name__ == "__main__":
    extras = liste_a()
    cookies = liste_b()
    blick_extras(extras)
    blick_cookies(cookies)
    messen(cookies)
    for n, p in sorted(extras.items()):
        print(f"{n}: {Image.open(p).size}")
