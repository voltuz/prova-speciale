"""Draws everything flat on the Impreza's dashboard as one texture: screen, switch panels, breakers, trip computer, carbon weave.
Needs Pillow:  python tools/paint_impreza_dash.py
Follows the cabin photos of R19 WRC in reference/impreza/photos. The cells are the same as CELL in build_impreza_cockpit.py, and the
empty frames on the screen the same as BARS there: the game fills them with light.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
N, SS = 1024, 3
CELL = {"left": (0, 0, 138, 186), "right": (144, 0, 138, 186), "screen": (290, 0, 384, 288), "breakers": (0, 192, 270, 142), "trip": (680, 0, 200, 104), "lcd": (680, 110, 110, 66),
        "radio": (680, 182, 200, 60), "carbon": (890, 0, 128, 128), "strip": (300, 300, 200, 40), "maker": (510, 300, 160, 46), "warning": (800, 110, 60, 60), "net": (890, 134, 128, 100), "seat": (680, 250, 160, 40)}
INK, DARK, LINE, TEAL, RED, NAVY = (222, 222, 218), (30, 30, 33), (214, 176, 70), (52, 176, 170), (206, 40, 36), (22, 28, 48)
img = Image.new("RGB", (N * SS, N * SS), (18, 18, 20)); d = ImageDraw.Draw(img)
def font(n, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", n), max(4, int(px * SS)))
def rect(x, y, w, h, c, edge=None, r=0, wide=1): d.rounded_rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), radius=r * SS, fill=c, outline=edge, width=int(wide * SS))
def text(x, y, s, px, c=INK, f="arialbd.ttf", anchor="mm"): d.text((x * SS, y * SS), s, font=font(f, px), fill=c, anchor=anchor)
def disc(x, y, r, c, edge=None): d.ellipse(((x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS), fill=c, outline=edge, width=SS)
def weave(x0, y0, w, h, step=3, light=1.0):
    """Twill: each thread goes over two and under two, shifted by one from row to row."""
    for j in range(math.ceil(h / step)):
        for i in range(math.ceil(w / step)):
            over = (i + j) % 4 < 2; c = tuple(int(v * light) for v in ((43, 42, 42) if over else (28, 28, 30))); d.rectangle((max(x0, x0 + i * step) * SS, (y0 + j * step) * SS, min(x0 + w, x0 + (i + 1) * step) * SS - 1, min(y0 + h, y0 + (j + 1) * step) * SS - 1), fill=c)

x, y, w, h = CELL["carbon"]; weave(x, y, w, h)
x, y, w, h = CELL["left"]; weave(x, y, w, h, light=.45)   # these two shine at night, so they are painted darker
for px, py, s in ((36, 62, "BRIGHT"), (104, 62, "PAGE"), (38, 72, "ISC"), (98, 70, "SPRAY"), (38, 118, "ON"), (98, 110, "ON"), (38, 127, "RECORD"), (98, 127, "BRAKE"), (38, 172, "ON"), (98, 172, "ON")): text(x + px, y + py, s, 11)
x, y, w, h = CELL["right"]; weave(x, y, w, h, light=.45); text(x + 28, y + 22, "ON", 10); text(x + 96, y + 22, "LOCK", 10); disc(x + 60, y + 22, 8, (70, 70, 74), INK)
text(x + 68, y + 39, "BRAKE PRELOAD", 13, INK, "ariblk.ttf"); text(x + 36, y + 90, "SUSP 1", 11); text(x + 92, y + 90, "SUSP 2", 11)
for px, s in ((26, "ALT."), (66, "FUEL"), (108, "M BEAM")): text(x + px, y + 138, s, 10)

# --- Screen: frames of all bars, words and scales. v counts from the lower edge, as in build_impreza_cockpit.py ---
x, y, w, h = CELL["screen"]; rect(x, y, w, h, (8, 9, 12)); at = lambda u, v: ((x + u * w) * SS, (y + (1 - v) * h) * SS); say = lambda u, v, s, px, c=LINE, anchor="mm": d.text(at(u, v), s, font=font("arial.ttf", px), fill=c, anchor=anchor)
def steps(xs, v): return next(a[1] + (b[1] - a[1]) * (v - a[0]) / (b[0] - a[0]) for a, b in zip(xs, xs[1:]) if a[0] <= v <= b[0])
REV, SPEED = [(3000, .017), (4000, .105), (5000, .215), (6000, .330), (7000, .465), (8000, .625)], [(0, .015), (50, .105), (100, .225), (150, .365), (200, .525), (230, .605)]
curve = lambda u, x1, y0, y1, p: y0 + (y1 - y0) * math.sin(math.pi / 2 * min(1, max(0, u / x1)) ** p)
def outline(q): p = [at(*q[0:2]), at(*q[2:4]), at(*q[6:8]), at(*q[4:6])]; d.line(p + p[:1], fill=LINE, width=2)
for xs, lo, hi, n, over, under in ((REV, 3000, 8000, 25, lambda u: curve(u, .62, .585, .885, .85), lambda u: curve(u, .34, .455, .690, 1.0)), (SPEED, 0, 230, 23, lambda u: curve(u, .62, .240, .470, .8), lambda u: curve(u, .55, .150, .335, .9))):
    for k in range(n): a, b = (steps(xs, lo + (hi - lo) * t / n) for t in (k, k + 1)); a, b = a + (b - a) * .02, b - (b - a) * .02; outline([a, over(a), b, over(b), a, under(a), b, under(b)])
for v in range(3, 9): u = steps(REV, v * 1000); say(max(u, .025), curve(u, .34, .455, .690, 1.0) - .035, str(v), 15)
for v in (0, 50, 100, 150, 200): u = steps(SPEED, v); say(max(u, .025), curve(u, .55, .150, .335, .9) - .035, str(v), 13)
say(.40, .600, "ENGINE RPM", 13); say(.42, .235, "Road Speed KPH", 13); say(.27, .085, "LOGGER STATUS :", 12)
d.text(at(.02, .955), "prodrive", font=font("ariblk.ttf", 15), fill=(196, 204, 222), anchor="lm"); d.line([at(.02, .925), at(.24, .925)], fill=(120, 140, 200), width=SS)
for k in range(5): u = .375 + .052 * k; outline([u, .955, u + .046, .955, u, .900, u + .046, .900])
def wedge(u, v, n=10, w_=.185, h_=.045): return [[u + w_ * k / n, v + h_ * (.25 + .75 * k / n), u + w_ * (k + 1) / n, v + h_ * (.25 + .75 * (k + 1) / n), u + w_ * k / n, v, u + w_ * (k + 1) / n, v] for k in range(n)]
rect((at(.638, 0)[0]) / SS, at(0, .690)[1] / SS, .34 * w, .035 * h, TEAL)
for (u, v), name, value, lit in (((.045, .845), "BOOST PRESSURE", "", 0), ((.640, .590), "WATER TEMP", "", 0), ((.640, .475), "OIL PRESSURE", "", 0), ((.640, .360), "OIL TEMP", "", 0), ((.640, .245), "BATTERY VOLTAGE", "13.8", 8), ((.640, .130), "FUEL LEVEL", "42", 7)):
    for k, q in enumerate(wedge(u, v)):
        if k < lit: d.polygon([at(*q[0:2]), at(*q[2:4]), at(*q[6:8]), at(*q[4:6])], fill=TEAL)
        outline(q)
    say(u + .10, v - .028, name, 11); value and say(.985, v + .02, value, 13, LINE, "rm")
for u in (.015, .56): rect(at(u, 0)[0] / SS, at(0, .045)[1] / SS, .032 * w, .032 * h, TEAL)

x, y, w, h = CELL["breakers"]; rect(x, y, w, h, NAVY, (60, 64, 80), 3)
for row, names in enumerate((("IGN", "PUMP 1", "PUMP 2", "FAN 1", "FAN 2", "GEAR", "TRANS", "SUSP"), ("H.F.S.", "SPOTS", "FOGS", "MAIN", "WIPER", "BLOWER", "I.S.C.", "SPARE"))):
    for k, s in enumerate(names): text(x + 22 + k * 32, y + (28 if row == 0 else 88), s, 7.6)
text(x + 62, y + 70, "LIGHTS", 13, INK, "ariblk.ttf"); text(x + 200, y + 70, "LIGHTS", 13, INK, "ariblk.ttf")
for px, py in ((8, 8), (262, 8), (8, 134), (262, 134)): disc(x + px, y + py, 3.5, (130, 130, 134))
x, y, w, h = CELL["trip"]; rect(x, y, w, h, (24, 24, 27), (70, 70, 74), 4)
rect(x + 10, y + 10, 62, 34, (70, 8, 10), (110, 110, 114)); rect(x + 78, y + 10, 62, 34, (70, 8, 10), (110, 110, 114)); text(x + 41, y + 28, "12.48", 21, (255, 74, 54), "consolab.ttf"); text(x + 109, y + 28, "03.76", 21, (255, 74, 54), "consolab.ttf")
rect(x + 12, y + 56, 56, 28, (230, 230, 226)); disc(x + 26, y + 70, 10, RED); rect(x + 24, y + 62, 14, 16, (230, 230, 226)); text(x + 48, y + 70, "coralba", 9, RED, "arialbi.ttf")
for i in range(4):
    for j in range(3): rect(x + 78 + i * 29, y + 52 + j * 16, 25, 12, (222, 218, 204), (90, 90, 90), 2)
rect(x + 146, y + 10, 46, 34, (222, 218, 204), (90, 90, 90), 2); text(x + 169, y + 27, "TRIP", 12, DARK)
x, y, w, h = CELL["lcd"]; rect(x, y, w, h, (28, 28, 31), (80, 80, 84), 3); rect(x + 8, y + 9, w - 16, h - 24, (120, 134, 118)); text(x + 54, y + 30, "11:42:07", 19, (28, 34, 30), "consolab.ttf"); [disc(x + 20 + k * 23, y + 58, 3, (180, 180, 176)) for k in range(4)]
x, y, w, h = CELL["radio"]; rect(x, y, w, h, (34, 34, 38), (90, 90, 94), 4); rect(x + 44, y + 10, 92, 22, (24, 34, 30)); text(x + 90, y + 21, "CH 1", 16, (150, 190, 160), "consolab.ttf"); disc(x + 22, y + 22, 12, (56, 56, 60), INK)
for k in range(5): rect(x + 44 + k * 26, y + 40, 21, 11, (188, 184, 168), (60, 60, 60), 2)
for k in range(2): rect(x + 148, y + 8 + k * 15, 18, 12, (188, 184, 168), (60, 60, 60), 2)
x, y, w, h = CELL["strip"]; t = Image.new("RGB", (w * SS, h * SS), (12, 16, 34)); ImageDraw.Draw(t).text((w * SS / 2, h * SS / 2), "SUBARU", font=font("arialbd.ttf", 26), fill=(150, 154, 166), anchor="mm"); img.paste(t.transpose(Image.FLIP_LEFT_RIGHT), (x * SS, y * SS))
x, y, w, h = CELL["maker"]; rect(x, y, w, h, (44, 45, 49)); text(x + w / 2, y + h / 2 - 2, "momo", 42, (246, 214, 30), "ariblk.ttf")
x, y, w, h = CELL["warning"]; rect(x, y, w, h, (30, 30, 34)); d.polygon([((x + a) * SS, (y + b) * SS) for a, b in ((30, 4), (57, 54), (3, 54))], fill=INK); d.polygon([((x + a) * SS, (y + b) * SS) for a, b in ((30, 12), (50, 50), (10, 50))], fill=(36, 74, 176)); d.polygon([((x + a) * SS, (y + b) * SS) for a, b in ((33, 19), (24, 36), (30, 35), (26, 48), (37, 31), (31, 32))], fill=RED)
x, y, w, h = CELL["net"]; rect(x, y, w, h, (20, 20, 22)); tile = Image.new("RGB", (w * SS, h * SS), (20, 20, 22)); q = ImageDraw.Draw(tile)
for k in range(-10, 14):
    for s in (1, -1): q.line([(k * 13 * SS, 0 if s > 0 else h * SS), ((k * 13 + h) * SS, h * SS if s > 0 else 0)], fill=(96, 94, 92), width=2 * SS)
q.rectangle((0, 0, w * SS, h * SS), outline=(60, 60, 62), width=5 * SS); img.paste(tile, (x * SS, y * SS))
x, y, w, h = CELL["seat"]; rect(x, y, w, h, (32, 32, 36)); text(x + w / 2, y + h / 2, "prodrive", 28, (186, 186, 190), "ariblk.ttf")
img.resize((N, N), Image.LANCZOS).save(os.path.join(ROOT, "game", "models", "dials_impreza.png")); print("PAINTED dials_impreza")
