# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# plan.py - Motive und Platzierungsliste der Winterdeko fuer Hollowmere im Winter (tools/winter_deco.py liest beides).
#
# MOTIFS: Name -> (Quelle, Zelle, Hoehe in m, Art, Sperrbreite in m)
#   Quelle: Rohblatt in _rework/winter/roh/MD/<quelle>.png (Raster in SHEETS) oder "proc" (Pillow, winter_deco.py)
#   Art:  floor = steht auf dem Boden (weicher Bodenschatten, Tiefe nach der Standlinie)
#         wall  = haengt an der Wand (kein Schatten, Standlinie = Wandflaeche, liegt hinter allem im Raum)
#         top   = steht oder haengt auf einem Moebel (Standlinie knapp vor der des Moebels)
#         flat  = liegt flach am Boden (Matte, Spuren, Schneeengel): Standlinie an der Hinterkante, man laeuft darueber
#   Sperrbreite: 0 = keine Glas-Sperre; sonst eine Sperre dieser Breite und SPERRTIEFE am Fuss (je Motiv abweichend:
#   SPERRTIEFE_MOTIV). Kollisionspruefung 16.12.: Geschenke, Kisten, Leuchter, Laternen, Haufen, Schlitten und
#   Weihnachtssterne sperren. Ohne Sperre bleiben deko_zapfenkorb (Tasche im Boiler Room) und deko_deckenkorb
#   (Durchgang Box Room / Observatory schon 0,9 m); der Deckenkorb neben dem Schlitten ist deko_deckenkorb_fest.
#
# PLACES: (Motiv, Raum, x, y, Extras)
#   x = Mitte in Weltmetern; y = Standlinie (floor/top), Wandflaeche (wall) oder Vorderkante (flat)
#   Quelle "x": aus einer Zelle abgeleitet (winter_deco.load_cells), z. B. einzelne Struempfe
#   Extras: lift = Unterkante des Bilds ueber y (wall/top), w = Breite in m statt Motivhoehe (Girlanden),
#           tile = Kacheln mit dieser Ueberlappung auf Breite w (Hoehe h oder Motivhoehe), h = Hoehe in m,
#           host = Moebel-Art, an dem das Stueck haengt (darf es ueberdecken), mirror = gespiegelt
#
# Pruefregeln (winter_deco.py): Konsolen, Vents, Kameras, Geheimgaenge >= 0,8 m; Tueren und Flure frei; Beschwoerungskreis
# im Seance Parlour (Ellipse 1,9 x 1,2 m + 3 m) und Buchpult der Long Library (1,5 m) frei; keine Ueberdeckung vorhandener
# Moebel ausser dem Wirt; keine zwei neuen Stuecke uebereinander; keine abgeschnittenen Laufwege (Rasterpruefung).

SHEETS = {"a": (4, 2), "b": (4, 2), "c": (4, 2), "e": (4, 2), "f": (2, 3)}
SPERRTIEFE = 0.35
SPERRTIEFE_MOTIV = {"deko_tanne": 0.4}    # Tannen: hinter den Aesten soll man weiter stehen koennen

MOTIFS = {
    # Blatt a: Weihnachten innen
    "deko_geschenkberg": ("a", 0, 0.80, "floor", 0.70),
    "deko_weihnachtsstern": ("a", 1, 0.72, "floor", 0.45),
    # dieselben Bilder ohne Sperre fuer Plaetze, an denen sie einen Laufweg abschneiden oder unter 1,2 m druecken wuerde
    # (Pruefung von winter_deco.py, 16.12.2026): Booth-Tuer, Hall, Greenhouse, Crypt
    "deko_weihnachtsstern_frei": ("a", 1, 0.72, "floor", 0.0),
    "deko_geschenkberg_frei": ("a", 0, 0.80, "floor", 0.0),
    "deko_lebkuchenhaus": ("a", 2, 0.40, "top", 0.0),
    "deko_punschtopf": ("a", 3, 0.72, "floor", 0.54),
    "deko_adventskalender": ("a", 4, 0.95, "floor", 0.78),
    "deko_krippe": ("a", 5, 1.25, "floor", 1.1),
    "deko_schaukelpferd": ("a", 6, 0.85, "floor", 0.8),
    "deko_eisenbahn": ("a", 7, 0.68, "floor", 0.0),
    # Blatt b: Eingang und Gemuetliches
    "deko_stiefel": ("b", 0, 0.46, "floor", 0.0),
    "deko_fussmatte": ("b", 1, 0.50, "flat", 0.0),
    "deko_schlitten_holz": ("b", 2, 1.25, "floor", 0.8),
    "deko_skier": ("b", 3, 1.75, "floor", 0.0),
    "deko_kaminholz": ("b", 4, 0.66, "floor", 0.62),
    "deko_zapfenkorb": ("b", 5, 0.50, "floor", 0.0),
    "deko_deckenkorb": ("b", 6, 0.58, "floor", 0.0),
    "deko_deckenkorb_fest": ("b", 6, 0.58, "floor", 0.45),
    "deko_pyramide": ("b", 7, 1.05, "floor", 0.50),
    # Blatt c: Kleines Festliches
    "deko_laterne": ("c", 0, 0.62, "floor", 0.0),
    "deko_schwibbogen": ("c", 1, 0.48, "top", 0.0),
    "deko_kerzenstaender": ("c", 2, 1.50, "floor", 0.50),
    "deko_obstkiste": ("c", 3, 0.56, "floor", 0.76),
    "deko_plaetzchen": ("c", 4, 0.20, "top", 0.0),
    "deko_struempfe": ("c", 5, 0.62, "top", 0.0),
    "deko_kranz": ("c", 6, 0.52, "wall", 0.0),
    "deko_mistel": ("c", 7, 0.50, "wall", 0.0),
    # Blatt e: draussen
    "deko_schneehaufen": ("e", 0, 0.75, "floor", 1.05),
    "deko_schneeschaufel": ("e", 1, 1.20, "floor", 0.0),
    "deko_schneemann_klein": ("e", 2, 1.40, "floor", 0.5),
    "deko_schneeengel": ("e", 3, 1.00, "flat", 0.0),
    "deko_schneelaterne": ("e", 4, 0.78, "floor", 0.64),
    "deko_tanne": ("e", 5, 1.90, "floor", 0.9),
    "deko_schubkarre": ("e", 6, 0.80, "floor", 0.9),
    "deko_futterkrippe": ("e", 7, 1.30, "floor", 1.1),
    # Blatt f: lange Stuecke
    "deko_girlande_bogen": ("f", 0, 0.45, "wall", 0.0),
    "deko_girlande": ("f", 1, 0.30, "wall", 0.0),
    "deko_eiszapfen": ("f", 2, 0.45, "wall", 0.0),
    "deko_schneewehe": ("f", 3, 0.55, "floor", 0.0),
    "deko_girlande_sterne": ("f", 4, 0.45, "wall", 0.0),
    "deko_eiszapfen_kurz": ("f", 5, 0.30, "wall", 0.0),
    # abgeleitet
    "deko_strumpf_l": ("x", "strumpf_l", 0.36, "top", 0.0),
    "deko_strumpf_r": ("x", "strumpf_r", 0.36, "top", 0.0),
    "deko_holzstapel": ("b", 4, 1.10, "floor", 1.0),       # Kaminholz gross, mit Schnee (SNOWY)
    # Pillow (winter_deco.py)
    "deko_lichter_treppe": ("proc", 0, 0.0, "top", 0.0),     # Lichterkette auf dem Gelaender der Freitreppe
    "deko_eis_brunnen": ("proc", 0, 0.0, "top", 0.0),        # zugefrorenes Becken des Brunnens
    "deko_spuren": ("proc", 0, 0.0, "flat", 0.0),            # Fussspuren im Schnee (Weg je Platz in TRAILS)
    "deko_schnee": ("proc", 0, 0.0, "top", 0.0),             # Schneekappe auf einem Moebel draussen (host)
}

# Fussspuren: Platz-Nummer -> Punkte des Wegs (Weltmeter)
TRAILS = {
    "terrasse": [(17.5, -1.5), (19.0, -2.4), (20.6, -3.2), (22.3, -4.2)],
    "brunnenhof": [(19.9, -12.6), (18.6, -14.0), (17.2, -15.4), (16.2, -16.6)],
    "lager": [(-12.6, -10.5), (-12.3, -11.8), (-12.1, -13.3)],
}

# Moebel draussen, die eine Schneekappe bekommen (alle Platzierungen dieser Arten im Freien)
SNOW_KINDS = ["zelt", "zelt_aufgeschlitzt", "jeep", "van", "aggregat", "dixi", "campingtisch", "getraenketisch",
              "gartentisch", "gartenbank", "urne", "kuebelpflanze", "laternenpfahl", "sonnenuhr", "statue_schleier",
              "kabeltrommel", "lichtstativ"]
# Motive, die selbst eine Schneekappe bekommen
SNOWY = {"deko_holzstapel"}

SNOW_ROOMS = {"terrace", "driveway", "crewcamp", "fountain", "graveyard", None}

P = []


def put(m, room, x, y, **kw):
    P.append((m, room, x, y, kw))


# --- Kitchen ---
put("deko_obstkiste", "kitchen", -16.2, 10.2)
put("deko_punschtopf", "kitchen", -11.6, 10.3)
put("deko_weihnachtsstern", "kitchen", -10.75, 13.2)
put("deko_kaminholz", "kitchen", -16.25, 11.55)
put("deko_adventskalender", "kitchen", -11.85, 8.9)    # vorher im Study, stand dort in der Wandoeffnung
# --- Laundry ---
put("deko_schlitten_holz", "laundry", -8.1, 9.7)   # Durchgang zur Seance (x -6, y 8,5..10,7) frei
put("deko_stiefel", "laundry", -7.5, 11.2)
put("deko_deckenkorb_fest", "laundry", -6.75, 11.0)
# --- Seance Parlour (Kreis frei) ---
put("deko_geschenkberg", "seance", -4.75, 6.5)
put("deko_weihnachtsstern", "seance", 5.2, 11.6)
put("deko_kerzenstaender", "seance", -5.3, 7.4)
# --- Radio Room ---
put("deko_zapfenkorb", "radio", 8.3, 9.6)
put("deko_laterne", "radio", 8.0, 7.9)
# --- Box Room ---
put("deko_schlitten_holz", "boxroom", 10.6, 13.2)
put("deko_deckenkorb", "boxroom", 11.6, 10.45)
# --- Observatory ---
put("deko_kerzenstaender", "observatory", 15.4, 7.6)
put("deko_girlande_sterne", "observatory", 11.35, 9.8, lift=0.0, w=2.1)   # 12,5..15,0 ist Durchgang zum Box Room
# --- Boiler Room ---
put("deko_kaminholz", "boiler", -11.0, 4.2)
put("deko_zapfenkorb", "boiler", -15.2, 1.3)
put("deko_holzstapel", "boiler", -15.95, 1.95)
# --- Long Library ---
put("deko_girlande", "library", -15.78, -0.2, lift=0.02, w=1.35, h=0.24, tile=0.06)   # -15..-12,5 Durchgang
put("deko_girlande", "library", -10.85, -0.2, lift=0.02, w=3.1, h=0.24, tile=0.06)
put("deko_geschenkberg", "library", -10.3, -1.0)
put("deko_deckenkorb", "library", -7.45, -0.8)
put("deko_weihnachtsstern", "library", -15.6, -0.9)
# --- Chapel ---
put("deko_krippe", "chapel", -13.0, -7.0)            # nicht vor den Durchgang zur Library (-14..-11,5)
put("deko_kerzenstaender", "chapel", -15.25, -5.95)
put("deko_weihnachtsstern", "chapel", -14.6, -7.9)
put("deko_kranz", "chapel", -14.55, -5.2, lift=-0.1, h=0.4)   # Rest der Wand: Altar, Leuchter, Durchgang
# --- Entrance Hall ---
put("deko_girlande_bogen", "hall", -3.2, 5.2, lift=0.5, w=1.6)
put("deko_girlande_bogen", "hall", 3.7, 5.2, lift=0.5, w=2.0)
put("deko_lichter_treppe", "hall", 0.0, 3.59, host="freitreppe")
put("deko_geschenkberg", "hall", -3.4, 3.95)
put("deko_weihnachtsstern_frei", "hall", -2.45, 3.3)
put("deko_pyramide", "hall", 4.6, -1.0)
put("deko_kranz", "hall", 5.3, 5.2, lift=0.4)
put("deko_mistel", "hall", 6.0, 2.5, lift=1.4)   # ueber der Tuer zur Galerie
put("deko_fussmatte", "hall", 0.0, -9.7)
put("deko_skier", "hall", -1.3, -7.0)
# --- Director's Booth ---
put("deko_obstkiste", "booth", -5.45, -7.45)
put("deko_geschenkberg_frei", "booth", -4.5, -7.3)
# --- Makeup ---
put("deko_laterne", "makeup", 4.6, -7.7)
put("deko_girlande", "makeup", 4.92, -6.2, lift=0.05, w=1.55, h=0.22, tile=0.06)
# --- Portrait Gallery ---
put("deko_weihnachtsstern", "gallery", 8.45, -0.5)    # zwischen den Seitendurchgaengen
put("deko_weihnachtsstern", "gallery", 6.55, -6.3)
# --- Trophy Room ---
put("deko_girlande", "trophy", 13.0, 5.2, lift=0.72, w=2.6, host="geweihe")   # Geweihe haengen davor
put("deko_eisenbahn", "trophy", 13.0, 1.25)
put("deko_zapfenkorb", "trophy", 12.0, 4.4)
# --- Fireplace Room ---
put("deko_strumpf_l", "fireplace", 13.99, -0.46, lift=0.65, host="kamin")   # an den Pfeilern, Feuer frei
put("deko_strumpf_r", "fireplace", 15.29, -0.46, lift=0.65, host="kamin")
put("deko_girlande", "fireplace", 11.5, 0.2, lift=0.0, w=4.2, h=0.15, tile=0.06)   # unter den Bildern
put("deko_schwibbogen", "fireplace", 14.15, -0.46, lift=0.99, host="kamin")
put("deko_geschenkberg", "fireplace", 12.3, -1.9)
put("deko_schaukelpferd", "fireplace", 11.0, -2.6)
put("deko_kerzenstaender", "fireplace", 13.1, -3.35)
put("deko_kranz", "fireplace", 16.3, 0.2, lift=0.3)
put("deko_plaetzchen", "fireplace", 14.65, -2.18, lift=0.89, host="beistelltisch")
# --- Study ---
put("deko_girlande", "study", 13.25, -4.2, lift=0.03, w=1.3, h=0.22, tile=0.06)
put("deko_weihnachtsstern", "study", 9.6, -5.1)
put("deko_geschenkberg", "study", 12.5, -6.5)
# --- Terrace ---
put("deko_schneehaufen", "terrace", 18.0, -6.5)
put("deko_tanne", "terrace", 22.3, 4.9)
put("deko_schneeschaufel", "terrace", 18.4, 4.8)
put("deko_spuren", "terrace", 0, 0, trail="terrasse")
# --- Greenhouse ---
put("deko_weihnachtsstern", "greenhouse", 24.2, 10.6)
put("deko_weihnachtsstern_frei", "greenhouse", 28.0, 3.1)
put("deko_eiszapfen", None, 28.0, 2.2, lift=-0.45, w=9.4, tile=0.0)   # ganze Traufe des Gewaechshauses
# --- Driveway ---
put("deko_schneemann_klein", "driveway", 5.1, -13.4)
put("deko_schneehaufen", "driveway", -0.6, -15.4)
put("deko_schubkarre", "driveway", -3.0, -14.2)
# --- Crew Camp ---
put("deko_eiszapfen", "crewcamp", -15.4, -10.2, lift=-0.45, w=2.6, tile=0.0)   # Fassade, Tuer -14..-11,5 frei
put("deko_eiszapfen", "crewcamp", -9.9, -10.2, lift=-0.45, w=3.0, tile=0.0)     # Aggregat-Konsole frei
put("deko_eiszapfen", "crewcamp", -6.25, -10.2, lift=-0.45, w=1.9, tile=0.0)
put("deko_spuren", "crewcamp", 0, 0, trail="lager")
# --- Fountain Court ---
put("deko_eis_brunnen", "fountain", 0, 0, host="brunnen")
put("deko_futterkrippe", "fountain", 19.6, -17.6)
put("deko_tanne", "fountain", 10.5, -21.0)
put("deko_tanne", "fountain", 16.5, -21.0)
put("deko_schneelaterne", "fountain", 11.6, -18.4)
put("deko_schneelaterne", "fountain", 16.2, -18.4)
put("deko_schneeengel", "fountain", 16.0, -14.6)
put("deko_schneewehe", "fountain", 15.6, -12.75, w=2.8)
put("deko_spuren", "fountain", 0, 0, trail="brunnenhof")
# --- Graveyard ---
put("deko_schneelaterne", "graveyard", 24.0, -2.0)
put("deko_tanne", "graveyard", 32.3, -1.2)
put("deko_schneehaufen", "graveyard", 31.8, -12.8)
# --- Family Crypt ---
put("deko_laterne", "crypt", 30.2, -15.4)
put("deko_weihnachtsstern_frei", "crypt", 27.7, -19.0)
# --- Hausfront zum Brunnenhof ---
put("deko_eiszapfen", None, 12.0, -10.2, lift=-0.45, w=9.4, tile=0.0)   # Fassade Gallery und Study
put("deko_eiszapfen", "driveway", -2.6, -10.2, lift=-0.45, w=2.4, tile=0.0)   # Kamera -4,4 frei   # Haustuer -1,25..1,25 frei
put("deko_eiszapfen", "driveway", 4.05, -10.2, lift=-0.45, w=5.3, tile=0.0)

PLACES = P
