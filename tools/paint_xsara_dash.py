"""Draws everything flat in the cabin of the Xsara Kit Car as one texture: screen, switch board, trip meter, vents, carbon.
Needs Pillow:  python tools/paint_xsara_dash.py
The cells are the same as CELL in build_xsara_cockpit.py, and the empty fields of the screen the same as BARS there: the game fills them with light.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont
import xsara_emblems as E
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); N, SS = 1024, 3
CELL = {"screen": (0, 0, 560, 240), "board": (570, 0, 300, 250), "trip": (0, 250, 300, 130), "weave": (310, 260, 256, 256), "badge": (880, 0, 128, 128), "strip": (0, 390, 300, 40), "plate": (0, 440, 300, 60), "label": (880, 140, 128, 50), "vent": (570, 260, 200, 110)}
INK, DIM, RED, YELLOW, GREY = (228, 228, 222), (104, 108, 104), (214, 34, 34), (246, 204, 40), (150, 152, 156)
img = Image.new("RGB", (N * SS, N * SS), (17, 17, 19)); d = ImageDraw.Draw(img)
def font(n, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", n), max(4, int(px * SS)))
def rect(x, y, w, h, c, edge=None, r=0, wide=1): d.rounded_rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), radius=r * SS, fill=c, outline=edge, width=int(wide * SS))
def text(x, y, s, px, c=INK, f="arialbd.ttf", anchor="mm"): d.text((x * SS, y * SS), s, font=font(f, px), fill=c, anchor=anchor)
def disc(x, y, r, c, edge=None): d.ellipse(((x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS), fill=c, outline=edge, width=SS)
def word(name, x, y, w, h, c, back, flip=False):
    for hole, l in getattr(E, name)[2]: d.polygon([((x + w * ((1 - a) if flip else a)) * SS, (y + h * (1 - b)) * SS) for a, b in l], fill=back if hole else c)

x, y, w, h = CELL["screen"]; BACK = (11, 13, 14); rect(x, y, w, h, BACK, (52, 54, 58), 8, 2); at = lambda u, v: ((x + u * w) * SS, (y + (1 - v) * h) * SS)
def row(u0, u1, n, over, under, gap=.16):
    g = (u1 - u0) / n
    for k in range(n): d.polygon([at(u0 + g * k, over(k / n)), at(u0 + g * (k + 1 - gap), over((k + 1) / n)), at(u0 + g * (k + 1 - gap), under((k + 1) / n)), at(u0 + g * k, under(k / n))], fill=(34, 36, 34))
row(.05, .95, 35, lambda t: .66 + .20 * min(t / .55, 1) ** .8, lambda t: .52); row(.30, .70, 7, lambda t: .975, lambda t: .905, .30)
for u in (.05, .375, .70): row(u, u + .25, 10, lambda t: .28, lambda t: .17)
say = lambda u, v, s, px, c=INK, anchor="mm": d.text(at(u, v), s, font=font("arialbd.ttf", px), fill=c, anchor=anchor)
for k in range(2, 10): say(.05 + .90 * (k - 2) / 7 + (.004 if k == 2 else 0 if k < 9 else -.006), .455, str(k), 20, RED if k == 9 else INK)
say(.50, .375, "x1000 tr/min", 12, GREY); d.line([at(.05, .335), at(.95, .335)], fill=(58, 60, 64), width=SS)
for u, s in ((.05, "T EAU"), (.375, "T HUILE"), (.70, "P HUILE")): say(u, .100, s, 15, INK, "lm")
say(.055, .935, "MAGNETI MARELLI", 11, GREY, "lm"); say(.945, .935, "CITROËN SPORT", 11, GREY, "rm")

x, y, w, h = CELL["board"]; rect(x, y, w, h, (146, 149, 153), (92, 94, 98), 5, 2)                                                   # brushed aluminium
for k in range(3, h - 3, 2): v = 140 + (k * 37) % 17; d.line(((x + 3) * SS, (y + k) * SS, (x + w - 3) * SS, (y + k) * SS), fill=(v, v + 2, v + 6), width=1)
for r, names in enumerate((("CONTACT", "POMPE", "VENTIL.", "PHARES", "RAMPE", "ESS.GL."), ("KLAXON", "DÉSEMB.", "RADIO", "TRIP", "A.T.P.", "STOP"))):
    for k, s in enumerate(names): disc(x + 30 + 48 * k, y + 62 + 66 * r, 11, (60, 61, 64), (30, 30, 32)); text(x + 30 + 48 * k, y + 36 + 66 * r, s, 9.5, (24, 24, 26))
text(x + 150, y + 15, "CITROËN SPORT", 15, (28, 28, 30), "ariblk.ttf"); disc(x + 40, y + 200, 24, (36, 36, 39), (20, 20, 22)); text(x + 40, y + 236, "DÉMARREUR", 9.5, (24, 24, 26)); disc(x + 262, y + 200, 26, YELLOW, (60, 50, 10)); text(x + 262, y + 236, "COUPURE", 9.5, (24, 24, 26))
rect(x + 84, y + 168, 138, 64, (28, 28, 31), (64, 66, 70), 3); [rect(x + 92 + 21 * k, y + 176, 17, 30, c, None, 2) for k, c in enumerate(((190, 40, 36), (40, 80, 170), (222, 180, 40), (190, 40, 36), (60, 140, 70), (222, 180, 40)))]; text(x + 153, y + 220, "FUSIBLES", 10)
for a in (7, 293):
    for b in (7, 243): disc(x + a, y + b, 3.5, (88, 90, 94), (54, 56, 60))

x, y, w, h = CELL["trip"]; rect(x, y, w, h, (26, 26, 28), (74, 74, 76), 4)
for k, s in enumerate(("15.90", "04.27")): rect(x + 14, y + 14 + k * 52, 128, 42, (24, 10, 8), DIM); text(x + 136, y + 35 + k * 52, s, 32, (255, 80, 44), "consolab.ttf", "rm")
for r in range(3):
    for c in range(4): px, py = x + 162 + c * 32, y + 16 + r * 32; rect(px, py, 26, 24, (62, 62, 65) if c < 3 else (150, 36, 30), None, 4); text(px + 13, py + 12, "123*456+789C"[r * 4 + c], 13)
text(x + 224, y + 118, "CORALBA", 10, YELLOW, "arialbi.ttf")
x, y, w, h = CELL["weave"]
for j in range(h // 4):
    for i in range(w // 4): v = 46 if (i + j) % 4 < 2 else 27; rect(x + i * 4, y + j * 4, 4, 4, (v, v, v + 2))
x, y, w, h = CELL["badge"]; disc(x + 64, y + 64, 62, (26, 26, 28), (90, 90, 92)); word("CHEVRONS", x + 30, y + 26, 68, 62, (200, 202, 206), (26, 26, 28)); text(x + 64, y + 104, "CITROËN", 12)
x, y, w, h = CELL["strip"]; rect(x, y, w, h, (16, 16, 18))
x, y, w, h = CELL["plate"]; rect(x, y, w, h, (24, 58, 160)); text(x + 150, y + 20, "35 RALLYE CATALUNYA", 24); text(x + 150, y + 45, "BUGALSKI - CHIARONI", 18, YELLOW)
x, y, w, h = CELL["label"]; rect(x, y, w, h, (26, 26, 29)); text(x + 64, y + 24, "eKtor", 30, (196, 196, 198), "arialbi.ttf")
x, y, w, h = CELL["vent"]; rect(x, y, w, h, (38, 38, 41), (54, 54, 57), 10, 2); rect(x + 10, y + 10, w - 20, h - 20, (12, 12, 13), None, 6)
for k in range(7): rect(x + 12, y + 16 + k * 12, w - 24, 5, (48, 48, 51), None, 2)
rect(x + w / 2 - 4, y + 10, 8, h - 20, (44, 44, 47))
img.resize((N, N), Image.LANCZOS).save(os.path.join(ROOT, "game", "models", "dials_xsara.png")); print("PAINTED dials_xsara")
