# make_art.py - Glacier Lodge, Grafik-Durchgang 11.12. (Auftrag GK): aus den H3-Rohbildern alle Einzelbilder erzeugen.
#
#   python make_art.py            Boegen aus _rework/winter/roh/GK zerlegen -> glacier_art/cut/<name>.png,
#                                 Einzel-Nachzeichnungen (roh/GK/einzeln/<name>.png) ersetzen die Zelle gleichen Namens,
#                                 Signatur-Konsolen (fixshower.png, pickuptowels.png) nach tools/signature/glacier,
#                                 Kontaktblatt glacier_art/blick.png
#
# Die Rohbilder kommen aus run_h3.sh (Prompts in glacier_art/prompts). H3 malt oft einen weissen Rand von etwa 10 px um
# das Blatt: der wird vor dem Freistellen abgeschnitten (sonst haelt key_bg den Rand fuer den Hintergrund).

import os
import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]                                   # TOR Mod
ROH = ROOT / "_rework" / "winter" / "roh" / "GK"
CUT = HERE / "cut"
SIG = HERE.parent / "signature" / "glacier"
sys.path.insert(0, str(ROOT / "_rework" / "winter" / "tools"))
sys.path.insert(0, str(ROOT / "Assets" / "TaskRework"))
import gpt_redraw as G  # noqa: E402
import schnitt  # noqa: E402

SHEETS = {
    "gk_props_3": ["wartebank", "werkzeugwand", "ersatzrollen", "schaltpult", "monitorwand", "oelfaesser", "kabeltrommel", "werkbank"],
    "gk_props_4": ["messhuette", "funkmast", "pistenplan", "funktisch", "spinde", "akja", "sondenregal", "kaffeeecke"],
    "gk_props_5": ["skistaender", "rodel", "laterne_gl", "holzstapel", "muelleimer", "fangzaun", "schlittschuhbank", "schneehaufen"],
    "gk_rocks": ["fels_0", "fels_1", "fels_2", "fels_3", "fels_4", "latsche", "fels_6", "fels_7"],
    "gk_consoles_3": ["con_brake", "con_gearbox", "con_cannondesk", "con_icebox", "con_saunabucket", "con_chopblock",
                      "con_snowstake", "con_riskboard"],
    "gk_consoles_4": ["con_pullgen", "con_patchpanel", "con_teakettle", "con_heatlamp", "con_chute", "con_waxbench",
                      "pistenstange", "bande"],
}
# Signatur-Konsolen (signature_tasks.py): Bild 100 px = 1 m, Fusspunkt unten Mitte. Quelle, Hoehe in m.
SIGNATURE = {"fixshower.png": ("cut:con_waxbench", 1.05), "pickuptowels.png": ("consoles_1:7", 1.0)}


def strip_border(im):
    """Weissen (oder andersfarbigen) Rand bis 30 px abschneiden: so lange die aeussere Zeile/Spalte nicht magentafarben ist."""
    a = np.asarray(im.convert("RGB")).astype(int)
    def magenta(px):
        r, g, b = px[..., 0], px[..., 1], px[..., 2]
        return float(np.mean((r > 140) & (b > 90) & (g < 90)))
    t = b_ = l = r = 0
    H, W = a.shape[:2]
    while t < 30 and magenta(a[t, :]) < 0.6:
        t += 1
    while b_ < 30 and magenta(a[H - 1 - b_, :]) < 0.6:
        b_ += 1
    while l < 30 and magenta(a[:, l]) < 0.6:
        l += 1
    while r < 30 and magenta(a[:, W - 1 - r]) < 0.6:
        r += 1
    m = 3
    return im.crop((l + m if l else 0, t + m if t else 0, W - (r + m if r else 0), H - (b_ + m if b_ else 0))), (t, b_, l, r)


def main():
    CUT.mkdir(exist_ok=True)
    made = []
    for sheet, names in SHEETS.items():
        src = ROH / f"{sheet}.png"
        if not src.exists():
            print(f"FEHLT: {src.name}")
            continue
        im, border = strip_border(Image.open(src))
        tmp = ROH / f"{sheet}_rand.png"
        im.save(tmp)
        cells = G.cut_local(str(tmp), 4, 2)
        for name, cell in zip(names, cells):
            if cell is None:
                print(f"LEER: {sheet} -> {name}")
                continue
            schnitt.trim(cell).save(CUT / f"{name}.png")
            made.append(name)
        print(f"{sheet}: Rand {border}, {sum(c is not None for c in cells)} Motive")
    one = ROH / "einzeln"
    if one.exists():
        for p in sorted(one.glob("*.png")):
            if p.stem.endswith("_frei"):
                continue
            frei, _bg = G.key_bg(strip_border(Image.open(p))[0])
            schnitt.trim(frei).save(CUT / f"{p.stem}.png")
            print(f"einzeln: {p.stem}")
    SIG.mkdir(parents=True, exist_ok=True)
    for out, (src, h) in SIGNATURE.items():
        if src.startswith("cut:"):
            p = CUT / f"{src[4:]}.png"
            if not p.exists():
                print(f"FEHLT fuer {out}: {p.name}")
                continue
            im = Image.open(p).convert("RGBA")
        else:
            sys.path.insert(0, str(HERE.parent))
            import winter_art as WA
            sheet, idx = src.split(":")
            im = WA.cells(f"glacier_{sheet}")[int(idx)]
        im = schnitt.trim(im)
        hp = round(h * 100)
        im = im.resize((max(1, round(im.width * hp / im.height)), hp), Image.LANCZOS)
        a = np.asarray(im.getchannel("A"))
        im.putalpha(Image.fromarray(np.where(a < 110, 0, 255).astype(np.uint8)))
        im.save(SIG / out)
        print(f"Signatur: {out} {im.size}")
    files = [str(CUT / f"{n}.png") for names in SHEETS.values() for n in names if (CUT / f"{n}.png").exists()]
    if files:
        schnitt.blick(str(HERE / "blick.png"), files)
        print("Kontaktblatt:", HERE / "blick.png")


if __name__ == "__main__":
    main()
