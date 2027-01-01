"""Draws the gauge faces after the Veglia Borletti originals. Needs Pillow:  python tools/paint_dials.py"""
import math, os
from PIL import Image, ImageDraw, ImageFont
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SS, N = 4, 512
FACE, INK, YEL, RED, BLUE = (14, 14, 16), (235, 232, 215), (236, 190, 40), (225, 50, 30), (70, 150, 220)
img = Image.new("RGB", (N * SS, N * SS), FACE); d = ImageDraw.Draw(img)
def font(n, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", n), int(px * SS))
def text(x, y, s, px, c=INK, f="arialbd.ttf"): d.text((x * SS, y * SS), s, font=font(f, px), fill=c, anchor="mm")
def at(cx, cy, r, deg): a = math.radians(deg); return (cx + r * math.cos(a)) * SS, (cy - r * math.sin(a)) * SS

def dial(x, y, size, lo, hi, step, minor, a0, a1, label, num, ring=(70, 70, 76), names=None, zones=(), tick=.90, where=.62):
    """Scale runs from angle a0 at lo to a1 at hi, degrees counter-clockwise from the right."""
    c = size / 2; cx, cy, R = x + c, y + c, c
    d.ellipse([x * SS, y * SS, (x + size) * SS, (y + size) * SS], fill=ring)
    d.ellipse([(x + size * .055) * SS, (y + size * .055) * SS, (x + size * .945) * SS, (y + size * .945) * SS], fill=FACE)
    ang = lambda v: a0 + (a1 - a0) * (v - lo) / (hi - lo)
    for z0, z1, col in zones:
        d.arc([(cx - R * .84) * SS, (cy - R * .84) * SS, (cx + R * .84) * SS, (cy + R * .84) * SS], -ang(z0), -ang(z1), fill=col, width=int(size * .055 * SS))
    v = lo; k = 0
    while v <= hi + 1e-6:
        big = k % minor == 0
        d.line([at(cx, cy, R * tick, ang(v)), at(cx, cy, R * (tick - (.17 if big else .10)), ang(v))], fill=INK, width=int(size * (.022 if big else .012) * SS))
        if big:
            tx, ty = at(cx, cy, R * where, ang(v)); s = names[k // minor] if names else f"{v:g}"
            d.text((tx, ty), s, font=font("arialbd.ttf", num), fill=INK, anchor="mm")
        v += step; k += 1
    for (dx, dy, s, px, col) in label: text(cx + dx * R, cy + dy * R, s, px, col)

dial(0, 0, 256, 0, 100, 5, 2, 200, -30, [(0, .40, "GIRI x100", 17, INK)], 27, zones=[(85, 100, RED)])
d.rectangle([98 * SS, 74 * SS, 158 * SS, 92 * SS], fill=BLUE); text(128, 83, "LANCIA", 14, INK, "georgiab.ttf")
S = dict(a0=215, a1=-35, num=20, tick=.90, where=.60)
dial(256, 0, 128, 50, 150, 25, 2, label=[(0, .68, "ACQUA", 14, YEL)], zones=[(115, 150, RED)], **S)
dial(384, 0, 128, 0, 100, 25, 2, label=[(0, .68, "OLIO", 14, YEL)], zones=[(0, 20, RED)], **S)
dial(256, 128, 128, 50, 150, 25, 2, label=[(0, .44, "TEMP", 13, YEL), (0, .68, "OLIO", 13, YEL)], zones=[(130, 150, RED)], **S)
dial(384, 128, 128, 0, 1, .25, 2, label=[(0, .68, "BENZ", 14, YEL)], ring=(205, 205, 210), names=["0", "½", "1"], zones=[(0, .12, RED)], **S)
dial(0, 256, 128, 0, 200, 20, 5, label=[(0, .68, "km/h", 15, YEL)], **S)
# Horn button
d.ellipse([128 * SS, 256 * SS, 256 * SS, 384 * SS], fill=(60, 60, 66)); d.ellipse([136 * SS, 264 * SS, 248 * SS, 376 * SS], fill=(16, 16, 18)); text(192, 320, "LANCIA", 24, INK, "georgiab.ttf")
# Co-driver's stopwatch pair
for x in (256, 384): dial(x, 256, 128, 0, 60, 5, 3, 90, -270 + .01, [], 19, ring=(180, 175, 160), names=["60", "15", "30", "45", ""])
# Labels, stitched seat cloth badge
for i, s in enumerate(("LUCI", "POMPA 1", "POMPA 2", "TERGI", "VENT", "FARI", "CLACSON", "AVVIAM.")):
    x, y = (i % 4) * 64, 384 + (i // 4) * 24; d.rectangle([x * SS, y * SS, (x + 62) * SS, (y + 20) * SS], outline=INK, width=SS); text(x + 31, y + 10, s, 12)
# The name on the steering wheel, yellow on the black of the spoke: wide, heavy letters
d.rectangle([0, 436 * SS, 164 * SS, 474 * SS], fill=(0x4B, 0x4A, 0x49)); word = Image.new("L", (400, 140), 0); w = ImageDraw.Draw(word); w.text((10, 100), "momo", font=ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", "ariblk.ttf"), 90), fill=255, anchor="ls")
word = word.crop(word.getbbox()).resize((148 * SS, 24 * SS)); img.paste((250, 196, 30), (6 * SS, 443 * SS), word)
img.resize((N, N), Image.LANCZOS).save(os.path.join(ROOT, "game", "models", "dials.png")); print("PAINTED dials")
