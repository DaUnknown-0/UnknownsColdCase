# Vorher/Nachher der Winterdeko: zwei Gesamtfotos aus dem Freeplay-Autotest nebeneinander, darunter drei Ausschnitte
# (Halle, Kaminzimmer, Brunnenhof) je links alt, rechts neu.
#   python vorher_nachher.py <foto_alt> <foto_neu> <ziel.png>
import sys
from PIL import Image, ImageDraw, ImageFont

PPM = 40                     # Gesamtfoto: 40 px/m
X0, Y1 = -17.0, 14.0         # linke obere Ecke der Karte in Metern

def px(x, y):
    return int((x - X0) * PPM), int((Y1 - y) * PPM)

AUSSCHNITTE = [("Hall", (-6.5, -10.5, 7.5, 6.5)), ("Fireplace / Study", (8.5, -8.0, 17.5, 1.5)),
               ("Fountain court", (8.5, -22.0, 22.0, -12.0))]

def font(sz):
    try:
        return ImageFont.truetype("arial.ttf", sz)
    except OSError:
        return ImageFont.load_default()

def main():
    alt = Image.open(sys.argv[1]).convert("RGB")
    neu = Image.open(sys.argv[2]).convert("RGB")
    ziel = sys.argv[3]
    s = 0.5
    w, h = int(alt.width * s), int(alt.height * s)
    kopf = 40
    teile = []
    for name, (x0, y0, x1, y1) in AUSSCHNITTE:
        a, b = px(x0, y1), px(x1, y0)
        box = (a[0], a[1], b[0], b[1])
        teile.append((name, alt.crop(box), neu.crop(box)))
    zh = []
    for _, ca, _ in teile:
        f = w / ca.width
        zh.append(int(ca.height * f))
    H = kopf + h + sum(kopf + z for z in zh)
    out = Image.new("RGB", (2 * w + 10, H), (24, 26, 32))
    d = ImageDraw.Draw(out)
    d.text((10, 8), "BEFORE", fill=(230, 230, 230), font=font(26))
    d.text((w + 20, 8), "AFTER (winter deco)", fill=(230, 230, 230), font=font(26))
    out.paste(alt.resize((w, h), Image.LANCZOS), (0, kopf))
    out.paste(neu.resize((w, h), Image.LANCZOS), (w + 10, kopf))
    y = kopf + h
    for (name, ca, cn), z in zip(teile, zh):
        d.text((10, y + 8), name, fill=(230, 230, 230), font=font(24))
        y += kopf
        out.paste(ca.resize((w, z), Image.LANCZOS), (0, y))
        out.paste(cn.resize((w, z), Image.LANCZOS), (w + 10, y))
        y += z
    out.save(ziel, optimize=True)
    print(ziel, out.size)

if __name__ == "__main__":
    main()
