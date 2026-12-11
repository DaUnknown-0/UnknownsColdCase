# make_images.py - fertige Minispiel-Bilder der Glacier-Gruppe C (Auftrag GD: neun Hollowmere-Bausteine im Glacier-Kleid).
#
#   python make_images.py            alles: H3-Blatt zerlegen, Szenen, Kopien, Umfaerbungen, gezeichnete Teile, Kontaktblatt
#   python make_images.py pillow     nur Kopien, Umfaerbungen und gezeichnete Teile (ohne H3-Rohbilder)
#
# Rohbilder: _rework/winter/roh/GD/<name>.png (gen_raw.sh, Prompts in prompts/). Zwischenstufe roh/GD/rand/, roh/GD/cut/.
# Ziel: UnknownsColdCase/Resources/maps/glacier/task_glacier_<art>_<teil>.png (gleiche Masse wie die Hollowmere-Teile, damit
# Trefferflaechen und Drehpunkte stimmen).
# Glacier laedt Bilder nur aus seinem eigenen Paket; Hollowmere-Teile, die auch auf die Berghuette passen (Messgeraete, Griffe,
# Streichholz, Glaskanne, Eisblumen ...), werden deshalb als Kopie abgelegt. Umgefaerbt (Pillow, Masse und Lage bleiben):
# Sicherungskasten (Holz -> Stahl), Funkgeraet (Holz -> Signalorange), Stecktafel (Holz -> Stahl). Gezeichnet bzw.
# zusammengesetzt: Schneewall aus dem Schneehaufen (shovel_pile), Raumsymbole der Stecktafel aus vorhandenen Glacier-Bildern,
# Papierknaeuel (entfaerbt), Rezeptkarte ohne Stechpalme.

import colorsys
import os
import shutil
import sys

from PIL import Image, ImageEnhance, ImageFilter, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(TOR, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

RAW = os.path.join(TOR, "_rework", "winter", "roh", "GD")
CUT = os.path.join(RAW, "cut")
GL = os.path.join(TOR, "UnknownsColdCase", "Resources", "maps", "glacier")
WM = os.path.join(TOR, "UnknownsColdCase", "Resources", "wmanor")
INK = (38, 30, 28)


def gl(name):
    return os.path.join(GL, f"task_glacier_{name}.png")


def wm(name):
    return os.path.join(WM, f"task_wm_{name}.png")


# ------------------------------------------------------------------ Kopien aus Hollowmere (neutral genug fuer die Berghuette)

COPIES = {
    "pullstart": ["engine", "grip", "choke", "gauge", "lever", "dial", "needle"],
    "matchlight": ["box", "match", "flame"],
    "recipe": ["pot", "fill", "gloss", "trivet", "spoon", "ladle", "ing1", "ing2"],
    "warmup": ["frost"],
    "patchboard": ["jack", "plug", "card", "lever", "plate"],
    "darksearch": ["candle", "fuse", "fuse_sooty", "spare_tray", "lever", "plate"],
    "tuner": ["antenna", "ice", "knob"],
    "scope": ["ring", "comet", "sleigh", "knob"],
}


def copies():
    made = []
    for kind, parts in COPIES.items():
        for p in parts:
            shutil.copyfile(wm(f"{kind}_{p}"), gl(f"{kind}_{p}"))
            made.append(gl(f"{kind}_{p}"))
    print(f"{len(made)} Kopien")
    return made


# ------------------------------------------------------------------ Umfaerbungen

def recolor(src, dst, pick, paint):
    """Pixel, auf die pick(h, s, v) passt, bekommen paint(h, s, v) -> (r, g, b) (0..1); Alpha und alle anderen bleiben."""
    im = Image.open(src).convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if pick(h * 360, s, v):
                nr, ng, nb = paint(h * 360, s, v)
                px[x, y] = (round(nr * 255), round(ng * 255), round(nb * 255), a)
    im.save(dst)
    print(f"{os.path.basename(dst)} {im.width}x{im.height} (umgefaerbt)")
    return [dst]


def wood(h, s, v):
    # braunes Holz: orange-rote Toene, gesaettigt, nicht hell (Messing ist heller und gelber)
    return 8 <= h <= 38 and s > 0.28 and v < 0.72


def steel(h, s, v):
    # kuehles Stahlgrau, Helligkeit des Holzes etwas angehoben
    k = min(1.0, v * 1.25 + 0.06)
    return (k * 0.86, k * 0.92, k * 1.0)


def signal_orange(h, s, v):
    # Bergwacht-Orange; dunkle Stufen bleiben dunkel (Kontur und Schatten)
    r, g, b = colorsys.hsv_to_rgb(18 / 360, min(1.0, s * 0.9 + 0.25), min(1.0, v * 1.35 + 0.05))
    return (r, g, b)


def recolors():
    made = []
    made += recolor(wm("darksearch_box"), gl("darksearch_box"), wood, steel)
    made += recolor(wm("patchboard_board"), gl("patchboard_board"), wood, steel)
    made += recolor(wm("tuner_radio"), gl("tuner_radio"), wood, signal_orange)
    return made


# ------------------------------------------------------------------ gezeichnete und zusammengesetzte Teile

def snowbank():
    """Schneewall statt Kranz (430 x 115): Schneehaufen der Glacier (shovel_pile) ueberlappend nebeneinander."""
    pile = S.trim(Image.open(gl("shovel_pile")).convert("RGBA"))
    w, h = 430, 115
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    # (Mitte x, Hoehe) von hinten nach vorn; die vorderen decken die Fugen der hinteren
    spots = [(60, 92), (165, 100), (270, 96), (370, 92), (112, 108), (218, 112), (322, 110)]
    for cx, ph in spots:
        k = ph / pile.height
        p = pile.resize((round(pile.width * k * 1.25), ph), Image.LANCZOS)
        x = max(0, min(w - p.width, cx - p.width // 2))
        out.alpha_composite(p, (x, h - p.height))
    dst = gl("matchlight_wreath")
    out.save(dst)
    print(f"{os.path.basename(dst)} {w}x{h} (Schneewall)")
    return [dst]


# Stecktafel: Raumbild je Ziel aus vorhandenen Glacier-Bildern (56 x 56)
ICONS = {
    "Weapons": "siren_body",          # Snow Cannon Yard: Schneekanone (Trichter)
    "Shields": "resurface_rink",      # Ice Rink
    "LifeSupp": "snowprobe_flag",     # Avalanche Pad: Lawinenfahne
    "Nav": "skipass_card",            # Summit Station: Gipfel
    "Security": "swing_cabin",        # Lift Control: Gondel
    "Comms": "icon_snow",             # Weather Station
    "UpperEngine": "taproom_mug",     # Apres Bar
    "LowerEngine": "infusion_bucket", # Sauna
}


def icons():
    made = []
    for sys_name, src in ICONS.items():
        dst = gl(f"patchboard_icon_{sys_name}")
        S.passend(gl(src), dst, 56, 56, "mitte")
        made.append(dst)
    return made


def recipe_card():
    """Rezeptkarte ohne Stechpalmenzweig: die linke obere Ecke ist die gespiegelte rechte (die Karte ist symmetrisch)."""
    im = Image.open(wm("recipe_card")).convert("RGBA")
    w = im.width
    half = w // 2
    band = 70
    right = im.crop((w - half, 0, w, band)).transpose(Image.FLIP_LEFT_RIGHT)
    im.paste(right, (0, 0))
    dst = gl("recipe_card")
    im.save(dst)
    print(f"{os.path.basename(dst)} {im.width}x{im.height} (ohne Zweig)")
    return [dst]


def paper_ball():
    """Zerknuelltes Zeitungspapier: das Geschenkpapier-Knaeuel (Hollowmere item1) entfaerbt und aufgehellt."""
    im = Image.open(wm("sack_item1")).convert("RGBA")
    a = im.getchannel("A")
    g = ImageEnhance.Color(im.convert("RGB")).enhance(0.0)
    g = ImageEnhance.Brightness(g).enhance(1.55)
    g = ImageEnhance.Contrast(g).enhance(1.1)
    out = g.convert("RGBA")
    out.putalpha(a)
    # leicht warmes Papierweiss
    tint = Image.new("RGBA", out.size, (255, 246, 228, 255))
    out = Image.composite(Image.blend(out, tint, 0.12), out, a)
    out.putalpha(a)
    dst = gl("sack_item3")
    out.save(dst)
    print(f"{os.path.basename(dst)} {out.width}x{out.height} (Papier)")
    return [dst]


def skipass_item():
    dst = gl("sack_item4")
    S.passend(gl("skipass_card"), dst, 85, 75, "mitte")
    return [dst]


def torch():
    """Pistenfackel (80 x 125, gleiche Masse wie die Hollowmere-Kerze, Docht sitzt oben in der Mitte): Holzstiel mit
    Signalband, Blechmanschette, gewickelter Kopf. Gezeichnet, weil das H3-Motiv sich als orange Kerze las."""
    k = 4
    w, h = 80 * k, 125 * k
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    ink = INK + (255,)
    cx = w // 2
    # Stiel
    d.polygon([(cx - 26, 250), (cx + 26, 250), (cx + 20, h), (cx - 20, h)], fill=ink)
    d.polygon([(cx - 15, 250), (cx + 15, 250), (cx + 10, h), (cx - 10, h)], fill=(140, 92, 48, 255))
    d.polygon([(cx - 15, 250), (cx - 6, 250), (cx - 5, h), (cx - 10, h)], fill=(172, 120, 66, 255))
    d.rectangle((cx - 13, 352, cx + 13, 392), fill=(236, 120, 30, 255))
    d.line((cx - 14, 352, cx + 14, 352), fill=ink, width=6)
    d.line((cx - 13, 392, cx + 13, 392), fill=ink, width=6)
    # Kopf: Becherform, oben breiter
    top, bot = 34, 252
    d.polygon([(cx - 76, top), (cx + 76, top), (cx + 52, bot), (cx - 52, bot)], fill=ink)
    d.ellipse((cx - 76, top - 24, cx + 76, top + 24), fill=ink)
    body = [(cx - 65, top + 4), (cx + 65, top + 4), (cx + 42, bot - 8), (cx - 42, bot - 8)]
    d.polygon(body, fill=(205, 170, 118, 255))
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(body, fill=255)
    band = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    bd = ImageDraw.Draw(band)
    for i, y in enumerate(range(top - 20, bot + 60, 46)):
        bd.line((cx - 90, y + 44, cx + 90, y - 14), fill=(150, 112, 70, 255), width=13)
        bd.line((cx - 90, y + 56, cx + 90, y - 2), fill=INK + (150,), width=4)
    band.putalpha(Image.composite(band.getchannel("A"), Image.new("L", (w, h), 0), mask))
    im.alpha_composite(band)
    d = ImageDraw.Draw(im)
    d.polygon([(cx - 65, top + 4), (cx - 46, top + 4), (cx - 30, bot - 8), (cx - 42, bot - 8)], fill=(228, 198, 150, 120))
    # getraenkte Oberseite
    d.ellipse((cx - 66, top - 16, cx + 66, top + 18), fill=(74, 52, 40, 255))
    d.ellipse((cx - 44, top - 9, cx + 30, top + 8), fill=(104, 76, 56, 255))
    # Manschette
    d.rounded_rectangle((cx - 56, bot - 26, cx + 56, bot + 22), 12, fill=ink)
    d.rounded_rectangle((cx - 46, bot - 17, cx + 46, bot + 13), 7, fill=(146, 156, 168, 255))
    d.rectangle((cx - 46, bot - 17, cx - 24, bot - 8), fill=(198, 206, 214, 255))
    out = im.resize((80, 125), Image.LANCZOS)
    dst = gl("matchlight_candle")
    out.save(dst)
    print(f"{os.path.basename(dst)} 80x125 (Fackel, gezeichnet)")
    return [dst]


def pillow_parts():
    made = []
    made += torch()
    made += copies()
    made += recolors()
    made += snowbank()
    made += icons()
    made += recipe_card()
    made += paper_ball()
    made += skipass_item()
    return made


# ------------------------------------------------------------------ H3: Blatt und Szenen

SHEET = ("parts", 4, 2, ["torch", "syrup", "bagopen", "bagshut", "bin", "can", "bottle", "goggles"])
TARGETS = {
    "torch": [],  # das H3-Motiv las sich als Kerze; die Fackel zeichnet torch()
    "syrup": [(gl("recipe_ing0"), 55, 115, "unten")],
    "bagopen": [(gl("sack_open"), 210, 250, "unten")],
    "bagshut": [(gl("sack_closed"), 160, 190, "unten")],
    "bin": [(gl("sack_chute"), 180, 240, "unten")],
    "can": [(gl("sack_item0"), 85, 75, "mitte")],
    "bottle": [(gl("sack_item1"), 85, 75, "mitte")],
    "goggles": [(gl("sack_item2"), 85, 75, "mitte")],
}

# Rohbild -> (Zieldatei, Breite, Hoehe, Anteil oben/unten beim Zuschnitt (1 = untere Kante bleibt), Helligkeit, Rahmen)
SCENES = {
    "slope": ("matchlight_scene", 644, 400, 1.0, 0.9, True),
    "kitchen": ("recipe_scene", 644, 400, 1.0, 0.78, True),
    "rescue": ("warmup_scene", 936, 624, 0.5, 1.0, False),
}


def unrand(name):
    src = os.path.join(RAW, name + ".png")
    if not os.path.exists(src):
        print(f"FEHLT: {src}")
        return None
    im = Image.open(src).convert("RGB")
    m = 14
    os.makedirs(os.path.join(RAW, "rand"), exist_ok=True)
    dst = os.path.join(RAW, "rand", name + ".png")
    im.crop((m, m, im.width - m, im.height - m)).save(dst)
    return dst


def defringe(path):
    """Halbdurchsichtige Randpixel auf die Konturfarbe setzen (kein Magenta-Saum), danach 1 px Rand abtragen."""
    im = Image.open(path).convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if 0 < a < 250:
                px[x, y] = INK + (a,)
            elif a >= 250 and r > 150 and b > 150 and g < 110:       # Magenta-Rest im Inneren der Kante
                px[x, y] = INK + (a,)
    a = im.getchannel("A").filter(ImageFilter.MinFilter(3))
    im.putalpha(a)
    im.save(path)


def sheet():
    name, cols, rows, motifs = SHEET
    src = unrand(name)
    if src is None:
        return []
    out = os.path.join(CUT, name)
    os.makedirs(out, exist_ok=True)
    S.blatt(src, cols, rows, out, motifs)
    made = []
    for m, targets in TARGETS.items():
        p = os.path.join(out, m + ".png")
        if not os.path.exists(p):
            print(f"KEIN MOTIV: {m}")
            continue
        defringe(p)
        for dst, w, h, anchor in targets:
            S.passend(p, dst, w, h, anchor)
            made.append(dst)
    return made


def rounded_mask(w, h, r):
    m = Image.new("L", (w * 2, h * 2), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, w * 2 - 1, h * 2 - 1), r * 2, fill=255)
    return m.resize((w, h), Image.LANCZOS)


def scene(raw, dst, w, h, keep, bright, frame):
    src = os.path.join(RAW, raw + ".png")
    if not os.path.exists(src):
        print(f"FEHLT: {src}")
        return []
    im = Image.open(src).convert("RGB")
    m = 10
    im = im.crop((m, m, im.width - m, im.height - m))
    ch = round(im.width * h / w)
    if ch <= im.height:
        y0 = round((im.height - ch) * keep)
        im = im.crop((0, y0, im.width, y0 + ch))
    else:
        cw = round(im.height * w / h)
        x0 = (im.width - cw) // 2
        im = im.crop((x0, 0, x0 + cw, im.height))
    im = im.resize((w, h), Image.LANCZOS)
    if not frame:
        im.save(gl(dst), optimize=True)
        print(f"task_glacier_{dst}.png {w}x{h}")
        return [gl(dst)]
    # wie die anderen Glacier-Szenen: ruhiger als die Motive, abgerundet, dunkle Kontur
    im = ImageEnhance.Color(im).enhance(0.85)
    im = ImageEnhance.Contrast(im).enhance(0.9)
    im = ImageEnhance.Brightness(im).enhance(bright)
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(im, (0, 0), rounded_mask(w, h, 14))
    d = ImageDraw.Draw(out)
    d.rounded_rectangle((1, 1, w - 2, h - 2), 14, outline=INK + (255,), width=4)
    out.save(gl(dst), optimize=True)
    print(f"task_glacier_{dst}.png {w}x{h}")
    return [gl(dst)]


def scenes():
    made = []
    for raw, (dst, w, h, keep, bright, frame) in SCENES.items():
        made += scene(raw, dst, w, h, keep, bright, frame)
    return made


def main(args):
    made = pillow_parts()
    if "pillow" not in args:
        made += sheet()
        made += scenes()
    made = [p for p in made if os.path.exists(p)]
    S.blick(os.path.join(RAW, "kontakt_alle.png"), sorted(set(made)))
    print(f"{len(set(made))} Bilder, Kontaktblatt roh/GD/kontakt_alle.png")


if __name__ == "__main__":
    main(sys.argv[1:])
