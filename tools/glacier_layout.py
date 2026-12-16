# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# glacier_layout.py - Glacier Lodge: Grundriss der Graybox (Fassung 2 aus dem Winterkarten-Artefakt, abgenommen 05.11.2026).
#
# Berghang in drei Terrassen: unten Tal mit Gondel-Talstation, Bergwacht, Skiverleih, Eisbahn und Schneekanonenhof, in der
# Mitte die grosse Huette mit Bar, Sauna, Pistenwacht, Liftwarte und Generator, oben Lawinenplattform, Wetterstation und
# Bergstation. Serpentine und Piste verbinden Tal und Huette, ein Weg fuehrt nach oben.
#
# Alle Masse stehen hier wie im Artefakt (SVG: x nach rechts, y nach UNTEN, Karte 44 x 30 m) und werden beim Laden in
# Weltmeter umgerechnet (x Osten, y Norden, Mitte 0/0). Abweichungen vom Artefakt (fuer die Begehbarkeit):
#   - Bergwacht unten und Skiverleih oben je 0,3/0,5 m kleiner, damit der Gang dazwischen 1,5 m breit ist.
#   - Verbindungsweg vom Gipfelweg zur Lawinenplattform (sonst nur ueber die Piste erreichbar).
#   - Bergstation von Westen betreten (der Weg des Artefakts lief durch ihre Suedwand, darunter liegen Bar und
#     Liftwarte zu dicht).
#   - Liftwarte und Generator innen verbunden, Westtuer des Generators entfaellt (fuehrte ins Leere).
#   - Tueren nur an Raeumen mit Tuersystem der Skeld; Pistenwacht, Talstation, Wetter- und Bergstation haben Durchgaenge.

import math

KEY = "glacier"
ART = "glacier"                         # Grafik: winter_floor/winter_art (sonniger Wintertag, User 06.11.)
DISPLAY_NAME = "Glacier Lodge"
ICON_TEXT = "GL"
WALL = 0.5
CORNER = 1.2
BOUNDS = (-22.0, -15.0, 22.0, 15.0)


def W(x, y):
    """Artefakt (SVG) -> Welt."""
    return (round(x - 22.0, 3), round(15.0 - y, 3))


def R(x, y, w, h):
    """SVG-Rechteck (x, y, Breite, Hoehe) -> Welt (x0, y0, x1, y1)."""
    return (round(x - 22.0, 3), round(15.0 - (y + h), 3), round(x + w - 22.0, 3), round(15.0 - y, 3))


def op(side, s, kind="gap", half=1.25, to=None):
    """Oeffnung auf einer Seite: s ist die SVG-Koordinate entlang der Wand (N/S: x, O/W: y); to = explizites Ende."""
    if side in "NS":
        a, b = (s - 22.0 - half, s - 22.0 + half) if to is None else (s - 22.0, to - 22.0)
    else:
        a, b = (15.0 - s - half, 15.0 - s + half) if to is None else (15.0 - to, 15.0 - s)
    return (side, round(min(a, b), 3), round(max(a, b), 3), kind)


def path(w, pts):
    return (w, [W(*p) for p in pts])


def bezier(p0, c1, c2, p1, n=14):
    out = []
    for i in range(n + 1):
        t = i / n
        u = 1 - t
        out.append((u ** 3 * p0[0] + 3 * u * u * t * c1[0] + 3 * u * t * t * c2[0] + t ** 3 * p1[0],
                    u ** 3 * p0[1] + 3 * u * u * t * c1[1] + 3 * u * t * t * c2[1] + t ** 3 * p1[1]))
    return out


# key, Name, System, Innenraum, Oeffnungen (Seite, von, bis, "door"|"gap")
BUILDINGS = [
    ("weather", "Weather Station", "Comms", R(27, 1, 7, 6), [op("S", 30)]),
    ("summit", "Summit Station", "Nav", R(35, 1, 8, 8), [op("W", 6.6, to=8.8)]),
    ("patrol", "Ski Patrol HQ", "Admin", R(8, 10.5, 6, 5), [op("S", 11)]),
    ("lodge", "Lodge Hall", "Cafeteria", R(15, 10.5, 12, 9),
     [op("W", 16.0, "door"), op("E", 13, "door"), op("E", 18), op("S", 21, "door"), op("N", 24, "door")]),
    ("bar", "Apres Bar", "UpperEngine", R(28, 10.5, 7, 5), [op("W", 13), op("E", 13, "door")]),
    ("sauna", "Sauna", "LowerEngine", R(28, 16.5, 5, 3.5), [op("W", 18, "door")]),
    ("booth", "Lift Control", "Security", R(36.5, 10.5, 6.5, 4.5), [op("W", 13, "door"), op("S", 39.75)]),
    ("generator", "Generator Hut", "Electrical", R(36.5, 15.5, 6.5, 4), [op("N", 39.75), op("S", 39.5, "door")]),
    ("valley", "Valley Station", "Reactor", R(1, 21.5, 9, 7.5), [op("N", 3.4, to=7.2), op("E", 25.65)]),
    ("rescue", "Mountain Rescue", "MedBay", R(11, 21.5, 6, 2.9), [op("S", 14, "door")]),
    ("rental", "Ski Rental", "Storage", R(11, 26.9, 6, 2.7), [op("N", 14, "door")]),
]

# offene Flaechen: key, Name, System, Form
CLEARINGS = [
    ("avalanche", "Avalanche Pad", "LifeSupp", ("rect",) + R(18.5, 1, 7.5, 6)),
    ("rink", "Ice Rink", "Shields", ("rect",) + R(18, 21.5, 9, 7.5)),
    ("snowyard", "Snow Cannon Yard", "Weapons", ("rect",) + R(28, 22, 9.5, 7)),
]
ICE = [("rink", CLEARINGS[1][3])]

_PISTE = bezier((21, 6.5), (17, 8.4), (12, 9.4), (7.5, 9.2))[:-1] + \
    bezier((7.5, 9.2), (3.0, 9.0), (2.2, 11.5), (2.4, 15))[:-1] + \
    bezier((2.4, 15), (2.6, 18.5), (3.4, 19.5), (4.4, 21.5))

PATHS = [
    path(2.2, [(6, 21.5), (6, 19.6), (3.6, 17.4), (9.8, 16.6), (15, 16.6)]),   # Serpentine Tal -> Huette
    path(1.8, [(10, 25.65), (18, 25.65)]),                                    # Talstation -> Gang -> Eisbahn
    path(2.0, [(21, 19.5), (21, 21.5)]),                                      # Huette S -> Eisbahn
    path(2.0, [(24, 10.5), (24, 8.6), (30, 8.6), (30, 7)]),                   # Huette N -> Wetterstation
    path(2.0, [(24, 8.6), (24, 6.4)]),                                        # Abzweig Lawinenplattform
    path(2.0, [(30, 8.6), (35.2, 7.7)]),                                      # -> Bergstation (Westeingang)
    path(1.6, [(35, 13), (36.5, 13)]),                                        # Bar -> Liftwarte
    path(1.8, [(39.5, 19.5), (39.5, 23.2), (37, 23.2)]),                      # Generator -> Schneekanonenhof
    path(1.6, [(27, 25.5), (28, 25.5)]),                                      # Eisbahn -> Schneekanonenhof
    path(2.0, _PISTE),                                                        # Piste durch die Felsen
]

ROCKS = [
    ("poly", [W(*p) for p in [(0, 0), (17.4, 0), (17.4, 7.6), (13, 8.4), (7, 8), (0, 8.6)]]),
    ("poly", [W(*p) for p in [(38.4, 24.4), (44, 21), (44, 30), (38.4, 30)]]),
]


def _line_quad(a, b, half):
    (x0, y0), (x1, y1) = W(*a), W(*b)
    dx, dy = x1 - x0, y1 - y0
    n = math.hypot(dx, dy)
    nx, ny = -dy / n * half, dx / n * half
    return ("poly", [(x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)])


# nur Optik: Gondelseile von den Seilraedern der Tal- und Bergstation nach Norden (verlassen die Karte oben)
# Seit 10.12. faehrt die Gondel (GlacierGondola.cs): die gemalten "cabins" deckt sie im Spiel mit Bodenflicken ab. Wer den
# Boden neu rechnet oder CABLE aendert, laesst danach tools/gondola/make_gondola_art.py laufen (Flicken neu, Abgleich am Rand).
CABLE = {"lines": [[W(5.5, 25.0), W(5.5, -1.0)], [W(39.0, 5.0), W(39.0, -1.0)]],
         "pylons": [W(5.5, 16.0), W(5.5, 5.0)],
         "cabins": [W(5.5, 12.1), W(5.5, 7.9)]}
DECO_AREAS = [("cable", _line_quad((5.5, 25), (5.5, 0), 0.07), (40, 46, 58)),
              ("cable", _line_quad((39, 5), (39, 0), 0.07), (40, 46, 58))]

SPAWN = W(21, 16.6)
SPAWN_RADIUS = 1.4
EMERGENCY = W(21, 15)                    # Alarmglocke am Kamin
SURVEILLANCE = W(41.6, 11.4)             # Liftwarte
ADMIN_TABLE = W(12.2, 13.0)              # Pistenplan in der Pistenwacht
FREEPLAY = W(25.6, 18.6)
FIXED = {
    "Reactor/UpperHandConsole/0": W(2.4, 23.0),       # Runaway Gondola: Notbremse Talstation
    "Reactor/LowerHandConsole/1": W(41.6, 2.4),       # Runaway Gondola: Notbremse Bergstation
    "LifeSupp/NoOxyConsole/0": W(20.4, 2.8),          # Avalanche Warning: Lawinenkanone
    "Admin/NoOxyConsole/1": W(28.6, 2.6),             # Avalanche Warning: Wetterstation
    "Electrical/SwitchConsole/0": W(42.2, 17.6),      # Blackout: Sicherungskasten (Platz seit 12/2026 in TASK_REWORK)
    "Comms/FixCommsConsole/0": W(42.2, 7.4),          # Frozen Antenna (Platz seit 12/2026 in TASK_REWORK)
    "MedBay/MedScanner/0": W(16.2, 22.4),             # (Platz seit 12/2026 in TASK_REWORK)
    "Admin/SwipeCardConsole/0": W(8.8, 27.8),         # Skipass entwerten an der Talstation (Artefakt)
}
# Task-Umzuege (Assets/TaskRework, 12/2026): ueberschreiben die Plaetze aus FIXED und der automatischen Verteilung erst
# am Ende von place_consoles, damit alle anderen Konsolen dort bleiben, wo der Boden sie erwartet. Weltmeter.
TASK_REWORK = {
    "Nav/FixWiringConsole/3": (-6.85, -7.05),         # Summit Station -> Mountain Rescue, Nordwand neben dem Erste-Hilfe-Kasten
    "MedBay/MedScanner/0": (-5.55, -8.9),             # abgerueckt in die Suedostecke (sonst 1,2 m neben dem Kabelkasten)
    "Nav/UploadDataConsole/0": (20.45, 1.3),          # Summit Station -> Lift Control, Ostwand
    "Comms/FixCommsConsole/0": (5.55, 10.2),          # Frozen Antenna an die Wetterstation, Westwand
    "Electrical/FixWiringConsole/0": (20.45, -2.35),  # Generator Hut: tauscht mit dem Sicherungskasten (Upload stand 1,5 m daneben)
    "Electrical/SwitchConsole/0": (20.45, -3.95),     # Sicherungskasten in die Suedostecke
    "Storage/AirlockConsole/0": (-7.6, -13.5),        # Ski Rental: Suedwand zwischen Skiregal und Theke (stand 1,1 m neben dem Kabelkasten)
}
VENTS = {
    0: W(9.2, 11.6), 1: W(3, 27.5), 2: W(14, 23), 3: W(13.5, 28.4),
    4: W(16.69, 18.58), 5: W(22.5, 27.5), 6: W(29.35, 18.4), 7: W(32, 26.5),
    8: W(23.80, 4.01), 9: W(31, 3), 10: W(40.5, 4), 11: W(40, 12.5),
}
VENT_NETS = [[0, 1, 2, 3], [4, 5, 6, 7], [8, 9, 10, 11]]
VENT_BRIDGES = []
CAMERAS = [W(9.5, 18.6), W(27.5, 8.6), W(20.4, 20.6), W(39.5, 21.5)]
VIEW_SPOTS = [SPAWN, W(5.5, 25), W(39, 5), W(22.5, 25), W(11, 13)]

# ------------------------------------------------------------------ Ausstattung (Graybox-Bloecke)
PROPS = [
    ("kamin", ("rect",) + R(20, 10.5, 2, 0.8), "opaque"),
    ("tisch", ("rect",) + R(16.2, 12.6, 3, 0.8), "glass"),
    ("tisch", ("rect",) + R(22.8, 12.6, 3, 0.8), "glass"),
    ("theke", ("rect",) + R(29.8, 11.0, 3.4, 0.6), "glass"),
    ("saunabank", ("rect",) + R(29.8, 19.2, 3, 0.6), "glass"),
    ("seilrad", ("circle",) + W(5.5, 25) + (0.8,), "opaque"),
    ("seilrad", ("circle",) + W(39, 5) + (0.8,), "opaque"),
    ("kanone", ("circle",) + W(22.6, 3.4) + (0.6,), "opaque"),
    ("schneekanone", ("circle",) + W(31, 24.6) + (0.45,), "glass"),
    ("schneekanone", ("circle",) + W(35, 27.4) + (0.45,), "glass"),
    ("skiregal", ("rect", -16.9, -13.85, -15.2, -13.4), "glass"),      # seit 11.12. in der Talstation (im Verleih steht die Wachsbank)
    ("trage", ("rect",) + R(11.4, 21.8, 1.6, 0.6), "glass"),
    ("windmesser", ("circle",) + W(33, 5.6) + (0.3,), "glass"),
    ("diesel", ("rect",) + R(40.8, 16.0, 1.8, 1.0), "glass"),
    # Ausstattung seit dem Grafik-Durchgang 06.11. (Huette, Bar, Sauna, Rettung, Verleih, Stationen, Plaetze)
    ("regal", ("rect",) + R(15.6, 10.6, 2.2, 0.5), "glass"),
    ("sessel", ("rect",) + R(18.2, 11.6, 1.0, 0.7), "glass"),
    ("sessel", ("rect",) + R(22.8, 11.6, 1.0, 0.7), "glass"),
    ("tisch_rund", ("circle",) + W(17.2, 17.6) + (0.75,), "glass"),
    ("tisch_rund", ("circle",) + W(32.6, 13.6) + (0.7,), "glass"),
    ("saunaofen", ("rect",) + R(31.6, 16.8, 1.0, 0.7), "glass"),
    ("erstehilfe", ("rect",) + R(13.6, 21.7, 1.2, 0.45), "glass"),
    ("verleih", ("rect",) + R(14.6, 28.6, 1.8, 0.55), "glass"),
    ("gondel", ("rect",) + R(38.3, 2.3, 1.4, 1.0), "glass"),            # haengt am Seil der Bergstation
    ("schneemann", ("circle",) + W(25.0, 2.0) + (0.35,), "glass"),
    ("schneemann", ("circle",) + W(36.4, 28.0) + (0.35,), "glass"),
    ("bank", ("rect",) + R(19.0, 6.2, 1.6, 0.5), "glass"),
    ("bank", ("rect",) + R(28.6, 22.6, 1.6, 0.5), "glass"),
    ("wegweiser", ("circle",) + W(25.4, 9.6) + (0.15,), "glass"),
    ("wegweiser", ("circle",) + W(4.6, 20.2) + (0.15,), "glass"),
    ("tanne_klein", ("circle",) + W(26.2, 2.0) + (0.3,), "glass"),
    ("tanne_klein", ("circle", 5.55, -13.5, 0.3), "deco"),             # vorher auf der Eisflaeche (Ecke unten links)
]

# ------------------------------------------------------------------ Grafik-Durchgang 11.12.2026 (Auftrag GK)
# Konsolenplaetze der automatischen Verteilung festgeschrieben (Stand vor dem Durchgang): neue Moebel aendern sonst die
# freie Flaeche und damit die Plaetze. Gilt ueber TASK_REWORK (zuletzt angewandt); verschobene Konsolen stehen darunter.
GK_PINS = {
    "Admin/FixWiringConsole/2": (-8.59, 3.95), "Admin/SwipeCardConsole/0": (-13.2, -12.8),
    "Admin/UploadDataConsole/0": (-13.41, 0.05), "Cafeteria/DataConsole/2": (-3.59, 3.95),
    "Cafeteria/FixWiringConsole/4": (4.45, 0.56), "Cafeteria/GarbageConsole/2": (-6.45, 0.49),
    "Comms/DivertPowerConsole/1": (11.45, 13.42), "Comms/UploadDataConsole/1": (11.45, 8.55),
    "Electrical/CalibrateConsole/0": (15.05, -3.31), "Electrical/DivertPowerConsole/0": (16.11, -1.05),
    "Electrical/FixWiringConsole/0": (20.45, -2.35), "Electrical/UploadDataConsole/0": (18.94, -3.95),
    "LifeSupp/CleanFilterConsole/0": (-0.47, 8.55), "LifeSupp/DivertPowerConsole/1": (-2.95, 9.68),
    "LifeSupp/GarbageConsole/0": (0.82, 13.45), "LowerEngine/AlignEngineConsole/1": (6.55, -4.45),
    "LowerEngine/DivertPowerConsole/1": (10.45, -3.25), "LowerEngine/FuelEngineConsole/0": (7.15, -2.05),
    "MedBay/MedBayConsole/0": (-10.45, -7.96), "Nav/ChartCourseConsole/0": (15.52, 13.45),
    "Nav/DivertPowerConsole/1": (17.64, 13.45), "Nav/FixWiringConsole/3": (-6.85, -7.05),
    "Nav/StabilizeSteeringConsole/0": (16.2, 6.55), "Nav/UploadDataConsole/0": (20.45, 1.3),
    "Reactor/StartReactorConsole/2": (-15.18, -7.05), "Reactor/UnlockManifoldsConsole/2": (-12.55, -9.24),
    "Security/DivertPowerConsole/1": (15.05, 0.61), "Security/FixWiringConsole/5": (15.05, 3.65),
    "Shields/DivertPowerConsole/1": (4.45, -12.03), "Shields/ShieldConsole/0": (4.45, -8.1),
    "Storage/AirlockConsole/0": (-7.6, -13.5), "Storage/FixWiringConsole/1": (-10.45, -12.6),
    "Storage/gasCanConsole/0": (-5.55, -12.54), "UpperEngine/AlignEngineConsole/0": (11.83, 3.95),
    "UpperEngine/DivertPowerConsole/1": (6.55, 3.5), "UpperEngine/FuelEngineConsole/0": (10.64, 0.05),
    "Weapons/DivertPowerConsole/1": (14.95, -11.32), "Weapons/UploadDataConsole/1": (13.31, -7.55),
    "Weapons/WeaponConsole/0": (9.08, -7.55),
}
GK_MOVED = {
    "Storage/FixWiringConsole/1": (-10.8, -12.6),     # Ski Rental: 0,35 m nach Westen, Platz fuer die Wachsbank (2-m-Abstand)
    "Storage/AirlockConsole/0": (-7.35, -13.45),      # Ski Rental: 0,26 m nach Osten, ebenso
}
TASK_REWORK = {**GK_PINS, **TASK_REWORK, **GK_MOVED}


def Q(x0, y0, x1, y1):
    """Rechteck in Weltmetern (x0, y0 = Suedwestecke; y0 ist die Fusslinie des Bildes)."""
    return ("rect", x0, y0, x1, y1)


# Ausstattung je Raum. "glass" = Fussflaeche sperrt den Weg; "deco" = steht im Schnee neben dem Weg (nicht begehbar).
GK_PROPS = [
    # Valley Station: Warteplatz, Werkbank, Skiregal an der Suedwand, Werkzeugwand und Ersatzrollen
    ("werkbank", Q(-20.9, -13.85, -19.5, -13.4), "glass"),
    ("wartebank", Q(-19.1, -13.85, -17.2, -13.4), "glass"),
    ("werkzeugwand", Q(-14.3, -7.3, -12.75, -6.7), "glass"),
    ("ersatzrollen", Q(-20.9, -11.45, -19.85, -11.0), "glass"),
    # Summit Station: Werkzeugwand, Wartebank, Ersatzrollen, Kabeltrommel (Bahnsteig, Parkplatz und Seil bleiben frei)
    ("werkzeugwand", Q(13.3, 13.35, 14.85, 13.95), "glass"),
    ("wartebank", Q(13.4, 10.6, 15.2, 11.05), "glass"),
    ("ersatzrollen", Q(19.55, 6.35, 20.7, 6.8), "glass"),
    ("kabeltrommel", Q(19.6, 8.3, 20.6, 8.75), "glass"),
    # Lift Control: Schaltpult und Monitorwand an der Nordwand
    ("schaltpult", Q(15.95, 3.85, 17.55, 4.4), "glass"),
    ("monitorwand", Q(17.7, 3.95, 18.85, 4.4), "glass"),
    # Generator Hut: Oelfaesser, Kabeltrommel mitten im Raum (beidseitig 2 m Platz)
    ("oelfaesser", Q(14.6, -1.95, 15.55, -1.5), "glass"),
    ("kabeltrommel", Q(17.0, -2.75, 17.9, -2.3), "glass"),
    # Weather Station: Messhuette im Messfeld, Funkmast
    ("messhuette", Q(7.4, 9.9, 8.3, 10.3), "glass"),
    ("funkmast", Q(10.0, 13.35, 10.8, 13.8), "glass"),
    # Ski Patrol HQ: Spinde, Pistenplan, Sondenregal (Nordwand), Rettungsschlitten, Funktisch, Kaffeeecke
    ("spinde", Q(-13.95, 4.0, -12.55, 4.45), "glass"),
    ("pistenplan", Q(-11.7, 4.05, -10.1, 4.45), "glass"),
    ("sondenregal", Q(-9.95, 4.05, -9.1, 4.45), "glass"),
    ("akja", Q(-13.9, 1.9, -12.6, 2.3), "glass"),
    ("funktisch", Q(-9.3, -0.3, -8.1, 0.15), "glass"),
    ("kaffeeecke", Q(-9.1, 1.25, -8.15, 1.7), "glass"),
    # Lodge-Vorplatz: Skistaender und Holzstapel an der Suedwand, Schlittschuhbank und Bande an der Eisbahn
    ("schlittschuhbank", Q(-4.1, -6.42, -2.6, -6.2), "deco"),
    ("skistaender", Q(0.25, -6.42, 1.75, -6.2), "deco"),
    ("bande", Q(1.9, -6.44, 3.2, -6.22), "deco"),
    ("bande", Q(3.3, -6.44, 4.6, -6.22), "deco"),
    ("holzstapel", Q(6.2, -6.4, 7.8, -6.2), "deco"),
    # Avalanche Pad: Skistaender, Laterne
    ("skistaender", Q(1.9, 8.35, 3.3, 8.75), "glass"),
    ("laterne_gl", Q(-2.9, 13.0, -2.5, 13.3), "glass"),
    # Snow Cannon Yard: Fangzaun am Suedrand, Rodel, Muelleimer, Laterne, Pistenstangen
    ("fangzaun", Q(8.6, -13.95, 10.3, -13.6), "glass"),
    ("fangzaun", Q(11.0, -13.95, 12.7, -13.6), "glass"),
    ("rodel", Q(6.4, -10.3, 7.3, -9.95), "glass"),
    ("muelleimer", Q(6.25, -9.2, 6.85, -8.85), "glass"),
    ("laterne_gl", Q(14.95, -8.0, 15.35, -7.7), "glass"),
    ("pistenstange", Q(7.6, -13.75, 7.85, -13.55), "glass"),
    ("pistenstange", Q(13.4, -13.75, 13.65, -13.55), "glass"),
    # Piste: Fangzaeune und Stangen am Fuss der Felsen, Stangen am Westrand der Serpentine
    ("fangzaun", Q(-13.2, 6.88, -11.6, 7.05), "deco"),
    ("fangzaun", Q(-9.4, 7.38, -7.8, 7.55), "deco"),
    ("pistenstange", Q(-14.6, 6.85, -14.35, 7.0), "deco"),
    ("pistenstange", Q(-6.2, 7.75, -5.95, 7.9), "deco"),
    ("pistenstange", Q(-21.0, 1.0, -20.75, 1.2), "deco"),
    ("pistenstange", Q(-21.0, -3.0, -20.75, -2.8), "deco"),
    # Schneehaufen an Wegraendern, Laternen an den Kreuzungen
    ("schneehaufen", Q(4.8, -6.45, 6.0, -6.2), "deco"),
    ("laterne_gl", Q(3.3, 7.5, 3.7, 7.7), "deco"),
    ("laterne_gl", Q(-7.9, -2.95, -7.5, -2.75), "deco"),
]
PROPS += GK_PROPS


def _hit(kind, shape):
    """Kollision am sichtbaren Fuss (Pruefung 08.11.: Sockel und Raeder ragten 0,25 bis 0,47 m ueber die Kreise hinaus,
    man stand auf dem Betonsockel des Seilrads). Die Bilder bleiben, wo sie sind."""
    _c, x, y, r = shape
    if kind == "seilrad":                       # Betonsockel 2,5 m breit, darueber das Rad
        return ("rect", x - 1.25, y - r, x + 1.25, y + 0.5)
    if kind == "kanone":                        # Turmfuss 1,7 m
        return ("rect", x - 0.85, y - r, x + 0.85, y + 0.3)
    return ("ellipse", x, y, 0.8, r)            # Schneekanone: Raeder 1,6 m auseinander


HITBOX = {(k, s): _hit(k, s) for k, s, _m in PROPS if k in ("seilrad", "kanone", "schneekanone")}
# Kollisionspruefung 16.12. (G-2 bis G-7)
HITBOX.update({
    # Saunabank und lange Tische: vorher nur ein Frontstreifen, man stand auf Bank bzw. Tischplatte. Die Bank ist am
    # Ostende abgestuft, sonst kommt man nicht mehr an LowerEngine/DivertPowerConsole/1 (10,45 / -3,25). Der Osttisch
    # endet bei 3,1 statt 3,3, sonst bleiben an der Nordtuer nur 0,85 m.
    ("saunabank", ("rect",) + R(29.8, 19.2, 3, 0.6)): ("poly", [(7.8, -4.8), (10.8, -4.8), (10.8, -3.75), (9.7, -3.75),
                                                              (9.7, -3.35), (9.0, -3.35), (9.0, -3.0), (7.8, -3.0)]),
    ("tisch", ("rect",) + R(16.2, 12.6, 3, 0.8)): ("rect", -5.8, 1.6, -2.8, 3.3),
    ("tisch", ("rect",) + R(22.8, 12.6, 3, 0.8)): ("rect", 0.8, 1.6, 3.8, 3.1),
    # beide Wartebaenke sind schraeg gezeichnet: zwei versetzte Rechtecke als ein Polygon
    ("wartebank", Q(13.4, 10.6, 15.2, 11.05)): ("poly", [(13.4, 10.6), (14.3, 10.6), (14.3, 11.05), (15.2, 11.05),
                                                         (15.2, 11.55), (14.3, 11.55), (14.3, 11.15), (13.4, 11.15)]),
    # in der Talstation bleibt die Ecke vorn rechts zu: frei waere sie eine Tasche (0,3 m bis zum Skiregal)
    ("wartebank", Q(-19.1, -13.85, -17.2, -13.4)): ("poly", [(-19.1, -13.85), (-17.2, -13.85), (-17.2, -12.85),
                                                             (-18.2, -12.85), (-18.2, -13.3), (-19.1, -13.3)]),
    # Wegweiser: Schneefuss
    ("wegweiser", ("circle",) + W(25.4, 9.6) + (0.15,)): ("ellipse", 3.38, 5.45, 0.3, 0.18),
    ("wegweiser", ("circle",) + W(4.6, 20.2) + (0.15,)): ("ellipse", -17.43, -5.15, 0.3, 0.18),
})
assert all(any((k, s) == (pk, ps) for pk, ps, _m in PROPS) for k, s in HITBOX), "HITBOX ohne passendes Objekt"
PROP_COLORS = {
    "kamin": (120, 70, 50), "tisch": (150, 112, 74), "theke": (130, 92, 60), "saunabank": (176, 140, 96),
    "seilrad": (90, 96, 110), "kanone": (110, 116, 128), "schneekanone": (190, 196, 210), "skiregal": (170, 70, 60),
    "trage": (200, 70, 70), "windmesser": (160, 170, 180), "diesel": (180, 150, 50),
}
FLAT_KINDS = ()

COLORS = {
    "void": (18, 26, 38), "rock": (82, 90, 104), "wall": (50, 56, 68), "snow": (226, 234, 242), "indoor": (168, 150, 128),
    "grid": (150, 134, 114), "ice": (172, 212, 238), "door": (110, 150, 210), "label": (56, 68, 92),
}

SKELD_CONSOLES = {
    "Cafeteria": ["Cafeteria/DataConsole/2", "Cafeteria/FixWiringConsole/4", "Cafeteria/GarbageConsole/2"],
    "Admin": ["Admin/SwipeCardConsole/0", "Admin/UploadDataConsole/0", "Admin/FixWiringConsole/2"],
    "Security": ["Security/DivertPowerConsole/1", "Security/FixWiringConsole/5"],
    "Electrical": ["Electrical/CalibrateConsole/0", "Electrical/DivertPowerConsole/0",
                   "Electrical/UploadDataConsole/0", "Electrical/FixWiringConsole/0"],
    "Reactor": ["Reactor/StartReactorConsole/2", "Reactor/UnlockManifoldsConsole/2"],
    "Weapons": ["Weapons/WeaponConsole/0", "Weapons/UploadDataConsole/1", "Weapons/DivertPowerConsole/1"],
    "Nav": ["Nav/ChartCourseConsole/0", "Nav/StabilizeSteeringConsole/0", "Nav/UploadDataConsole/0",
            "Nav/DivertPowerConsole/1", "Nav/FixWiringConsole/3"],
    "Shields": ["Shields/ShieldConsole/0", "Shields/DivertPowerConsole/1"],
    "Comms": ["Comms/UploadDataConsole/1", "Comms/DivertPowerConsole/1"],
    "UpperEngine": ["UpperEngine/AlignEngineConsole/0", "UpperEngine/FuelEngineConsole/0",
                    "UpperEngine/DivertPowerConsole/1"],
    "LowerEngine": ["LowerEngine/AlignEngineConsole/1", "LowerEngine/FuelEngineConsole/0",
                    "LowerEngine/DivertPowerConsole/1"],
    "MedBay": ["MedBay/MedBayConsole/0"],
    "Storage": ["Storage/gasCanConsole/0", "Storage/FixWiringConsole/1", "Storage/AirlockConsole/0"],
    "LifeSupp": ["LifeSupp/CleanFilterConsole/0", "LifeSupp/GarbageConsole/0", "LifeSupp/DivertPowerConsole/1"],
}

TASK_NAMES = {
    "FixWiring": "Splice the Lift Cables", "SwipeCard": "Validate the Ski Pass", "CalibrateDistributor": "Tune the Generator",
    "ChartCourse": "Aim the Telescope", "CleanO2Filter": "Clear the Snow Grates", "DivertPower": "Route the Power",
    "PrimeShields": "Smooth the Ice", "StabilizeSteering": "Steady the Gondola", "UnlockManifolds": "Release the Cable Brakes",
    "UploadData": "Upload the Weather Data", "AlignEngineOutput": "Tap the Keg", "ClearAsteroids": "Aim the Snow Cannons",
    "EmptyGarbage": "Take Out the Trash", "FuelEngines": "Stoke the Stove", "InspectSample": "Check the Snow Sample",
    "StartReactor": "Restart the Lift", "SubmitScan": "See the Rescue Team",
    "ResetReactor": "Runaway Gondola", "RestoreOxy": "Avalanche Warning", "FixLights": "Blackout", "FixComms": "Frozen Antenna",
}
