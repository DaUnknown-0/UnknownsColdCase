# make_images.py - fertige Bilder des Bausteins "chute" (Empty Chute, Auftrag EC 11.12.2026) fuer beide Winterkarten.
#
#   python make_images.py        H3-Blaetter zerlegen, Teile einpassen, Kontaktblatt bauen
#
# Rohbilder: _rework/winter/roh/EC/wm_sheet.png und gl_sheet.png (gen_raw.sh, Prompts in prompts/), je 3 x 2 Motive.
# Zwischenstufe: _rework/winter/roh/EC/cut/. Ziel: UnknownsColdCase/Resources/wmanor/task_wm_chute_<teil>.png und
# Resources/maps/glacier/task_glacier_chute_<teil>.png. Teile (Namen wie im Baustein, AtlasWinterChute.cs):
#   piece0..2  lange Stuecke im Schacht, waagerecht, auf 270 px Laenge gebracht
#   hatch      Klappenrahmen mit dunklem Schacht, eingepasst in 380 x 330
#   item0/1    Sortiergut (Klasse 0 und 1); die Groesse setzt der Baustein selbst
#   bin0/1     Behaelter der Klassen, auf die Unterkante einer 160 x 140-Leinwand gesetzt
# Hintergruende sind vorhandene Szenen der Karten (Zuordnung in WinterTasksChute.cs), hier nichts zu tun.

import colorsys
import os
import shutil
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(TOR, "_rework", "winter", "tools"))
import schnitt as S  # noqa: E402

RAW = os.path.join(TOR, "_rework", "winter", "roh", "EC")
CUT = os.path.join(RAW, "cut")
WM = os.path.join(TOR, "UnknownsColdCase", "Resources", "wmanor")
GL = os.path.join(TOR, "UnknownsColdCase", "Resources", "maps", "glacier")

SHEETS = {
    "wm": ["wm_log_dark", "wm_log_birch", "wm_coal", "wm_scuttle", "wm_basket", "wm_hatch"],
    "gl": ["gl_ski_red", "gl_pole", "gl_ski_yellow", "gl_crate", "gl_bucket", "gl_hatch"],
}


def cut(name):
    return os.path.join(CUT, name + ".png")


def target(m, part):
    return os.path.join(WM, f"task_wm_chute_{part}.png") if m == "wm" else os.path.join(GL, f"task_glacier_chute_{part}.png")


def length(src, dst, px):
    """Waagerechtes Stueck auf px Breite bringen (Seitenverhaeltnis bleibt)."""
    im = S.trim(Image.open(src).convert("RGBA"))
    k = px / im.width
    im = im.resize((px, max(1, round(im.height * k))), Image.LANCZOS)
    im.save(dst)
    print(f"{os.path.basename(dst)} {im.width}x{im.height}")


def from_box(sheet, box, dst):
    """Motiv aus einem festen Ausschnitt des Rohblatts freistellen (die Birke: der Zellschnitt nahm eine Randlinie mit)."""
    tmp = os.path.join(CUT, "_box.png")
    Image.open(sheet).convert("RGB").crop(box).save(tmp)
    S.einzeln(tmp, dst)
    os.remove(tmp)


def warmer(src, dst):
    """Rinde heller und roetlicher, Scheit kuerzer (drittes Scheit, damit nicht zweimal dasselbe im Schacht steckt)."""
    im = Image.open(src).convert("RGBA")
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if v > 0.18:
                h = (h - 0.03) % 1.0
                s = min(1.0, s * 1.15)
                v = min(1.0, v * 1.4)
            nr, ng, nb = colorsys.hsv_to_rgb(h, s, v)
            px[x, y] = (round(nr * 255), round(ng * 255), round(nb * 255), a)
    im = im.transpose(Image.FLIP_TOP_BOTTOM)
    im = im.resize((round(im.width * 0.8), im.height), Image.LANCZOS)
    im.save(dst)
    print(f"{os.path.basename(dst)} umgefaerbt")


def main():
    for m, names in SHEETS.items():
        S.blatt(os.path.join(RAW, f"{m}_sheet.png"), 3, 2, CUT, names)
    from_box(os.path.join(RAW, "wm_sheet.png"), (425, 130, 840, 295), cut("wm_log_birch"))
    made = []

    # Hollowmere: Scheite im Kohleschacht, unten Kohle in den Eimer und Scheite in den Korb
    length(cut("wm_log_dark"), target("wm", "piece0"), 270)
    length(cut("wm_log_birch"), target("wm", "piece1"), 270)
    warmer(target("wm", "piece0"), target("wm", "piece2"))
    shutil.copyfile(target("wm", "piece0"), target("wm", "item1"))
    S.passend(cut("wm_coal"), target("wm", "item0"), 90, 80, "mitte")
    S.passend(cut("wm_hatch"), target("wm", "hatch"), 380, 330, "mitte")
    S.passend(cut("wm_scuttle"), target("wm", "bin0"), 160, 140, "unten")
    S.passend(cut("wm_basket"), target("wm", "bin1"), 160, 140, "unten")

    # Glacier: Ski und Stoecke im Rueckgabeschacht, unten Ski in die Kiste und Stoecke in den Eimer
    length(cut("gl_ski_red"), target("gl", "piece0"), 280)
    length(cut("gl_pole"), target("gl", "piece1"), 270)
    length(cut("gl_ski_yellow"), target("gl", "piece2"), 280)
    shutil.copyfile(target("gl", "piece0"), target("gl", "item0"))
    shutil.copyfile(target("gl", "piece1"), target("gl", "item1"))
    S.passend(cut("gl_hatch"), target("gl", "hatch"), 380, 330, "mitte")
    S.passend(cut("gl_crate"), target("gl", "bin0"), 160, 140, "unten")
    S.passend(cut("gl_bucket"), target("gl", "bin1"), 160, 140, "unten")

    for m in ("wm", "gl"):
        for p in ("piece0", "piece1", "piece2", "hatch", "item0", "item1", "bin0", "bin1"):
            made.append(target(m, p))
    S.blick(os.path.join(RAW, "chute_alle.png"), made)


if __name__ == "__main__":
    main()
