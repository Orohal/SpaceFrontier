"""Generate orthographic calibration reference planes for the shared HQ station.

Output (transparent PNGs) goes to Assets/Textures/StationRefs/:
  profile.png - side elevation, 8,064.5 m x 1,600 m
  plan.png    - top-down view, 1,600 m x 8,064.5 m
  front.png   - docking-bay frontal view, 1,600 m x 1,600 m

These are original calibration guides for exact alignment. To work from external
free blueprints instead, replace the three PNGs with your own orthographic images
of the same proportions (the HQ reference planes are hidden by default; press F6
in-game or set ShowReferencePlanes on StationHQ to display them).
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parents[1] / "Assets" / "Textures" / "StationRefs"
OUT.mkdir(parents=True, exist_ok=True)

CYAN = (90, 210, 255, 235)
CYAN_FILL = (90, 210, 255, 45)
WHITE_FILL = (225, 240, 255, 35)
WHITE = (225, 240, 255, 220)
DIM = (120, 180, 220, 110)
GRID = (90, 150, 200, 55)

TOTAL = 8064.5
FRONT = TOTAL * 0.20
CYL = TOTAL * 0.55
REAR = TOTAL * 0.25
CYL_R = 420.0
TIP_R = 800.0


def font(size):
    for path in ("C:/Windows/Fonts/consola.ttf", "C:/Windows/Fonts/arial.ttf"):
        if Path(path).exists():
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def grid(draw, w, h, step=100):
    for x in range(0, w, step):
        draw.line([(x, 0), (x, h)], fill=GRID, width=4)
    for y in range(0, h, step):
        draw.line([(0, y), (w, y)], fill=GRID, width=4)


def make_profile():
    w, h = 2520, 500
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    grid(d, w, h)
    sx = w / TOTAL
    sy = h / (TIP_R * 2)
    cx = h / 2
    X = lambda m: m * sx  # 0 m at left (docking tip)
    Y = lambda m: cx - m * sy

    # Station silhouette (left = docking tip, right = aft reactor)
    d.ellipse([X(0) - 190 * sx, Y(190), X(380), Y(-190)], outline=CYAN, width=14)
    d.rectangle([X(380), Y(150), X(FRONT), Y(-150)], outline=CYAN, width=14)
    d.rectangle([X(FRONT), Y(CYL_R), X(FRONT + CYL), Y(-CYL_R)], outline=WHITE, width=14, fill=WHITE_FILL)
    d.rectangle([X(FRONT + CYL * 0.19), Y(TIP_R), X(FRONT + CYL * 0.81), Y(-TIP_R)], outline=CYAN, width=14, fill=CYAN_FILL)
    d.rectangle([X(FRONT + CYL), Y(270), X(TOTAL - 100), Y(-270)], outline=CYAN, width=14)
    d.ellipse([X(TOTAL - 160), Y(100), X(TOTAL), Y(-100)], outline=WHITE, width=14)

    # Section dividers and dimension labels
    for m, label in ((FRONT, "20% C&C"), (FRONT + CYL, "55% CYL"), (TOTAL, "25% REAR")):
        d.line([(X(m), 10), (X(m), h - 10)], fill=DIM, width=8)
        d.text((max(4, X(m) - 110), h - 28), label, fill=WHITE, font=font(38))
    d.line([(X(0), 24), (X(TOTAL), 24)], fill=WHITE, width=8)
    d.text((w // 2 - 180, 30), "TOTAL 8064.5 m (5 mi)", fill=WHITE, font=font(44))
    d.text((X(FRONT + CYL * 0.19), 42), "RADIATOR SPAN 1600 m", fill=CYAN, font=font(32))
    d.text((X(FRONT + 40), Y(CYL_R) + 20), "CYLINDER 840 m", fill=WHITE, font=font(32))
    img.save(OUT / "profile.png")


def make_plan():
    w, h = 500, 2520
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    grid(d, w, h)
    sx = w / (TIP_R * 2)
    sy = h / TOTAL
    cx = w / 2
    X = lambda m: cx + m * sx
    Y = lambda m: m * sy

    d.ellipse([X(-190), Y(0), X(190), Y(380)], outline=CYAN, width=14)
    d.rectangle([X(-150), Y(380), X(150), Y(FRONT)], outline=CYAN, width=14)
    d.rectangle([X(-CYL_R), Y(FRONT), X(CYL_R), Y(FRONT + CYL)], outline=WHITE, width=14, fill=WHITE_FILL)
    d.rectangle([X(-TIP_R), Y(FRONT + CYL * 0.19), X(TIP_R), Y(FRONT + CYL * 0.81)], outline=CYAN, width=14, fill=CYAN_FILL)
    d.rectangle([X(-270), Y(FRONT + CYL), X(270), Y(TOTAL - 100)], outline=CYAN, width=14)

    for m, label in ((FRONT, "20%"), (FRONT + CYL, "55%"), (TOTAL, "25%")):
        d.line([(10, Y(m)), (w - 10, Y(m))], fill=DIM, width=8)
        d.text((12, Y(m) + 8), label, fill=WHITE, font=font(38))
    d.line([(24, Y(0)), (24, Y(TOTAL))], fill=WHITE, width=8)
    d.text((40, Y(TOTAL * 0.42)), "8064.5 m", fill=WHITE, font=font(40))
    d.text((40, Y(FRONT + CYL * 0.5)), "1600 m", fill=CYAN, font=font(38))
    img.save(OUT / "plan.png")


def make_front():
    s = 1024
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    grid(d, s, s, 64)
    cx = s / 2
    m2p = s / (TIP_R * 2)
    X = lambda m: cx + m * m2p
    Y = lambda m: cx - m * m2p

    # 4 radiator fins at 0/90/180/270 deg, main hull, docking sphere & collar
    d.rectangle([X(-TIP_R), Y(9), X(TIP_R), Y(-9)], outline=CYAN, width=14)
    d.rectangle([X(-9), Y(TIP_R), X(9), Y(-TIP_R)], outline=CYAN, width=14)
    d.ellipse([X(-CYL_R), Y(CYL_R), X(CYL_R), Y(-CYL_R)], outline=WHITE, width=14)
    d.ellipse([X(-190), Y(190), X(190), Y(-190)], outline=CYAN, width=14)
    d.ellipse([X(-130), Y(130), X(130), Y(-130)], outline=WHITE, width=14)
    d.line([(X(-TIP_R), Y(0)), (X(TIP_R), Y(0))], fill=DIM, width=4)
    d.line([(X(0), Y(-TIP_R)), (X(0), Y(TIP_R))], fill=DIM, width=4)
    d.text((20, 20), "FRONT ALIGNMENT - 1600 m / 840 m / 190 m", fill=WHITE, font=font(40))
    d.text((20, 52), "4 radiator fins @ 90 deg", fill=CYAN, font=font(32))
    img.save(OUT / "front.png")


if __name__ == "__main__":
    make_profile()
    make_plan()
    make_front()
    print("Generated orthographic HQ reference planes in", OUT)
