# bau_bilder.py - aus den Rohbildern der Gruppe A (MiniMax H3, _rework/winter/roh/MA) alle fertigen Minispiel-Bilder
# UnknownsColdCase/Resources/wmanor/task_wm_<art>_<teil>.png erzeugen. Fehlende Rohbilder werden uebersprungen.
#   python bau_bilder.py            alles neu schneiden
#   python bau_bilder.py blick      zusaetzlich Kontaktblaetter je Art nach _rework/winter/roh/MA/blick_<art>.png
# Massstab 100 px je Einheit; die Groessen stehen bei jedem Motiv und entsprechen dem, was der Baustein erwartet.

import os
import sys

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
ROH = os.path.join(TOR, "_rework", "winter", "roh", "MA")
OUT = os.path.join(TOR, "UnknownsColdCase", "Resources", "wmanor")
sys.path.insert(0, os.path.join(TOR, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

G = S.G
made = {}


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
    name = f"task_wm_{kind}_{part}.png"
    im.save(os.path.join(OUT, name))
    made.setdefault(kind, []).append(os.path.join(OUT, name))
    print(f"{name} {im.width}x{im.height}")


def sheet(raw, cols, rows):
    p = os.path.join(ROH, raw + ".png")
    if not os.path.exists(p):
        print(f"fehlt: {raw}.png")
        return None
    return G.cut_local(p, cols, rows)


def single(raw):
    """Einzelmotiv auf Magenta: freistellen."""
    p = os.path.join(ROH, raw + ".png")
    if not os.path.exists(p):
        print(f"fehlt: {raw}.png")
        return None
    im, _ = G.key_bg(Image.open(p))
    return S.trim(im)


def scene(raw):
    p = os.path.join(ROH, raw + ".png")
    if not os.path.exists(p):
        print(f"fehlt: {raw}.png")
        return None
    return Image.open(p).convert("RGBA")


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


# ---------------------------------------------------------------- tapedeck (+ Stecker der Stecktafel)
c = sheet("tapedeck", 4, 2)
if c:
    mic, player, reel, roller, knob, lever, note, plug = c
    save("tapedeck", "mic", fit(mic, 220, 320, "unten"))
    save("tapedeck", "player", fit(player, 290, 330, "unten"))
    save("tapedeck", "reel", fit(reel, 110, 110))
    save("tapedeck", "roller", fit(roller, 50, 50))
    save("tapedeck", "knob", fit(knob, 42, 58))
    save("tapedeck", "lever", fit(lever, 30, 105, "unten"))
    save("tapedeck", "note", fit(note, 30, 40))
    save("patchboard", "plug", fit(plug, 80, 34))

# ---------------------------------------------------------------- sack
c = sheet("sack", 4, 2)
if c:
    op, cl, red, green, bow, box, blue, chute = c
    save("sack", "open", fit(op, 210, 250, "unten"))
    save("sack", "closed", fit(cl, 160, 190, "unten"))
    for i, it in enumerate([red, green, bow, box, blue]):
        save("sack", f"item{i}", fit(it, 85, 75))
    save("sack", "chute", fit(chute, 180, 240))

# ---------------------------------------------------------------- bulbs (+ Buchse der Stecktafel)
c = sheet("bulbs", 3, 2)
if c:
    bulb, dead, cap, box, plug, jack = c
    save("bulbs", "bulb", fit(bulb, 30, 60))
    save("bulbs", "dead", fit(dead, 30, 60))
    save("bulbs", "cap", fit(cap, 28, 24))
    save("bulbs", "box", fit(box, 150, 90))
    save("bulbs", "plug", fit(plug, 50, 50))
    save("patchboard", "jack", fit(jack, 44, 44))
im = single("rail")
if im:
    save("bulbs", "rail", fit(im, 680, 124))

# ---------------------------------------------------------------- signature (+ Hebel, Platte, Karte der Stecktafel)
c = sheet("sigsmall", 3, 2)
if c:
    ink, quill, blot, grip, plate, card = c
    save("signature", "ink", fit(ink, 80, 80))
    save("signature", "quill", fit(quill, 110, 110))
    save("signature", "blotter", fit(blot, 130, 88))
    save("patchboard", "lever", fit(grip, 110, 60))
    save("patchboard", "plate", fit(plate, 132, 300))
    save("patchboard", "card", fit(card, 110, 132))
im = single("book")
if im:
    save("signature", "book", fit(im, 630, 370))

# ---------------------------------------------------------------- wallsafe
c = sheet("wallsafe", 4, 2)
if c:
    painting, safe, opened, lamp, book, bookopen, note, dial = c
    save("wallsafe", "painting", fit(painting, 240, 225))
    save("wallsafe", "safe", fit(safe, 230, 230))
    save("wallsafe", "open", fit(opened, 230, 230))
    save("wallsafe", "lamp", fit(lamp, 100, 160, "unten"))
    save("wallsafe", "book", fit(book, 110, 85))
    save("wallsafe", "bookopen", fit(bookopen, 130, 85))
    save("wallsafe", "note", fit(note, 130, 95))
    save("wallsafe", "dial", fit(dial, 150, 150))
c = sheet("symbols", 3, 2)
if c:
    for i, s in enumerate(c):
        save("wallsafe", f"sym{i}", fit(s, 60, 60))

# ---------------------------------------------------------------- moodlight: Grundbild und drei Lichtebenen aus einer Szene
im = scene("hall")
if im:
    lit = cover(im, 300, 200).convert("RGB")
    W, H = lit.size

    def radial(cx, cy, rx, ry, power=1.6):
        m = Image.new("L", (W, H), 0)
        px = m.load()
        for y in range(H):
            for x in range(W):
                d = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2
                px[x, y] = int(255 * max(0.0, 1.0 - d ** 0.5) ** power)
        return m

    def tinted(rgb, k):
        r, g, b = rgb
        return Image.merge("RGB", [ch.point(lambda v, f=f: min(255, int(v * f))) for ch, f in zip(lit.split(), (r * k, g * k, b * k))])

    # Grundbild: dunkel und kuehl
    base = Image.merge("RGB", [ch.point(lambda v, f=f: int(v * f)) for ch, f in zip(lit.split(), (0.2, 0.2, 0.3))])
    save("moodlight", "base", rounded(base.convert("RGBA"), 10))
    # Lagen der Lichter in der Szene (von Hand aus dem Rohbild abgelesen, siehe MOOD unten)
    MOOD = {"key": (0.15, 0.36, 0.33, 0.55), "fill": (0.5, 0.3, 0.75, 0.95), "back": (0.79, 0.55, 0.3, 0.6)}
    cols = {"key": (1.25, 0.95, 0.65), "fill": (0.7, 0.85, 1.3), "back": (1.0, 1.15, 0.8)}
    for k, (cx, cy, rx, ry) in MOOD.items():
        mask = radial(cx * W, cy * H, rx * W, ry * H, 1.2 if k == "fill" else 1.5)
        layer = tinted(cols[k], 1.0).convert("RGBA")
        frame = Image.new("L", (W, H), 0)
        ImageDraw.Draw(frame).rounded_rectangle([0, 0, W - 1, H - 1], 10, fill=255)
        from PIL import ImageChops
        layer.putalpha(ImageChops.multiply(mask, frame))
        save("moodlight", k, layer)

# ---------------------------------------------------------------- boilers
c = sheet("boilers", 3, 2)
if c:
    gauge, wheel, steam = c[0], c[1], c[2]
    save("boilers", "gauge", fit(gauge, 150, 150))
    save("boilers", "wheel", fit(wheel, 130, 130))
    save("boilers", "steam", fit(steam, 90, 70))
im = scene("pipes")
if im:
    save("boilers", "pipes", rounded(cover(im, 660, 390), 16))

# ---------------------------------------------------------------- patchboard: Tafel und Raumbilder
im = single("board")
if im:
    save("patchboard", "board", fit(im, 540, 370))
c = sheet("icons", 4, 2)
if c:
    rooms = ["Comms", "LifeSupp", "LowerEngine", "Nav", "Security", "Shields", "UpperEngine", "Weapons"]
    for r, ic in zip(rooms, c):
        save("patchboard", f"icon_{r}", fit(ic, 56, 56))

if len(sys.argv) > 1 and sys.argv[1] == "blick":
    for kind, files in made.items():
        S.blick(os.path.join(ROH, f"blick_{kind}.png"), files)
