# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# krampusmarket_layout.py - Krampus Market: Grundriss der Graybox (Fassung 2 aus dem Winterkarten-Artefakt, abgenommen
# 05.11.2026).
#
# Altstadt-Weihnachtsmarkt bei Nacht, sternfoermig: in der Mitte ein runder Platz mit Baum und Karussell, darum ein Ring
# aus Buden und die Ringstrasse, von der acht Gassen zu den Haeusern fuehren. Im Suedwesten schneidet ein zugefrorener
# Kanal schraeg durch die Stadt.
#
# Masse wie im Artefakt (SVG: y nach unten, 44 x 30 m), beim Laden in Weltmeter umgerechnet (Mitte des Platzes = 0/0).
# Abweichungen vom Artefakt (fuer die Begehbarkeit):
#   - vier Durchgaenge zwischen den Buden vom Platz zur Ringstrasse (im Artefakt fehlte die Verbindung).
#   - Spielzeugwerkstatt 1,6 m schmaler, Bahnhof 0,6 m hoeher: Suedostgasse erreicht den Bahnhof, Umspannwerk und
#     Bahnhof sind innen verbunden (die Tuer bei 37/24,8 fuehrte ins Leere).
#   - Gassen-Tueren auf die Gassenenden geschoben (Uhrturm, Baeckerei, Apotheke), Baeckerei bekommt einen Ausgang zum Kanal.
#   - Die Waffen-Konsolen der Skeld stehen an der Ringstrasse (13 Raeume, 14 Systeme; ohne Platz parkt Atlas Konsolen
#     ausserhalb der Karte).

import math

KEY = "krampusmarket"
DISPLAY_NAME = "Krampus Market"
ICON_TEXT = "KM"
WALL = 0.5
CORNER = 1.2
BOUNDS = (-22.0, -15.0, 22.0, 15.0)


def W(x, y):
    return (round(x - 22.0, 3), round(15.0 - y, 3))


def R(x, y, w, h):
    return (round(x - 22.0, 3), round(15.0 - (y + h), 3), round(x + w - 22.0, 3), round(15.0 - y, 3))


def op(side, s, kind="gap", half=1.25, to=None):
    if side in "NS":
        a, b = (s - 22.0 - half, s - 22.0 + half) if to is None else (s - 22.0, to - 22.0)
    else:
        a, b = (15.0 - s - half, 15.0 - s + half) if to is None else (15.0 - to, 15.0 - s)
    return (side, round(min(a, b), 3), round(max(a, b), 3), kind)


def path(w, pts):
    return (w, [W(*p) for p in pts])


def polar(r, deg):
    a = math.radians(deg)
    return (round(r * math.cos(a), 3), round(r * math.sin(a), 3))


RING_IN, RING_OUT = 6.7, 9.3            # Ringstrasse (Mittellinie r = 8, 2,6 m breit)
STALLS_IN = 5.0                         # Budenring zwischen Platz und Strasse

BUILDINGS = [
    ("church", "Old Church", "Shields", R(0.6, 0.6, 9.4, 7), [op("E", 5)]),
    ("townhall", "Town Hall", "Admin", R(14, 0.6, 14, 4), [op("S", 22)]),
    ("clock", "Clock Tower", "Reactor", R(29.5, 0.6, 5.5, 5.6), [op("S", 31.0)]),
    ("post", "Post Office", "Comms", R(36.2, 0.6, 7.2, 7), [op("S", 37)]),
    ("tavern", "Tavern", "UpperEngine", R(33, 10.5, 10.4, 8), [op("W", 15, "door"), op("N", 37)]),
    ("toys", "Toy Workshop", "Storage", R(32.6, 19.5, 3.8, 3.9), [op("W", 21.5, "door"), op("E", 21.5)]),
    ("substation", "Substation", "Electrical", R(37, 19.5, 6.4, 4), [op("W", 21.5, "door"), op("S", 40)]),
    ("station", "Train Station", "Nav", R(31, 24.2, 12.4, 5.2), [op("N", 40), op("N", 31.0, to=33.0)]),
    ("watch", "Night Watch", "Security", R(17, 25.5, 10, 4), [op("N", 22, "door")]),
    ("pharmacy", "Pharmacy", "MedBay", R(7.4, 24.5, 7, 5), [op("N", 13, "door"), op("W", 26.2, "door", half=1.0)]),
    ("bakery", "Bakery", "LowerEngine", R(0.6, 8.6, 9.4, 8), [op("E", 15, "door"), op("S", 2.4, half=1.1)]),
]

_SQUARE = ("poly", [W(*p) for p in [(27, 17.07), (24.07, 20), (19.93, 20), (17, 17.07), (17, 12.93), (19.93, 10),
                                     (24.07, 10), (27, 12.93)]])
_CANAL = ("poly", [W(*p) for p in [(0.6, 17.5), (4.2, 17.5), (7, 29.6), (3, 29.6)]])
CLEARINGS = [
    ("square", "Market Square", "Cafeteria", _SQUARE),
    ("canal", "Frozen Canal", "LifeSupp", _CANAL),
]
ICE = [("canal", _CANAL)]

# Ringstrasse als eigene Flaeche (kein Raum: Flur), plus vier Durchgaenge durch die Buden auf den Diagonalen.
# Der Budenring zwischen Platz und Strasse ist begehbar (Pruefung 08.11.: als Wand gesperrt blieb man an leerem Pflaster
# neben den aeusseren Buden und 0,3 m vor den Budenboegen haengen); gesperrt sind nur die Budenreihen selbst (BLOCKERS).
WALK_EXTRA = [("ring", 0.0, 0.0, RING_IN, RING_OUT), ("ring", 0.0, 0.0, STALLS_IN - 0.3, RING_IN + 0.05)]
STREET_ROOM = ("Ring Road", "Weapons")   # Ringstrasse samt Gassen als Raum der Waffen-Konsolen
PATHS = [(2.0, [polar(4.2, d), polar(7.4, d)]) for d in (45, 135, 225, 315)] + [
    path(2.0, [(22, 7.4), (22, 4.6)]),                  # N  -> Rathaus
    path(2.0, [(27.6, 9.4), (31.0, 6.2)]),              # NO -> Uhrturm
    path(2.0, [(29.6, 15), (33, 15)]),                  # O  -> Taverne
    path(2.0, [(27.6, 20.6), (32.0, 23.0), (32.0, 24.5)]),            # SO -> Bahnhof
    path(1.8, [(28.7, 21.5), (32.6, 21.5)]),            #       Abzweig Spielzeugwerkstatt
    path(2.0, [(22, 22.6), (22, 25.5)]),                # S  -> Nachtwache
    path(2.0, [(16.4, 20.6), (13, 24.5)]),              # SW -> Apotheke
    path(2.0, [(14.4, 15), (10, 15)]),                  # W  -> Baeckerei
    path(2.0, [(16.4, 9.4), (10, 5)]),                  # NW -> Kirche
    path(1.6, [(37, 7.6), (37, 10.5)]),                 # Post -> Taverne
    path(1.6, [(6.0, 26.2), (7.6, 26.2)]),              # Kanal -> Apotheke (Bruecke)
    path(2.0, [(2.4, 16.6), (2.4, 18.4)]),              # Baeckerei -> Kanal
]

DECO_AREAS = [("stalls", ("ring", 0.0, 0.0, STALLS_IN, RING_IN), (120, 84, 70))]

SPAWN = (0.0, -2.2)
SPAWN_RADIUS = 1.6
EMERGENCY = (0.0, -0.4)                  # Marktglocke am Baum
SURVEILLANCE = W(24.6, 28.4)             # Nachtwache
ADMIN_TABLE = W(19, 2.6)                 # Stadtplan im Rathaus
FREEPLAY = W(25.2, 17.2)
FIXED = {
    "Reactor/UpperHandConsole/0": W(32.6, 2.4),       # Midnight Strike: Hebel im Uhrturm
    "Reactor/LowerHandConsole/1": W(25.6, 2.4),       # Midnight Strike: Uhr-Pult im Rathaus
    "LifeSupp/NoOxyConsole/0": W(2.4, 10.4),          # Heating Failure: Ventil am Baeckerofen
    "Admin/NoOxyConsole/1": W(41.4, 17.0),            # Heating Failure: Ventil am Tavernenkessel
    "Electrical/SwitchConsole/0": W(41.4, 21.0),      # Lights Out
    "Comms/FixCommsConsole/0": W(39, 2.4),            # Telegraph Down
    "MedBay/MedScanner/0": W(9, 28.4),
    # Platz: die Plaetze vom 06.11. festhalten (seit der Budenring begehbar ist, faende die Platzsuche dort keinen Rand mehr)
    "Cafeteria/DataConsole/2": (-1.54, 4.45),
    "Cafeteria/FixWiringConsole/4": (2.22, 4.08),
    "Cafeteria/GarbageConsole/2": (-4.45, 1.62),
    # Waffen-Konsolen an der Ringstrasse (aussen, zwischen den Gassen)
    "Weapons/WeaponConsole/0": polar(8.7, 67.5),
    "Weapons/UploadDataConsole/1": polar(8.7, 157.5),
    "Weapons/DivertPowerConsole/1": polar(8.7, 292.5),
}
# Task-Umzuege (Assets/TaskRework, 12/2026): ueberschreiben die Plaetze aus FIXED und der automatischen Verteilung erst
# am Ende von place_consoles, damit alle anderen Konsolen dort bleiben, wo der Boden sie erwartet. Weltmeter.
TASK_REWORK = {
    "Nav/UploadDataConsole/0": (-20.85, 11.2),        # Train Station -> Old Church, Westwand zwischen Bank und Altarecke
    "Nav/FixWiringConsole/3": (-9.8, -13.95),         # Train Station -> Pharmacy, Suedwand
    "Admin/UploadDataConsole/0": (-4.45, -13.9),      # Send a Telegram: Town Hall -> Night Watch, Suedwestecke
    "Storage/FixWiringConsole/1": (11.4, -7.9),       # Toy Workshop: Suedwand neben der Hobelbank (drei Konsolen auf 2,7 m Nordwand)
    "Storage/AirlockConsole/0": (11.15, -5.05),       # Toy Workshop: auf den Platz des Kabelkastens in der Nordwestecke
}
VENTS = {
    0: W(4, 4), 1: W(4, 13.5), 2: W(10.5, 28), 3: W(19.5, 28),
    4: W(17.5, 2.6), 5: W(31.55, 3.2), 6: W(40, 4.2),
    7: W(40, 13), 8: W(41, 22), 9: W(39.5, 27.5), 10: W(34.2, 21.05),
}
VENT_NETS = [[0, 1, 2, 3], [4, 5, 6], [7, 8, 9, 10]]
VENT_BRIDGES = []
CAMERAS = [W(11.4, 6.2), W(30.6, 7.0), W(14.2, 22.6), W(30.4, 22.9)]
VIEW_SPOTS = [SPAWN, polar(8, 90), W(5, 12), W(38, 14), W(4, 22)]

ART = "krampus"                          # volle Grafik (winter_floor/winter_art), sonst Graybox

# zwoelf Buden im Budenring (Mitte r = 5,85), je drei zwischen zwei Durchgaengen
_STALL_KINDS = ["bude_gluehwein", "bude_lebkuchen", "bude_spielzeug", "maronistand", "bude_lebkuchen", "bude_gluehwein",
                "bude_spielzeug", "bude_lebkuchen", "maronistand", "bude_gluehwein", "bude_spielzeug", "bude_lebkuchen"]
_STALL_ANGLES = [q + d for q in (0, 90, 180, 270) for d in (-24, 0, 24)]
# Die Buden selbst haben keine eigene Kollision mehr: je Bogen sperrt eine Flaeche die drei Buden samt der Luecken dazwischen
# (sonst schluepfte man zwischen zwei Buden hindurch, deren Daecher sich im Bild beruehren).
# Seit 15.11. (User: "Alles eigene Staende, eigene Hitboxen") hat jede Bude wieder ihre eigene Sperre ueber dem gezeichneten
# Fuss (HITBOX unten); die gemeinsamen Budenreihen (BLOCKERS) sind weg. Zwischen zwei Buden bleiben 0,4 m, zu schmal
# fuer einen Spieler, man schluepft also weiterhin nicht hindurch.
_STALLS = [(k, ("circle",) + polar(5.85, a) + (0.65,), "glass") for k, a in zip(_STALL_KINDS, _STALL_ANGLES)]
_STALL_FOOT = {"maronistand": (-0.75, 0.45)}         # gezeichneter Fuss relativ zur Mitte (Buden: +-1,0 m), Tiefe 1,0 m


def _stall_rows():
    """Je Bogen: die drei Budenfuesse plus Verbindungsstuecke dazwischen, nur so breit, wie sich die Nachbarn ueberlappen
    (eine konvexe Huelle sperrte neben dem schmalen Maronistand einen Keil leeres Pflaster)."""
    from shapely.geometry import box as _box
    from shapely.ops import unary_union
    rects = []
    for k, a in zip(_STALL_KINDS, _STALL_ANGLES):
        x, y = polar(5.85, a)
        d0, d1 = _STALL_FOOT.get(k, (-1.0, 1.0))
        base = y - 0.65
        rects.append((x + d0, base, x + d1, base + 1.0))
    rows = []
    for g, q in enumerate((0, 90, 180, 270)):
        r = rects[3 * g:3 * g + 3]
        parts = [_box(*b) for b in r]
        if q in (0, 180):                    # Ost/West: Buden uebereinander
            r = sorted(r, key=lambda b: b[1])
            for lo, up in zip(r, r[1:]):
                if lo[3] < up[1]:
                    parts.append(_box(max(lo[0], up[0]), lo[3], min(lo[2], up[2]), up[1]))
        else:                                # Nord/Sued: Buden nebeneinander
            r = sorted(r, key=lambda b: b[0])
            for le, ri in zip(r, r[1:]):
                if le[2] < ri[0]:
                    parts.append(_box(le[2], max(le[1], ri[1]), ri[0], min(le[3], ri[3])))
        u = unary_union(parts).buffer(0.001, join_style=2).buffer(-0.001, join_style=2)
        rows.append(("poly", [(round(px, 3), round(py, 3)) for px, py in list(u.exterior.coords)[:-1]]))
    return rows


# bis 15.11.: _stall_rows() (eine Sperre je Bogen). Seit 16.12. nur das Pult von DataConsole/2 (K-3: die Konsole bekommt
# keine automatische Grundflaeche, der oestliche Teil war begehbar).
BLOCKERS = [("rect", -2.15, 4.42, -0.93, 4.72)]

PROPS = [
    ("baum", ("circle", 0.0, 0.7, 0.55), "glass"),
    ("karussell", ("circle",) + W(24.9, 12.6) + (1.3,), "glass"),
    ("krampus", ("circle", -2.9, 2.4, 0.5), "glass"),
    ("brunnen", ("circle", -3.0, -2.6, 0.75), "glass"),
    ("kessel", ("circle",) + W(40.6, 15.8) + (0.5,), "glass"),
    ("wirtstisch", ("rect",) + R(35.0, 11.9, 1.8, 0.9), "glass"),
    ("wirtstisch", ("rect",) + R(35.4, 16.9, 1.8, 0.9), "glass"),
    ("faesser", ("rect",) + R(41.4, 11.0, 1.4, 0.7), "glass"),
    ("ofen", ("rect",) + R(1.2, 8.9, 2.2, 0.9), "opaque"),
    ("backtheke", ("rect",) + R(5.0, 8.9, 2.2, 0.7), "glass"),
    ("uhrwerk", ("circle",) + W(32.6, 4.2) + (0.6,), "opaque"),
    ("krippe", ("rect",) + R(4.0, 1.0, 2.4, 0.8), "glass"),
    ("kirchenbank", ("rect",) + R(1.5, 5.2, 2.2, 0.7), "glass"),
    ("kirchenbank", ("rect",) + R(5.6, 5.2, 2.2, 0.7), "glass"),
    ("schreibpult", ("rect",) + R(15.0, 1.0, 1.6, 0.7), "glass"),
    ("postschalter", ("rect",) + R(36.6, 1.0, 2.0, 0.7), "glass"),
    ("hobelbank", ("rect",) + R(33.8, 22.4, 1.8, 0.6), "glass"),
    ("wartebank", ("rect",) + R(33.6, 27.0, 1.8, 0.6), "glass"),
    ("schublade", ("rect",) + R(9.4, 24.8, 2.0, 0.5), "glass"),
    ("hellebarde", ("rect",) + R(17.4, 25.9, 1.4, 0.4), "glass"),
] + _STALLS + [
    ("laterne", ("circle",) + polar(9.0, a) + (0.15,), "glass") for a in (22.5, 112.5, 202.5, 247.5, 337.5)
]
PROP_FLIP = {i for i, p in enumerate(PROPS) if p[0].startswith("bude") and i % 2}


def _hit(kind, shape):
    """Kollision am sichtbaren Fuss (Pruefung 08.11.)."""
    _c, x, y, r = shape
    if kind == "laterne":                    # der Mast steht 0,32 m oestlich der Layout-Mitte (Kopf haengt nach Westen)
        return ("ellipse", round(x + 0.32, 3), y, 0.3, r)
    if kind == "baum":                       # unterste Aeste 2,8 m breit, vorher nur der Stamm (1,1 m)
        return ("ellipse", x, y - 0.05, 1.2, 0.5)
    return ("ellipse", x, y, 0.84, r)        # Kessel: Fuesse 1,7 m auseinander


HITBOX = {(k, s): _hit(k, s) for k, s, _m in PROPS if k in ("laterne", "baum", "kessel")}


def _stall_hit(kind, shape):
    """Bude: Rechteck ueber dem gezeichneten Fuss (2,0 m, Maronistand 1,2 m), 1,0 m tief ab der Standlinie."""
    _c, x, y, _r = shape
    d0, d1 = _STALL_FOOT.get(kind, (-1.0, 1.0))
    base = y - 0.65
    return ("rect", round(x + d0 + 0.03, 3), round(base, 3), round(x + d1 - 0.03, 3), round(base + 1.0, 3))


HITBOX.update({(k, s): _stall_hit(k, s) for k, s, _m in _STALLS})
# Krampus-Figur (Pruefung 15.11., K-3): der Steinsockel reichte 0,3 m westlich und suedlich ueber den Kreis
HITBOX[("krampus", ("circle", -2.9, 2.4, 0.5))] = ("rect", -3.66, 1.92, -2.14, 2.8)
# Pruefung 16.12. (K-1, K-2): Hobelbank bis unter die Platte, Uhrwerk am ganzen Gestell
HITBOX[("hobelbank", ("rect",) + R(33.8, 22.4, 1.8, 0.6))] = ("rect", 11.8, -8.0, 13.6, -7.0)
HITBOX[("uhrwerk", ("circle",) + W(32.6, 4.2) + (0.6,))] = ("rect", 9.95, 10.2, 11.45, 11.3)
assert all(any((k, s) == (pk, ps) for pk, ps, _m in PROPS) for k, s in HITBOX), "HITBOX ohne passendes Objekt"
PROP_COLORS = {
    "baum": (40, 110, 60), "karussell": (200, 90, 110), "kessel": (110, 80, 60), "ofen": (120, 70, 50),
    "uhrwerk": (170, 150, 80), "krippe": (150, 112, 74), "hobelbank": (150, 112, 74),
    "schublade": (130, 92, 60), "hellebarde": (150, 150, 160),
}

COLORS = {
    "void": (20, 22, 34), "rock": (82, 90, 104), "wall": (54, 50, 62), "snow": (222, 228, 238), "indoor": (172, 150, 124),
    "grid": (154, 134, 110), "ice": (172, 212, 238), "door": (110, 150, 210), "label": (60, 60, 90),
}

SKELD_CONSOLES = {
    "Cafeteria": ["Cafeteria/DataConsole/2", "Cafeteria/FixWiringConsole/4", "Cafeteria/GarbageConsole/2"],
    "Admin": ["Admin/SwipeCardConsole/0", "Admin/UploadDataConsole/0", "Admin/FixWiringConsole/2"],
    "Security": ["Security/DivertPowerConsole/1", "Security/FixWiringConsole/5"],
    "Electrical": ["Electrical/CalibrateConsole/0", "Electrical/DivertPowerConsole/0",
                   "Electrical/UploadDataConsole/0", "Electrical/FixWiringConsole/0"],
    "Reactor": ["Reactor/StartReactorConsole/2", "Reactor/UnlockManifoldsConsole/2"],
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
    "FixWiring": "Untangle the Fairy Lights", "SwipeCard": "Stamp the Market Permit", "CalibrateDistributor": "Tune the Substation",
    "ChartCourse": "Set the Timetable", "CleanO2Filter": "Clear the Ice Hole", "DivertPower": "Route the Power",
    "PrimeShields": "Light the Church Candles", "StabilizeSteering": "Switch the Points", "UnlockManifolds": "Wind the Clockwork",
    "UploadData": "Send a Telegram", "AlignEngineOutput": "Stir the Mulled Wine", "ClearAsteroids": "Shovel the Ring Road",
    "EmptyGarbage": "Take Out the Trash", "FuelEngines": "Stoke the Oven", "InspectSample": "Taste the Gingerbread",
    "StartReactor": "Set the Clock", "SubmitScan": "See the Pharmacist",
    "ResetReactor": "Midnight Strike", "RestoreOxy": "Heating Failure", "FixLights": "Lights Out", "FixComms": "Telegraph Down",
}
