"""Draws everything flat in the cabin of the Peugeot 106 as one texture: instrument panel, switch board, trip meter, kevlar.
Needs Pillow:  python tools/paint_106_dash.py
The six-sided instrument panel and the switch board follow the decal sheet for the works car of the 1994 Tour de Corse
(reference/106/works). The cells are the same as CELL in build_106_cockpit.py.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
N, SS = 1024, 3
CELL = {"panel": (0, 0, 600, 280), "board": (610, 0, 260, 330), "trip": (0, 290, 300, 130), "weave": (310, 340, 256, 256), "badge": (880, 0, 128, 128), "strip": (0, 430, 300, 40), "plate": (0, 480, 300, 60), "maker": (880, 140, 128, 40)}
INK, DIM, FACE, YELLOW, RED = (232, 232, 226), (124, 124, 120), (16, 16, 18), (240, 212, 60), (222, 44, 34)
img = Image.new("RGB", (N * SS, N * SS), FACE); d = ImageDraw.Draw(img)
def font(n, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", n), max(4, int(px * SS)))
def at(cell): return CELL[cell][:2]
def rect(x, y, w, h, c, edge=None, r=0): d.rounded_rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), radius=r * SS, fill=c, outline=edge, width=SS)
def text(x, y, s, px, c=INK, f="arialbd.ttf", anchor="mm"): d.text((x * SS, y * SS), s, font=font(f, px), fill=c, anchor=anchor)
def disc(x, y, r, c, edge=None, w=1): d.ellipse(((x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS), fill=c, outline=edge, width=int(w * SS))
def screw(x, y, r=4): disc(x, y, r, (150, 150, 150), (60, 60, 60)); d.line(((x - r * .6) * SS, (y - r * .6) * SS, (x + r * .6) * SS, (y + r * .6) * SS), fill=(70, 70, 70), width=SS)

# Angles of the needles in degrees, 0 to the right, as in cockpit_106.json
REV, SMALL = (220, -40), (210, -30)
def dial(x, y, r, top, step, minor, sweep, size, red=99, label="", name="", numbers=lambda v: f"{v:g}"):
    disc(x, y, r * 1.09, (52, 52, 55)); disc(x, y, r, (10, 10, 11), (170, 170, 170), 2); a = lambda v: math.radians(sweep[0] + (sweep[1] - sweep[0]) * v / top); p = lambda q, v: ((x + r * q * math.cos(a(v))) * SS, (y - r * q * math.sin(a(v))) * SS)
    for k in range(int(top / minor) + 1): v = k * minor; big = abs(v / step - round(v / step)) < 1e-6; d.line((p(.93, v), p(.77 if big else .85, v)), fill=RED if v >= red else INK, width=int((3 if big else 1.4) * SS))
    for k in range(int(top / step) + 1): v = k * step; q = p(.60, v); d.text(q, numbers(v), font=font("arialbd.ttf", size), fill=RED if v >= red else INK, anchor="mm")
    text(x, y + r * .42, label, size * .55, DIM); text(x, y + r * .64, name, size * .55, DIM)
x0, y0 = at("panel"); rect(x0, y0, 600, 280, (24, 24, 26))
for i in range(0, 600, 5):
    for j in range(0, 280, 5): d.point(((x0 + i) * SS, (y0 + j) * SS), fill=(36, 36, 39))
dial(x0 + 300, y0 + 116, 96, 10, 1, .5, REV, 21, 8, "x1000", "tr/min"); dial(x0 + 106, y0 + 186, 62, 150, 50, 10, SMALL, 15, 130, "°C", "HUILE"); dial(x0 + 494, y0 + 186, 62, 130, 40, 10, SMALL, 15, 110, "°C", "EAU")
for x, c in ((190, (60, 190, 90)), (410, RED)): disc(x0 + x, y0 + 60, 10, (40, 40, 42), DIM); disc(x0 + x, y0 + 60, 7, tuple(int(v * .5) for v in c))
rect(x0 + 206, y0 + 228, 188, 26, (110, 16, 16)); text(x0 + 300, y0 + 241, "PEUGEOT SPORT", 16, (240, 226, 220), "arialbi.ttf")
for a, b in ((16, 262), (584, 262), (120, 16), (480, 16)): screw(x0 + a, y0 + b)

x0, y0 = at("board"); rect(x0, y0, 260, 330, (20, 20, 22), (70, 70, 72))
d.polygon([((x0 + a) * SS, (y0 + b) * SS) for a, b in ((190, 24), (226, 24), (240, 44), (208, 78), (176, 44))], fill=RED); text(x0 + 208, y0 + 44, "!", 24, INK)
for k, s in enumerate(("CONTACT", "DEMARR.", "POMPES")): disc(x0 + 34 + k * 50, y0 + 44, 12, (46, 46, 48), INK, 1.5); text(x0 + 34 + k * 50, y0 + 70, s, 8.5)
for r, row in enumerate((("PHARES", "LONGUE", "ESS.GL.", "VENTIL.", "FEUX"), ("ANTIB.", "KLAXON", "DESEMB.", "LECTEUR", "TRIP"))):
    for c, s in enumerate(row): rect(x0 + 12 + c * 48, y0 + 98 + r * 52, 42, 30, (34, 34, 37), DIM, 3); rect(x0 + 26 + c * 48, y0 + 103 + r * 52, 14, 20, (190, 190, 186), None, 3); text(x0 + 33 + c * 48, y0 + 137 + r * 52, s, 8, INK)
for k in range(2): rect(x0 + 22, y0 + 214 + k * 54, 74, 40, (206, 206, 198), None, 2); [d.line(((x0 + 28) * SS, (y0 + 223 + k * 54 + j * 8) * SS, (x0 + 80 - j * 7) * SS, (y0 + 223 + k * 54 + j * 8) * SS), fill=(60, 60, 62), width=SS) for j in range(4)]
rect(x0 + 118, y0 + 210, 122, 104, (206, 206, 198), None, 2)
for r in range(6): text(x0 + 128, y0 + 222 + r * 16, f"{r + 1}  {('INJECTION', 'POMPE', 'CODES', 'ESSUIE-GL.', 'VENTIL.', 'STOP')[r]}", 10, (40, 40, 42), anchor="lm")
[screw(x0 + a, y0 + b, 3) for a in (8, 252) for b in (8, 322)]

x0, y0 = at("trip"); rect(x0, y0, 300, 130, (26, 26, 28), (74, 74, 76), 4)
for k, s in enumerate(("12.84", "03.17")): rect(x0 + 14, y0 + 14 + k * 52, 128, 42, (24, 10, 8), DIM); text(x0 + 136, y0 + 35 + k * 52, s, 32, (255, 80, 44), "consolab.ttf", "rm")
for r in range(3):
    for c in range(4): px, py = x0 + 162 + c * 32, y0 + 16 + r * 32; rect(px, py, 26, 24, (62, 62, 65) if c < 3 else (150, 36, 30), None, 4); text(px + 13, py + 12, "123*456+789C"[r * 4 + c], 13)
text(x0 + 224, y0 + 118, "TERRATRIP", 10, YELLOW, "arialbi.ttf")

x0, y0 = at("weave")                                                                                             # brown kevlar of the foot boards, as on the decal sheet
for i in range(64):
    for j in range(64): k = (i + j * 2) % 4; v = (112, 90, 58) if k < 2 else (92, 72, 45); w = 6 if (i + j) % 2 else -4; rect(x0 + i * 4, y0 + j * 4, 4, 4, tuple(c + w for c in v))
x0, y0 = at("badge"); disc(x0 + 64, y0 + 64, 62, (28, 28, 30), (90, 90, 92), 2); text(x0 + 64, y0 + 52, "PEUGEOT", 20, INK, "arialbi.ttf"); text(x0 + 64, y0 + 78, "SPORT", 20, RED, "arialbi.ttf")
x0, y0 = at("strip"); rect(x0, y0, 300, 40, (26, 42, 104)); text(x0 + 150, y0 + 20, "PEUGEOT", 30, INK, "arialbi.ttf"); box = tuple(v * SS for v in (x0, y0, x0 + 300, y0 + 40)); img.paste(img.crop(box).transpose(Image.FLIP_LEFT_RIGHT), box[:2])   # seen from behind, through the glass
x0, y0 = at("plate"); rect(x0, y0, 300, 60, (30, 46, 108)); text(x0 + 150, y0 + 22, "38e TOUR DE CORSE", 24, INK); text(x0 + 150, y0 + 46, "DOENLEN - SAUVAGE", 18, INK)
x0, y0 = at("maker"); rect(x0, y0, 128, 40, (24, 24, 26)); text(x0 + 64, y0 + 20, "momo", 30, YELLOW, "arialbi.ttf")
img.resize((N, N), Image.LANCZOS).save(os.path.join(ROOT, "game", "models", "dials_106.png")); print("PAINTED dials_106")
