# plan_view.py - Planungsansicht fuer GK: Bodenbild mit 1-m-Raster, Konsolen, Requisiten-Fuessen und Gondel-Sperrzonen.
#   python plan_view.py <ausgabe.png> [x0 y0 x1 y1] [ppm]
import json, sys, importlib
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
L = importlib.import_module("glacier_layout")
RES = HERE.parent.parent / "Resources" / "maps" / "glacier"
m = json.load(open(RES / "map.json", encoding="utf-8"))
out = sys.argv[1]
x0, y0, x1, y1 = (float(v) for v in sys.argv[2:6]) if len(sys.argv) >= 6 else L.BOUNDS
s = float(sys.argv[6]) if len(sys.argv) >= 7 else 40
fl = Image.open(HERE.parent / "_glacier" / "preview_floor.jpg").convert("RGB")
fppm = fl.width / (L.BOUNDS[2] - L.BOUNDS[0])
bx0, by1 = L.BOUNDS[0], L.BOUNDS[3]
crop = fl.crop((int((x0 - bx0) * fppm), int((by1 - y1) * fppm), int((x1 - bx0) * fppm), int((by1 - y0) * fppm)))
im = crop.resize((int((x1 - x0) * s), int((y1 - y0) * s)))
d = ImageDraw.Draw(im, "RGBA")
P = lambda x, y: ((x - x0) * s, (y1 - y) * s)
f = ImageFont.truetype("arial.ttf", max(9, int(s * 0.22)))
for gx in range(int(x0), int(x1) + 1):
    d.line([P(gx, y0), P(gx, y1)], fill=(0, 0, 0, 60 if gx % 5 else 140))
    d.text(P(gx + 0.05, y1 - 0.05), str(gx), fill=(200, 0, 0), font=f)
for gy in range(int(y0), int(y1) + 1):
    d.line([P(x0, gy), P(x1, gy)], fill=(0, 0, 0, 60 if gy % 5 else 140))
    d.text(P(x0 + 0.05, gy + 0.3), str(gy), fill=(200, 0, 0), font=f)
for p in m["props"]:
    d.rectangle([P(p["footX0"], p["baseY"] + 0.15), P(p["footX1"], p["baseY"] - 0.15)], outline=(0, 120, 255, 255), width=2)
    d.text(P(p["footX0"], p["baseY"] - 0.15), p["kind"], fill=(0, 60, 200), font=f)
for k, (x, y) in m["consoles"].items():
    d.ellipse([P(x - 0.12, y + 0.12), P(x + 0.12, y - 0.12)], fill=(255, 230, 0, 255), outline=(0, 0, 0))
    d.text(P(x + 0.15, y), k.split("/")[0][:4] + "/" + k.split("/")[1].replace("Console", "")[:10], fill=(0, 0, 0), font=f)
for poly in m["glass"] + m["opaque"]:
    d.polygon([P(*q) for q in poly], outline=(255, 0, 0, 255))
for (px, py) in [(-18.2, -7.9), (18.5, 12.2), (-16.5, -7.55), (17, 12.63)]:
    d.ellipse([P(px - 1.5, py + 1.5), P(px + 1.5, py - 1.5)], outline=(255, 0, 255, 255), width=2)
for v in m["vents"].values():
    d.rectangle([P(v[0] - 0.3, v[1] + 0.2), P(v[0] + 0.3, v[1] - 0.2)], outline=(0, 160, 0, 255), width=2)
for c in m["cameras"]:
    d.ellipse([P(c[0] - 0.15, c[1] + 0.15), P(c[0] + 0.15, c[1] - 0.15)], fill=(220, 0, 0, 255))
for nm in ("emergencyButton", "surveillanceConsole", "adminTable", "freeplayLaptop", "spawn"):
    x, y = m[nm]
    d.rectangle([P(x - 0.15, y + 0.15), P(x + 0.15, y - 0.15)], fill=(255, 140, 0, 255))
    d.text(P(x + 0.2, y + 0.3), nm[:6], fill=(120, 40, 0), font=f)
for door in m["verticalDoors"] + m["horizontalDoors"]:
    if door["label"].startswith("parked"):
        continue
    d.ellipse([P(door["x"] - 0.2, door["y"] + 0.2), P(door["x"] + 0.2, door["y"] - 0.2)], fill=(80, 120, 255, 255))
im.save(out)
print(out, im.size)
