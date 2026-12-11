# bau_bilder.py - aus den Rohbildern der Glacier-Gruppe A (MiniMax H3, _rework/winter/roh/GA) alle fertigen Minispiel-Bilder
# UnknownsColdCase/Resources/maps/glacier/task_glacier_<art>_<teil>.png erzeugen. Fehlende Rohbilder werden uebersprungen.
#   python bau_bilder.py            alles neu schneiden
#   python bau_bilder.py blick      zusaetzlich Kontaktblaetter je Art nach _rework/winter/roh/GA/blick_<art>.png
# Massstab 100 px je Einheit; die Groessen stehen bei jedem Motiv und entsprechen dem, was der Baustein erwartet
# (Kopfkommentar der Datei UnknownsAtlas/src/AtlasGlacierA_<Art>.cs).
# H3 malt um ein Blatt oft einen weissen Rand von etwa 10 px: der wird vor dem Zerlegen abgeschnitten.

import os
import sys
import tempfile

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
ROH = os.path.join(TOR, "_rework", "winter", "roh", "GA")
OUT = os.path.join(TOR, "UnknownsColdCase", "Resources", "maps", "glacier")
sys.path.insert(0, os.path.join(TOR, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

G = S.G
made = {}
RAND = 14


def fit(im, w, h, anchor="mitte"):
    """Freigestelltes Motiv seitenrichtig in eine Leinwand w x h (transparenter Rand)."""
    im = S.trim(im.convert("RGBA"))
    k = min(w / im.width, h / im.height)
    im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    y = h - im.height if anchor == "unten" else (h - im.height) // 2
    out.alpha_composite(im, ((w - im.width) // 2, y))
    return out


def save(kind, part, im):
    name = f"task_glacier_{kind}_{part}.png"
    im.save(os.path.join(OUT, name))
    made.setdefault(kind, []).append(os.path.join(OUT, name))
    print(f"{name} {im.width}x{im.height}")


def sheet(raw, cols, rows):
    p = os.path.join(ROH, raw + ".png")
    if not os.path.exists(p):
        print(f"fehlt: {raw}.png")
        return None
    im = Image.open(p).convert("RGB")
    im = im.crop((RAND, RAND, im.width - RAND, im.height - RAND))
    fd, tmp = tempfile.mkstemp(suffix=".png")
    os.close(fd)
    try:
        im.save(tmp)
        cells = G.cut_local(tmp, cols, rows)
    finally:
        os.remove(tmp)
    for i, c in enumerate(cells):
        if c is None:
            print(f"LEER: {raw} Zelle {i + 1}")
    return cells


def scene(raw):
    p = os.path.join(ROH, raw + ".png")
    if not os.path.exists(p):
        print(f"fehlt: {raw}.png")
        return None
    im = Image.open(p).convert("RGBA")
    return im.crop((RAND, RAND, im.width - RAND, im.height - RAND))


def cover(im, w, h):
    """Szene auf w x h zuschneiden (fuellend, mittig)."""
    k = max(w / im.width, h / im.height)
    im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    x, y = (im.width - w) // 2, (im.height - h) // 2
    return im.crop((x, y, x + w, y + h))


def rounded(im, r, border=(40, 30, 24, 255), bw=4):
    """Szene mit runden Ecken und dunklem Rand (Stil der Tafeln)."""
    m = Image.new("L", im.size, 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, im.width - 1, im.height - 1], r, fill=255)
    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    out.paste(im, (0, 0), m)
    ImageDraw.Draw(out).rounded_rectangle([0, 0, im.width - 1, im.height - 1], r, outline=border, width=bw)
    return out


def flat_bottom(im, keep=0.8, line=(40, 52, 70, 255), lw=3):
    """Haufen mit flacher Unterkante: unten abschneiden und die Schnittkante dunkel nachziehen (liegt auf dem Gitter)."""
    im = S.trim(im.convert("RGBA"))
    h = round(im.height * keep)
    im = im.crop((0, 0, im.width, h))
    px = im.load()
    for x in range(im.width):
        if px[x, h - 1][3] > 40:
            for y in range(h - lw, h):
                px[x, y] = line
    return im


def square_low(im):
    """Rad mit Griff oben: unten so viel Leerraum anfuegen, dass die Bildmitte auf der Radmitte liegt (es dreht sich darum)."""
    im = S.trim(im.convert("RGBA"))
    if im.height <= im.width:
        return im
    out = Image.new("RGBA", (im.width, im.height + (im.height - im.width)), (0, 0, 0, 0))
    out.alpha_composite(im, (0, 0))
    return out


def ok(c, i):
    return c is not None and i < len(c) and c[i] is not None


# ---------------------------------------------------------------- skipass, cablebrake
c = sheet("turnstile", 4, 2)
if c:
    for i, (kind, part, w, h, a) in enumerate([
            ("skipass", "reader", 160, 130, "mitte"), ("skipass", "card", 120, 80, "mitte"),
            ("skipass", "post", 120, 170, "unten"), ("skipass", "arm", 185, 32, "mitte"),
            ("cablebrake", "caliper", 140, 100, "mitte"), ("cablebrake", "open", 140, 100, "mitte"),
            ("cablebrake", "lever", 42, 168, "unten"), ("cablebrake", "base", 150, 90, "unten")]):
        if ok(c, i):
            save(kind, part, fit(c[i], w, h, a))

# ---------------------------------------------------------------- geartrain, swing, snowcannon (Teile)
c = sheet("lift", 4, 2)
if c:
    for i, (kind, part, w, h, a) in enumerate([
            ("geartrain", "gear0", 156, 156, "mitte"), ("geartrain", "gear1", 110, 110, "mitte"),
            ("geartrain", "gear2", 72, 72, "mitte"), ("geartrain", "button", 80, 80, "mitte"),
            ("geartrain", "pulley", 90, 90, "mitte"), ("swing", "cabin", 150, 140, "mitte"),
            ("snowcannon", "base", 130, 100, "unten"), ("snowcannon", "barrel", 130, 50, "mitte")]):
        if ok(c, i):
            save(kind, part, fit(c[i], w, h, a))

# ---------------------------------------------------------------- shovel, thaw
c = sheet("grate", 3, 2)
if c:
    for i, (kind, part, w, h, a) in enumerate([
            ("shovel", "grate", 0, 0, "strecken"), ("shovel", "pile", 130, 95, "unten"),
            ("shovel", "shovel", 150, 150, "mitte"), ("thaw", "box", 380, 300, "mitte"),
            ("thaw", "switch", 36, 80, "unten"), ("thaw", "gun", 140, 90, "mitte")]):
        if not ok(c, i):
            continue
        if a == "strecken":
            # das Gitter kommt quadratisch; Gitterstaebe vertragen das Strecken auf die Breite des Bausteins
            save(kind, part, S.trim(c[i]).resize((440, 260), Image.LANCZOS))
        elif part == "pile":
            save(kind, part, fit(flat_bottom(c[i]), w, h, a))
        else:
            save(kind, part, fit(c[i], w, h, a))

# ---------------------------------------------------------------- brakewheel, siren, windgauge
c = sheet("weather", 4, 2)
if c:
    c = list(c)
    if ok(c, 0):
        c[0] = square_low(c[0])
    for i, (kind, part, w, h, a) in enumerate([
            ("brakewheel", "wheel", 260, 260, "mitte"), ("brakewheel", "gauge", 180, 180, "mitte"),
            ("siren", "body", 240, 180, "mitte"), ("siren", "crank", 130, 48, "mitte"),
            ("siren", "lever", 70, 170, "unten"), ("windgauge", "cup", 70, 70, "mitte"),
            ("windgauge", "hub", 60, 60, "mitte"), ("windgauge", "vane", 180, 60, "mitte")]):
        if ok(c, i):
            save(kind, part, fit(c[i], w, h, a))

# ---------------------------------------------------------------- Eis, Schnee, Dampf
c = sheet("ice", 3, 2)
if c:
    for i, (kind, part, w, h, a) in enumerate([
            ("windgauge", "ice", 95, 95, "mitte"), ("windgauge", "crack", 95, 95, "mitte"),
            ("shovel", "steam", 80, 80, "mitte"), ("snowcannon", "snow", 110, 60, "mitte"),
            ("snowcannon", "patch", 100, 55, "mitte"), ("windgauge", "mast", 120, 120, "mitte")]):
        if ok(c, i):
            save(kind, part, fit(c[i], w, h, a))

# ---------------------------------------------------------------- Szenen
im = scene("sky")
if im:
    save("swing", "sky", rounded(cover(im, 640, 380), 16))
im = scene("slope")
if im:
    save("snowcannon", "slope", rounded(cover(im, 640, 380), 16))
im = scene("plate")
if im:
    save("geartrain", "plate", rounded(cover(im, 420, 330), 18))
im = scene("icetex")
if im:
    # H3 hat mitten ins Eis eine Brille gemalt: nur der saubere obere Streifen, gestreckt (Eis vertraegt das)
    save("thaw", "ice", im.crop((0, 0, im.width, 230)).resize((380, 300), Image.LANCZOS))

# ---------------------------------------------------------------- Feinschliff 11.12. (GF): Szenen, Saeume, gezeichnete Teile
sys.path.insert(0, os.path.join(HERE, "gf"))
import gf_bilder  # noqa: E402
for f in gf_bilder.run("a", fresh=True):
    made.setdefault(os.path.basename(f).split("_")[2], []).append(f)

if len(sys.argv) > 1 and sys.argv[1] == "blick":
    for kind, files in made.items():
        S.blick(os.path.join(ROH, f"blick_{kind}.png"), files)
