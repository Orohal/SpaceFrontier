"""Generate high-contrast, visibly detailed basecolor maps for the shared HQ.

These combine panel/rivet/rib detail with the CC0 1.0 normal & roughness maps
from 3d.freegameui.net in Assets/Textures/Station/CC0/. Original procedural
basecolors are released under CC0 1.0 alongside the material set.
"""
from pathlib import Path
import random
from PIL import Image, ImageDraw, ImageEnhance

OUT = Path(__file__).resolve().parents[1] / "Assets" / "Textures" / "Station" / "CC0"
OUT.mkdir(parents=True, exist_ok=True)
random.seed(12)
S = 1024


def noise(img, amount=14):
    px = img.load()
    for _ in range(18000):
        x = random.randrange(S); y = random.randrange(S)
        v = random.randint(-amount, amount)
        c = px[x, y]
        px[x, y] = (max(0, min(255, c[0] + v)), max(0, min(255, c[1] + v)), max(0, min(255, c[2] + v)))
    return img


def save(name, img):
    img = noise(img)
    img.save(OUT / name, optimize=True)
    print("wrote", name, img.size, (OUT / name).stat().st_size)


def hull_panels():
    img = Image.new("RGB", (S, S), (126, 138, 156))
    d = ImageDraw.Draw(img)
    p = 128
    for x in range(0, S, p):
        for y in range(0, S, p):
            c = random.randint(-10, 10)
            base = (126 + c, 138 + c, 156 + c)
            d.rectangle([x + 3, y + 3, x + p - 4, y + p - 4], fill=base, outline=(170, 185, 205), width=2)
            d.line([(x + 3, y + p - 4), (x + p - 4, y + p - 4)], fill=(70, 80, 96), width=3)
            d.line([(x + p - 4, y + 3), (x + p - 4, y + p - 4)], fill=(78, 90, 108), width=3)
            # Rivets in corners
            for rx in (x + 12, x + p - 13):
                for ry in (y + 12, y + p - 13):
                    d.ellipse([rx - 3, ry - 3, rx + 3, ry + 3], fill=(190, 205, 225))
                    d.ellipse([rx - 1, ry - 1, rx + 1, ry + 1], fill=(60, 72, 88))
            # Service hatch on some panels
            if (x // p + y // p) % 3 == 0:
                d.rectangle([x + 34, y + 34, x + p - 34, y + p - 34], outline=(88, 102, 124), width=3)
    save("hull_basecolor.png", img)


def rib_basecolor():
    img = Image.new("RGB", (S, S), (62, 72, 88))
    d = ImageDraw.Draw(img)
    step = 64
    for x in range(0, S, step):
        d.rectangle([x + 2, 0, x + 18, S], fill=(126, 140, 162))
        d.rectangle([x + 18, 0, x + 22, S], fill=(36, 44, 56))
        d.rectangle([x + 22, 0, x + 28, S], fill=(92, 106, 128))
        d.line([(x, 0), (x, S)], fill=(24, 30, 40), width=3)
    for y in range(0, S, 128):
        d.line([(0, y), (S, y)], fill=(30, 38, 50), width=4)
        for x in range(10, S, step):
            d.ellipse([x - 3, y + 14 - 3, x + 3, y + 14 + 3], fill=(165, 180, 200))
    save("rib_basecolor.png", img)


def radiator_basecolor():
    img = Image.new("RGB", (S, S), (20, 28, 40))
    d = ImageDraw.Draw(img)
    step = 24
    for y in range(0, S, step):
        d.rectangle([0, y, S, y + step - 3], fill=(46, 60, 80))
        d.line([(0, y + step - 3), (S, y + step - 3)], fill=(110, 145, 190), width=2)
    for x in range(0, S, 128):
        d.rectangle([x, 0, x + 6, S], fill=(70, 86, 110))
        d.line([(x + 6, 0), (x + 6, S)], fill=(16, 22, 32), width=2)
    save("radiator_basecolor.png", img)


def docking_basecolor():
    img = Image.new("RGB", (S, S), (52, 96, 146))
    d = ImageDraw.Draw(img)
    step = 48
    for y in range(0, S, step):
        d.rectangle([0, y + 2, S, y + step - 6], fill=(62, 110, 164))
        d.line([(0, y + step - 6), (S, y + step - 6)], fill=(28, 56, 92), width=4)
        d.line([(0, y + 2), (S, y + 2)], fill=(110, 165, 215), width=2)
    for x in range(0, S, 256):
        d.line([(x, 0), (x, S)], fill=(24, 48, 80), width=5)
        d.ellipse([x + 10, 18, x + 22, 30], fill=(185, 220, 250))
    # Yellow/black docking hazard stripe
    for x in range(0, S, 32):
        d.polygon([(x, S - 30), (x + 16, S - 30), (x + 8, S - 12), (x - 8, S - 12)], fill=(220, 175, 50))
    save("docking_basecolor.png", img)


if __name__ == "__main__":
    hull_panels(); rib_basecolor(); radiator_basecolor(); docking_basecolor()
    print("done")
