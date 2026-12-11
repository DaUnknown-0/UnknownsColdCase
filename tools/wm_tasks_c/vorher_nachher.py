# vorher_nachher.py - Vorher/Nachher-Bilder je Minispiel (altes und neues half-Foto nebeneinander) fuer den Bericht MF.
#   python vorher_nachher.py <neuer Testordner, z. B. winter_mf_t1>
# Alt: UnknownsAtlas/tools/hive/_out/winter_mc_bild1/wintermanor_shots/. Ziel: _rework/winter/roh/MF/vn_<art>.png.
# Bei mehrstufigen Arten steht die zweite Zeile (Schritt 1) darunter.
import glob
import os
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(TOR, "UnknownsAtlas", "tools", "hive", "_out")
DST = os.path.join(TOR, "_rework", "winter", "roh", "MF")
OLD = os.path.join(OUT, "winter_mc_bild1", "wintermanor_shots")
# Art -> Liste alter half-Fotos (Reihenfolge = Teile)
ARTS = {
    "recipe": ["task_recipe_half_005454.png", "task_recipe_half_005458.png"],
    "measure": ["task_measure_half_005523.png"],
    "orders": ["task_orders_half_005559.png"],
    "matchlight": ["task_matchlight_half_005608.png"],
    "snap": ["task_snap_half_005535.png"],
    "handpump": ["task_handpump_half_005505.png", "task_handpump_half_005513.png"],
    "funnel": ["task_handpump_half_005513.png"],  # alt nur als handpump-Schritt 1 fotografiert
    "pullstart": ["task_pullstart_half_005548.png"],
    "chestnuts": ["task_chestnuts_half_005542.png"],
    "warmup": ["task_warmup_half_005622.png"],
}


def main(new_dirs):
    news = []
    for d in new_dirs:
        news += sorted(glob.glob(os.path.join(OUT, d, "wintermanor_shots", "task_*_half_*.png")))
    for art, olds in ARTS.items():
        mine = [p for p in news if os.path.basename(p).startswith(f"task_{art}_half_")]
        if not mine:
            print(f"kein neues Foto: {art}")
            continue
        rows = []
        for i, o in enumerate(olds):
            op = os.path.join(OLD, o)
            np_ = mine[min(i, len(mine) - 1)] if i < len(mine) else None
            if not os.path.exists(op) or np_ is None:
                continue
            a = Image.open(op).convert("RGB")
            b = Image.open(np_).convert("RGB").resize(a.size)
            rows.append((a, b))
        if not rows:
            continue
        w, h = rows[0][0].size
        img = Image.new("RGB", (w * 2 + 10, (h + 24) * len(rows)), (30, 30, 34))
        d = ImageDraw.Draw(img)
        for r, (a, b) in enumerate(rows):
            y = r * (h + 24)
            d.text((6, y + 4), "vorher (mc_bild1)", fill=(230, 230, 230))
            d.text((w + 16, y + 4), "nachher", fill=(230, 230, 230))
            img.paste(a, (0, y + 24))
            img.paste(b, (w + 10, y + 24))
        p = os.path.join(DST, f"vn_{art}.png")
        img.save(p)
        print(p)


if __name__ == "__main__":
    main(sys.argv[1:])
