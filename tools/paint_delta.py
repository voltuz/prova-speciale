"""Draws the 1992 works livery of the Delta as one texture: car number 3, Auriol and Occelli, 1000 Lakes Rally 1992.
Needs Pillow:  python tools/paint_delta.py
The number plate is from the same crew's car in photo 22; the one in photo 23 can't be read.
Everything is placed in metres on the car (z back from the front axle, y up, x to the right) and laid out like livery_uv()
in build_delta.py. Traced from the photos in reference/delta.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont

PX, SIZE, SS, X0, TOPY, W = 150, 1024, 4, .80, 1.42, 594
WHITE, NAVY, SKY, RED, BLACK = (241, 241, 238), (15, 20, 38), (92, 184, 232), (212, 36, 34), (18, 18, 22)
GOLD, BLUE = (196, 160, 84), (28, 44, 120)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_martini.png")
img = Image.new("RGB", (SIZE * SS, SIZE * SS), WHITE); d = ImageDraw.Draw(img)

LEFT = lambda z, y: ((z + X0) * PX * SS, (TOPY - y) * PX * SS)
RIGHT = lambda z, y: ((W - (z + X0) * PX) * SS, (214 + (TOPY - y) * PX) * SS)
TOP = lambda z, x: ((z + X0) * PX * SS, (428 + (x + .93) * PX) * SS)
FRONT = lambda x, y: ((.93 - x) * PX * SS, (710 + (.92 - y) * PX) * SS)
REAR = lambda x, y: ((290 + (x + .93) * PX) * SS, (710 + (1.36 - y) * PX) * SS)

def font(name, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name), int(px))
def poly(f, c, *pts): d.polygon([f(*p) for p in pts], fill=c)
def spline(pts, n=12):
    """A smooth line through the points."""
    p = [pts[0]] + list(pts) + [pts[-1]]; out = []
    for i in range(1, len(p) - 2):
        for k in range(n):
            t = k / n; a, b, c, e = p[i - 1:i + 3]
            out.append(tuple(.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3) for j in (0, 1)))
    return out + [pts[-1]]
def band(f, upper, lower, stripes=((0, 1, NAVY), (.17, .39, SKY), (.61, .83, SKY))):
    """The team's ribbon between two smooth lines: navy with two light blue stripes."""
    a, b = spline(upper), spline(lower); n = min(len(a), len(b)); a, b = a[:n - 1] + [a[-1]], b[:n - 1] + [b[-1]]
    at = lambda t: [tuple(u + (v - u) * t for u, v in zip(p, q)) for p, q in zip(a, b)]
    for t0, t1, c in stripes: poly(f, c, *at(t0), *at(t1)[::-1])
def stamp(s, name, c, w, h, turn=0):
    ft = font(name, 220); x0, y0, x1, y1 = ft.getbbox(s); t = Image.new("L", (x1 - x0, y1 - y0)); ImageDraw.Draw(t).text((-x0, -y0), s, fill=255, font=ft)
    t = t.resize((max(1, int(w)), max(1, int(h))), Image.LANCZOS); return t.rotate(turn, expand=True, resample=Image.BICUBIC) if turn else t
def text(f, s, at, height, c, name="ariblk.ttf", squeeze=1.0, turn=0):
    """Centred on a point, always reading left to right on the texture."""
    ft = font(name, 220); x0, y0, x1, y1 = ft.getbbox(s); h = height * PX * SS; w = h * (x1 - x0) / (y1 - y0) * squeeze
    t = stamp(s, name, c, w, h, turn); x, y = f(*at); img.paste(c, (int(x - t.width / 2), int(y - t.height / 2)), t); return w / PX / SS
def box(f, at, w, h, fill, edge=None):
    x, y = f(*at); a, b = w * PX * SS / 2, h * PX * SS / 2; d.rounded_rectangle((x - a, y - b, x + a, y + b), radius=int(.10 * b), fill=fill, outline=edge, width=max(2, SS // 2) if edge else 0)
def label(f, s, at, w, h, ink=BLACK, fill=WHITE, name="ariblk.ttf"): box(f, at, w, h, fill, BLACK); text(f, s, at, h * .55, ink, name, min(1, w * .86 / (h * .55 * len(s) * .80)))
def ball(f, at, r, c): x, y = f(*at); r *= PX * SS; d.ellipse((x - r, y - r, x + r, y + r), fill=c)
def martini(f, at, w):
    """Black bar with the name across a red ball."""
    ball(f, at, w * .33, GOLD); ball(f, at, w * .31, RED); box(f, at, w, w * .27, GOLD); box(f, at, w * .975, w * .235, BLACK); text(f, "MARTINI", at, w * .13, WHITE, "ariblk.ttf", 1.05)
def ringtext(f, s, at, r, height, c, start, step):
    """Letters set round a circle, top at 90 degrees."""
    x, y = f(*at)
    for i, ch in enumerate(s):
        a = start - i * step; h = height * PX * SS; ft = font("ariblk.ttf", 220); x0, y0, x1, y1 = ft.getbbox(ch); w = h * (x1 - x0) / (y1 - y0)
        t = stamp(ch, "ariblk.ttf", c, w, h, a - 90); R = r * PX * SS; px, py = x + R * math.cos(math.radians(a)), y - R * math.sin(math.radians(a)); img.paste(c, (int(px - t.width / 2), int(py - t.height / 2)), t)
def roundel(f, at, r, c=NAVY):
    ball(f, at, r, c); ball(f, at, r * .66, WHITE); ringtext(f, "SPORTLINE", at, r * .83, r * .20, WHITE, 90 + 4 * 17, 17)
    x, y = f(*at); w = r * 1.5
    ball(f, at, r * .34, RED); box(f, at, w * .86, r * .30, BLACK); text(f, "MARTINI", at, r * .17, WHITE, "ariblk.ttf", .98)

def side(f, left):
    # Red: a blade over the front wing, a thin line under the windows, then the whole rear quarter up to the roof
    poly(f, RED, *spline([(-.70, .80), (-.30, .90), (.10, .955), (.50, .985)]), (.50, 1.02), (2.30, 1.02), (2.10, 1.42), (2.62, 1.42), (2.62, .62), *spline([(2.45, .60), (2.20, .72), (1.75, .87), (1.10, .905), (.60, .880), (.10, .845), (-.30, .800), (-.70, .765)]))
    # Ribbon: nose, over the front wheel, along the doors, down to the rear wheel
    band(f, [(-.74, .775), (-.35, .806), (.05, .846), (.45, .874), (.95, .905), (1.40, .902), (1.80, .862), (2.10, .775), (2.32, .640)],
            [(-.74, .690), (-.35, .705), (.05, .742), (.45, .790), (.95, .830), (1.40, .826), (1.72, .782), (1.96, .690), (2.10, .560)])
    # Its lower branch falls behind the front wheel
    band(f, [(.02, .800), (.24, .775), (.40, .700), (.50, .580)], [(.02, .742), (.18, .715), (.30, .650), (.38, .560)], ((0, 1, NAVY), (.30, .66, SKY)))
    # Tail: ribbon from the roof down to the lamps, white behind it
    poly(f, WHITE, (2.60, 1.42), (3.30, 1.42), (3.30, .2), (2.86, .2), (2.78, .62), (2.66, .95), (2.56, 1.24))
    band(f, [(2.385, 1.40), (2.52, 1.20), (2.60, .95), (2.62, .60), (2.62, .50)], [(2.60, 1.40), (2.74, 1.20), (2.90, .95), (2.99, .72), (2.99, .50)], ((0, 1, NAVY), (.16, .38, SKY), (.60, .82, SKY)))
    poly(f, WHITE, (2.30, .50), (3.4, .50), (3.4, .1), (2.3, .1)); poly(f, WHITE, (2.60, .612), (3.4, .612), (3.4, .1), (2.60, .1))
    poly(f, WHITE, (.36, .36), (2.14, .36), (2.14, .1), (.36, .1))
    # Start number panel on the front door
    n = (1.175, .600); box(f, n, .300, .415, WHITE, BLACK); box(f, (n[0], .752), .292, .105, BLACK)
    text(f, "OKOBANK", (n[0], .776), .026, WHITE, "arialbd.ttf", 1.1); text(f, "1000 LAKES '92", (n[0], .735), .025, WHITE, "arialbd.ttf", .92); text(f, "3", (n[0], .555), .185, BLACK, "arialbd.ttf", 1.0)
    # Small sponsors on the front edge of the door
    for i, (s, fill, ink) in enumerate((("ERG", BLUE, WHITE), ("CECOMP", WHITE, BLACK), ("SELENIA", WHITE, BLACK), ("sparco", WHITE, BLACK), ("brembo", WHITE, BLACK), ("TRW Sabelt", WHITE, BLACK))): label(f, s, (.800, .722 - i * .058), .165, .050, ink, fill, "arialbd.ttf")
    roundel(f, (1.785, .565), .185, BLACK)
    # Front wing: tyre maker and the crew
    text(f, "MICHELIN", (-.460, .648), .050, BLACK, "ariblk.ttf", .80)
    tilt = -8 if left else 8
    text(f, "D. AURIOL", (.16, .902), .026, WHITE, "arialbd.ttf", 1.05, -tilt); text(f, "B. OCCELLI", (.17, .866), .026, WHITE, "arialbd.ttf", 1.05, -tilt)
    for i, (s, h) in enumerate((("MAGNETI", .105), ("WEBER", .050), ("SELENIA", .075))):
        y = (.520, .425, .345)[i]
        if i == 0: box(f, (-.515, y), .215, h, WHITE, BLACK); text(f, "MAGNETI", (-.515, y + .023), .032, BLACK, "ariblk.ttf", .92); text(f, "MARELLI", (-.515, y - .022), .032, BLACK, "ariblk.ttf", .98)
        else: label(f, s, (-.515, y), .200, h)

side(LEFT, True); side(RIGHT, False)

# --- From above ---
for s in (-1, 1):
    P = lambda c, *pts: poly(TOP, c, *[(z, x * s) for z, x in pts])
    f = lambda z, x: TOP(z, x * s)
    P(RED, (-.80, .60), (-.62, .53), (-.20, .555), (.20, .60), (.52, .66), (.52, .95), (-.80, .95))     # wing tops
    band(f, [(-.72, .455), (-.45, .435), (-.10, .415), (.20, .365), (.44, .290)], [(-.72, .560), (-.45, .555), (-.10, .580), (.20, .630), (.44, .700)], ((0, 1, NAVY), (.14, .34, SKY), (.52, .72, SKY)))
    P(NAVY, (-.80, .74), (-.50, .775), (.0, .800), (.50, .80), (.50, .93), (-.80, .93))
    P(RED, (.45, .74), (2.60, .74), (2.60, .95), (.45, .95))
def across(s, at, height, c, name="ariblk.ttf", squeeze=1.0):
    """Lettering read from in front of the car, so it runs across the texture."""
    ft = font(name, 220); x0, y0, x1, y1 = ft.getbbox(s); h = height * PX * SS; w = h * (x1 - x0) / (y1 - y0) * squeeze
    t = stamp(s, name, c, w, h).transpose(Image.ROTATE_90); x, y = TOP(*at); img.paste(c, (int(x - t.width / 2), int(y - t.height / 2)), t)
def round_across(at, r):
    x, y = TOP(*at); size = int(2 * r * PX * SS) + 8; keep = img.crop((0, 0, size, size)); global d
    tile = Image.new("RGB", (size, size), WHITE); mask = Image.new("L", (size, size)); ImageDraw.Draw(mask).ellipse((4, 4, size - 4, size - 4), fill=255)
    was = d; img.paste(tile, (0, 0)); g = lambda a, b: (size / 2 + a * PX * SS, size / 2 - b * PX * SS); roundel(g, (0, 0), r, BLUE)
    tile = img.crop((0, 0, size, size)); img.paste(keep, (0, 0)); d = was
    img.paste(tile.transpose(Image.ROTATE_90), (int(x - size / 2), int(y - size / 2)), mask.transpose(Image.ROTATE_90))
round_across((-.165, 0), .205)
for x in (-.255, .255): across("MICHELIN", (-.585, x), .032, BLACK)
ball(TOP, (.262, 0), .050, NAVY); ball(TOP, (.262, 0), .040, WHITE); across("LANCIA", (.262, 0), .020, NAVY, "georgiab.ttf", 1.0)
for x, c in ((-.13, (30, 70, 170)), (0, WHITE), (.13, RED)): poly(TOP, c, (1.02, x - .065), (1.02, x + .065), (1.46, x + .065), (1.46, x - .065))   # the driver's colours on the roof vent
for s in (-1, 1): poly(TOP, NAVY, (2.36, .47 * s), (2.60, .43 * s), (2.60, .95 * s), (2.36, .95 * s))

# --- Front and rear ---
for x, words in ((.49, (("TURBO", BLACK), ("GARRETT", RED))), (-.49, (("GARRETT", RED), ("TURBO", BLACK)))):
    for k, (s, c) in enumerate(words): text(FRONT, s, (x + (.075 if k == 0 else -.075), .578), .021, c, "ariblk.ttf", .88)
    text(FRONT, "CARELLO", (x + .02 * (1 if x > 0 else -1), .443), .020, BLUE, "ariblk.ttf", 1.0)
for x in (-.42, .42): text(REAR, "MICHELIN", (x, .520), .042, BLACK, "ariblk.ttf", .92)
for x in (-.36, .36): roundel(REAR, (x, .725), .072, BLUE); martini(REAR, (x * .95, .855), .20)
text(REAR, "HF integrale", (.40, .635), .024, BLACK, "georgiab.ttf", .9)

# --- Lettering cells ---
def cell(s, x, y, w, h, ink, fill, name="ariblk.ttf", fillw=.90, fillh=.60, yellow=False):
    d.rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), fill=fill); t = stamp(s, name, ink, w * SS * fillw, h * SS * fillh)
    img.paste(ink, (int((x + w / 2) * SS - t.width / 2), int((y + h / 2) * SS - t.height / 2)), t)
cell("MARTINI RACING", 620, 0, 330, 54, BLACK, WHITE, fillw=.88); cell("MARTINI RACING", 620, 56, 330, 54, BLACK, WHITE, fillw=.88)
cell("MARTINI RACING", 620, 112, 360, 44, WHITE, NAVY, fillw=.62, fillh=.62); d.rectangle((632 * SS, 124 * SS, 652 * SS, 146 * SS), fill=(240, 210, 40))
cell("Fiat Lubrificanti", 620, 160, 280, 26, NAVY, WHITE, "arialbi.ttf", .72, .78)
cell("TO 76571S", 620, 188, 120, 26, BLACK, WHITE, "arialbd.ttf", .80, .70)

img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT)
