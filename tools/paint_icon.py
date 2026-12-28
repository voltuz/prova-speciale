"""Draws the game's icon, start screen and menu logo from its name and the car's side view. Needs Pillow:  python tools/paint_icon.py"""
import os
from PIL import Image, ImageDraw, ImageFont
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "branding")
GREEN, DEEP, RED, WHITE, INK, GOLD = (0, 110, 62), (10, 44, 30), (206, 32, 36), (244, 243, 236), (20, 21, 25), (242, 194, 30)

def car(d, x, y, k):
    """Side view, nose to the left. x, y = ground under the front axle, k = pixels per metre. Outline from the FIA drawing."""
    P = lambda *pts: [(x + a * k, y - b * k) for a, b in pts]
    dot = lambda cx, cy, r, c: d.ellipse([x + (cx - r) * k, y - (cy + r) * k, x + (cx + r) * k, y - (cy - r) * k], fill=c)
    d.polygon(P((-.90, .46), (-.66, .575), (-.385, .648), (0, .74), (.21, .80), (.83, 1.088), (1.06, 1.106), (1.70, 1.098), (2.30, .90), (2.72, .80), (2.90, .92), (2.80, .62), (2.74, .40), (2.57, .22), (-.56, .19), (-.80, .36)), fill=WHITE)
    d.polygon(P((.30, .815), (.85, 1.06), (.96, 1.04), (.70, .82)), fill=INK)                                  # screen
    d.polygon(P((.80, .825), (1.07, 1.045), (1.44, 1.035), (1.53, .95), (1.44, .862)), fill=INK)               # side window
    d.polygon(P((1.72, 1.09), (1.60, .86), (1.93, .86), (2.45, .85)), fill=GREEN)                              # buttress
    d.polygon(P((.36, .37), (1.12, .37), (1.45, .55), (1.63, .86), (1.93, .86), (1.93, .27), (.36, .27)), fill=GREEN)
    d.polygon(P((1.80, .66), (1.52, .27), (1.80, .27)), fill=RED); d.polygon(P((-.86, .44), (-.36, .42), (-.36, .24), (-.62, .24)), fill=GREEN)
    d.polygon(P((-.72, .56), (-.76, .70), (-.46, .66), (-.42, .63)), fill=INK)                                 # lamp pod
    for cx in (0, 2.18): dot(cx, .33, .40, INK); dot(cx, .305, .305, (38, 38, 42)); dot(cx, .305, .185, GOLD); dot(cx, .305, .06, INK)

def lettering(parts, px, slant=.20):
    """Heavy slanted letters on one line. parts = (text, size as a share of px, colour)."""
    fonts = [ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", "ariblk.ttf"), round(px * k)) for _, k, _ in parts]
    wide = sum(f.getlength(t) for f, (t, _, _) in zip(fonts, parts)); lean = px * slant; im = Image.new("RGBA", (int(wide + lean + px * .3), int(px * 1.1)), (0, 0, 0, 0)); d = ImageDraw.Draw(im); x = px * .05
    for f, (t, _, c) in zip(fonts, parts): d.text((x, px * .92), t, font=f, fill=c, anchor="ls"); x += f.getlength(t)
    im = im.transform(im.size, Image.AFFINE, (1, slant, -lean, 0, 1, 0), Image.BICUBIC)
    return im.crop(im.getbbox())

def name(px): return lettering([("P", 1, WHITE), ("ROVA ", .74, WHITE), ("S", 1, WHITE), ("PECIALE", .74, WHITE)], px)

def icon(n):
    s = 8 if n < 64 else 4; N = n * s; im = Image.new("RGBA", (N, N), (0, 0, 0, 0)); d = ImageDraw.Draw(im); r = N * .17
    base = Image.new("RGBA", (N, N), DEEP + (255,)); b = ImageDraw.Draw(base)
    for i, c in enumerate((GREEN, WHITE, RED)): w = N * (.30, .035, .20)[i]; x0 = N * (.18, .48, .515)[i]; b.polygon([(x0 + N * .30, 0), (x0 + w + N * .30, 0), (x0 + w - N * .30, N), (x0 - N * .30, N)], fill=c + (255,))
    b.rectangle([0, N * .755, N, N], fill=(44, 46, 54, 255)); b.rectangle([0, N * .755, N, N * .772], fill=(90, 94, 104, 255))
    mask = Image.new("L", (N, N), 0); ImageDraw.Draw(mask).rounded_rectangle([0, 0, N - 1, N - 1], r, fill=255); im.paste(base, (0, 0), mask)
    if n >= 48:  # below that the letters are only specks
        ps = lettering([("PS", 1, WHITE)], N * .32); im.alpha_composite(ps, (int(N * .09), int(N * .10)))
    k = N * .90 / 3.82; car(ImageDraw.Draw(im), N * .05 + .91 * k, N * .80, k)
    return im.resize((n, n), Image.LANCZOS)

os.makedirs(OUT, exist_ok=True)
sizes = [16, 24, 32, 48, 64, 128, 256]; made = {n: icon(n) for n in sizes}
made[256].save(os.path.join(OUT, "icon.png")); made[256].save(os.path.join(OUT, "icon.ico"), format="ICO", sizes=[(n, n) for n in sizes], append_images=[made[n] for n in sizes[:-1]])
# Start screen: the car and the name on the menu's dark background, same shape as the game window.
W, H, s = 1708, 960, 2; im = Image.new("RGB", (W * s, H * s), INK); d = ImageDraw.Draw(im)
for i, c in enumerate((GREEN, WHITE, RED)): y = (566 + (0, 20, 26)[i]) * s; d.rectangle([0, y, W * s, y + (16, 3, 16)[i] * s], fill=c)
car(d, 632 * s, 562 * s, 235 * s); t = name(104 * s); im.paste(t, ((W * s - t.width) // 2, 660 * s), t)
im.resize((W, H), Image.LANCZOS).save(os.path.join(OUT, "splash.png")); 
# The name for the main menu, in the menu's own coarse pixels.
t = name(46 * 4); t.resize((round(t.width / 4), round(t.height / 4)), Image.LANCZOS).save(os.path.join(OUT, "logo.png")); print("PAINTED icon, start screen and logo", Image.open(os.path.join(OUT, "logo.png")).size)
