"""Generate seamless surface textures for the shared HQ station."""
from pathlib import Path
import random
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[1] / "Assets" / "Textures" / "Station"
OUT.mkdir(parents=True, exist_ok=True)
random.seed(7)

def save(name, img):
    img.save(OUT / name)
    print("wrote", name, img.size)

def hull_panels():
    s = 512
    img = Image.new("RGB", (s, s), (38, 46, 58))
    d = ImageDraw.Draw(img)
    # panel seams
    panel = 64
    for x in range(0, s, panel):
        d.line([(x, 0), (x, s)], fill=(22, 28, 38), width=2)
    for y in range(0, s, panel):
        d.line([(0, y), (s, y)], fill=(22, 28, 38), width=2)
    # rivets
    for x in range(panel // 2, s, panel):
        for y in range(panel // 2, s, panel):
            r = 3
            d.ellipse([x - r, y - r, x + r, y + r], fill=(95, 110, 135))
            d.ellipse([x - 1, y - 1, x + 1, y + 1], fill=(160, 180, 210))
    # noise
    px = img.load()
    for _ in range(4000):
        x = random.randrange(s); y = random.randrange(s)
        v = random.randint(-12, 12)
        c = px[x, y]
        px[x, y] = (max(0, min(255, c[0] + v)), max(0, min(255, c[1] + v)), max(0, min(255, c[2] + v)))
    save("hull_panels.png", img)

def radiator():
    s = 512
    img = Image.new("RGB", (s, s), (18, 24, 34))
    d = ImageDraw.Draw(img)
    fin = 16
    for y in range(0, s, fin):
        d.rectangle([0, y, s, y + fin - 2], fill=(40, 52, 70))
        d.line([(0, y + fin - 2), (s, y + fin - 2)], fill=(90, 120, 160), width=1)
    # vertical struts
    for x in range(0, s, 64):
        d.line([(x, 0), (x, s)], fill=(60, 78, 105), width=2)
    px = img.load()
    for _ in range(2000):
        x = random.randrange(s); y = random.randrange(s)
        v = random.randint(-8, 8)
        c = px[x, y]
        px[x, y] = (max(0, min(255, c[0] + v)), max(0, min(255, c[1] + v)), max(0, min(255, c[2] + v)))
    save("radiator.png", img)

def docking_sphere():
    s = 512
    img = Image.new("RGB", (s, s), (28, 52, 82))
    d = ImageDraw.Draw(img)
    panel = 48
    for x in range(0, s, panel):
        d.line([(x, 0), (x, s)], fill=(18, 34, 58), width=2)
    for y in range(0, s, panel):
        d.line([(0, y), (s, y)], fill=(18, 34, 58), width=2)
    # windows
    for x in range(panel // 2, s, panel):
        for y in range(panel // 2, s, panel):
            r = 4
            d.ellipse([x - r, y - r, x + r, y + r], fill=(120, 200, 255))
            d.ellipse([x - 2, y - 2, x + 2, y + 2], fill=(200, 235, 255))
    px = img.load()
    for _ in range(3000):
        x = random.randrange(s); y = random.randrange(s)
        v = random.randint(-10, 10)
        c = px[x, y]
        px[x, y] = (max(0, min(255, c[0] + v)), max(0, min(255, c[1] + v)), max(0, min(255, c[2] + v)))
    save("docking_sphere.png", img)

def reactor_truss():
    s = 512
    img = Image.new("RGB", (s, s), (24, 28, 36))
    d = ImageDraw.Draw(img)
    panel = 32
    for x in range(0, s, panel):
        d.line([(x, 0), (x, s)], fill=(14, 18, 24), width=2)
    for y in range(0, s, panel):
        d.line([(0, y), (s, y)], fill=(14, 18, 24), width=2)
    # bolts
    for x in range(panel // 2, s, panel):
        for y in range(panel // 2, s, panel):
            d.ellipse([x - 2, y - 2, x + 2, y + 2], fill=(70, 80, 95))
    # glow stripe
    for y in range(s // 2 - 3, s // 2 + 4):
        for x in range(s):
            d.point((x, y), fill=(40, 120, 180))
    px = img.load()
    for _ in range(2500):
        x = random.randrange(s); y = random.randrange(s)
        v = random.randint(-8, 8)
        c = px[x, y]
        px[x, y] = (max(0, min(255, c[0] + v)), max(0, min(255, c[1] + v)), max(0, min(255, c[2] + v)))
    save("reactor_truss.png", img)

if __name__ == "__main__":
    hull_panels(); radiator(); docking_sphere(); reactor_truss()
    print("done")
