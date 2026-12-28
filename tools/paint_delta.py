"""Draws the 1992 works livery of the Delta as one texture: car number 3, Auriol and Occelli, 1000 Lakes Rally 1992.
Needs Pillow:  python tools/paint_delta.py
The number plate is from the same crew's car in photo 22; the one in photo 23 can't be read.
Everything is placed in metres on the car (z back from the front axle, y up, x to the right) and laid out like livery_uv()
in build_delta.py. Traced from the photos in reference/delta.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont

PX, SIZE, SS, X0, TOPY, W = 150, 1024, 4, .80, 1.42, 594
WHITE, NAVY, SKY, RED, BLACK = (241, 241, 238), (13, 16, 28), (84, 178, 232), (212, 36, 34), (18, 18, 22)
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
def stripe(f, c, *pts):
    """A line that changes its width along the way. Points are (along, up, width)."""
    n = 10; line = spline([p[:2] for p in pts], n); w = [pts[min(i // n, len(pts) - 1)][2] + (pts[min(i // n + 1, len(pts) - 1)][2] - pts[min(i // n, len(pts) - 1)][2]) * (i % n) / n for i in range(len(line))]
    up, down = [], []
    for i, p in enumerate(line):
        q, r = line[max(0, i - 1)], line[min(len(line) - 1, i + 1)]; dx, dy = r[0] - q[0], r[1] - q[1]; k = math.hypot(dx, dy) or 1
        up.append((p[0] - dy / k * w[i] / 2, p[1] + dx / k * w[i] / 2)); down.append((p[0] + dy / k * w[i] / 2, p[1] - dx / k * w[i] / 2))
    poly(f, c, *up, *down[::-1])
def fan(f, inner, outer, *cuts):
    """Area between two smooth lines, divided lengthways: (from, to, colour) as shares of its width, at the first and last point."""
    a, b = spline(inner), spline(outer); n = len(a)
    for (s0, e0), (s1, e1), c in cuts:
        at = lambda t0, t1: [tuple(u + (v - u) * (t0 + (t1 - t0) * i / (n - 1)) for u, v in zip(a[i], b[i])) for i in range(n)]
        poly(f, c, *at(s0, s1), *at(e0, e1)[::-1])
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
    # Traced from photos 20, 22 and 30. Red first: the wing, the belt under the windows, the rear quarter up to the roof.
    # Black ground of the ribbon. On the wing it has a red tongue pointing down at the V over the wheel; behind the wheel it
    # climbs to the belt, runs along the doors and falls to the rear arch.
    top = spline([(-.80, .775), (-.66, .786), (-.45, .806), (-.25, .816), (-.08, .812), (.035, .790)]) + spline([(.035, .790), (.075, .826), (.16, .862), (.30, .888), (.50, .901), (.90, .915), (1.30, .924), (1.60, .913), (1.85, .884), (2.07, .832), (2.28, .757), (2.44, .67)])
    low = spline([(-.80, .700), (-.66, .714), (-.45, .722), (-.32, .712), (-.21, .680), (-.13, .62)]) + spline([(.13, .62), (.17, .690), (.26, .742), (.42, .783), (.60, .803), (.95, .821), (1.30, .824), (1.53, .806), (1.73, .764), (1.90, .698), (2.03, .612), (2.12, .50)])
    poly(f, RED, (-.80, .775), (-.66, .81), (-.30, .92), (.10, .99), (.50, 1.02), (2.30, 1.02), (2.10, 1.42), (2.70, 1.42), (2.70, .60), (2.44, .60), *[(z, y - .01) for z, y in top[::-1]])
    poly(f, NAVY, *top, (2.44, .50), *low[::-1])
    poly(f, WHITE, (-.80, .700), (-.66, .714), *spline([(-.66, .714), (-.45, .722), (-.32, .712), (-.21, .680), (-.13, .62)]), (-.13, .5), (-.80, .5))
    # Upper blue line: level over the wing, then a sharp V above the wheel and up to the door
    stripe(f, SKY, (-.80, .757, .014), (-.66, .763, .016), (-.45, .777, .022), (-.25, .781, .028), (-.08, .768, .034), (.030, .738, .040))
    stripe(f, SKY, (.030, .738, .040), (.085, .782, .042), (.18, .822, .038), (.32, .850, .032), (.52, .867, .026), (.90, .884, .024), (1.30, .893, .024), (1.60, .881, .028), (1.85, .847, .034), (2.06, .790, .042), (2.24, .712, .048), (2.38, .620, .052))
    # Lower blue line: one part ends at the wheel arch, the other starts behind it
    stripe(f, SKY, (-.80, .729, .014), (-.66, .735, .016), (-.45, .744, .022), (-.28, .738, .030), (-.15, .712, .038), (-.06, .660, .042))
    stripe(f, SKY, (.065, .640, .044), (.105, .712, .044), (.18, .760, .040), (.30, .796, .034), (.48, .820, .028), (.62, .832, .025), (.95, .849, .023), (1.30, .855, .023), (1.55, .838, .027), (1.77, .796, .034), (1.95, .732, .042), (2.09, .645, .048), (2.19, .52, .052))
    # Rear quarter: the ribbon comes down from the back edge of the roof, narrow at the top, and widens to the lamps
    poly(f, WHITE, (2.52, 1.42), (3.30, 1.42), (3.30, .2), (2.96, .2), (2.96, .62), (2.90, .90), (2.72, 1.16))
    fan(f, [(2.40, 1.40), (2.50, 1.20), (2.58, .98), (2.63, .78), (2.65, .50)], [(2.54, 1.40), (2.72, 1.17), (2.90, .95), (2.99, .78), (3.00, .50)],
        ((0, 1), (0, 1), NAVY), ((.20, .40), (.20, .42), SKY), ((.60, .80), (.58, .80), SKY))
    poly(f, WHITE, (2.60, .608), (3.4, .608), (3.4, .1), (2.60, .1)); poly(f, WHITE, (.36, .36), (2.14, .36), (2.14, .1), (.36, .1))
    # Start number panel on the front door
    n = (1.175, .600); box(f, n, .300, .415, WHITE, BLACK); box(f, (n[0], .752), .292, .105, BLACK)
    text(f, "OKOBANK", (n[0], .776), .026, WHITE, "arialbd.ttf", 1.1); text(f, "1000 LAKES '92", (n[0], .735), .025, WHITE, "arialbd.ttf", .92); text(f, "3", (n[0], .555), .185, BLACK, "arialbd.ttf", 1.0)
    # Small sponsors on the front edge of the door
    for i, (s, fill, ink) in enumerate((("ERG", BLUE, WHITE), ("CECOMP", WHITE, BLACK), ("SELENIA", WHITE, BLACK), ("sparco", WHITE, BLACK), ("brembo", WHITE, BLACK), ("TRW Sabelt", WHITE, BLACK))): label(f, s, (.800, .722 - i * .058), .165, .050, ink, fill, "arialbd.ttf")
    roundel(f, (1.785, .565), .185, BLACK)
    # Front wing: tyre maker and the crew
    text(f, "MICHELIN", (-.450, .660), .060, BLACK, "ariblk.ttf", .72)
    for i, (s, h) in enumerate((("MAGNETI", .105), ("WEBER", .050), ("SELENIA", .075))):
        y = (.520, .425, .345)[i]
        if i == 0: box(f, (-.515, y), .215, h, WHITE, BLACK); text(f, "MAGNETI", (-.515, y + .023), .032, BLACK, "ariblk.ttf", .92); text(f, "MARELLI", (-.515, y - .022), .032, BLACK, "ariblk.ttf", .98)
        else: label(f, s, (-.515, y), .200, h)

side(LEFT, True); side(RIGHT, False)

# --- From above ---
# This part of the texture lies mirrored on the car (seen from above, z to the right and x up), so lettering is turned over.
def plan(img_, how, at, c): t = img_.transpose(how); x, y = TOP(*at); img.paste(c, (int(x - t.width / 2), int(y - t.height / 2)), t)
def words(s, at, height, c, how, name="ariblk.ttf", squeeze=1.0):
    ft = font(name, 220); x0, y0, x1, y1 = ft.getbbox(s); h = height * PX * SS; plan(stamp(s, name, c, h * (x1 - x0) / (y1 - y0) * squeeze, h), how, at, c)
FROM_AHEAD, FROM_LEFT, FROM_RIGHT = Image.TRANSVERSE, Image.FLIP_TOP_BOTTOM, Image.FLIP_LEFT_RIGHT
def round_ahead(at, r):
    size = int(2 * r * PX * SS) + 8; keep = img.crop((0, 0, size, size)); mask = Image.new("L", (size, size)); ImageDraw.Draw(mask).ellipse((4, 4, size - 4, size - 4), fill=255)
    img.paste(WHITE, (0, 0, size, size)); roundel(lambda a, b: (size / 2 + a * PX * SS, size / 2 - b * PX * SS), (0, 0), r, BLUE); tile = img.crop((0, 0, size, size)); img.paste(keep, (0, 0))
    x, y = TOP(*at); img.paste(tile.transpose(FROM_AHEAD), (int(x - size / 2), int(y - size / 2)), mask.transpose(FROM_AHEAD))
for s in (-1, 1):
    g = lambda z, x: TOP(z, x * s)
    poly(g, RED, (-.80, .47), (-.66, .475), (-.35, .505), (0, .575), (.33, .69), (.45, .72), (2.60, .72), (2.60, .95), (-.80, .95))    # wings and belt
    # Bonnet: two blue lines on black, a finger wide at the lamps and flaring towards the windscreen
    fan(g, [(-.80, .405), (-.66, .402), (-.35, .388), (-.05, .362), (.18, .318), (.42, .235)], [(-.80, .470), (-.66, .475), (-.35, .505), (-.05, .562), (.18, .632), (.42, .715)],
        ((0, 1), (0, 1), NAVY), ((.18, .42), (.17, .36), SKY), ((.60, .84), (.54, .76), SKY))
    how = FROM_LEFT if s < 0 else FROM_RIGHT
    for name, x in (("B. OCCELLI", .655), ("D. AURIOL", .700)): words(name, (.10, x * s), .030, WHITE, how, "arialbi.ttf", 1.0)
    for k, c in enumerate(((40, 70, 170), WHITE, (200, 30, 30))): poly(g, c, (-.075 + k * .012, .640), (-.063 + k * .012, .640), (-.063 + k * .012, .715), (-.075 + k * .012, .715)) if s < 0 else poly(g, c, (.275 - k * .012, .640), (.263 - k * .012, .640), (.263 - k * .012, .715), (.275 - k * .012, .715))
round_ahead((-.165, 0), .205)
for x in (-.235, .235): words("MICHELIN", (-.600, x), .034, BLACK, FROM_AHEAD)
ball(TOP, (.235, 0), .070, NAVY); ball(TOP, (.235, 0), .058, WHITE); words("LANCIA", (.235, 0), .026, NAVY, FROM_AHEAD, "georgiab.ttf", .9)
for x, c in ((.13, (30, 70, 170)), (0, WHITE), (-.13, RED)): poly(TOP, c, (1.02, x - .065), (1.02, x + .065), (1.46, x + .065), (1.46, x - .065))   # the driver's colours on the roof vent
for s in (-1, 1): poly(TOP, NAVY, (2.40, .50 * s), (2.60, .46 * s), (2.60, .95 * s), (2.40, .95 * s))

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
cell("MARTINI RACING", 620, 112, 360, 44, WHITE, (32, 46, 128), fillw=.62, fillh=.62); d.rectangle((632 * SS, 124 * SS, 652 * SS, 146 * SS), fill=(240, 210, 40))
cell("Fiat Lubrificanti", 620, 160, 280, 26, NAVY, WHITE, "arialbi.ttf", .72, .78)
cell("TO 76571S", 620, 188, 120, 26, BLACK, WHITE, "arialbd.ttf", .80, .70)

img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT)
