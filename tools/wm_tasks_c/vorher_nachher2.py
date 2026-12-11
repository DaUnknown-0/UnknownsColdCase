# vorher_nachher2.py - Vorher/Nachher-Bilder fuer den zweiten Feinschliff (MF2: Gruppen A und B, Reste aus C).
#   python vorher_nachher2.py <neuer Testordner, z. B. winter_mf2_t1> [weitere Ordner, der erste hat Vorrang]
# Alt: die Laeufe der Erbauer (ma_p2/ma_p3, mb_art2..4) und mf_t1. Ziel: _rework/winter/roh/MF/vn2_<art>.png.
# Je Zeile ein Schritt: (alter Ordner, altes Foto, neue Fotoart "half"/"done", Index unter den neuen Fotos dieser Art).
import glob
import os
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
TOR = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(TOR, "UnknownsAtlas", "tools", "hive", "_out")
DST = os.path.join(TOR, "_rework", "winter", "roh", "MF")

ARTS = {
    "sack": [("winter_ma_p2", "task_sack_half_003400.png", "half", -1)],
    "patchboard": [("winter_ma_p3", "task_patchboard_half_004842.png", "half", 0),
                   ("winter_ma_p3", "task_patchboard_half_004846.png", "half", 1)],
    "tapedeck": [("winter_ma_p2", "task_tapedeck_half_003339.png", "half", 0),
                 ("winter_ma_p2", "task_tapedeck_half_003345.png", "half", 1)],
    "moodlight": [("winter_ma_p2", "task_moodlight_half_003434.png", "half", 0)],
    "darksearch": [("winter_mb_art3", "task_darksearch_done_004032.png", "done", 0)],
    "tuner": [("winter_mb_art3", "task_tuner_half_004039.png", "half", 0)],
    "slidebox": [("winter_mb_art4", "task_slidebox_half_005019.png", "half", 0)],
    "scope": [("winter_mb_art2", "task_scope_half_002837.png", "half", 0)],
    "hearth": [("winter_mb_art3", "task_hearth_half_004023.png", "half", 0)],
    "handpump": [("winter_mf_t1", "task_handpump_half_053524.png", "half", -1)],
    "matchlight": [("winter_mf_t1", "task_matchlight_half_053458.png", "half", 0)],
}


def main(new_dirs):
    for art, rows_def in ARTS.items():
        rows = []
        for old_dir, old, phase, idx in rows_def:
            # erster Ordner, der genug Fotos dieser Art hat (ein Nachtest nur mit Schritt 0 liefert Schritt 1 nicht)
            news = []
            for d in new_dirs:
                cand = sorted(glob.glob(os.path.join(OUT, d, "wintermanor_shots", f"task_{art}_{phase}_*.png")))
                if cand and (idx < 0 or len(cand) > idx):
                    news = cand
                    break
            op = os.path.join(OUT, old_dir, "wintermanor_shots", old)
            if not news or not os.path.exists(op):
                print(f"fehlt: {art} ({old})")
                continue
            a = Image.open(op).convert("RGB")
            b = Image.open(news[idx]).convert("RGB").resize(a.size)
            rows.append((a, b, old_dir))
        if not rows:
            continue
        w, h = rows[0][0].size
        img = Image.new("RGB", (w * 2 + 10, (h + 24) * len(rows)), (30, 30, 34))
        dr = ImageDraw.Draw(img)
        for r, (a, b, od) in enumerate(rows):
            y = r * (h + 24)
            dr.text((6, y + 4), f"vorher ({od})", fill=(230, 230, 230))
            dr.text((w + 16, y + 4), "nachher", fill=(230, 230, 230))
            img.paste(a, (0, y + 24))
            img.paste(b, (w + 10, y + 24))
        p = os.path.join(DST, f"vn2_{art}.png")
        img.save(p)
        print(p)


if __name__ == "__main__":
    main(sys.argv[1:])
