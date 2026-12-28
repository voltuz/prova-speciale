"""Draws everything flat on the Delta's dashboard as one texture: display, switch panels, fuse board, trip computer, door cloth.
Needs Pillow:  python tools/paint_delta_dash.py
Follows the photos of works cabins in reference/delta/cabin, first of all the Martini car. The cells are the same as CELL in
build_delta_cockpit.py. Numbers that change while driving are not painted here; the game lights them.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
N, SS = 1024, 3
CELL = {"panel": (0, 0, 506, 174), "gauges": (512, 0, 334, 184), "console": (0, 190, 296, 354), "fuses": (300, 190, 214, 260), "relay": (520, 190, 206, 130), "trip": (520, 330, 252, 114),
        "radio": (520, 450, 220, 54), "badge": (860, 0, 128, 128), "cloth": (740, 190, 256, 128), "strip": (300, 460, 200, 40), "maker": (0, 560, 200, 60)}
INK, DIM, FACE, AMBER, RED = (226, 226, 220), (120, 120, 116), (15, 15, 17), (255, 168, 48), (222, 44, 34)
img = Image.new("RGB", (N * SS, N * SS), FACE); d = ImageDraw.Draw(img)
def font(n, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", n), max(4, int(px * SS)))
def at(cell): x, y, w, h = CELL[cell]; return x, y
def rect(x, y, w, h, c, edge=None, r=0): d.rounded_rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), radius=r * SS, fill=c, outline=edge, width=SS)
def text(x, y, s, px, c=INK, f="arialbd.ttf", anchor="mm"): d.text((x * SS, y * SS), s, font=font(f, px), fill=c, anchor=anchor)
def disc(x, y, r, c, edge=None, w=1): d.ellipse(((x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS), fill=c, outline=edge, width=int(w * SS))
def screw(x, y, r=4): disc(x, y, r, (150, 150, 150), (60, 60, 60)); d.line(((x - r * .6) * SS, (y - r * .6) * SS, (x + r * .6) * SS, (y + r * .6) * SS), fill=(70, 70, 70), width=SS)
def martini(x, y, w): disc(x, y, w * .30, (210, 40, 36)); rect(x - w / 2, y - w * .13, w, w * .26, (12, 12, 12), INK); text(x, y, "MARTINI", w * .19, INK, "ariblk.ttf")
def lancia(x, y, w, c=INK): text(x, y, "LANCIA", w * .235, c, "timesbd.ttf"); text(x, y + w * .165, "WORLD RALLY CHAMPION", w * .082, c, "arialnb.ttf" if os.path.exists("C:/Windows/Fonts/arialnb.ttf") else "arialbd.ttf")

# --- Instrument panel: lit warning squares on the left, the display module in the middle ---
x0, y0 = at("panel"); rect(x0, y0, 506, 174, (20, 20, 22))
for i in range(0, 506, 6):
    for j in range(0, 174, 6): d.point(((x0 + i) * SS, (y0 + j) * SS), fill=(32, 32, 35))
rect(x0 + 78, y0 + 8, 60, 158, (26, 26, 29)); [screw(x0 + 42, y0 + k) for k in (20, 154)]
# Display module: 400 pixels to 1/3 metre, see DISPLAY in build_delta_cockpit.py
mx, my, mw, mh = x0 + 150, y0 + 20, 216, 134; rect(mx - 5, my - 5, mw + 10, mh + 10, (30, 30, 32), (62, 62, 64)); rect(mx, my, mw, mh, (31, 30, 24))
cx, cy, rx, ry = mx + 104, my + 112, 86, 88
ang = lambda rpm: 188 - (188 - 62) * rpm / 9
pt = lambda r, a: ((cx + rx * r * math.cos(math.radians(a))) * SS, (cy - ry * r * math.sin(math.radians(a))) * SS)
band = [pt(1, ang(k / 8)) for k in range(73)] + [pt(.80, ang(k / 8)) for k in range(72, -1, -1)]; d.polygon(band, fill=(58, 54, 40))
for k in range(1, 10):
    for h in ((0, .5) if k < 9 else (0,)): d.line((pt(.78, ang(k + h)), pt(.70 if h == 0 else .74, ang(k + h))), fill=INK if k < 8 else RED, width=2 * SS if h == 0 else SS)
    q = pt(.59, ang(k)); d.text(q, str(k), font=font("arialbd.ttf", 13), fill=INK if k < 8 else RED, anchor="mm")
rect(mx + 78, my + 72, 104, 50, (44, 42, 32)); # one large readout: the two narrow ones of the real car can't be read at this resolution
rect(mx + 188, my + 40, 20, 28, (52, 49, 37)); rect(mx + 180, my + 18, 28, 14, (52, 49, 37), DIM, 6)
text(mx + 198, my + 114, "km/h", 9, DIM); text(mx + 50, my + 124, "x1000", 8, DIM)
for k, s in enumerate(("OIL", "BAT", "H2O")): rect(x0 + 400, y0 + 14 + k * 50, 40, 36, (24, 24, 26), (70, 70, 72), 3); text(x0 + 420, y0 + 32 + k * 50, s, 10, DIM)
disc(x0 + 385, y0 + 22, 4, FACE, INK, 1.5); [screw(x0 + 482, y0 + k) for k in (20, 154)]

# --- Second box: boost gauge, lamp switch lights, LANCIA ---
x0, y0 = at("gauges"); rect(x0, y0, 334, 184, (17, 17, 19)); [screw(x0 + a, y0 + b, 6) for a, b in ((22, 162), (314, 20), (314, 164))]
gx, gy, gr = x0 + 68, y0 + 86, 37; disc(gx, gy, gr, (12, 12, 13), (176, 176, 178), 3.2)
for k in range(13):
    a = math.radians(170 - k * 160 / 12); r1 = .60 if k % 3 == 0 else .68; d.line(((gx + gr * .80 * math.cos(a)) * SS, (gy + 6 - gr * .80 * math.sin(a)) * SS, (gx + gr * r1 * math.cos(a)) * SS, (gy + 6 - gr * r1 * math.sin(a)) * SS), fill=(255, 70, 40), width=2 * SS)
d.arc(((gx - gr * .82) * SS, (gy + 6 - gr * .82) * SS, (gx + gr * .82) * SS, (gy + 6 + gr * .82) * SS), 190, 350, fill=(255, 70, 40), width=2 * SS); text(gx, gy + 19, "bar", 9, (255, 70, 40))
for k, s in enumerate((0, .5, 1, 1.5, 2)): a = math.radians(170 - k * 40); text(gx + gr * .44 * math.cos(a), gy + 6 - gr * .44 * math.sin(a), f"{s:g}", 7, (255, 70, 40))
for k, c in enumerate((INK, (236, 206, 60), INK)): disc(gx - 24 + k * 22, y0 + 34, 6, (60, 60, 58), c, 2.2)
disc(gx - 46, y0 + 50, 6, (40, 40, 40), INK, 1.5); text(gx + 6, y0 + 18, "D  D  E", 7, DIM)
for k, s in enumerate(("OFF", "PILOTA", "INTERFONO")): px = x0 + 150 + k * 50; disc(px, y0 + 58, 8, (30, 30, 30), (160, 160, 160), 2); text(px, y0 + 42, s, 7, DIM)
text(x0 + 200, y0 + 78, "ON", 7, DIM); disc(gx, y0 + 150, 6, (190, 190, 186)); text(gx + 26, y0 + 151, "S.S.", 9, INK); lancia(x0 + 226, y0 + 122, 128)

# --- Centre console: plaque, switches, heater, knobs, extinguisher ---
x0, y0 = at("console"); rect(x0, y0, 296, 354, (19, 19, 21)); rect(x0 + 14, y0 + 14, 268, 96, (11, 11, 12), (74, 74, 76), 3); [screw(x0 + a, y0 + b, 3) for a in (24, 272) for b in (24, 100)]; martini(x0 + 148, y0 + 62, 136)
rect(x0 + 14, y0 + 122, 268, 32, (12, 12, 13), (58, 58, 60)); [(rect(x0 + 24 + k * 36, y0 + 127, 28, 22, (28, 28, 30), (72, 72, 74), 2), disc(x0 + 38 + k * 36, y0 + 138, 4, (170, 170, 168) if k != 5 else RED)) for k in range(7)]
rect(x0 + 14, y0 + 164, 268, 28, (10, 10, 11), (58, 58, 60)); d.line(((x0 + 30) * SS, (y0 + 178) * SS, (x0 + 86) * SS, (y0 + 178) * SS), fill=DIM, width=SS); [rect(x0 + 116 + k * 15, y0 + 171, 14, 5, ((60, 90, 210), (130, 70, 140), RED)[k // 2]) for k in range(5)]; text(x0 + 236, y0 + 178, "v  v  *", 10)
for k in range(3): disc(x0 + 54 + k * 94, y0 + 222, 25, (30, 30, 33), (52, 52, 56), 2)
rect(x0 + 14, y0 + 256, 100, 14, (40, 70, 170)); text(x0 + 64, y0 + 263, "GAS   A   B", 8); text(x0 + 112, y0 + 288, "A", 18, (240, 200, 40)); rect(x0 + 160, y0 + 256, 104, 12, (190, 30, 28)); text(x0 + 212, y0 + 262, "ESTINTORE", 8)

# --- Co-driver: fuse board, relay box, trip computer with its keys, radio ---
x0, y0 = at("fuses"); rect(x0, y0, 214, 260, (24, 24, 26), (80, 80, 82), 3)
for r in range(5):
    for c in range(8): px, py = x0 + 12 + c * 24.4, y0 + 14 + r * 26; rect(px, py, 20, 20, (14, 14, 15), (150, 150, 148)); d.line(((px + 5) * SS, (py + 7) * SS, (px + 15) * SS, (py + 7) * SS), fill=INK, width=SS); d.line(((px + 7) * SS, (py + 13) * SS, (px + 13) * SS, (py + 13) * SS), fill=DIM, width=SS)
for r, row in enumerate((("ABBAGL.", "SPOT", "RALLY", "TERGI"), ("VENTOLA", "PARABR.", "POMPA 1", "POMPA 2"), ("LUCI", "CLACSON", "", "SUPPL."))):
    for c, s in enumerate(row): rect(x0 + 12 + c * 49, y0 + 150 + r * 34, 45, 30, (14, 14, 15) if s else (74, 26, 20), (150, 150, 148)); text(x0 + 34 + c * 49, y0 + 165 + r * 34, s, 8.5)
x0, y0 = at("relay"); rect(x0, y0, 206, 130, (34, 34, 38), (90, 90, 92), 3); rect(x0 + 100, y0 + 10, 98, 110, (150, 152, 148))
for k in range(9): d.line(((x0 + 106) * SS, (y0 + 20 + k * 11) * SS, (x0 + 150 + (k * 37 % 42)) * SS, (y0 + 20 + k * 11) * SS), fill=(50, 50, 52), width=2 * SS)
x0, y0 = at("trip"); rect(x0, y0, 252, 114, (92, 58, 40), (56, 34, 24)); rect(x0 + 12, y0 + 16, 122, 52, (16, 14, 12)); text(x0 + 74, y0 + 42, "003.71", 34, (255, 120, 40), "consolab.ttf"); text(x0 + 72, y0 + 78, "RALLY COMPUTER", 9, (240, 120, 50))
for k in range(4): disc(x0 + 26 + k * 32, y0 + 98, 9, (60, 120, 200))
for r in range(4):
    for c in range(4): px, py = x0 + 150 + c * 25, y0 + 10 + r * 26; col = ((214, 40, 50), (214, 40, 50), (214, 40, 50), (60, 120, 200)) if r == 0 else ((36, 34, 34),) * 3 + (((60, 120, 200),) if r == 1 else ((40, 160, 80),)); rect(px, py, 20, 20, col[c], None, 6); text(px + 10, py + 10, "123F456G789H-0.E"[r * 4 + c], 12)
x0, y0 = at("radio"); rect(x0, y0, 220, 54, (28, 28, 30), (70, 70, 72), 4); rect(x0 + 40, y0 + 10, 82, 26, (120, 128, 100)); text(x0 + 81, y0 + 23, "CH 04", 15, (30, 34, 26), "consolab.ttf"); disc(x0 + 20, y0 + 28, 11, (14, 14, 15), DIM)
for r in range(3):
    for c in range(5): rect(x0 + 132 + c * 17, y0 + 7 + r * 14, 14, 11, (206, 206, 200))
x0, y0 = at("badge"); disc(x0 + 64, y0 + 64, 62, (24, 24, 26), (110, 110, 112), 3); disc(x0 + 64, y0 + 64, 44, (190, 192, 194)); disc(x0 + 64, y0 + 64, 38, (26, 34, 70)); rect(x0 + 24, y0 + 54, 80, 20, (190, 192, 194)); text(x0 + 64, y0 + 64, "LANCIA", 18, (26, 34, 70), "timesbd.ttf")
# Door cloth: grey with thin coloured stripes
x0, y0 = at("cloth"); rect(x0, y0, 256, 128, (56, 58, 60))
for k in range(0, 128, 4): d.line((x0 * SS, (y0 + k) * SS, (x0 + 256) * SS, (y0 + k) * SS), fill=(48, 50, 52) if k % 8 else (64, 66, 68), width=SS)
for k, c in ((14, (96, 44, 48)), (34, (46, 56, 96)), (56, (88, 50, 54)), (76, (46, 74, 82)), (98, (96, 44, 48)), (116, (46, 56, 96))): rect(x0, y0 + k, 256, 2, c)
x0, y0 = at("strip"); rect(x0, y0, 200, 40, (208, 210, 214)); text(x0 + 100, y0 + 20, "MARTINI RACING", 21, (40, 52, 130), "ariblk.ttf")
box = tuple(v * SS for v in (x0, y0, x0 + 200, y0 + 40)); img.paste(img.crop(box).transpose(Image.FLIP_LEFT_RIGHT), box[:2])   # seen from behind, through the glass
x0, y0 = at("maker"); rect(x0, y0, 200, 60, (32, 32, 34)); text(x0 + 100, y0 + 30, "momo", 44, (240, 196, 40), "arialbi.ttf")
img.resize((N, N), Image.LANCZOS).save(os.path.join(ROOT, "game", "models", "dials_delta.png")); print("PAINTED dials_delta")
