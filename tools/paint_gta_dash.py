"""Draws everything flat in the cabin of the Alfa Romeo GTA 1300 Junior as one texture: dials, the wooden plate, the drilled floor plate, trip meter.
Needs Pillow:  python tools/paint_gta_dash.py
After photos of chassis AR 775403 (reference/gta/bonhams). The cells are the same as CELL in build_gta_cockpit.py.
"""
import math, os, random
from PIL import Image, ImageDraw, ImageFont
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
N, SS = 1024, 3
CELL = {"panel": (0, 0, 640, 212), "wood": (0, 220, 260, 80), "gauge": (270, 220, 120, 120), "trip": (400, 220, 240, 100), "plate": (650, 0, 256, 256), "badge": (912, 0, 96, 96), "label": (0, 310, 200, 40)}
INK, DIM, FACE, RED, BLUE = (226, 226, 218), (130, 130, 126), (19, 19, 21), (206, 44, 34), (72, 92, 116)
img = Image.new("RGB", (N * SS, N * SS), FACE); d = ImageDraw.Draw(img)
def font(n, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", n), max(4, int(px * SS)))
def at(cell): return CELL[cell][:2]
def rect(x, y, w, h, c, edge=None, r=0): d.rounded_rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), radius=r * SS, fill=c, outline=edge, width=SS)
def text(x, y, s, px, c=INK, f="arialbd.ttf", anchor="mm"): d.text((x * SS, y * SS), s, font=font(f, px), fill=c, anchor=anchor)
def disc(x, y, r, c, edge=None, w=1): d.ellipse(((x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS), fill=c, outline=edge, width=int(w * SS))
def snake(x, y, h, c):
    """The small snake of the badge."""
    p = [(x + h * .22 * math.sin(t * 9.2) * (1 - t * .25), y - h * .5 + h * t) for t in (i / 40 for i in range(41))]; d.line([(a * SS, b * SS) for a, b in p], fill=c, width=int(h * .13 * SS), joint="curve"); disc(p[0][0], p[0][1], h * .10, c)

# Angles of the needles in degrees, 0 to the right, as in cockpit_gta.json
LARGE, SMALL = (225, -45), (210, -30)
def dial(x, y, r, top, step, minor, sweep, size, face, red=1e9, first=0, numbers=lambda v: f"{v:g}"):
    disc(x, y, r * 1.02, (60, 60, 62)); disc(x, y, r, face); a = lambda v: math.radians(sweep[0] + (sweep[1] - sweep[0]) * v / top); p = lambda q, v: ((x + r * q * math.cos(a(v))) * SS, (y - r * q * math.sin(a(v))) * SS)
    for k in range(int(top / minor) + 1): v = k * minor; big = abs(v / step - round(v / step)) < 1e-6; v >= first and d.line((p(.95, v), p(.80 if big else .88, v)), fill=RED if v >= red else INK, width=int((2.6 if big else 1.2) * SS))
    for k in range(int(top / step) + 1): v = k * step; q = p(.63, v); v >= first and d.text(q, numbers(v), font=font("arialbd.ttf", size), fill=RED if v >= red else INK, anchor="mm")
x0, y0 = at("panel"); rect(x0, y0, 640, 212, FACE); random.seed(4)
for _ in range(5200): x, y, v = random.randrange(640), random.randrange(212), random.choice((14, 26, 29)); rect(x0 + x, y0 + y, 1, 1, (v, v, v + 2))   # the grain of the black vinyl
x, y = x0 + 196, y0 + 104; dial(x, y, 78, 220, 20, 10, LARGE, 12.5, (22, 24, 23)); rect(x - 25, y - 34, 50, 13, (10, 10, 10), DIM); text(x, y - 27, "10410", 11, INK, "consolab.ttf"); text(x, y + 32, "22.", 11, INK, "consolab.ttf"); text(x + 14, y + 32, "0", 11, RED, "consolab.ttf"); text(x, y + 50, "km/h", 9); text(x, y + 63, "VEGLIA BORLETTI", 5.5, DIM)
x, y = x0 + 424, y0 + 104; dial(x, y, 78, 10, 1, .5, LARGE, 15, BLUE, 9); text(x, y - 26, "Veglia", 11, INK, "ariali.ttf"); text(x, y + 38, "GIRI/1' x 1000", 7.5)
dial(x0 + 62, y0 + 100, 42, 8, 2, 1, SMALL, 11, (22, 24, 23)); text(x0 + 62, y0 + 124, "OLIO", 7, DIM); dial(x0 + 566, y0 + 100, 42, 120, 40, 10, SMALL, 10, (22, 24, 23), 105); text(x0 + 566, y0 + 124, "ACQUA", 7, DIM)
x0, y0 = at("wood"); rect(x0, y0, 260, 80, (104, 48, 30))
for k in range(80):
    w = random.uniform(-1, 1); pts = [((x0 + i * 10) * SS, (y0 + k + 1.6 * math.sin(i * .5 + k * .11) + w) * SS) for i in range(27)]; d.line([(min(max(a, x0 * SS), (x0 + 260) * SS), min(max(b, y0 * SS), (y0 + 80) * SS)) for a, b in pts], fill=tuple(int(v * random.uniform(.80, 1.12)) for v in (104, 48, 30)), width=SS)
d.rectangle((x0 * SS, y0 * SS, (x0 + 260) * SS, (y0 + 80) * SS), outline=(176, 172, 164), width=3 * SS); disc(x0 + 146, y0 + 40, 24, (26, 26, 28), (170, 170, 166), 2); snake(x0 + 146, y0 + 40, 32, (214, 214, 208))
x0, y0 = at("gauge"); rect(x0, y0, 120, 120, (12, 12, 13)); dial(x0 + 60, y0 + 60, 54, 100, 50, 25, (150, 30), 13, (22, 24, 23), numbers=lambda v: {0: "0", 50: "½", 100: "1"}[v]); a = math.radians(105); d.line(((x0 + 60) * SS, (y0 + 66) * SS, (x0 + 60 + 40 * math.cos(a)) * SS, (y0 + 66 - 40 * math.sin(a)) * SS), fill=INK, width=3 * SS); disc(x0 + 60, y0 + 66, 7, (50, 50, 52)); text(x0 + 60, y0 + 92, "BENZINA", 9, DIM)
x0, y0 = at("trip"); rect(x0, y0, 240, 100, (34, 34, 36), (90, 90, 92), 4); text(x0 + 120, y0 + 14, "HALDA  TWINMASTER", 12, INK)
for k, s in enumerate(("0 1 2.8", "0 0 3.1")): rect(x0 + 14 + k * 112, y0 + 32, 100, 34, (236, 234, 224), (20, 20, 20)); text(x0 + 64 + k * 112, y0 + 49, s, 24, (20, 20, 22), "consolab.ttf")
for k in range(4): disc(x0 + 38 + k * 55, y0 + 82, 8, (120, 120, 122), (50, 50, 52))
x0, y0 = at("plate"); rect(x0, y0, 256, 256, (150, 152, 152))
for _ in range(900): x, y, v = random.randrange(250), random.randrange(254), random.randrange(128, 172); d.line(((x0 + x) * SS, (y0 + y) * SS, (x0 + min(x + random.randrange(4, 30), 255)) * SS, (y0 + y + random.uniform(-1, 1)) * SS), fill=(v, v, v), width=SS)
for j in range(8):
    for i in range(7): disc(x0 + 26 + i * 33 + (8 if j % 2 else 0), y0 + 20 + j * 31, 8, (44, 44, 46), (104, 104, 106))
x0, y0 = at("badge"); disc(x0 + 48, y0 + 48, 46, (28, 28, 30), DIM, 2); snake(x0 + 48, y0 + 48, 62, INK)
x0, y0 = at("label"); rect(x0, y0, 200, 40, (150, 28, 26), (190, 190, 186)); [d.polygon([((x0 + 100 + s * 66) * SS, (y0 + 20) * SS), ((x0 + 100 + s * 34) * SS, (y0 + 8) * SS), ((x0 + 100 + s * 34) * SS, (y0 + 32) * SS)], fill=(20, 20, 20)) for s in (-1, 1)]; disc(x0 + 100, y0 + 20, 8, (40, 60, 120))
img.resize((N, N), Image.LANCZOS).save(os.path.join(ROOT, "game", "models", "dials_gta.png")); print("PAINTED dials_gta")
