# make_images_mf.py - Feinschliff 11.12. (MF) der Minispiel-Bilder der Gruppe C (Hollowmere Winter).
#
# Wird von make_images.py aufgerufen ("python make_images.py mf" oder ohne Argumente), laesst sich aber auch allein starten:
#   python make_images_mf.py              alles (Szenen, Motivblatt, Fuellbilder, gezeichnete Teile, Saeume)
#   python make_images_mf.py scenes       nur die Szenenbilder
#
# Rohbilder: _rework/winter/roh/MF/<name>.png (gen_raw.sh mf, Prompts in prompts/scene_*.txt und prompts/sheet_mf.txt).
# Ziel: UnknownsColdCase/Resources/wmanor/task_wm_<art>_<teil>.png. Massstab 100 px je Einheit; Lagen und Pixelzeilen, die
# der Baustein kennen muss, stehen als Konstanten in UnknownsAtlas/src/AtlasManorC_<Art>.cs (Kommentar dort nennt die Zeilen).

import math
import os
import random
import sys
from collections import deque

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(TOR, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

RAW = os.path.join(TOR, "_rework", "winter", "roh", "MF")
RAW_MC = os.path.join(TOR, "_rework", "winter", "roh", "MC")
WM = os.path.join(TOR, "UnknownsColdCase", "Resources", "wmanor")
INK = (34, 26, 23)
SW, SH = 644, 400                       # Szenenbild im Tafelrahmen (6,44 x 4,0 Einheiten)


def wm(name):
    return os.path.join(WM, f"task_wm_{name}.png")


# ------------------------------------------------------------------ Szenen

# Rohbild -> (Zieldatei, Anteil der Hoehe, der unten bleibt (1 = untere Kante), Helligkeit)
SCENES = {
    "scene_recipe": ("recipe_scene", 1.0, 0.6),
    "scene_greenhouse": ("measure_scene", 1.0, 0.68),
    "scene_workshop": ("handpump_scene", 1.0, 0.68),
    "scene_counter": ("orders_scene", 0.4, 0.95),
    "scene_matchlight": ("matchlight_scene", 1.0, 0.85),
    "scene_campfire": ("chestnuts_scene", 1.0, 0.72),
}


def rounded_mask(w, h, r, inset=0):
    m = Image.new("L", (w * 2, h * 2), 0)
    ImageDraw.Draw(m).rounded_rectangle((inset * 2, inset * 2, w * 2 - 1 - inset * 2, h * 2 - 1 - inset * 2), r * 2, fill=255)
    return m.resize((w, h), Image.LANCZOS)


def scene(raw, dst, keep, bright):
    src = os.path.join(RAW, raw + ".png")
    if not os.path.exists(src):
        print(f"FEHLT: {src}")
        return []
    im = Image.open(src).convert("RGB")
    m = 10                                                  # Rand, den H3 manchmal hell malt
    im = im.crop((m, m, im.width - m, im.height - m))
    h = round(im.width * SH / SW)
    y0 = round((im.height - h) * keep)
    im = im.crop((0, y0, im.width, y0 + h)).resize((SW, SH), Image.LANCZOS)
    # ruhiger und dunkler als die Motive
    im = ImageEnhance.Color(im).enhance(0.78)
    im = ImageEnhance.Contrast(im).enhance(0.88)
    im = ImageEnhance.Brightness(im).enhance(bright)
    # Vignette: Raender etwas dunkler
    vig = Image.new("L", (SW, SH), 0)
    vp = vig.load()
    for y in range(SH):
        for x in range(SW):
            dx = (x - SW / 2) / (SW / 2)
            dy = (y - SH / 2) / (SH / 2)
            vp[x, y] = int(255 * min(1.0, 0.78 + 0.22 * (1 - min(1.0, (dx * dx * 0.7 + dy * dy * 0.9)))))
    black = Image.new("RGB", (SW, SH), (0, 0, 0))
    im = Image.composite(im, black, vig)
    out = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    out.paste(im, (0, 0), rounded_mask(SW, SH, 18))
    # Kontur in der Farbe der Bildkonturen, innen eine feine helle Kante
    d = ImageDraw.Draw(out)
    d.rounded_rectangle((1, 1, SW - 2, SH - 2), 18, outline=INK + (255,), width=5)
    d.rounded_rectangle((6, 6, SW - 7, SH - 7), 14, outline=(255, 235, 200, 40), width=1)
    out.save(wm(dst), optimize=True)
    print(f"task_wm_{dst}.png {SW}x{SH}")
    return [wm(dst)]


def scenes():
    made = []
    for raw, (dst, keep, bright) in SCENES.items():
        made += scene(raw, dst, keep, bright)
    return made


# ------------------------------------------------------------------ Saeume

def defringe(path):
    """Halbdurchsichtige Randpixel freigestellter Motive auf die Konturfarbe setzen (statt Magenta-Schimmer). Wiederholbar."""
    im = Image.open(path).convert("RGBA")
    a = im.getchannel("A")
    edge = a.point(lambda v: 255 if v <= 8 else 0).filter(ImageFilter.MaxFilter(5))
    px, ep = im.load(), edge.load()
    n = 0
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, al = px[x, y]
            if al == 0 or not ep[x, y]:
                continue
            pink = r > 120 and b > 120 and g < min(r, b) - 50
            if al < 250 or pink:
                px[x, y] = INK + (al,)
                n += 1
    im.save(path)
    return n


FRINGE = ["recipe_pot", "recipe_ing0", "recipe_ing1", "recipe_ing2", "recipe_ladle", "recipe_spoon",
          "handpump_pump", "handpump_handle", "handpump_can", "handpump_ice", "funnel_can", "funnel_generator", "funnel_funnel",
          "measure_tap", "measure_can", "measure_pot", "measure_plant0", "measure_plant1", "measure_plant2",
          "snap_stem", "snap_head_open", "snap_head_shut", "snap_tongs", "snap_meat", "snap_plate",
          "chestnuts_fire", "chestnuts_pan", "chestnuts_raw", "chestnuts_open", "chestnuts_burnt", "chestnuts_bowl",
          "pullstart_engine", "pullstart_grip", "pullstart_choke", "pullstart_gauge", "pullstart_lever",
          "orders_dispenser", "orders_lever", "orders_top0", "orders_top1", "orders_top2", "orders_tray",
          "matchlight_wreath", "matchlight_candle", "matchlight_match"]


def fringes():
    for n in FRINGE:
        p = wm(n)
        if os.path.exists(p):
            k = defringe(p)
            if k:
                print(f"Saum {n}: {k} px")
    return []


# ------------------------------------------------------------------ Innenform von Gefaessen

def inner_mask(im, seed, dark=110, erode=2, ymin=0, ymax=None):
    """Innenraum eines Gefaesses: von seed aus alle hellen, deckenden Pixel (die Kontur ist dunkel), dann um erode px verkleinert."""
    im = im.convert("RGBA")
    w, h = im.size
    px = im.load()
    ymax = h if ymax is None else ymax
    ok = [[False] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            ok[y][x] = a > 200 and (r * 0.3 + g * 0.59 + b * 0.11) > dark and ymin <= y < ymax
    m = Image.new("L", (w, h), 0)
    mp = m.load()
    q = deque([seed])
    seen = {seed}
    while q:
        x, y = q.popleft()
        if not ok[y][x]:
            continue
        mp[x, y] = 255
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h and (nx, ny) not in seen:
                seen.add((nx, ny))
                q.append((nx, ny))
    # Loecher (dunkle Spiegelungen im Glas) schliessen, dann verkleinern
    m = m.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.MinFilter(5))
    if erode:
        m = m.filter(ImageFilter.MinFilter(erode * 2 + 1))
    return m


def fill_from_mask(m, shade_right=0.22, top_line=True):
    """Weisses Fuellbild aus einer Maske: rechts eine Schattenstufe, oben eine feine helle Linie (Oberflaeche)."""
    w, h = m.size
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    op, mp = out.load(), m.load()
    for y in range(h):
        xs = [x for x in range(w) if mp[x, y] > 127]
        if not xs:
            continue
        x0, x1 = xs[0], xs[-1]
        cut = x1 - (x1 - x0) * shade_right
        for x in xs:
            v = 204 if x > cut else 255
            op[x, y] = (v, v, v, 255)
    return out


def rows(m):
    """Unterste und oberste Zeile der Maske, gezaehlt von unten (wie Unity)."""
    box = m.getbbox()
    if not box:
        return 0, 0
    return m.height - box[3], m.height - box[1]


def recipe_parts():
    made = []
    pot = Image.open(wm("recipe_pot")).convert("RGBA")
    m = inner_mask(pot, (105, 110), dark=120, erode=3, ymin=30)
    fill = fill_from_mask(m)
    fill.save(wm("recipe_fill"))
    lo, hi = rows(m)
    print(f"task_wm_recipe_fill.png {pot.size}, Zeilen von unten {lo}..{hi}")
    made.append(wm("recipe_fill"))
    # Glanz auf dem Glas: zwei weiche senkrechte Streifen links, nur innerhalb der Innenform
    gl = Image.new("RGBA", pot.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(gl)
    box = m.getbbox()
    x0, y0, x1, y1 = box
    d.rounded_rectangle((x0 + 8, y0 + 10, x0 + 18, y1 - 22), 5, fill=(255, 255, 255, 110))
    d.rounded_rectangle((x0 + 25, y0 + 30, x0 + 30, y0 + 95), 3, fill=(255, 255, 255, 80))
    d.rounded_rectangle((x1 - 14, y0 + 20, x1 - 9, y0 + 60), 3, fill=(255, 255, 255, 60))
    gl.putalpha(Image.composite(gl.getchannel("A"), Image.new("L", pot.size, 0), m))
    gl.save(wm("recipe_gloss"))
    made.append(wm("recipe_gloss"))
    # Untersetzer: flaches Holzbrett (Ellipse) mit Kontur, Schattenstufe unten, Ring
    w, h = 190, 46
    t = Image.new("RGBA", (w * 2, h * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(t)
    d.ellipse((4, 14, w * 2 - 5, h * 2 - 5), fill=(92, 56, 32, 255), outline=INK + (255,), width=8)   # Kante
    d.ellipse((4, 4, w * 2 - 5, h * 2 - 22), fill=(158, 104, 62, 255), outline=INK + (255,), width=8)  # Oberseite
    d.ellipse((60, 22, w * 2 - 61, h * 2 - 40), outline=(118, 76, 44, 255), width=5)
    t = t.resize((w, h), Image.LANCZOS)
    t.save(wm("recipe_trivet"))
    # besser: der Untersetzer aus dem Motivblatt (Zelle 3), sofern zerlegt (orders_parts zerlegt das Blatt)
    cut3 = os.path.join(RAW, "cut", "trivet.png")
    if os.path.exists(cut3):
        S.passend(cut3, wm("recipe_trivet"), 190, 60, "mitte")
        defringe(wm("recipe_trivet"))
    made.append(wm("recipe_trivet"))
    # Klemmbrett mit Papier (Rezeptkarte); Stechpalme aus der alten Karte oben links
    w, h = 155, 270
    c = Image.new("RGBA", (w * 2, h * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(c)
    d.rounded_rectangle((4, 18, w * 2 - 5, h * 2 - 5), 26, fill=(120, 78, 46, 255), outline=INK + (255,), width=8)
    d.rounded_rectangle((12, h * 2 - 40, w * 2 - 13, h * 2 - 14), 14, fill=(98, 62, 36, 255))
    d.rectangle((28, 58, w * 2 - 29, h * 2 - 30), fill=(250, 244, 226, 255), outline=INK + (255,), width=6)
    d.rectangle((34, h * 2 - 52, w * 2 - 35, h * 2 - 37), fill=(226, 216, 192, 255))
    # Klammer
    d.rounded_rectangle((w - 62, 6, w + 62, 70), 16, fill=(176, 182, 190, 255), outline=INK + (255,), width=8)
    d.rounded_rectangle((w - 38, 44, w + 38, 60), 6, fill=(126, 132, 142, 255))
    d.ellipse((w - 13, 16, w + 13, 40), fill=(70, 74, 80, 255), outline=INK + (255,), width=4)
    c = c.resize((w, h), Image.LANCZOS)
    holly_src = os.path.join(RAW_MC, "cut", "recipe", "card.png")
    if os.path.exists(holly_src):
        old = Image.open(holly_src).convert("RGBA")
        k = old.width / 155
        hol = old.crop((0, 0, int(62 * k), int(62 * k))).resize((38, 38), Image.LANCZOS)
        # nur die Blaetter (gruen/rot), nicht das Papier der alten Karte
        hp = hol.load()
        for y in range(hol.height):
            for x in range(hol.width):
                r, g, b, a = hp[x, y]
                if r > 200 and g > 200 and b > 170:
                    hp[x, y] = (0, 0, 0, 0)
        c.alpha_composite(hol, (16, 20))
    c.save(wm("recipe_card"))
    made.append(wm("recipe_card"))
    return made


# ------------------------------------------------------------------ measure: Sichtfenster im Topf

def pot_edges(pot, y):
    a = pot.getchannel("A").load()
    xs = [x for x in range(pot.width) if a[x, y] > 128]
    return (xs[0], xs[-1]) if xs else (0, pot.width - 1)


def soil(draw, poly, base, rnd, dots):
    draw.polygon(poly, fill=base)
    xs = [p[0] for p in poly]
    ys = [p[1] for p in poly]
    for _ in range(dots):
        x = rnd.uniform(min(xs) + 3, max(xs) - 3)
        y = rnd.uniform(min(ys) + 3, max(ys) - 3)
        r = rnd.uniform(1.2, 2.6)
        shade = rnd.choice([-28, -18, 22])
        c = tuple(max(0, min(255, v + shade)) for v in base[:3]) + (255,)
        draw.ellipse((x - r, y - r, x + r, y + r), fill=c)


# Fenster: Zeilen von oben (Bild 120 x 100); der Baustein rechnet mit WinBottom = 14 und WinTop = 66 Zeilen von unten
WIN_TOP, WIN_BOTTOM = 34, 86


def measure_parts():
    made = []
    pot = Image.open(wm("measure_pot")).convert("RGBA")
    w, h = pot.size
    l0, r0 = pot_edges(pot, WIN_TOP)
    l1, r1 = pot_edges(pot, WIN_BOTTOM)
    inset = 14
    poly = [(l0 + inset, WIN_TOP), (r0 - inset, WIN_TOP), (r1 - inset + 2, WIN_BOTTOM), (l1 + inset - 2, WIN_BOTTOM)]
    S2 = 4
    big = [(x * S2, y * S2) for x, y in poly]
    rnd = random.Random(5)
    # Rahmen und trockene Erde
    win = Image.new("RGBA", (w * S2, h * S2), (0, 0, 0, 0))
    d = ImageDraw.Draw(win)
    frame = [(big[0][0] - 18, big[0][1] - 18), (big[1][0] + 18, big[1][1] - 18), (big[2][0] + 18, big[2][1] + 18), (big[3][0] - 18, big[3][1] + 18)]
    d.polygon(frame, fill=(150, 72, 34, 255), outline=INK + (255,))
    d.line(frame + [frame[0]], fill=INK + (255,), width=10, joint="curve")
    soil(d, big, (150, 110, 72, 255), rnd, 70)
    d.line(big + [big[0]], fill=INK + (255,), width=8, joint="curve")
    # Glas: ein schmaler Glanzstreifen
    d.line([(big[0][0] + 14, big[0][1] + 10), (big[3][0] + 18, big[3][1] - 12)], fill=(255, 255, 255, 70), width=8)
    win = win.resize((w, h), Image.LANCZOS)
    win.save(wm("measure_window"))
    made.append(wm("measure_window"))
    # nasse Erde: gleiche Innenform, dunkel, ohne Rahmen (wird von oben her gezeigt)
    wet = Image.new("RGBA", (w * S2, h * S2), (0, 0, 0, 0))
    d = ImageDraw.Draw(wet)
    soil(d, big, (66, 42, 28, 255), random.Random(9), 70)
    # Mask so, dass sie die Kontur des Fensters nicht ueberdeckt
    mk = Image.new("L", (w * S2, h * S2), 0)
    ImageDraw.Draw(mk).polygon(big, fill=255)
    mk = mk.filter(ImageFilter.MinFilter(9))
    wet.putalpha(Image.composite(wet.getchannel("A"), Image.new("L", wet.size, 0), mk))
    wet = wet.resize((w, h), Image.LANCZOS)
    wet.save(wm("measure_wet"))
    made.append(wm("measure_wet"))
    print(f"measure Fenster: Zeilen von unten {h - WIN_BOTTOM}..{h - WIN_TOP}, oben {l0 + inset}..{r0 - inset}")
    return made


# ------------------------------------------------------------------ matchlight: Schachtel mit Reibflaeche

def matchlight_parts():
    # 140 x 80; Reibflaeche oben (Zeilen 4..26 von oben), passt zur Trefferflaeche Strip = Box + (0 | 0,28), halbe Hoehe 0,13
    w, h, k = 140, 80, 4
    im = Image.new("RGBA", (w * k, h * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    body = (6 * k, 4 * k, (w - 6) * k, (h - 4) * k)
    d.rounded_rectangle(body, 7 * k, fill=(44, 92, 150, 255))
    d.rectangle((6 * k + 8, (h - 16) * k, (w - 6) * k - 8, (h - 4) * k - 10), fill=(32, 66, 112, 255))   # Schattenstufe
    # Reibflaeche: braun, koernig
    d.rounded_rectangle((6 * k, 4 * k, (w - 6) * k, 27 * k), 7 * k, fill=(104, 64, 40, 255))
    d.rectangle((6 * k, 16 * k, (w - 6) * k, 27 * k), fill=(104, 64, 40, 255))
    rnd = random.Random(3)
    for _ in range(420):
        x = rnd.uniform(9 * k, (w - 9) * k)
        y = rnd.uniform(6 * k, 25 * k)
        r = rnd.uniform(1.5, 4)
        c = rnd.choice([(70, 42, 26, 255), (134, 88, 56, 255), (58, 34, 22, 255)])
        d.ellipse((x - r, y - r, x + r, y + r), fill=c)
    d.line((6 * k, 27 * k, (w - 6) * k, 27 * k), fill=INK + (255,), width=3 * k)
    # Etikett: hell, mit kleiner Flamme (keine Schrift)
    d.rounded_rectangle((34 * k, 36 * k, 106 * k, 66 * k), 5 * k, fill=(246, 238, 214, 255), outline=INK + (255,), width=2 * k)
    fl = [(70 * k, 40 * k), (78 * k, 52 * k), (76 * k, 60 * k), (70 * k, 63 * k), (64 * k, 60 * k), (62 * k, 52 * k)]
    d.polygon(fl, fill=(232, 96, 40, 255), outline=INK + (255,))
    d.polygon([(70 * k, 50 * k), (73 * k, 56 * k), (70 * k, 61 * k), (67 * k, 56 * k)], fill=(255, 210, 80, 255))
    d.rounded_rectangle(body, 7 * k, outline=INK + (255,), width=4 * k)
    im = im.resize((w, h), Image.LANCZOS)
    im.save(wm("matchlight_box"))
    return [wm("matchlight_box")]


# ------------------------------------------------------------------ pullstart: Skala und Nadel

GREEN_LO, GREEN_HI = 0.58, 0.76        # wie WmPullstartMechanic.GreenLo/GreenHi


def ang(kv):
    """Winkel (mathematisch, Grad) der Nadel fuer kv in 0..1, wie im Baustein: 200 - kv * 220."""
    return 200 - kv * 220


def pullstart_parts():
    made = []
    k = 4
    w = h = 170
    c = w * k / 2
    im = Image.new("RGBA", (w * k, h * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    R = 66 * k
    d.ellipse((c - R, c - R, c + R, c + R), fill=(242, 238, 228, 255))      # neues Zifferblatt ueber dem alten

    def band(k0, k1, r_in, r_out, col):
        # PIL: Winkel im Uhrzeigersinn ab 3 Uhr, also -mathematisch
        a0, a1 = -ang(k0), -ang(k1)
        box_o = (c - r_out, c - r_out, c + r_out, c + r_out)
        d.pieslice(box_o, a0, a1, fill=col)

    ro, ri = 60 * k, 47 * k
    band(0.0, 1.0, ri, ro, (196, 194, 188, 255))
    band(GREEN_LO, GREEN_HI, ri, ro, (74, 186, 88, 255))
    band(0.86, 1.0, ri, ro, (206, 64, 50, 255))
    d.ellipse((c - ri, c - ri, c + ri, c + ri), fill=(242, 238, 228, 255))
    # Konturen des Bandes
    for r in (ri, ro):
        d.arc((c - r, c - r, c + r, c + r), -ang(0.0), -ang(1.0), fill=INK + (255,), width=3 * k)
    for kv in (0.0, 1.0, GREEN_LO, GREEN_HI):
        a = math.radians(ang(kv))
        d.line((c + math.cos(a) * ri, c - math.sin(a) * ri, c + math.cos(a) * ro, c - math.sin(a) * ro), fill=INK + (255,), width=3 * k)
    # Teilstriche innen
    for i in range(11):
        kv = i / 10
        a = math.radians(ang(kv))
        r2 = (38 if i % 5 == 0 else 41) * k
        d.line((c + math.cos(a) * (ri - 3 * k), c - math.sin(a) * (ri - 3 * k), c + math.cos(a) * r2, c - math.sin(a) * r2),
               fill=INK + (255,), width=(3 if i % 5 == 0 else 2) * k)
    im = im.resize((w, h), Image.LANCZOS)
    im.save(wm("pullstart_dial"))
    made.append(wm("pullstart_dial"))
    # Nadel: spitz, rot, Kontur; Drehpunkt 14 px ueber der Unterkante (Pivot 0,5 | 14/84)
    nw, nh = 18, 84
    n = Image.new("RGBA", (nw * k, nh * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(n)
    cx = nw * k / 2
    poly = [(cx, 2 * k), (cx + 5 * k, (nh - 14) * k), (cx + 4 * k, (nh - 3) * k), (cx - 4 * k, (nh - 3) * k), (cx - 5 * k, (nh - 14) * k)]
    d.polygon(poly, fill=(214, 44, 36, 255))
    d.line(poly + [poly[0]], fill=INK + (255,), width=2 * k, joint="curve")
    n = n.resize((nw, nh), Image.LANCZOS)
    n.save(wm("pullstart_needle"))
    made.append(wm("pullstart_needle"))
    return made


# ------------------------------------------------------------------ orders: Bon und Glasbecher

def orders_parts():
    made = []
    # Bon: helles Papier, gezackte Unterkante, Kontur (130 x 230)
    w, h, k = 130, 230, 4
    im = Image.new("RGBA", (w * k, h * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pts = [(4 * k, 4 * k), ((w - 4) * k, 4 * k), ((w - 4) * k, (h - 14) * k)]
    n = 9
    for i in range(n + 1):
        x = (w - 4) * k - i * (w - 8) * k / n
        y = (h - 4) * k if i % 2 else (h - 14) * k
        pts.append((x, y))
    pts.append((4 * k, (h - 14) * k))
    d.polygon(pts, fill=(250, 246, 232, 255))
    d.rectangle((4 * k, 4 * k, (w - 4) * k, 18 * k), fill=(232, 224, 204, 255))       # Falz unter der Klammer
    for y in (82, 152):
        d.line((14 * k, y * k, (w - 14) * k, y * k), fill=(214, 204, 184, 255), width=2 * k)
    d.line(pts + [pts[0]], fill=INK + (255,), width=3 * k, joint="curve")
    im = im.resize((w, h), Image.LANCZOS)
    im.save(wm("orders_slip"))
    made.append(wm("orders_slip"))
    # Glasbecher aus dem Motivblatt (Zelle 1) und seine Innenform als Fuellbild
    sheet = os.path.join(RAW, "sheet_mf.png")
    if os.path.exists(sheet):
        rand = os.path.join(RAW, "rand")
        os.makedirs(rand, exist_ok=True)
        src = Image.open(sheet).convert("RGB")
        m = 14
        cropped = os.path.join(rand, "sheet_mf.png")
        src.crop((m, m, src.width - m, src.height - m)).save(cropped)
        S.blatt(cropped, 3, 2, os.path.join(RAW, "cut"), ["mug", "clipboard", "trivet", "matchbox", "stake", "receipt"])
        mug = os.path.join(RAW, "cut", "mug.png")
        if os.path.exists(mug):
            S.passend(mug, wm("orders_cup"), 76, 84, "mitte")
            defringe(wm("orders_cup"))
            cup = Image.open(wm("orders_cup")).convert("RGBA")
            a = cup.getchannel("A")
            bx = a.getbbox()
            # Innenraum: von der Mitte des Glaskoerpers (links vom Henkel) aus fluten
            seed = (bx[0] + (bx[2] - bx[0]) * 2 // 5, (bx[1] + bx[3]) // 2)
            mk = inner_mask(cup, seed, dark=120, erode=2, ymin=bx[1] + 12)
            fill = fill_from_mask(mk, 0.25)
            fill.save(wm("orders_fill"))
            lo, hi = rows(mk)
            print(f"task_wm_orders_fill.png {cup.size}, Zeilen von unten {lo}..{hi}, Saat {seed}")
            made += [wm("orders_cup"), wm("orders_fill")]
    return made


def run(prev=None, what=None):
    made = []
    if what in (None, "scenes"):
        made += scenes()
    if what is None:
        fringes()
        made += orders_parts() + recipe_parts() + measure_parts() + matchlight_parts() + pullstart_parts()
        S.blick(os.path.join(RAW, "kontakt_mf.png"), [p for p in made if not p.endswith("_scene.png")])
        sc = [p for p in made if p.endswith("_scene.png")]
        if sc:
            S.blick(os.path.join(RAW, "kontakt_mf_szenen.png"), sc)
    return made


if __name__ == "__main__":
    os.makedirs(RAW, exist_ok=True)
    run(None, sys.argv[1] if len(sys.argv) > 1 else None)
