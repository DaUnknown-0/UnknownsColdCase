# Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
# Licensed under GPL-3.0-or-later. See LICENSE for details.
#
# winter_xmas.py - Weihnachtsdeko fuer Hollowmere im Winter (User 05.11.: "Weihnachtsdeko innen").
#
# GPT hat zwoelf Stuecke im Hollowmere-Stil gezeichnet (villa_qwen/gpt/wmanor/xmas_1.png, 4 x 3 auf Magenta). Dieses Werkzeug
# schneidet sie, bringt sie auf Objekt-Massstab (160 px/m, weicher Bodenschatten), packt sie in einen eigenen Atlas
# (Resources/wmanor/villa_props_<n>.png, n = naechster freier Index) und schreibt WinterManor/WinterManorXmas.g.cs mit den
# Eintraegen fuer AtlasMapDef.Props und kleinen Glas-Sperren am Fuss der grossen Stuecke.
#
#   python tools/winter_xmas.py

import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
CC = HERE.parent
QWEN = Path(r"D:\KI\sdcpp\villa_qwen")
sys.path.insert(0, str(QWEN))
import angel_costume as AC  # noqa: E402  (cut_cells: Magenta-Blatt -> Zellen)

SHEET = QWEN / "gpt" / "wmanor" / "xmas_1.png"
OUT = CC / "Resources" / "wmanor"
OUT_CS = CC / "WinterManor" / "WinterManorXmas.g.cs"
DATA_CS = CC / "WinterManor" / "WinterManorData.g.cs"
PPM = 160

# Zelle des Blatts -> Art, Hoehe des Sprites in Metern, Glas-Sperre am Fuss (Breite in m, 0 = keine)
KINDS = {
    "xmas_baum": (0, 2.7, 1.1), "xmas_baum_klein": (1, 1.5, 0.6), "xmas_geschenke": (2, 0.65, 0.0),
    "xmas_nussknacker": (3, 1.8, 0.4), "xmas_adventskranz": (4, 1.0, 0.5), "xmas_lebkuchenhaus": (5, 1.1, 0.9),
    "xmas_festtafel": (6, 1.25, 1.6), "xmas_schlitten": (7, 1.3, 1.6), "xmas_rentier_a": (8, 1.6, 0.8),
    "xmas_rentier_b": (9, 1.5, 0.8), "xmas_schneemann": (10, 1.8, 0.7), "xmas_holzkiste": (11, 0.95, 0.0),
}
# Platz: (Art, Mitte x, Standlinie y) in Weltmetern (Hausuebersicht mit Raster, Freeplay 06.11.).
# Kollisionspruefung 08.11.: Baum, Baeumchen und Nussknacker umgesetzt. Der Baum stand 0,47 m hinter der Daten-Konsole
# (sie verlor ihre Grundflaeche, man lief ins Bild) und 0,4 m vor der Osttuer, das Baeumchen genau auf Vent 3 (wer dort
# ausstieg, steckte im Glas fest), der Nussknacker 0,45 m vor der Westtuer.
PLACES = [
    ("xmas_baum", 3.4, 1.9),            # Eingangshalle, rechts vor der Freitreppe
    ("xmas_geschenke", 3.9, 1.4),       # davor
    ("xmas_nussknacker", -4.5, 2.4),    # Eingangshalle, Westseite
    ("xmas_baum_klein", -3.0, 13.0),    # Seance-Salon links neben dem Kamin
    ("xmas_lebkuchenhaus", -11.6, 12.4),  # Kueche
    ("xmas_adventskranz", -14.5, -6.6),   # Kapelle
    ("xmas_festtafel", 11.0, -5.6),     # Arbeitszimmer
    ("xmas_geschenke", 10.4, 3.1),      # Trophaeenzimmer
    ("xmas_holzkiste", 16.4, -1.6),     # Kaminzimmer
    ("xmas_schlitten", 3.0, -12.8),     # Vorplatz
    ("xmas_rentier_a", 9.5, -14.6),     # Brunnenhof
    ("xmas_rentier_b", 17.8, -18.2),    # Brunnenhof
    ("xmas_schneemann", 21.5, 7.2),     # Terrasse
]


def sprite(cell, height):
    h = int(round(height * PPM))
    w = max(1, int(round(cell.width * h / cell.height)))
    im = cell.resize((w, h), Image.LANCZOS)
    pad = int(0.12 * PPM)
    canvas = Image.new("RGBA", (w + 2 * pad, h + pad), (0, 0, 0, 0))
    sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([pad + w * 0.06, h - 0.16 * PPM, pad + w * 0.97, h + 0.07 * PPM], fill=(0, 0, 0, 105))
    canvas.alpha_composite(sh.filter(ImageFilter.GaussianBlur(0.06 * PPM)))
    canvas.alpha_composite(im, (pad, 0))
    return canvas, pad


def pack(images, width=2048):
    """Einfaches Regal-Packen: (Art, Bild) -> Atlas und Lage (x, y oben)."""
    x = y = row = 0
    pos = {}
    for k, im in images:
        if x + im.width > width:
            x, y, row = 0, y + row + 4, 0
        pos[k] = (x, y)
        x += im.width + 4
        row = max(row, im.height)
    h = y + row
    atlas = Image.new("RGBA", (width, int(2 ** np.ceil(np.log2(max(h, 1))))), (0, 0, 0, 0))
    for k, im in images:
        atlas.alpha_composite(im, pos[k])
    return atlas, pos


def main():
    cells = AC.cut_cells(str(SHEET), 4, 3)
    assert all(cells), "leere Zelle im Weihnachtsblatt"
    used = sorted({p[0] for p in PLACES})
    images, pads = [], {}
    for k in used:
        idx, height, _g = KINDS[k]
        im, pad = sprite(cells[idx], height)
        images.append((k, im))
        pads[k] = pad
    atlas, pos = pack(images)
    data = DATA_CS.read_text(encoding="utf-8")
    block = data[data.index("Props ="):data.index("};", data.index("Props ="))]
    n = max(int(a) for a in re.findall(r'\("[a-z_0-9]+", (\d+),', block)) + 1
    atlas.save(OUT / f"villa_props_{n}.png", optimize=True)
    size = dict(images)
    L = ["// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0",
         "// Licensed under GPL-3.0-or-later. See LICENSE for details.",
         "//",
         "// AUTOMATISCH ERZEUGT von tools/winter_xmas.py - NICHT VON HAND AENDERN.",
         f"// Weihnachtsdeko fuer Hollowmere im Winter: Atlas villa_props_{n}.png, Eintraege wie WinterManorData.Props.",
         "",
         "using UnityEngine;",
         "",
         "namespace UnknownsColdCase;",
         "",
         "internal static class WinterManorXmas",
         "{",
         "    public static readonly (string Kind, int Atlas, int X, int Y, int W, int H, float WorldX, float WorldY, float BaseY, float FootX0, float FootX1)[] Props =",
         "    {"]
    glass = []
    for kind, cx, base in PLACES:
        im = size[kind]
        x, top = pos[kind]
        y = atlas.height - top - im.height
        pad = pads[kind]
        wx = cx - im.width / 2 / PPM
        wy = base - pad / PPM
        w_m = (im.width - 2 * pad) / PPM
        L.append(f'        ("{kind}", {n}, {x}, {y}, {im.width}, {im.height}, {wx:.3f}f, {wy:.3f}f, {base:.3f}f, {cx - w_m / 2:.3f}f, {cx + w_m / 2:.3f}f),')
        gw = KINDS[kind][2]
        if gw > 0:
            glass.append((cx - gw / 2, base - 0.05, cx + gw / 2, base + 0.35))
    L += ["    };", "", "    // Glas-Sperren am Fuss der grossen Stuecke (man laeuft nicht durch den Baum)",
          "    public static readonly Vector2[][] Glass =", "    {"]
    for x0, y0, x1, y1 in glass:
        L.append(f"        new Vector2[] {{ new({x0:.3f}f, {y0:.3f}f), new({x1:.3f}f, {y0:.3f}f), new({x1:.3f}f, {y1:.3f}f), new({x0:.3f}f, {y1:.3f}f) }},")
    L += ["    };", "}", ""]
    OUT_CS.write_text("\n".join(L), encoding="utf-8")
    print(f"atlas villa_props_{n}.png {atlas.size}, {len(PLACES)} placements, {len(glass)} glass blocks -> {OUT_CS.name}")


if __name__ == "__main__":
    main()
