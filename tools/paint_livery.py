"""Draws the 1970s works livery as one small texture. Needs Pillow:  python tools/paint_livery.py
Everything is placed in metres on the car (z back from the front axle, y up, x to the right) and laid out like
livery_uv() in build_stratos.py.
"""
import os
from PIL import Image, ImageDraw, ImageFont

PX, SIZE, SS = 112, 512, 4   # pixels per metre, texture size, oversampling
GREEN, RED, WHITE, BLACK = (0, 110, 62), (206, 32, 36), (240, 239, 232), (24, 24, 26)
YELLOW, BLUE = (244, 190, 30), (30, 130, 190)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_alitalia.png")
img = Image.new("RGB", (SIZE * SS, SIZE * SS), WHITE); d = ImageDraw.Draw(img)

def font(name, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name), int(px * SS))
LEFT = lambda z, y: ((z + .95) * PX * SS, (1.20 - y) * PX * SS)
RIGHT = lambda z, y: ((448 - (z + .95) * PX) * SS, (118 + (1.20 - y) * PX) * SS)
TOP = lambda z, x: ((z + .95) * PX * SS, (236 + (x + .92) * PX) * SS)
FRONT = lambda x, y: ((.92 - x) * PX * SS, (442 + (.75 - y) * PX) * SS)
REAR = lambda x, y: ((210 + (x + .92) * PX) * SS, (442 + (.95 - y) * PX) * SS)

def poly(f, c, *pts): d.polygon([f(*p) for p in pts], fill=c)
def line(f, c, w, *pts): d.line([f(*p) for p in pts], fill=c, width=max(1, int(w * PX * SS)), joint="curve")
def text(f, s, at, height, c, name, squeeze=1.0):
    """Centred on a point. Always reads left to right on the texture."""
    ft = font(name, 200 / SS); x0, y0, x1, y1 = ft.getbbox(s); w, h = x1 - x0, y1 - y0
    t = Image.new("L", (w, h)); ImageDraw.Draw(t).text((-x0, -y0), s, fill=255, font=ft)
    H = int(height * PX * SS); W = int(H * w / h * squeeze); t = t.resize((W, H), Image.LANCZOS)
    x, y = f(*at); img.paste(c, (int(x - W / 2), int(y - H / 2)), t); return W, H
def alitalia(f, at, height):
    """The wordmark: green letters, and the A has a red triangle for its leg."""
    W, H = text(f, "Alitalia", at, height, GREEN, "arialbi.ttf", 1.02)
    x, y = f(*at); x -= W / 2; y += H / 2
    d.polygon([(x + H * .05, y), (x + H * .42, y - H * .62), (x + H * .52, y)], fill=RED)

def side(f, sign):
    # Pillars, buttress and roof edge. Belt line at about y = .84
    poly(f, GREEN, (.30, .80), (.62, .79), (1.10, .835), (1.75, .855), (2.52, .845), (2.52, 1.2), (.60, 1.2))
    poly(f, RED, (.90, 1.055), (1.72, 1.055), (1.72, 1.2), (.90, 1.2))
    line(f, WHITE, .014, (.98, 1.052), (1.70, 1.052)); line(f, WHITE, .016, (1.70, 1.03), (2.50, .850))
    # Low stripe from the nose, along the sill and sweeping up behind the door
    poly(f, GREEN, (-.95, .455), (-.55, .440), (-.36, .425), (-.36, .285), (-.62, .280), (-.95, .33))
    poly(f, GREEN, (.36, .375), (1.12, .375), (1.30, .43), (1.45, .55), (1.57, .72), (1.63, .86), (1.93, .86), (1.93, .285), (.36, .285))
    poly(f, WHITE, (1.80, .74), (1.42, .275), (1.49, .275), (1.80, .64), (1.80, .275), (1.86, .275), (1.86, .74))
    poly(f, RED, (1.79, .57), (1.55, .285), (1.79, .285))
    alitalia(f, (2.27, .775), .088)
    alitalia(f, (-.63, .487), .042)
    # HF badge: flag above, letters below
    for i, c in enumerate((GREEN, WHITE, RED)):
        z = .60 + .085 * (i if sign < 0 else 2 - i); poly(f, c, (z, .685), (z + .085, .685), (z + .085, .635), (z, .635))
    text(f, "HF", (.73, .560), .105, BLACK, "arialbi.ttf", 1.15)
    line(f, RED, .016, (.61, .560), (.85, .560))
    # Start number
    poly(f, BLACK, (.96, .745), (1.32, .745), (1.32, .435), (.96, .435)); poly(f, WHITE, (.97, .735), (1.31, .735), (1.31, .445), (.97, .445))
    text(f, "10", (1.14, .590), .20, BLACK, "arialbd.ttf", .9)
    poly(f, YELLOW, (.50, .432), (.86, .432), (.86, .388), (.50, .388)); text(f, "OLIO FIAT", (.68, .410), .026, BLACK, "arialbd.ttf")
    poly(f, BLUE, (2.50, .735), (2.60, .735), (2.60, .645), (2.50, .645)); x, y = f(2.645, .69); r = .042 * PX * SS; d.ellipse((x - r, y - r, x + r, y + r), fill=YELLOW, outline=BLACK, width=SS)

side(LEFT, -1); side(RIGHT, 1)

for s in (-1, 1):  # top view, both halves
    P = lambda c, *pts: poly(TOP, c, *[(z, x * s) for z, x in pts])
    L = lambda c, w, *pts: line(TOP, c, w, *[(z, x * s) for z, x in pts])
    # Bonnet: green fan opening toward the screen, with a red wedge in each half
    P(GREEN, (-.40, 0), (-.40, .36), (-.05, .40), (.30, .52), (.62, .72), (.85, .74), (.85, 0))
    P(RED, (-.10, .165), (.30, .17), (.60, .19), (.60, .46), (.36, .36)); L(WHITE, .020, (-.40, .150), (-.10, .160), (.60, .185)); L(WHITE, .020, (-.40, .185), (-.10, .175), (.36, .37), (.60, .48))
    L(WHITE, .016, (-.40, .055), (.60, .060))
    # Roof: red with a green centre
    P(RED, (.78, 0), (.78, .60), (1.72, .60), (1.72, 0)); P(GREEN, (.78, 0), (.78, .20), (1.72, .20), (1.72, 0)); L(WHITE, .022, (.78, .20), (1.72, .20))
    P(GREEN, (.55, .70), (.60, .57), (.95, .53), (1.72, .56), (1.80, .92), (.55, .92))  # door tops and pillars
    # Hoop, slats and rear deck
    P(RED, (1.72, .20), (1.72, .62), (2.42, .52), (2.42, .20)); P(GREEN, (1.72, 0), (1.72, .20), (2.42, .20), (2.42, 0)); L(WHITE, .022, (1.72, .20), (2.42, .20)); L(WHITE, .016, (1.72, 0), (2.42, 0))
    P(GREEN, (1.75, .54), (2.42, .50), (2.42, .92), (1.75, .92))
    P(GREEN, (2.40, 0), (2.40, .92), (2.52, .80), (2.70, .60), (2.70, 0)); P(WHITE, (2.40, .0), (2.40, .07), (2.72, .27), (2.72, 0))
    P(RED, (2.40, .27), (2.40, .47), (2.60, .43)); L(WHITE, .020, (2.40, .25), (2.62, .44), (2.40, .49))
    P(WHITE, (2.70, 0), (2.70, .92), (3.05, .92), (3.05, 0)); P(WHITE, (2.52, .82), (2.70, .60), (2.72, .92), (2.50, .92))
# Nose: green chin, white above
poly(FRONT, GREEN, (-.92, .455), (.92, .455), (.92, .335), (-.92, .335))
# Tail: names on the spoiler
text(REAR, "LANCIA", (-.33, .845), .075, BLACK, "georgiab.ttf", .95); alitalia(REAR, (.30, .845), .072)

img.resize((SIZE, SIZE), Image.BOX).save(OUT); print("PAINTED", OUT)
