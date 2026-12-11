# gf_bilder.py - Feinschliff 11.12. (GF) der Glacier-Minispiele: gezeichnete Teile (Pillow), Szenen aus H3-Rohbildern und
# Nachbearbeitung (Saeume entfernen). Wird am Ende von glacier_tasks_a/bau_bilder.py (run("a")) und glacier_tasks_b/make_images.py
# (run("b")) aufgerufen, damit beide Skripte weiter alle fertigen Bilder aus den Rohbildern erzeugen.
#   python gf_bilder.py                 alles (Gruppe A und B)
#   python gf_bilder.py taproom skipass nur diese Arten
#   python gf_bilder.py blick           zusaetzlich Kontaktblatt _rework/winter/roh/GF/blick_gf.png
# Rohbilder: _rework/winter/roh/GF/<name>.png (gen_gf.sh), dazu aus GA die Hangszene (slope) und die Stahlplatte (plate).
# Massstab 100 px je Einheit. Szenen: 644 x 400 px (WmcScene, Tafelrahmen unter der Ueberschrift), dunkler und ruhiger gestellt.

import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
GL = os.path.join(TOR, "UnknownsColdCase", "Resources", "maps", "glacier")
ROH = os.path.join(TOR, "_rework", "winter", "roh")
GF = os.path.join(ROH, "GF")
sys.path.insert(0, os.path.join(TOR, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

INK = (36, 28, 25, 255)
K = 3                     # Ueberabtastung: dreifach zeichnen, dann verkleinern (glatte Kanten)
made = []


def gl(name):
    return os.path.join(GL, f"task_glacier_{name}.png")


def save(name, im):
    im.save(gl(name))
    made.append(gl(name))
    print(f"task_glacier_{name}.png {im.width}x{im.height}")


def canvas(w, h):
    im = Image.new("RGBA", (w * K, h * K), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def down(im, w, h):
    return im.resize((w, h), Image.LANCZOS)


def P(*v):
    """Pixelwerte auf die Ueberabtastung umrechnen."""
    return tuple(int(round(x * K)) for x in v) if len(v) > 1 else int(round(v[0] * K))


def raw(name, group="GF", border=14):
    p = os.path.join(ROH, group, name + ".png")
    if not os.path.exists(p):
        print(f"fehlt: {group}/{name}.png")
        return None
    im = Image.open(p).convert("RGBA")
    return im.crop((border, border, im.width - border, im.height - border))


def cover(im, w, h, fy=0.5):
    """Fuellend auf w x h zuschneiden; fy = Lage des Ausschnitts in der Hoehe (0 oben, 1 unten)."""
    k = max(w / im.width, h / im.height)
    im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    x, y = (im.width - w) // 2, int((im.height - h) * fy)
    return im.crop((x, y, x + w, y + h))


def calm(im, light=0.78, sat=0.8):
    """Szene ruhiger und dunkler als die Spielteile."""
    rgb = ImageEnhance.Color(im.convert("RGB")).enhance(sat)
    rgb = ImageEnhance.Brightness(rgb).enhance(light)
    out = rgb.convert("RGBA")
    out.putalpha(im.getchannel("A"))
    return out


def framed(im, r=16, bw=4):
    """Runde Ecken und dunkler Rand (Stil der Tafeln)."""
    m = Image.new("L", (im.width * K, im.height * K), 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, im.width * K - 1, im.height * K - 1], r * K, fill=255)
    m = m.resize(im.size, Image.LANCZOS)
    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    out.paste(im, (0, 0), m)
    ov, d = canvas(im.width, im.height)
    d.rounded_rectangle([0, 0, im.width * K - 1, im.height * K - 1], r * K, outline=INK, width=bw * K)
    out.alpha_composite(down(ov, im.width, im.height))
    return out


def scene(name, src, group="GF", light=0.78, sat=0.8, fy=0.5):
    im = raw(src, group)
    if im is None:
        return False
    save(name, framed(calm(cover(im, 644, 400, fy), light, sat)))
    return True


FRESH = False             # True, wenn bau_bilder.py/make_images.py die Bilder eben neu geschnitten haben


def defringe(name, grow=1):
    """Saum entfernen (dunkle oder magentafarbene Fransen): Magenta-Reste weg, weiche Randpixel weg, Rand um grow px einziehen.
    Arbeitet immer auf der unbearbeiteten Fassung (roh/GF/orig/), damit wiederholte Laeufe nicht weiter abtragen."""
    orig = os.path.join(GF, "orig", f"task_glacier_{name}.png")
    if FRESH or not os.path.exists(orig):
        os.makedirs(os.path.dirname(orig), exist_ok=True)
        Image.open(gl(name)).save(orig)
    im = Image.open(orig).convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, al = px[x, y]
            if al and r > 140 and b > 140 and g < 120:
                px[x, y] = (r, g, b, 0)
    hard = im.getchannel("A").point(lambda v: 255 if v > 160 else 0)
    if grow > 0:
        hard = hard.filter(ImageFilter.MinFilter(grow * 2 + 1))
    im.putalpha(hard.filter(ImageFilter.GaussianBlur(0.7)))
    save(name, im)


# ============================================================================================== Gruppe B

def taproom():
    # Tresen 644 x 56: Platte (hell, 24 px) mit Vorderkante, Front aus Paneelen (dunkler)
    w, h = 644, 56
    im, d = canvas(w, h)
    o = P(4)
    d.rounded_rectangle((P(2), P(2), P(w - 2), P(26)), P(8), fill=(176, 116, 66, 255), outline=INK, width=o)
    d.rectangle((P(6), P(17), P(w - 6), P(23)), fill=(150, 96, 54, 255))
    rnd = random.Random(4)
    for _ in range(10):
        x = rnd.randint(20, w - 120)
        y = rnd.randint(7, 14)
        d.line((P(x), P(y), P(x + rnd.randint(50, 110)), P(y)), fill=(150, 98, 56, 255), width=P(2))
    d.rectangle((P(4), P(25), P(w - 4), P(h)), fill=(112, 70, 40, 255), outline=INK, width=o)
    for i in range(1, 8):
        x = w * i / 8
        d.line((P(x), P(27), P(x), P(h)), fill=INK, width=P(3))
        d.rectangle((P(x - 72), P(31), P(x - 8), P(h - 4)), outline=(90, 55, 31, 255), width=P(2))
    d.line((P(4), P(27), P(w - 4), P(27)), fill=INK, width=o)
    save("taproom_counter", down(im, w, h))

    # Fuellform des Krugs (115 x 130 wie task_glacier_taproom_mug.png): Glas innen x 6..73, Rand oben y 10, Boden als Ellipse
    w, h = 115, 130
    im, d = canvas(w, h)
    x0, x1, top, base, ry = 6, 73, 6, 106, 6
    cx, rx = (x0 + x1) / 2, (x1 - x0) / 2
    pts = [(P(x0), P(top)), (P(x1), P(top))]
    for i in range(33):
        t = i / 32
        x = x1 - (x1 - x0) * t
        u = (x - cx) / rx
        pts.append((P(x), P(base + ry * math.sqrt(max(0.0, 1 - u * u)))))
    d.polygon(pts, fill=(255, 255, 255, 255))
    # eine Schattenstufe rechts, ein heller Streifen links (bleibt beim Toenen sichtbar)
    shade = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ds = ImageDraw.Draw(shade)
    ds.rectangle((P(x1 - 14), 0, P(x1), P(h)), fill=(205, 205, 205, 255))
    ds.rectangle((P(x0 + 6), 0, P(x0 + 11), P(h)), fill=(255, 255, 255, 255))
    mask = im.getchannel("A")
    im.paste(shade, (0, 0), Image.composite(shade.getchannel("A"), Image.new("L", im.size, 0), mask))
    im.putalpha(mask)
    save("taproom_fill", down(im, w, h))

    scene("taproom_back", "taproom_back", light=0.72, sat=0.85, fy=0.35)


def card(name="snowprobe_card"):
    # Messkarte 130 x 260: Karton mit Kontur, Aufhaengeloch oben, gestrichelte Lochspalte links, vier leere Bandfelder rechts
    w, h = 130, 260
    im, d = canvas(w, h)
    d.rounded_rectangle((P(3), P(3), P(w - 3), P(h - 3)), P(12), fill=(250, 244, 226, 255), outline=INK, width=P(4))
    d.rounded_rectangle((P(7), P(h - 22), P(w - 7), P(h - 7)), P(8), fill=(228, 219, 196, 255))
    d.ellipse((P(w / 2 - 8), P(10), P(w / 2 + 8), P(26)), fill=(60, 52, 48, 255), outline=INK, width=P(3))
    # Lochspalte (x 29 = Welt -0,36) und Bandfeld (x 82 +/- 31)
    for y in range(36, 248, 12):
        d.line((P(29), P(y), P(29), P(y + 6)), fill=(150, 138, 120, 255), width=P(2))
    d.rounded_rectangle((P(49), P(36), P(115), P(244)), P(9), fill=(236, 228, 208, 255), outline=(170, 158, 138, 255), width=P(2))
    save(name, down(im, w, h))


def snowprobe():
    card()
    # Schneeschnitt 320 x 255 (Surface 0,6 bis Floor -1,95, x -3,0..0,2): Rahmen, wellige Oberflaeche, Schichten
    w, h = 320, 255
    top = 14
    im, d = canvas(w, h)
    rnd = random.Random(8)
    wave = [(0, top)]
    x = 0
    while x < w:
        x = min(w, x + rnd.randint(18, 34))
        wave.append((x, top + rnd.randint(-5, 4)))
    body = [(P(a), P(b)) for a, b in wave] + [(P(w - 4), P(h - 4)), (P(4), P(h - 4))]
    d.polygon(body, fill=(236, 245, 255, 255))
    layers = [(0.24, (212, 230, 250)), (0.45, (236, 245, 255)), (0.63, (200, 222, 246)), (0.82, (222, 236, 252))]
    for k, col in layers:
        y0 = top + (h - top) * k
        pts = [(P(0), P(y0 + 3 * math.sin(0.04 * 0)))]
        for xx in range(0, w + 1, 10):
            pts.append((P(xx), P(y0 + 3 * math.sin(xx * 0.045 + k * 9))))
        poly = pts + [(P(w), P(h)), (P(0), P(h))]
        d.polygon(poly, fill=col + (255,))
        d.line(pts, fill=(150, 180, 215, 255), width=P(2))
    # Eiskoerner
    for _ in range(40):
        cx, cy = rnd.randint(10, w - 10), rnd.randint(top + 12, h - 10)
        d.ellipse((P(cx - 1.5), P(cy - 1.5), P(cx + 1.5), P(cy + 1.5)), fill=(170, 200, 235, 255))
    # Rahmen: Seiten und Boden als Kontur (oben offen, die Welle ist die Oberflaeche)
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).polygon(body, fill=255)
    im.putalpha(mask)
    d = ImageDraw.Draw(im)
    d.line([(P(a), P(b)) for a, b in wave], fill=INK, width=P(4))
    d.line((P(2), P(top - 2), P(2), P(h - 2), P(w - 2), P(h - 2), P(w - 2), P(top - 2)), fill=INK, width=P(4), joint="curve")
    # Schneekante oben: kleine Wechte ueber dem Rand
    save("snowprobe_snow", down(im, w, h))

    # Fels 320 x 255 (gleicher Rahmen): Erde oben, darunter Gestein mit Steinen
    im, d = canvas(w, h)
    d.rectangle((P(2), 0, P(w - 2), P(h - 2)), fill=(110, 98, 92, 255))
    for _ in range(26):
        cx, cy = rnd.randint(12, w - 12), rnd.randint(8, h - 12)
        r = rnd.randint(6, 13)
        d.ellipse((P(cx - r), P(cy - r * 0.7), P(cx + r), P(cy + r * 0.7)), fill=(88, 78, 74, 255), outline=INK, width=P(2))
        d.arc((P(cx - r + 3), P(cy - r * 0.7 + 2), P(cx + r - 3), P(cy + r * 0.7 - 2)), 200, 290, fill=(140, 128, 120, 255), width=P(2))
    for yy in range(30, h, 46):
        d.line((P(8), P(yy), P(w - 8), P(yy + 6)), fill=(96, 86, 80, 255), width=P(2))
    d.line((P(2), 0, P(2), P(h - 2), P(w - 2), P(h - 2), P(w - 2), 0), fill=INK, width=P(4), joint="curve")
    save("snowprobe_rock", down(im, w, h))

    # Erdkante 320 x 20 (liegt auf der Grundtiefe): dunkle Erde mit welliger Oberkante und Grasresten
    w2, h2 = 320, 20
    im, d = canvas(w2, h2)
    pts = [(P(0), P(8))]
    for xx in range(0, w2 + 1, 12):
        pts.append((P(xx), P(7 + 2.5 * math.sin(xx * 0.09))))
    d.polygon(pts + [(P(w2), P(h2)), (P(0), P(h2))], fill=(92, 70, 52, 255))
    for xx in range(10, w2 - 6, 23):
        d.line((P(xx), P(8), P(xx + 3), P(2)), fill=(96, 120, 70, 255), width=P(2))
    d.line(pts, fill=INK, width=P(3))
    d.line((P(2), P(4), P(2), P(h2)), fill=INK, width=P(4))
    d.line((P(w2 - 2), P(4), P(w2 - 2), P(h2)), fill=INK, width=P(4))
    save("snowprobe_ground", down(im, w2, h2))

    scene("snowprobe_scene", "slope", group="GA", light=0.66, sat=0.7, fy=0.3)


def skiwax():
    # Werkbank 644 x 250 (Mitte y -0,78: Platte y 0,47..-1,23, Kante bis -1,58, Beine bis -2,03); Ski liegt bei y -0,25
    w, h = 644, 250
    im, d = canvas(w, h)
    o = P(4)
    for x0 in (14, w - 74):
        d.rounded_rectangle((P(x0), P(160), P(x0 + 60), P(h - 2)), P(6), fill=(96, 62, 38, 255), outline=INK, width=o)
        d.rectangle((P(x0 + 40), P(170), P(x0 + 56), P(h - 6)), fill=(78, 50, 30, 255))
    d.rounded_rectangle((P(2), P(166), P(w - 2), P(206)), P(8), fill=(140, 92, 54, 255), outline=INK, width=o)
    d.rectangle((P(6), P(190), P(w - 6), P(202)), fill=(116, 75, 43, 255))
    d.rounded_rectangle((P(2), P(2), P(w - 2), P(172)), P(14), fill=(190, 136, 86, 255), outline=INK, width=o)
    rnd = random.Random(6)
    for i, y in enumerate((58, 114)):
        d.line((P(8), P(y), P(w - 8), P(y)), fill=(120, 80, 46, 255), width=P(3))
    for _ in range(16):
        x = rnd.randint(20, w - 140)
        y = rnd.choice((20, 36, 80, 96, 136, 152))
        d.line((P(x), P(y), P(x + rnd.randint(60, 130)), P(y)), fill=(166, 114, 70, 255), width=P(2))
    d.rectangle((P(8), P(158), P(w - 8), P(168)), fill=(164, 112, 68, 255))
    # zwei Skihalter unter dem Ski (Ski-Mitte 72 px unter der Oberkante)
    for cx in (0.25, 0.75):
        x = w * cx
        d.rounded_rectangle((P(x - 38), P(44), P(x + 38), P(104)), P(8), fill=(84, 88, 98, 255), outline=INK, width=o)
        d.rectangle((P(x - 33), P(88), P(x + 33), P(100)), fill=(62, 65, 74, 255))
        d.rounded_rectangle((P(x - 46), P(66), P(x - 36), P(80)), P(3), fill=(150, 154, 162, 255), outline=INK, width=P(2))
        d.rounded_rectangle((P(x + 36), P(66), P(x + 46), P(80)), P(3), fill=(150, 154, 162, 255), outline=INK, width=P(2))
    save("skiwax_bench", down(im, w, h))

    # Ski auf 590 px kuerzen (Leinwand bleibt 640 x 75): sonst ragt die Spitze rechts in den Tafelrahmen. Immer von der
    # unbearbeiteten Fassung aus (roh/GF/orig/), damit wiederholte Laeufe nicht weiter schrumpfen.
    orig = os.path.join(GF, "orig", "task_glacier_skiwax_ski.png")
    if FRESH or not os.path.exists(orig):
        os.makedirs(os.path.dirname(orig), exist_ok=True)
        Image.open(gl("skiwax_ski")).save(orig)
    src = Image.open(orig).convert("RGBA")
    body = src.crop(src.getbbox())
    body = body.resize((590, body.height), Image.LANCZOS)
    ski = Image.new("RGBA", src.size, (0, 0, 0, 0))
    ski.paste(body, ((src.width - 590) // 2, src.getbbox()[1]), body)
    save("skiwax_ski", ski)

    # Wachsschicht in Skiform (640 x 75 wie der Ski): weiss mit Glanzstreifen und unterer Schattenstufe, getoent im Baustein
    a = ski.getchannel("A").point(lambda v: 255 if v > 128 else 0).filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(0.6))
    g = Image.new("RGBA", ski.size, (228, 228, 228, 255))
    dg = ImageDraw.Draw(g)
    dg.rectangle((0, 44, ski.width, ski.height), fill=(200, 200, 200, 255))
    for x in range(-40, ski.width, 70):
        dg.polygon([(x, ski.height), (x + 14, ski.height), (x + 44, 0), (x + 30, 0)], fill=(255, 255, 255, 255))
    g.putalpha(a)
    save("skiwax_gloss", g)

    scene("skiwax_scene", "skiwax_scene", light=0.72, sat=0.8, fy=0.3)


def stoke():
    # Glutbett 110 x 28 (liegt auf dem Boden der Feueroeffnung): Haufen gluehender Kohlen mit Kontur
    w, h = 110, 28
    im, d = canvas(w, h)
    d.chord((P(3), P(4), P(w - 3), P(h * 2 - 6)), 180, 360, fill=(150, 40, 20, 255), outline=INK, width=P(3))
    rnd = random.Random(11)
    for _ in range(16):
        cx, cy = rnd.randint(12, w - 12), rnd.randint(12, h - 5)
        r = rnd.randint(5, 9)
        col = rnd.choice([(250, 140, 40), (255, 200, 70), (230, 90, 30)])
        d.ellipse((P(cx - r), P(cy - r * 0.7), P(cx + r), P(cy + r * 0.7)), fill=col + (255,), outline=(90, 24, 14, 255), width=P(2))
    m = Image.new("L", im.size, 0)
    ImageDraw.Draw(m).chord((P(3), P(4), P(w - 3), P(h * 2 - 6)), 180, 360, fill=255)
    im.putalpha(Image.composite(im.getchannel("A"), Image.new("L", im.size, 0), m))
    d = ImageDraw.Draw(im)
    d.arc((P(3), P(4), P(w - 3), P(h * 2 - 6)), 180, 360, fill=INK, width=P(3))
    d.line((P(3), P(h - 2), P(w - 3), P(h - 2)), fill=INK, width=P(3))
    save("stoke_embers", down(im, w, h))
    scene("stoke_scene", "stoke_scene", light=0.72, sat=0.85, fy=0.4)


def infusion():
    scene("infusion_scene", "infusion_scene", light=0.74, sat=0.85)


def chop():
    scene("chop_scene", "chop_scene", light=0.74, sat=0.8, fy=0.4)


def stickroast():
    scene("stickroast_scene", "stickroast_scene", light=0.85, sat=0.9, fy=0.5)


def resurface():
    im = raw("resurface_machine", border=8)
    if im is None:
        return
    p = os.path.join(GF, "cut_resurface_machine.png")
    im.convert("RGB").save(os.path.join(GF, "tmp_machine.png"))
    S.einzeln(os.path.join(GF, "tmp_machine.png"), p)
    os.remove(os.path.join(GF, "tmp_machine.png"))
    S.passend(p, gl("resurface_machine"), 150, 95, "mitte")
    made.append(gl("resurface_machine"))
    defringe("resurface_machine")


def riskboard():
    pass        # nur Code (Felder, Schiene, Riegelbahn); die Karte kommt von snowprobe


GROUP_B = {"taproom": taproom, "snowprobe": snowprobe, "riskboard": riskboard, "skiwax": skiwax, "stoke": stoke,
           "infusion": infusion, "chop": chop, "stickroast": stickroast, "resurface": resurface}


# ============================================================================================== Gruppe A

def brakewheel():
    defringe("brakewheel_wheel")
    defringe("brakewheel_gauge")
    scene("brakewheel_scene", "plate", group="GA", light=0.62, sat=0.8)


def skipass():
    scene("skipass_scene", "skipass_scene", light=0.74, sat=0.8, fy=0.45)


def windgauge():
    scene("windgauge_scene", "windgauge_scene", light=0.78, sat=0.85, fy=0.5)


def siren():
    scene("siren_scene", "siren_scene", light=0.74, sat=0.8, fy=0.5)


def cablebrake():
    scene("cablebrake_scene", "cablebrake_scene", light=0.72, sat=0.8, fy=0.45)


def shovel():
    # Gitter: links steht ausserhalb der Kontur eine dunkellila, gestrichelte Schnittspalte (x 0..5) -> weg, Spalte 6 wird Kontur
    orig = os.path.join(GF, "orig", "task_glacier_shovel_grate.png")
    if FRESH or not os.path.exists(orig):
        os.makedirs(os.path.dirname(orig), exist_ok=True)
        Image.open(gl("shovel_grate")).save(orig)
    im = Image.open(orig).convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(6):
            px[x, y] = (0, 0, 0, 0)
        if px[6, y][3] > 0:
            px[6, y] = INK[:3] + (px[6, y][3],)
    save("shovel_grate", im)


GROUP_A = {"brakewheel": brakewheel, "skipass": skipass, "windgauge": windgauge, "siren": siren, "cablebrake": cablebrake,
           "shovel": shovel}


def run(group=None, arts=None, fresh=False):
    global FRESH
    FRESH = fresh
    table = {"a": GROUP_A, "b": GROUP_B}
    todo = {}
    for g, t in table.items():
        if group in (None, g):
            todo.update(t)
    for name, fn in todo.items():
        if not arts or name in arts:
            fn()
    return made


if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if a != "blick"]
    run(None, args or None)
    if "blick" in sys.argv[1:]:
        S.blick(os.path.join(GF, "blick_gf.png"), made)
