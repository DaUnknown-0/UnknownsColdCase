# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# winter_art.py - Objekte und Konsolen der Winterkarten aus den GPT-Boegen (D:\KI\sdcpp\villa_qwen\gpt\winter, je 4 x 3 auf
# Magenta, Stilvorlage: der Weihnachtsbogen von Hollowmere Winter). Jede Zelle wird ausgeschnitten, auf Weltmeter skaliert und so
# gesetzt, dass ihre Unterkante auf der Suedkante der Grundflaeche steht (schraege Aufsicht: das Objekt ragt nach Norden).
#
# SCHNITTSTELLE (gen_winter_map):
#   draw(kind, shp, i, ppm) -> (RGBA, wx, wy, base)   Objekt; wx/wy = Weltlage links unten, base = Fusslinie (Sortierung)
#   sprite(kind, ppm, height=None) -> RGBA             nur das Bild (fuer den Boden: Baeume, Liftstuetzen ...)
#   console(key, ppm) -> (RGBA, ax, ay) oder None      Konsole, Anker links unten = Konsolenpunkt
#   KINDS                                              bekannte Arten

import math
import random
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

QWEN = Path(r"D:\KI\sdcpp\villa_qwen")
GPT = QWEN / "gpt" / "winter"
if str(QWEN) not in sys.path:
    sys.path.insert(0, str(QWEN))
import angel_costume as AC  # noqa: E402

# Art -> (Bogen, Zelle, Hoehe des Bildes in m, Breite der Grundflaeche in m oder None = aus der Form)
KINDS = {
    # Glacier Lodge, innen
    "kamin": ("glacier_props_1", 0, 2.1, None), "tisch": ("glacier_props_1", 1, 1.25, None), "tisch_rund": ("glacier_props_1", 2, 1.3, None),
    "theke": ("glacier_props_1", 3, 1.45, None), "regal": ("glacier_props_1", 4, 1.9, None), "saunabank": ("glacier_props_1", 5, 1.3, None),
    "saunaofen": ("glacier_props_1", 6, 1.35, None), "trage": ("glacier_props_1", 7, 0.85, None), "skiregal": ("glacier_props_1", 8, 1.75, None),
    "verleih": ("glacier_props_1", 9, 1.55, None), "erstehilfe": ("glacier_props_1", 10, 1.5, None), "sessel": ("glacier_props_1", 11, 1.15, None),
    # Glacier Lodge, aussen
    "seilrad": ("glacier_props_2", 0, 2.2, None), "gondel": ("glacier_props_2", 1, 1.9, None), "kanone": ("glacier_props_2", 2, 2.4, None),
    "schneekanone": ("glacier_props_2", 3, 1.5, None), "windmesser": ("glacier_props_2", 4, 2.3, None), "diesel": ("glacier_props_2", 5, 1.35, None),
    "tanne": ("glacier_props_2", 6, 3.2, None), "tanne_klein": ("glacier_props_2", 7, 2.0, None), "schneemann": ("glacier_props_2", 8, 1.6, None),
    "wegweiser": ("glacier_props_2", 9, 1.8, None), "liftstuetze": ("glacier_props_2", 10, 4.2, None), "bank": ("glacier_props_2", 11, 1.45, None),
    # Krampus Market, Markt und Gassen
    "bude_gluehwein": ("krampus_props_1", 0, 2.3, None), "bude_lebkuchen": ("krampus_props_1", 1, 2.3, None),
    "bude_spielzeug": ("krampus_props_1", 2, 2.3, None), "maronistand": ("krampus_props_1", 3, 1.8, None),
    "baum": ("krampus_props_1", 4, 4.4, None), "karussell": ("krampus_props_1", 5, 2.9, None), "krampus": ("krampus_props_1", 6, 2.3, None),
    "krippe": ("krampus_props_1", 7, 2.0, None), "brunnen": ("krampus_props_1", 8, 1.7, None), "laterne": ("krampus_props_1", 9, 2.5, None),
    "bank_alt": ("krampus_props_1", 10, 1.1, None), "faesser": ("krampus_props_1", 11, 1.4, None),
    # Krampus Market, innen
    "ofen": ("krampus_props_2", 0, 2.0, None), "backtheke": ("krampus_props_2", 1, 1.45, None), "kessel": ("krampus_props_2", 2, 1.8, None),
    "wirtstisch": ("krampus_props_2", 3, 1.25, None), "uhrwerk": ("krampus_props_2", 4, 1.9, None), "hobelbank": ("krampus_props_2", 5, 1.45, None),
    "schublade": ("krampus_props_2", 6, 1.95, None), "hellebarde": ("krampus_props_2", 7, 2.1, None), "wartebank": ("krampus_props_2", 8, 1.2, None),
    "postschalter": ("krampus_props_2", 9, 1.65, None), "kirchenbank": ("krampus_props_2", 10, 1.25, None), "schreibpult": ("krampus_props_2", 11, 1.3, None),
}

# Glacier Lodge, Grafik-Durchgang 11.12. (Auftrag GK): Einzelbilder aus den H3-Boegen in glacier_art/ (Zuschnitt
# glacier_art/make_art.py nach glacier_art/cut/). Quelle "gk:<name>" = eine Datei, Zelle 0.
GK_CUT = Path(__file__).resolve().parent / "glacier_art" / "cut"
KINDS.update({
    # Stationen und Technik
    "wartebank": ("gk:wartebank", 0, 1.0, None), "werkzeugwand": ("gk:werkzeugwand", 0, 1.9, None),
    "ersatzrollen": ("gk:ersatzrollen", 0, 1.0, None), "schaltpult": ("gk:schaltpult", 0, 1.3, None),
    "monitorwand": ("gk:monitorwand", 0, 1.6, None), "oelfaesser": ("gk:oelfaesser", 0, 1.15, None),
    "kabeltrommel": ("gk:kabeltrommel", 0, 1.1, None), "werkbank": ("gk:werkbank", 0, 1.35, None),
    # Wetterstation und Pistenwacht
    "messhuette": ("gk:messhuette", 0, 1.6, None), "funkmast": ("gk:funkmast", 0, 3.6, None),
    "pistenplan": ("gk:pistenplan", 0, 1.9, None), "funktisch": ("gk:funktisch", 0, 1.25, None),
    "spinde": ("gk:spinde", 0, 2.0, None), "akja": ("gk:akja", 0, 0.8, None),
    "sondenregal": ("gk:sondenregal", 0, 1.8, None), "kaffeeecke": ("gk:kaffeeecke", 0, 1.45, None),
    # draussen
    "skistaender": ("gk:skistaender", 0, 1.6, None), "rodel": ("gk:rodel", 0, 0.75, None),
    "laterne_gl": ("gk:laterne_gl", 0, 2.4, None), "holzstapel": ("gk:holzstapel", 0, 1.6, None),
    "muelleimer": ("gk:muelleimer", 0, 1.1, None), "fangzaun": ("gk:fangzaun", 0, 1.1, None),
    "schlittschuhbank": ("gk:schlittschuhbank", 0, 1.0, None), "schneehaufen": ("gk:schneehaufen", 0, 1.1, None),
    "pistenstange": ("gk:pistenstange", 0, 1.6, None), "bande": ("gk:bande", 0, 0.9, None),
    # Felsen (nur Boden, winter_floor.rock_field_painted)
    "fels_0": ("gk:fels_0", 0, 3.0, None), "fels_1": ("gk:fels_1", 0, 2.2, None), "fels_2": ("gk:fels_2", 0, 2.2, None),
    "fels_3": ("gk:fels_3", 0, 3.0, None), "fels_4": ("gk:fels_4", 0, 1.6, None), "latsche": ("gk:latsche", 0, 1.0, None),
    "fels_6": ("gk:fels_6", 0, 1.3, None), "fels_7": ("gk:fels_7", 0, 2.4, None),
})
_CELLS = {}


def cells(sheet):
    if sheet not in _CELLS:
        if sheet.startswith("gk:"):
            p = GK_CUT / f"{sheet[3:]}.png"
            _CELLS[sheet] = [Image.open(p).convert("RGBA") if p.exists() else None]
            return _CELLS[sheet]
        p = GPT / f"{sheet}.png"
        _CELLS[sheet] = AC.cut_cells(str(p), 4, 3) if p.exists() else [None] * 12
    return _CELLS[sheet]


def has(kind):
    if kind not in KINDS:
        return False
    sheet, idx, _h, _w = KINDS[kind]
    return cells(sheet)[idx] is not None


def _clean(im):
    """Weiche Raender hart schneiden (das Spiel faerbt beim Hervorheben jeden Pixel mit Deckkraft ein)."""
    a = np.asarray(im.getchannel("A")).astype(np.uint8)
    a = np.where(a < 110, 0, 255).astype(np.uint8)
    out = im.copy()
    out.putalpha(Image.fromarray(a))
    return out


def sprite(kind, ppm, height=None, width=None, flip=False):
    sheet, idx, h, _w = KINDS[kind]
    c = cells(sheet)[idx]
    if c is None:
        return None
    if width is not None:
        w_px = max(1, int(round(width * ppm)))
        h_px = max(1, int(round(c.height * w_px / c.width)))
    else:
        h_px = max(1, int(round((height or h) * ppm)))
        w_px = max(1, int(round(c.width * h_px / c.height)))
    im = c.resize((w_px, h_px), Image.LANCZOS)
    if flip:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    return _clean(im)


def shape_bounds(shp):
    if shp[0] == "rect":
        return shp[1], shp[2], shp[3], shp[4]
    if shp[0] == "circle":
        return shp[1] - shp[3], shp[2] - shp[3], shp[1] + shp[3], shp[2] + shp[3]
    if shp[0] == "poly":
        xs = [p[0] for p in shp[1]]
        ys = [p[1] for p in shp[1]]
        return min(xs), min(ys), max(xs), max(ys)
    raise ValueError(shp)


def draw(kind, shp, i, ppm, height=None, flip=False):
    """Objekt fuer props[]: Bild auf die Grundflaeche gesetzt (mittig in x, Unterkante an der Suedkante)."""
    x0, y0, x1, y1 = shape_bounds(shp)
    _sheet, _idx, h, _w = KINDS[kind]
    foot_w = x1 - x0
    im = sprite(kind, ppm, height=height or h, flip=flip)
    # zu schmal fuer die Grundflaeche (Tische, Theke): auf die Breite strecken, Hoehe mitziehen
    if im.width < foot_w * ppm * 0.92:
        im = sprite(kind, ppm, width=foot_w * 1.0, flip=flip)
    pad = int(0.04 * ppm)
    canvas = Image.new("RGBA", (im.width + 2 * pad, im.height + pad), (0, 0, 0, 0))
    canvas.alpha_composite(im, (pad, 0))
    cx = (x0 + x1) / 2
    base = y0
    wx = cx - canvas.width / 2 / ppm
    wy = base - pad / ppm
    return canvas, wx, wy, base


# ------------------------------------------------------------------ Konsolen

# Konsolenname (zweiter Teil des Skeld-Schluessels) -> (Bogen, Zelle, Hoehe m)
CONSOLES_GLACIER = {
    "FixWiringConsole": ("glacier_consoles_1", 0, 1.05), "SwipeCardConsole": ("glacier_consoles_1", 1, 1.1),
    "UploadDataConsole": ("glacier_consoles_1", 2, 1.1), "DataConsole": ("glacier_consoles_1", 2, 1.1),
    "DivertPowerConsole": ("glacier_consoles_1", 3, 1.1), "SwitchConsole": ("glacier_consoles_1", 3, 1.0),
    "CalibrateConsole": ("glacier_consoles_1", 4, 1.15), "ChartCourseConsole": ("glacier_consoles_1", 5, 1.3),
    "CleanFilterConsole": ("glacier_consoles_1", 6, 1.0), "ShieldConsole": ("glacier_consoles_1", 7, 0.95),
    "StabilizeSteeringConsole": ("glacier_consoles_1", 8, 1.1), "UnlockManifoldsConsole": ("glacier_consoles_1", 9, 1.05),
    "AlignEngineConsole": ("glacier_consoles_1", 10, 1.0), "WeaponConsole": ("glacier_consoles_1", 11, 1.15),
    "GarbageConsole": ("glacier_consoles_2", 0, 1.0), "AirlockConsole": ("glacier_consoles_2", 0, 1.0),
    "FuelEngineConsole": ("glacier_consoles_2", 1, 1.2), "gasCanConsole": ("glacier_consoles_2", 2, 0.85),
    "MedBayConsole": ("glacier_consoles_2", 3, 1.05), "StartReactorConsole": ("glacier_consoles_2", 4, 1.4),
    "NoOxyConsole": ("glacier_consoles_2", 5, 1.7), "UpperHandConsole": ("glacier_consoles_2", 6, 1.2),
    "LowerHandConsole": ("glacier_consoles_2", 6, 1.2), "FixCommsConsole": ("glacier_consoles_2", 7, 1.9),
    "EmergencyButton": ("glacier_consoles_2", 8, 1.5), "SurveillanceConsole": ("glacier_consoles_2", 9, 1.25),
    "AdminTable": ("glacier_consoles_2", 10, 1.0), "FreeplayLaptop": ("glacier_consoles_2", 11, 0.8),
}
# gleiche Zellen-Reihenfolge wie Glacier (Boegen krampus_consoles_1/2)
CONSOLES_KRAMPUS = {k: (v[0].replace("glacier_", "krampus_"), v[1], v[2]) for k, v in CONSOLES_GLACIER.items()}
CONSOLES_KRAMPUS.update({"EmergencyButton": ("krampus_consoles_2", 8, 1.6), "NoOxyConsole": ("krampus_consoles_2", 5, 1.2),
                         "FixCommsConsole": ("krampus_consoles_2", 7, 1.6), "ChartCourseConsole": ("krampus_consoles_1", 5, 1.45)})
CONSOLE_SETS = {"glacier": CONSOLES_GLACIER, "krampus": CONSOLES_KRAMPUS}

# Glacier Lodge seit 11.12.: jede Konsole passt zu ihrer Aufgabe. Diese Tabellen gelten nur fuer Glacier und stehen VOR
# CONSOLES_GLACIER (die bleibt unveraendert, Krampus Market leitet seine Tabelle davon ab). Erst der volle Schluessel,
# dann der Konsolenname.
GK_CONSOLE_KEYS = {
    "Reactor/UnlockManifoldsConsole/2": ("gk:con_brake", 0, 1.25),       # Release the Cable Brakes: Bremszange, drei Hebel
    "Reactor/StartReactorConsole/2": ("gk:con_gearbox", 0, 1.25),        # Restart the Lift: offenes Getriebe
    "Weapons/WeaponConsole/0": ("gk:con_cannondesk", 0, 1.25),           # Fire the Snow Cannons: Steuerpult
    "Reactor/UpperHandConsole/0": ("glacier_consoles_1", 9, 1.15),       # Runaway Gondola: Notbrems-Handrad
    "Reactor/LowerHandConsole/1": ("glacier_consoles_1", 9, 1.15),
    "LowerEngine/AlignEngineConsole/1": ("gk:con_saunabucket", 0, 0.95), # Sauna: Aufgusseimer mit Kelle
    "Storage/gasCanConsole/0": ("gk:con_chopblock", 0, 1.0),             # Holz: Hackklotz mit Axt
    "Admin/UploadDataConsole/0": ("gk:con_riskboard", 0, 1.5),           # Abgabe Schneebericht: Lawinentafel
    "Electrical/CalibrateConsole/0": ("gk:con_pullgen", 0, 1.0),         # Start the Generator: Aggregat mit Seilzug
    "Electrical/DivertPowerConsole/0": ("gk:con_patchpanel", 0, 1.3),    # Route the Power: Stecktafel
    "MedBay/MedBayConsole/0": ("gk:con_teakettle", 0, 1.0),              # Brew the Rescue Tea
    "MedBay/MedScanner/0": ("gk:con_heatlamp", 0, 1.5),                  # Warm-Up Check: Waermelampe mit Matte
    "Storage/AirlockConsole/0": ("gk:con_chute", 0, 1.2),                # Take Out the Trash: Muellschacht
}
GK_CONSOLE_NAMES = {
    "FixWiringConsole": ("gk:con_icebox", 0, 1.15),                      # Thaw the Junction Boxes: vereister Kasten
    "UploadDataConsole": ("gk:con_snowstake", 0, 1.5),                   # Messpunkt: Schneepegel mit Sonde
    "DataConsole": ("gk:con_snowstake", 0, 1.5),
    "DivertPowerConsole": ("glacier_consoles_2", 6, 1.1),                # Zielraum: Hebelschalter (vorher Notbremse)
}


def _console_img(sheet, idx, h, ppm):
    cs = cells(sheet)
    if idx >= len(cs) or cs[idx] is None:
        return None
    c = cs[idx]
    h_px = max(1, int(round(h * ppm)))
    w_px = max(1, int(round(c.width * h_px / c.height)))
    return _clean(c.resize((w_px, h_px), Image.LANCZOS))


def console(key, ppm, mapkey):
    """Konsolenbild fuer einen Skeld-Schluessel ("Room/Name/i") oder einen Sondernamen; Anker = Mitte unten (etwas angehoben)."""
    table = CONSOLE_SETS.get(mapkey, {})
    name = key.split("/")[1] if "/" in key else key
    if mapkey == "glacier" and (key in GK_CONSOLE_KEYS or name in GK_CONSOLE_NAMES):
        sheet, idx, h = GK_CONSOLE_KEYS.get(key) or GK_CONSOLE_NAMES[name]
        im = _console_img(sheet, idx, h, ppm)
        if im is not None:
            return im, im.width / 2, 0.06 * ppm
    if name not in table:
        return None
    sheet, idx, h = table[name]
    im = _console_img(sheet, idx, h, ppm)
    if im is None:
        return None
    return im, im.width / 2, 0.06 * ppm


def medscanner(ppm, night=False):
    """Scanner-Platte zum Draufstellen (flach, keine Zelle): runde Platte mit Leuchtring."""
    s = int(0.9 * ppm)
    im = Image.new("RGBA", (s, int(s * 0.62)), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    w, h = im.size
    d.ellipse([2, h * 0.18, w - 2, h - 2], fill=(70, 76, 90, 255), outline=(20, 22, 30, 255), width=max(2, int(ppm * 0.02)))
    d.ellipse([w * 0.12, h * 0.28, w * 0.88, h * 0.86], fill=(120, 200, 240, 255) if not night else (90, 170, 230, 255), outline=(30, 60, 90, 255), width=max(2, int(ppm * 0.015)))
    d.ellipse([w * 0.3, h * 0.42, w * 0.7, h * 0.72], fill=(190, 236, 255, 255))
    return im, w / 2, 0.08 * ppm


# ------------------------------------------------------------------ alle Konsolen-Bilder einer Karte (gen_winter_map.render_consoles)

def camera(ppm, on, night=False):
    """Ueberwachungskamera an einem kurzen Mast mit Schneehaube; on = rote Lampe an. Anker = Mastfuss."""
    W, H = int(0.6 * ppm), int(1.5 * ppm)
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    ol = (20, 22, 30, 255)
    lw = max(2, int(ppm * 0.02))
    cx = W * 0.4
    d.rectangle([cx - ppm * 0.03, H * 0.35, cx + ppm * 0.03, H - 2], fill=(90, 96, 108, 255), outline=ol, width=lw)
    d.rectangle([cx - ppm * 0.1, H - ppm * 0.06, cx + ppm * 0.1, H - 2], fill=(70, 74, 84, 255), outline=ol, width=lw)
    d.rectangle([cx - ppm * 0.16, H * 0.22, cx + ppm * 0.22, H * 0.38], fill=(220, 224, 230, 255), outline=ol, width=lw)
    d.ellipse([cx + ppm * 0.14, H * 0.24, cx + ppm * 0.26, H * 0.36], fill=(40, 60, 90, 255), outline=ol, width=lw)
    d.ellipse([cx - ppm * 0.12, H * 0.24, cx - ppm * 0.06, H * 0.29], fill=(255, 40, 30, 255) if on else (90, 30, 30, 255))
    d.rectangle([cx - ppm * 0.19, H * 0.19, cx + ppm * 0.25, H * 0.23], fill=(236, 242, 250, 255) if not night else (150, 160, 196, 255), outline=ol, width=max(1, lw // 2))
    return _clean(im), cx, 0.04 * ppm


DOOR_PALETTE = {
    "glacier": dict(WALNUT="#a8743e", WALNUT_L="#c8915a", WALNUT_D="#74502a", FRAME="#5e3e22", IRON="#2c2e34", IRON_L="#5a5e68", BRASS="#c09a50"),
    "krampus": dict(WALNUT="#7a3a2c", WALNUT_L="#9a5040", WALNUT_D="#52261c", FRAME="#3e2418", IRON="#24242a", IRON_L="#4e4e58", BRASS="#c8a050"),
}


def render_all(ctx, ppm, door_slots, art):
    import villa_console_art as VCA
    import villa_consoles as VC
    import villa_doors as VD
    from museum_art import hexc
    night = art == "krampus"
    out = {}
    for key in sorted(ctx.consoles):
        name = key.split("/")[1]
        if name == "MedScanner" and not (art == "glacier" and key in GK_CONSOLE_KEYS and console(key, ppm, art)):
            out[key] = medscanner(ppm, night)
            continue
        r = console(key, ppm, art)
        if r is None:
            print(f"WARN no console art for {key}")
            continue
        out[key] = r
    for special in ("EmergencyButton", "SurveillanceConsole", "AdminTable", "FreeplayLaptop"):
        r = console(special, ppm, art)
        if r is not None:
            out[special] = r
    for vid in ctx.layout.VENTS:
        frames = VCA.grate_frames(ppm, seed=vid)
        out[f"Vent/{vid}"] = frames[0]
        for k, fr in enumerate(frames[1:], 1):
            out[f"Vent/{vid}/{k}"] = fr
    pal = DOOR_PALETTE.get(art, {})
    saved = {k: getattr(VD, k) for k in pal}
    for k, v in pal.items():
        setattr(VD, k, hexc(v))
    VD.WALL_T = 0.5
    VD.FACE_Y0 = -0.25
    orig = VD.Canvas.text

    def text(self, x, y, s_, size_m, fill, anchor="mm"):                             # Sturz-Inschrift der Villa weglassen
        if s_ == "HOLLOWMERE":
            return
        orig(self, x, y, s_, size_m, fill, anchor)
    VD.Canvas.text = text
    try:
        for slot in door_slots:
            side = slot["label"].split("-")[1]
            frames = [VC.clean(f) for f in VD.door_frames("wood", "x" if side in "EW" else "y", ppm)]
            out[f"Door/{slot['label']}"] = frames[0]
            for k, fr in enumerate(frames[1:], 1):
                out[f"Door/{slot['label']}/{k}"] = fr
    finally:
        VD.Canvas.text = orig
        for k, v in saved.items():
            setattr(VD, k, v)
    for i in range(len(ctx.layout.CAMERAS)):
        out[f"Camera/{i}"] = camera(ppm, False, night)
        out[f"Camera/{i}/on"] = camera(ppm, True, night)
    return out
