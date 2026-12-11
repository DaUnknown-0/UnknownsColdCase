# bilder_bauen.py - Rohbilder des Winter-Beschwoerungskreises (lokales Modell, Magenta-Grund) in fertige Spielbilder
# verwandeln: weissen Rand abschneiden, freistellen, zerlegen, verkleinern, Portraets zuschneiden, Kontaktblatt.
#
#   python bilder_bauen.py [rohordner] [zielordner]
#
# Standard: rohordner = TOR Mod/_rework/winter/roh/WS, zielordner = UnknownsColdCase/Resources/wmanor.
# Fehlende Rohbilder werden uebersprungen (die Mod malt dann einen Platzhalter).

import os
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
MOD = os.path.normpath(os.path.join(HERE, "..", ".."))
ROOT = os.path.normpath(os.path.join(MOD, ".."))
sys.path.insert(0, os.path.join(ROOT, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402
G = S.G

RAW = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "_rework", "winter", "roh", "WS")
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(MOD, "Resources", "wmanor")
TMP = os.path.join(RAW, "_tmp")

EDGE = 12           # das Modell malt oft einen hellen Rand von etwa 10 px
SHEET = ["summon_circle", "summon_candle_off", "summon_candle_on", "summon_book", "summon_frost", "summon_ice"]
SHEET_MAX = {"summon_circle": 640, "summon_candle_off": 200, "summon_candle_on": 220, "summon_book": 384,
             "summon_frost": 512, "summon_ice": 320}
BEINGS = {"krampus": "summon_krampus", "krampus_act": "summon_krampus_act",
          "perchta_fair": "summon_perchta_fair", "perchta_ugly": "summon_perchta_ugly",
          "wendigo": "summon_wendigo", "wendigo_act": "summon_wendigo_act",
          "julkatze": "summon_julkatze", "julkatze_act": "summon_julkatze_act"}
PORTRAITS = {"krampus": "krampus", "perchta_fair": "perchta", "wendigo": "wendigo", "julkatze_act": "julkatze"}
# Portraets, deren Kopf nicht oben in der Mitte sitzt: fester Ausschnitt (Anteile des freigestellten Bildes)
PORTRAIT_BOX = {"julkatze": (0.02, 0.04, 0.66, 0.6)}
# weisse Teile mit Magenta-Stich (Schneeflocken, Frostnebel): Zielfarbe fuer die Entmischung
UNSPILL = {"perchta_fair": (240, 246, 255), "wendigo_act": (232, 242, 255)}
BEING_MAX = 512
PORTRAIT = 256


def unedge(src):
    """Hellen Rand abschneiden und als Zwischenbild ablegen."""
    os.makedirs(TMP, exist_ok=True)
    im = Image.open(src).convert("RGB")
    im = im.crop((EDGE, EDGE, im.width - EDGE, im.height - EDGE))
    dst = os.path.join(TMP, os.path.basename(src))
    im.save(dst)
    return dst


def unspill(path, fg, bg, top=1.0):
    """Lichtschein und Puder, die das Modell mit dem Magenta-Grund gemischt und deckend gelassen hat, entmischen:
    Farbe c = a*fg + (1-a)*bg nach a aufloesen (nur Pixel mit Magenta-Stich, nur im oberen Anteil 'top' des Bildes)."""
    import numpy as np
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32)
    rgb, al = im[..., :3], im[..., 3] / 255.0
    f, b = np.array(fg, np.float32), np.array(bg, np.float32)
    tint = (rgb[..., 0] - rgb[..., 1] > 18) & (rgb[..., 2] - rgb[..., 1] > 8)
    rows = np.arange(im.shape[0])[:, None] < im.shape[0] * top
    m = tint & rows & (al > 0)
    a = np.clip(((rgb - b) @ (f - b)) / float((f - b) @ (f - b)), 0, 1)
    rgb[m] = f
    al[m] = al[m] * a[m]
    out = np.dstack([rgb, al * 255]).astype(np.uint8)
    Image.fromarray(out, "RGBA").save(path)
    print(f"{os.path.basename(path)}: {int(m.sum())} Pixel entmischt")


def border_color(path):
    import numpy as np
    a = np.asarray(Image.open(path).convert("RGB")).astype(np.float32)
    edge = np.concatenate([a[:6].reshape(-1, 3), a[-6:].reshape(-1, 3), a[:, :6].reshape(-1, 3), a[:, -6:].reshape(-1, 3)])
    return tuple(float(v) for v in np.median(edge, axis=0))


def shrink(path, limit):
    im = Image.open(path).convert("RGBA")
    k = min(1.0, limit / max(im.width, im.height))
    if k < 1.0:
        im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    im.save(path, optimize=True)
    return im


def portrait(src, dst, box=None):
    """Kopf und Schultern: oberer Teil des freigestellten Ganzkoerperbildes, quadratisch um die Masse des Kopfes."""
    im = Image.open(src).convert("RGBA")
    if box:
        x0, y0, x1, y1 = box
        side = int(min((x1 - x0) * im.width, (y1 - y0) * im.height))
        l, t = int(x0 * im.width), int(y0 * im.height)
        im.crop((l, t, l + side, t + side)).resize((PORTRAIT, PORTRAIT), Image.LANCZOS).save(dst, optimize=True)
        print(f"{os.path.basename(dst)} {PORTRAIT}x{PORTRAIT} (fester Ausschnitt)")
        return
    a = im.getchannel("A")
    top = a.crop((0, 0, im.width, max(1, int(im.height * 0.3))))
    cols = [sum(1 for y in range(0, top.height, 4) if top.getpixel((x, y)) > 40) for x in range(im.width)]
    tot = sum(cols) or 1
    cx = sum(x * c for x, c in enumerate(cols)) / tot
    side = min(im.width, int(im.height * 0.55))
    x0 = int(max(0, min(im.width - side, cx - side / 2)))
    sq = im.crop((x0, 0, x0 + side, side))
    sq = sq.resize((PORTRAIT, PORTRAIT), Image.LANCZOS)
    sq.save(dst, optimize=True)
    print(f"{os.path.basename(dst)} {PORTRAIT}x{PORTRAIT}")


def main():
    os.makedirs(OUT, exist_ok=True)
    made = []
    sheet = os.path.join(RAW, "sheet.png")
    if os.path.exists(sheet):
        flat = unedge(sheet)
        S.blatt(flat, 3, 2, OUT, SHEET)
        bg = border_color(flat)
        if os.path.exists(os.path.join(OUT, "summon_candle_on.png")):
            unspill(os.path.join(OUT, "summon_candle_on.png"), (255, 196, 90), bg, 0.42)
        if os.path.exists(os.path.join(OUT, "summon_frost.png")):
            unspill(os.path.join(OUT, "summon_frost.png"), (236, 246, 255), bg)
        for n in SHEET:
            p = os.path.join(OUT, n + ".png")
            if os.path.exists(p):
                shrink(p, SHEET_MAX[n])
                made.append(p)
    ring = os.path.join(RAW, "circle.png")                 # eigener Kreis in voller Aufloesung ersetzt die Blattzelle
    if os.path.exists(ring):
        dst = os.path.join(OUT, "summon_circle.png")
        S.einzeln(unedge(ring), dst)
        shrink(dst, 900)
        if dst not in made:
            made.append(dst)
    for raw, name in BEINGS.items():
        src = os.path.join(RAW, raw + ".png")
        if not os.path.exists(src):
            print(f"fehlt: {raw}.png")
            continue
        dst = os.path.join(OUT, name + ".png")
        flat = unedge(src)
        S.einzeln(flat, dst)
        if raw in UNSPILL:
            unspill(dst, UNSPILL[raw], border_color(flat))
        shrink(dst, BEING_MAX)
        made.append(dst)
        if raw in PORTRAITS:
            pd = os.path.join(OUT, f"summon_portrait_{PORTRAITS[raw]}.png")
            portrait(dst, pd, PORTRAIT_BOX.get(PORTRAITS[raw]))
            made.append(pd)
    if made:
        S.blick(os.path.join(RAW, "blick.png"), made)


if __name__ == "__main__":
    main()
