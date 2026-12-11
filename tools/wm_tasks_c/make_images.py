# make_images.py - fertige Minispiel-Bilder der Gruppe C (Hollowmere Winter) aus den Rohbildern erzeugen.
#
#   python make_images.py            alle Blaetter zerlegen, einpassen, nach Resources schreiben, Kontaktblatt bauen
#   python make_images.py recipe     nur dieses Blatt
#
# Rohbilder: _rework/winter/roh/MC/<blatt>.png (gen_raw.sh, Prompts in prompts/). Zwischenstufe: roh/MC/cut/<blatt>/<motiv>.png.
# Ziel: UnknownsColdCase/Resources/wmanor/task_wm_<art>_<teil>.png, fuer "stickroast" Resources/maps/glacier/
# task_glacier_stickroast_<teil>.png. Massstab 100 px je Einheit; die Groessen entsprechen den Ersatzflaechen der Bausteine
# (UnknownsAtlas/src/AtlasManorC_*.cs). Eisblumen fuer "warmup" zeichnet dieses Skript selbst (kein Modell).
#
# Feinschliff 11.12. (MF): Rohbilder in _rework/winter/roh/MF/ (gen_raw.sh mf). Dazu kommen Szenenbilder je Minispiel
# (task_wm_<art>_scene.png, 644 x 400, im Tafelrahmen), Fuellbilder aus der Innenform der Gefaesse (task_wm_<art>_fill.png,
# gleiche Leinwand wie das Gefaess, weiss, der Baustein toent und schneidet sie), mit Pillow gezeichnete Teile, die genau
# sitzen muessen (Schachtel mit Reibflaeche, Skala des Drehzahlmessers, Nadel, Sichtfenster, Klemmbrett, Bon), und eine
# Saumreinigung fuer alle freigestellten Motive (dunkler Rand statt Magenta-Schimmer).
#   python make_images.py mf          nur die MF-Teile (Szenen, Fuellungen, gezeichnete Teile, Saeume)

import math
import os
import random
import shutil
import sys

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(TOR, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

RAW = os.path.join(TOR, "_rework", "winter", "roh", "MC")
CUT = os.path.join(RAW, "cut")
WM = os.path.join(TOR, "UnknownsColdCase", "Resources", "wmanor")
GL = os.path.join(TOR, "UnknownsColdCase", "Resources", "maps", "glacier")

# Blatt -> (Spalten, Zeilen, Motive in Lesereihenfolge)
SHEETS = {
    "candles": (4, 2, ["wreath", "candle", "box", "match", "flame", "sr_fire", "sr_stick", "sr_mallow"]),
    "recipe": (4, 2, ["pot", "card", "ing0", "ing1", "ing2", "ladle", "spoon", "-"]),
    "fuel": (3, 2, ["pump", "handle", "can", "ice", "generator", "funnel"]),
    "measure": (3, 2, ["tap", "can", "pot", "plant0", "plant1", "plant2"]),
    "snap": (3, 2, ["stem", "head_open", "head_shut", "tongs", "meat", "plate"]),
    "chestnuts": (3, 2, ["fire", "pan", "raw", "open", "burnt", "bowl"]),
    "pullstart": (3, 2, ["engine", "grip", "choke", "gauge", "lever", "-"]),
    "orders": (4, 2, ["dispenser", "lever", "cup", "top0", "top1", "top2", "slip", "tray"]),
}

# (Blatt, Motiv) -> [(Zieldatei, Breite, Hoehe, Anker)]
def wm(name):
    return os.path.join(WM, f"task_wm_{name}.png")


def gl(name):
    return os.path.join(GL, f"task_glacier_stickroast_{name}.png")


TARGETS = {
    ("recipe", "pot"): [(wm("recipe_pot"), 210, 220, "mitte")],
    ("recipe", "card"): [(wm("recipe_card"), 155, 270, "mitte")],
    ("recipe", "ing0"): [(wm("recipe_ing0"), 55, 115, "unten")],
    ("recipe", "ing1"): [(wm("recipe_ing1"), 55, 115, "unten")],
    ("recipe", "ing2"): [(wm("recipe_ing2"), 55, 115, "unten")],
    ("recipe", "ladle"): [(wm("recipe_ladle"), 45, 155, "unten")],
    ("recipe", "spoon"): [(wm("recipe_spoon"), 200, 50, "mitte")],
    ("fuel", "pump"): [(wm("handpump_pump"), 130, 200, "unten")],
    ("fuel", "handle"): [(wm("handpump_handle"), 110, 170, "mitte")],
    ("fuel", "can"): [(wm("handpump_can"), 150, 160, "mitte"), (wm("funnel_can"), 130, 145, "mitte")],
    ("fuel", "ice"): [(wm("handpump_ice"), 100, 45, "mitte")],
    ("fuel", "generator"): [(wm("funnel_generator"), 200, 155, "mitte")],
    ("fuel", "funnel"): [(wm("funnel_funnel"), 75, 60, "mitte")],
    ("measure", "tap"): [(wm("measure_tap"), 90, 75, "mitte")],
    ("measure", "can"): [(wm("measure_can"), 120, 85, "mitte")],
    ("measure", "pot"): [(wm("measure_pot"), 120, 100, "mitte")],
    ("measure", "plant0"): [(wm("measure_plant0"), 95, 135, "unten")],
    ("measure", "plant1"): [(wm("measure_plant1"), 95, 135, "unten")],
    ("measure", "plant2"): [(wm("measure_plant2"), 95, 135, "unten")],
    ("snap", "stem"): [(wm("snap_stem"), 130, 190, "unten")],
    ("snap", "head_open"): [(wm("snap_head_open"), 160, 150, "mitte")],
    ("snap", "head_shut"): [(wm("snap_head_shut"), 160, 110, "mitte")],
    ("snap", "tongs"): [(wm("snap_tongs"), 150, 40, "mitte")],
    ("snap", "meat"): [(wm("snap_meat"), 55, 38, "mitte")],
    ("snap", "plate"): [(wm("snap_plate"), 150, 55, "mitte")],
    ("chestnuts", "fire"): [(wm("chestnuts_fire"), 240, 110, "unten")],
    ("chestnuts", "pan"): [(wm("chestnuts_pan"), 440, 160, "mitte")],
    ("chestnuts", "raw"): [(wm("chestnuts_raw"), 55, 50, "mitte")],
    ("chestnuts", "open"): [(wm("chestnuts_open"), 55, 50, "mitte")],
    ("chestnuts", "burnt"): [(wm("chestnuts_burnt"), 55, 50, "mitte")],
    ("chestnuts", "bowl"): [(wm("chestnuts_bowl"), 130, 65, "unten")],
    ("pullstart", "engine"): [(wm("pullstart_engine"), 220, 180, "mitte")],
    ("pullstart", "grip"): [(wm("pullstart_grip"), 60, 60, "mitte")],
    ("pullstart", "choke"): [(wm("pullstart_choke"), 42, 42, "mitte")],
    ("pullstart", "gauge"): [(wm("pullstart_gauge"), 170, 170, "mitte")],
    ("pullstart", "lever"): [(wm("pullstart_lever"), 45, 48, "mitte")],
    ("orders", "dispenser"): [(wm("orders_dispenser"), 150, 165, "unten")],
    ("orders", "lever"): [(wm("orders_lever"), 36, 52, "mitte")],
    ("orders", "cup"): [(wm("orders_cup"), 62, 76, "mitte")],
    ("orders", "top0"): [(wm("orders_top0"), 52, 58, "mitte")],
    ("orders", "top1"): [(wm("orders_top1"), 52, 58, "mitte")],
    ("orders", "top2"): [(wm("orders_top2"), 52, 58, "mitte")],
    ("orders", "slip"): [(wm("orders_slip"), 145, 260, "mitte")],
    ("orders", "tray"): [(wm("orders_tray"), 185, 45, "mitte")],
    ("candles", "wreath"): [(wm("matchlight_wreath"), 430, 115, "mitte")],
    ("candles", "candle"): [(wm("matchlight_candle"), 80, 125, "unten")],
    ("candles", "box"): [(wm("matchlight_box"), 140, 80, "mitte")],
    ("candles", "match"): [(wm("matchlight_match"), 90, 16, "mitte")],
    ("candles", "flame"): [(wm("matchlight_flame"), 24, 42, "unten"), (gl("flame"), 60, 80, "unten")],
    ("candles", "sr_fire"): [(gl("fire"), 200, 130, "unten")],
    ("candles", "sr_stick"): [(gl("stick"), 320, 18, "mitte")],
}


def cut(sheet):
    cols, rows, names = SHEETS[sheet]
    src = os.path.join(RAW, sheet + ".png")
    if not os.path.exists(src):
        print(f"FEHLT: {src}")
        return False
    # H3 malt hier oft einen weissen Rand von etwa 10 px um das Blatt; dann haelt die Freistellung Weiss fuer den
    # Hintergrund und findet keine Zellen. Deshalb vorher 14 px Rand abschneiden (Zwischenstufe roh/MC/rand/).
    im = Image.open(src).convert("RGB")
    m = 14
    os.makedirs(os.path.join(RAW, "rand"), exist_ok=True)
    src = os.path.join(RAW, "rand", sheet + ".png")
    im.crop((m, m, im.width - m, im.height - m)).save(src)
    S.blatt(src, cols, rows, os.path.join(CUT, sheet), names)
    return True


def place(sheet):
    made = []
    for (sh, name), outs in TARGETS.items():
        if sh != sheet:
            continue
        src = os.path.join(CUT, sh, name + ".png")
        if not os.path.exists(src):
            print(f"FEHLT: {src}")
            continue
        for dst, w, h, anchor in outs:
            S.passend(src, dst, w, h, anchor)
            made.append(dst)
    if sheet == "candles":
        made += mallow_halves()
    return made


def mallow_halves():
    """Marshmallow in obere und untere Haelfte teilen (der Baustein toent beide Seiten einzeln)."""
    src = os.path.join(CUT, "candles", "sr_mallow.png")
    if not os.path.exists(src):
        return []
    tmp = os.path.join(CUT, "candles", "sr_mallow_fit.png")
    S.passend(src, tmp, 70, 72, "mitte")
    im = Image.open(tmp).convert("RGBA")
    # aufhellen: der Baustein toent (multipliziert), das Motiv muss also fast weiss sein
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a:
                lum = (r + g + b) / 3
                v = int(min(255, 70 + lum * 0.8))
                px[x, y] = (v, v, v, a)
    top = im.crop((0, 0, 70, 36))
    bottom = im.crop((0, 36, 70, 72))
    top.save(gl("top"))
    bottom.save(gl("bottom"))
    return [gl("top"), gl("bottom")]


def frost():
    """Eisblumen: verzweigte helle Ranken aus den Ecken und Raendern, Mitte frei genug fuer den Blick."""
    w, h = 900, 640
    rnd = random.Random(12)
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    def branch(x, y, ang, length, width, depth):
        if depth <= 0 or length < 6:
            return
        x2, y2 = x + math.cos(ang) * length, y + math.sin(ang) * length
        d.line([(x, y), (x2, y2)], fill=(235, 248, 255, 225), width=max(1, int(width)))
        for side in (-1, 1):
            if rnd.random() < 0.85:
                branch(x + (x2 - x) * 0.55, y + (y2 - y) * 0.55, ang + side * rnd.uniform(0.6, 1.0), length * 0.5, width * 0.7, depth - 1)
        branch(x2, y2, ang + rnd.uniform(-0.25, 0.25), length * 0.72, width * 0.8, depth - 1)

    for _ in range(26):
        edge = rnd.randrange(4)
        if edge == 0:
            x, y, a = rnd.uniform(0, w), 0, math.pi / 2
        elif edge == 1:
            x, y, a = rnd.uniform(0, w), h, -math.pi / 2
        elif edge == 2:
            x, y, a = 0, rnd.uniform(0, h), 0.0
        else:
            x, y, a = w, rnd.uniform(0, h), math.pi
        branch(x, y, a + rnd.uniform(-0.6, 0.6), rnd.uniform(90, 170), 7, 6)
    # zarter Reif ueber allem, zum Rand hin dichter
    haze = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    hp = haze.load()
    for y in range(h):
        for x in range(w):
            ex = min(x, w - 1 - x) / (w / 2)
            ey = min(y, h - 1 - y) / (h / 2)
            e = min(ex, ey)
            hp[x, y] = (225, 240, 255, int(150 * (1 - e) ** 1.6 + 25))
    out = Image.alpha_composite(haze, im.filter(ImageFilter.GaussianBlur(0.6)))
    dst = wm("warmup_frost")
    out.save(dst)
    print(f"{os.path.basename(dst)} {w}x{h}")
    return [dst]


def scene():
    src = os.path.join(RAW, "warmup_scene.png")
    if not os.path.exists(src):
        print(f"FEHLT: {src}")
        return []
    im = Image.open(src).convert("RGB")
    im = im.resize((936, 624), Image.LANCZOS)
    dst = wm("warmup_scene")
    im.save(dst, optimize=True)
    print(f"{os.path.basename(dst)} 936x624")
    return [dst]


def main(args):
    sheets = [a for a in args if a in SHEETS]
    extra = [a for a in args if a not in SHEETS]
    if not args:
        sheets, extra = list(SHEETS), ["frost", "scene", "mf"]
    made = []
    for sh in sheets:
        if cut(sh):
            made += place(sh)
    if "frost" in extra:
        made += frost()
    if "scene" in extra:
        made += scene()
    if "mf" in extra:
        import make_images_mf as MF
        made += MF.run(made)
    if made:
        S.blick(os.path.join(RAW, "kontakt_" + ("alle" if not args else "_".join(args)) + ".png"), made)


if __name__ == "__main__":
    main(sys.argv[1:])
