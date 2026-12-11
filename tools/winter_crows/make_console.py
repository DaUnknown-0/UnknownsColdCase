# Unknown's Cold Case: Konsolenbild fuer "Shoo the Crows" auf Hollowmere Winter (Vogelscheuche mit Glockenpfosten).
# Setzt die Minispiel-Teile task_wm_crows_{scarecrow,post,bell}.png zu Resources/wmanor/villa_consoles_9.png zusammen
# (160 Pixel je Meter wie die uebrigen Konsolen der Karte). Aufruf: python make_console.py
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
RES = os.path.normpath(os.path.join(HERE, "..", "..", "Resources", "wmanor"))
W, H, GROUND = 312, 256, 6


def part(name, scale):
    im = Image.open(os.path.join(RES, f"task_wm_crows_{name}.png")).convert("RGBA")
    return im.resize((round(im.width * scale), round(im.height * scale)), Image.LANCZOS)


def main():
    page = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    scare, post, bell = part("scarecrow", 0.8), part("post", 0.72), part("bell", 0.72)
    px = W - post.width - 4
    py = H - GROUND - post.height
    page.alpha_composite(post, (px, py))
    page.alpha_composite(bell, (px + 8 - bell.width // 2, py + 27))
    page.alpha_composite(scare, (2, H - GROUND - scare.height))
    out = os.path.join(RES, "villa_consoles_9.png")
    page.save(out)
    print(f"{out}: {W}x{H}, Fusspunkt {GROUND / H:.4f}")


if __name__ == "__main__":
    main()
