# make_images.py - fertige Minispiel-Bilder der Glacier-Gruppe B aus den Rohbildern erzeugen.
#
#   python make_images.py            alle Blaetter zerlegen, einpassen, gezeichnete Teile bauen, Kontaktblatt
#   python make_images.py wood       nur dieses Blatt (und die gezeichneten Teile)
#
# Rohbilder: _rework/winter/roh/GB/<blatt>.png (gen_raw.sh, Prompts in prompts/). Zwischenstufe: roh/GB/rand/ (Rand ab),
# roh/GB/cut/<blatt>/<motiv>.png. Ziel: UnknownsColdCase/Resources/maps/glacier/task_glacier_<art>_<teil>.png.
# Massstab 100 px je Einheit; die Groessen entsprechen den Ersatzflaechen der Bausteine (UnknownsAtlas/src/AtlasGlacierB_*.cs).
# Selbst gezeichnet (Pillow, weil Lage und Masse genau stimmen muessen): Tresen (taproom_counter), Fels- und Erdkante
# (snowprobe_rock), Werkbank (skiwax_bench), Eisbahn (resurface_rink, Eisflaeche 580 x 360 px mit 90 px Eckradius).

import os
import random
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(TOR, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

RAW = os.path.join(TOR, "_rework", "winter", "roh", "GB")
CUT = os.path.join(RAW, "cut")
GL = os.path.join(TOR, "UnknownsColdCase", "Resources", "maps", "glacier")

INK = (38, 30, 28, 255)

# Blatt -> (Spalten, Zeilen, Motive in Lesereihenfolge); Spalten 0 = Einzelbild
SHEETS = {
    "sauna": (3, 2, ["bucket", "ladle", "stove", "bench", "towel", "cloud"]),
    "barstove": (3, 2, ["tower", "handle", "mug", "stove", "door", "basket"]),
    "wood": (4, 2, ["stump", "log", "half", "axe", "pile", "slog", "fire", "grip"]),
    "patrol": (4, 2, ["flag", "card", "board", "pointer", "bolt", "wax", "scraper", "machine"]),
    "ski": (0, 0, ["ski"]),
}


def gl(name):
    return os.path.join(GL, f"task_glacier_{name}.png")


# (Blatt, Motiv) -> [(Zieldatei, Breite, Hoehe, Anker)]
TARGETS = {
    ("sauna", "bucket"): [(gl("infusion_bucket"), 120, 100, "unten")],
    ("sauna", "ladle"): [(gl("infusion_ladle"), 160, 42, "mitte")],
    ("sauna", "stove"): [(gl("infusion_stove"), 210, 160, "unten")],
    ("sauna", "bench"): [(gl("infusion_bench"), 300, 120, "mitte")],
    ("sauna", "towel"): [(gl("infusion_towel"), 130, 95, "mitte")],
    ("sauna", "cloud"): [(gl("infusion_cloud"), 160, 100, "mitte")],
    ("barstove", "tower"): [(gl("taproom_tower"), 205, 280, "mitte")],
    ("barstove", "handle"): [(gl("taproom_handle"), 30, 95, "unten")],
    ("barstove", "mug"): [(gl("taproom_mug"), 115, 130, "mitte")],
    ("barstove", "stove"): [(gl("stoke_stove"), 270, 280, "unten")],
    ("barstove", "door"): [(gl("stoke_door"), 145, 115, "fuellen")],
    ("barstove", "basket"): [(gl("stoke_basket"), 160, 95, "unten")],
    ("wood", "stump"): [(gl("chop_stump"), 150, 125, "mitte")],
    ("wood", "log"): [(gl("chop_log"), 85, 105, "unten")],
    ("wood", "half"): [(gl("chop_half"), 42, 105, "unten")],
    ("wood", "axe"): [(gl("chop_axe"), 65, 120, "unten")],
    ("wood", "pile"): [(gl("chop_pile"), 160, 190, "unten")],
    ("wood", "slog"): [(gl("stoke_log"), 95, 36, "mitte")],
    ("wood", "fire"): [(gl("stoke_fire"), 120, 90, "unten")],
    ("wood", "grip"): [(gl("snowprobe_grip"), 60, 80, "unten")],
    ("patrol", "flag"): [(gl("snowprobe_flag"), 55, 100, "unten")],
    ("patrol", "card"): [(gl("snowprobe_card"), 130, 260, "mitte")],
    ("patrol", "board"): [(gl("riskboard_board"), 350, 290, "mitte")],
    ("patrol", "pointer"): [(gl("riskboard_pointer"), 42, 50, "mitte")],
    ("patrol", "bolt"): [(gl("riskboard_bolt"), 110, 36, "mitte")],
    ("patrol", "wax"): [(gl("skiwax_wax"), 70, 45, "mitte")],
    ("patrol", "scraper"): [(gl("skiwax_scraper"), 22, 85, "mitte")],
    ("patrol", "machine"): [(gl("resurface_machine"), 100, 62, "mitte")],
    ("ski", "ski"): [(gl("skiwax_ski"), 640, 75, "mitte")],
}


def unrand(sheet):
    """H3 malt oft einen weissen Rand von etwa 10 px um das Blatt; 14 px abschneiden (Zwischenstufe roh/GB/rand/)."""
    src = os.path.join(RAW, sheet + ".png")
    if not os.path.exists(src):
        print(f"FEHLT: {src}")
        return None
    im = Image.open(src).convert("RGB")
    m = 14
    os.makedirs(os.path.join(RAW, "rand"), exist_ok=True)
    dst = os.path.join(RAW, "rand", sheet + ".png")
    im.crop((m, m, im.width - m, im.height - m)).save(dst)
    return dst


def cut(sheet):
    cols, rows, names = SHEETS[sheet]
    src = unrand(sheet)
    if src is None:
        return False
    out = os.path.join(CUT, sheet)
    os.makedirs(out, exist_ok=True)
    if cols == 0:
        S.einzeln(src, os.path.join(out, names[0] + ".png"))
    else:
        S.blatt(src, cols, rows, out, names)
    return True


def place(sheet):
    made = []
    for (sh, name), targets in TARGETS.items():
        if sh != sheet:
            continue
        src = os.path.join(CUT, sheet, name + ".png")
        if not os.path.exists(src):
            print(f"KEIN MOTIV: {sheet}/{name}")
            continue
        for dst, w, h, anchor in targets:
            if anchor == "fuellen":
                # auf genau w x h strecken (Ofentuer: die Angel muss an der rechten Bildkante sitzen)
                S.trim(Image.open(src).convert("RGBA")).resize((w, h), Image.LANCZOS).save(dst)
            else:
                S.passend(src, dst, w, h, anchor)
            made.append(dst)
    return made


# ---- selbst gezeichnete Teile (doppelt gross zeichnen, dann verkleinern: glatte Kanten)

def _canvas(w, h, k=2):
    im = Image.new("RGBA", (w * k, h * k), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im), k


def _down(im, w, h):
    return im.resize((w, h), Image.LANCZOS)


def counter():
    w, h = 660, 45
    im, d, k = _canvas(w, h)
    o = 4 * k
    d.rounded_rectangle((o // 2, o // 2, w * k - o // 2, h * k - o // 2), radius=8 * k, fill=(158, 101, 58, 255), outline=INK, width=o)
    d.rectangle((o, int(h * k * 0.62), w * k - o, h * k - o), fill=(118, 72, 40, 255))
    rnd = random.Random(3)
    for _ in range(9):
        x = rnd.randint(30, w - 90) * k
        y = rnd.randint(9, 22) * k
        d.line((x, y, x + rnd.randint(40, 120) * k, y), fill=(122, 76, 42, 255), width=2 * k)
    d.line((o, int(h * k * 0.62), w * k - o, int(h * k * 0.62)), fill=INK, width=2 * k)
    _down(im, w, h).save(gl("taproom_counter"))
    return gl("taproom_counter")


def rock():
    w, h = 380, 50
    im, d, k = _canvas(w, h)
    top = int(h * 0.15) * k
    rnd = random.Random(5)
    pts = [(0, top)]
    x = 0
    while x < w * k:
        x = min(w * k, x + rnd.randint(14, 30) * k)
        pts.append((x, top + rnd.randint(-3, 3) * k))
    poly = pts + [(w * k, h * k), (0, h * k)]
    d.polygon(poly, fill=(104, 92, 86, 255))
    for _ in range(14):
        cx, cy = rnd.randint(10, w - 10) * k, rnd.randint(14, 44) * k
        r = rnd.randint(4, 9) * k
        d.ellipse((cx - r, cy - r * 0.7, cx + r, cy + r * 0.7), fill=(80, 70, 66, 255), outline=INK, width=2 * k)
    d.line(pts, fill=INK, width=4 * k)
    _down(im, w, h).save(gl("snowprobe_rock"))
    return gl("snowprobe_rock")


def bench():
    w, h = 680, 240
    im, d, k = _canvas(w, h)
    o = 4 * k
    planks = 3
    ph = (h - 20) * k // planks
    for i in range(planks):
        y0 = 10 * k + i * ph
        col = (176, 124, 78, 255) if i % 2 == 0 else (166, 115, 71, 255)
        d.rounded_rectangle((6 * k, y0, w * k - 6 * k, y0 + ph), radius=10 * k, fill=col, outline=INK, width=o)
        d.rectangle((6 * k + o, y0 + ph - 12 * k, w * k - 6 * k - o, y0 + ph - o), fill=(140, 96, 58, 255))
    # zwei Skihalter (Schraubstoecke) unter dem Ski
    for cx in (0.27, 0.73):
        x = int(w * cx) * k
        d.rounded_rectangle((x - 34 * k, 70 * k, x + 34 * k, 170 * k), radius=8 * k, fill=(84, 88, 98, 255), outline=INK, width=o)
        d.rectangle((x - 30 * k, 140 * k, x + 30 * k, 166 * k), fill=(62, 65, 74, 255))
    _down(im, w, h).save(gl("skiwax_bench"))
    return gl("skiwax_bench")


def rink():
    w, h = 630, 405
    iw, ih, rad = 580, 360, 90
    im, d, k = _canvas(w, h)
    o = 5 * k
    # Bande: weisser Rand mit blauer Oberkante
    d.rounded_rectangle((o, o, w * k - o, h * k - o), radius=(rad + 25) * k, fill=(240, 244, 248, 255), outline=INK, width=o)
    d.rounded_rectangle((o + 6 * k, o + 6 * k, w * k - o - 6 * k, h * k - o - 6 * k), radius=(rad + 19) * k,
                        outline=(60, 120, 200, 255), width=6 * k)
    x0, y0 = (w - iw) // 2 * k, (h - ih) // 2 * k
    box = (x0, y0, x0 + iw * k, y0 + ih * k)
    # glattes Eis mit hellen Glanzstreifen
    ice = Image.new("RGBA", im.size, (0, 0, 0, 0))
    di = ImageDraw.Draw(ice)
    di.rounded_rectangle(box, radius=rad * k, fill=(196, 230, 250, 255))
    sheen = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ds = ImageDraw.Draw(sheen)
    for sx in (90, 150, 330, 370, 470):
        ds.polygon([(sx * k, y0), ((sx + 26) * k, y0), ((sx - 80) * k, y0 + ih * k), ((sx - 106) * k, y0 + ih * k)], fill=(255, 255, 255, 70))
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius=rad * k, fill=255)
    ice.alpha_composite(Image.composite(sheen, Image.new("RGBA", im.size, (0, 0, 0, 0)), mask))
    di = ImageDraw.Draw(ice)
    cx, cy = w * k // 2, h * k // 2
    di.line((cx, y0, cx, y0 + ih * k), fill=(220, 70, 70, 200), width=4 * k)
    di.ellipse((cx - 50 * k, cy - 50 * k, cx + 50 * k, cy + 50 * k), outline=(70, 120, 210, 200), width=3 * k)
    for bx in (0.3, 0.7):
        x = int(w * bx) * k
        di.line((x, y0, x, y0 + ih * k), fill=(70, 120, 210, 170), width=3 * k)
    di.rounded_rectangle(box, radius=rad * k, outline=INK, width=4 * k)
    im.alpha_composite(ice)
    _down(im, w, h).save(gl("resurface_rink"))
    return gl("resurface_rink")


DRAWN = [counter, rock, bench, rink]


def main(argv):
    sheets = argv or list(SHEETS)
    made = []
    for sh in sheets:
        if sh not in SHEETS:
            print(f"unbekanntes Blatt: {sh}")
            continue
        if cut(sh):
            made += place(sh)
    for f in DRAWN:
        made.append(f())
    # Feinschliff 11.12. (GF): ersetzt Tresen, Fels, Werkbank und Messkarte, dazu Szenen, Fuellbilder und Saeume
    sys.path.insert(0, os.path.join(HERE, "..", "glacier_tasks_a", "gf"))
    import gf_bilder  # noqa: E402
    made += gf_bilder.run("b", fresh=True)
    for m in made:
        print("geschrieben:", os.path.relpath(m, TOR))
    # Kontaktblatt aller Bilder dieser Gruppe
    arts = ("infusion", "taproom", "chop", "stoke", "snowprobe", "riskboard", "skiwax", "resurface")
    files = sorted(os.path.join(GL, f) for f in os.listdir(GL) if any(f.startswith(f"task_glacier_{a}_") for a in arts))
    S.blick(os.path.join(RAW, "kontakt_alle.png"), files)
    print("Kontaktblatt:", os.path.relpath(os.path.join(RAW, "kontakt_alle.png"), TOR))


if __name__ == "__main__":
    main(sys.argv[1:])
