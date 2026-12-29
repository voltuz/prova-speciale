"""Draws the livery of the Impreza WRC98 as one texture: car number 3, McRae and Grist, winners of Rally Portugal 1998 (R19 WRC).
Needs Pillow:  python tools/paint_impreza.py
Everything is placed in metres on the car (z back from the front axle, y up, x to the right) and laid out like livery_uv()
in build_impreza.py. Traced from the photos of the restored car in reference/impreza/photos; the right side after photos of its sister cars.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont

PX, SIZE, SS, X0, TOPY, W = 150, 1024, 4, .95, 1.40, 666
BLUE, YELLOW, CYAN, WHITE, BLACK, RED = (22, 56, 162), (238, 240, 40), (64, 166, 220), (244, 244, 242), (16, 16, 20), (206, 32, 38)
GLASS, GOLD = (38, 50, 62), (240, 196, 40)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_555.png")
img = Image.new("RGB", (SIZE * SS, SIZE * SS), BLUE); d = ImageDraw.Draw(img); K = PX * SS

LEFT = lambda z, y: ((z + X0) * K, (TOPY - y) * K)
RIGHT = lambda z, y: (W * SS - (z + X0) * K, 212 * SS + (TOPY - y) * K)
TOP = lambda z, x: ((z + X0) * K, 424 * SS + (x + .93) * K)
FRONT = lambda x, y: ((.93 - x) * K, 706 * SS + (.80 - y) * K)
REAR = lambda x, y: (290 * SS + (x + .93) * K, 706 * SS + (1.25 - y) * K)

def font(name, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name), int(px))
def stamp(s, name, w, h, turn=0, slant=0.0):
    """Lettering as a mask of exactly this size, leaned over and turned if wanted."""
    ft = font(name, 220); x0, y0, x1, y1 = ft.getbbox(s); t = Image.new("L", (x1 - x0, y1 - y0)); ImageDraw.Draw(t).text((-x0, -y0), s, fill=255, font=ft)
    t = t.resize((max(1, int(w)), max(1, int(h))), Image.LANCZOS)
    if slant: more = int(abs(slant) * h); t = t.transform((t.width + more, t.height), Image.AFFINE, (1, slant, -more if slant > 0 else 0, 0, 1, 0), Image.BICUBIC)
    return t.rotate(turn, expand=True, resample=Image.BICUBIC) if turn else t
def natural(s, name): x0, y0, x1, y1 = font(name, 220).getbbox(s); return (x1 - x0) / (y1 - y0)
def paste(t, at, c): img.paste(c, (int(at[0] - t.width / 2), int(at[1] - t.height / 2)), t)
def text(f, s, at, height, c, name="ariblk.ttf", squeeze=1.0, turn=0, slant=0.0): h = height * K; paste(stamp(s, name, h * natural(s, name) * squeeze, h, turn, slant), f(*at), c)
def box(f, at, w, h, fill): x, y = f(*at); a, b = w * K / 2, h * K / 2; d.rectangle((x - a, y - b, x + a, y + b), fill=fill)

def spline(pts, n=14):
    p = [pts[0]] + list(pts) + [pts[-1]]; out = []
    for i in range(1, len(p) - 2):
        for k in range(n):
            t = k / n; a, b, c, e = p[i - 1:i + 3]
            out.append(tuple(.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3) for j in (0, 1)))
    return out + [pts[-1]]
def crescent(f):
    """The yellow sickle in front of the figures: round towards the nose, its lower end drawn out long to the back. Unit: 1 = its height."""
    outer = spline([(.46, 1.0), (.20, .86), (.03, .62), (.0, .42), (.10, .24), (.36, .10), (.80, .02), (1.30, -.03)])
    inner = spline([(1.30, -.03), (.92, .10), (.66, .27), (.50, .50), (.45, .74), (.46, 1.0)])
    d.polygon([f(*p) for p in outer + inner[1:]], fill=YELLOW)
FIVE = "georgiab.ttf"
def figures(f, unit, spots, slant=.14, turn=0, how=None):
    """The three fives, each with its light blue shadow down to the right. Spots: middle and height, in the units of the sickle."""
    for x, y, h in spots:
        H = h * unit * K; t = stamp("5", FIVE, H * .84, H, turn, slant); t = t.transpose(how) if how is not None else t; cx, cy = f(x, y); s = H * .075
        dx, dy = {None: (s, s * .8), Image.TRANSVERSE: (-s * .8, -s)}.get(how, (s, s * .8))
        for k in (1, .66, .33): paste(t, (cx + dx * k, cy + dy * k), CYAN)
        paste(t, (cx, cy), YELLOW)

def pirelli(f, at, w, c=YELLOW, turn=None):
    """The long P that reaches over the other letters."""
    h = w * .215; tile = Image.new("L", (int(w * K), int(h * K))); q = ImageDraw.Draw(tile); a, b = tile.size
    q.rounded_rectangle((0, 0, a, b * .34), radius=b * .16, fill=255); q.rectangle((0, 0, a * .06, b), fill=255); q.rectangle((a * .02, 0, a * .115, b), fill=255); q.rectangle((a * .115, b * .11, a * .93, b * .20), fill=0); q.rounded_rectangle((a * .12, b * .34, a * .21, b * .56), radius=b * .08, fill=255)
    t = stamp("IRELLI", "ariblk.ttf", a * .74, b * .52); tile.paste(255, (int(a * .23), int(b * .46)), t); tile = tile.transpose(turn) if turn is not None else tile; paste(tile, f(*at), c)
def subaru(f, at, h, c=YELLOW, squeeze=1.35): text(f, "SUBARU", at, h, c, "arialbd.ttf", squeeze)

def side(f, sign):
    """sign: 1 on the left, where the front is on the left of the picture; -1 on the right."""
    # Start number panel on the door, tilted like the photo: event strip on top, blue edge at the back
    cz, x = 1.03, (lambda dz: 1.03 + dz)
    d.polygon([f(*p) for p in ((.80, .815), (1.255, .815), (1.255, .275), (.80, .275))], fill=WHITE)
    for k in range(30):                                                                              # edge that fades into the blue
        a = k / 30; c = tuple(int(u + (v - u) * a) for u, v in zip(CYAN, BLUE)); z0 = 1.255 + .055 * a; d.polygon([f(z0, .815), f(z0 + .003, .815), f(z0 + .003, .275), f(z0, .275)], fill=c)
    left = lambda dz: cz + sign * dz                                                                 # to the right on the picture
    box(f, (left(-.178), .775), .095, .080, GOLD); text(f, "A", (left(-.178), .775), .050, BLACK, "arial.ttf")
    box(f, (left(.185), .800), .072, .024, (20, 110, 70)); box(f, (left(.200), .800), .040, .024, RED)
    text(f, "ap", (left(-.055), .770), .042, RED, "ariblk.ttf", 1.0, 0, .2); text(f, "AIR", (left(.045), .783), .017, (70, 70, 74), "arial.ttf"); text(f, "PORTUGAL", (left(.080), .758), .017, (70, 70, 74), "arial.ttf")
    text(f, "3", (cz, .530), .300, BLACK, "arialbd.ttf", .84)
    d.polygon([f(.80, .325), f(1.255, .325), f(1.255, .275), f(.80, .275)], fill=(60, 60, 66)); text(f, "SG", (left(-.170), .300), .036, WHITE, "ariblk.ttf", 1.0, 0, .2)
    # Sickle and figures, from the door to the shoulder over the rear wheel
    g = lambda u, v: f(1.385 + u * .44, .290 + v * .44)
    crescent(g)
    figures(g, .44, [(.86, .73, .78), (1.35, .92, .55), (1.73, 1.01, .41)], .12)
    # Front wing
    pirelli(f, (.395, .722), .155); text(f, "Beta", (.395 + sign * .022, .600), .036, YELLOW, "ariblk.ttf", .95); x, y = f(.395 - sign * .060, .600); d.rectangle((x - .018 * K, y - .020 * K, x + .018 * K, y + .020 * K), fill=YELLOW); d.ellipse((x - .010 * K, y - .014 * K, x + .010 * K, y + .006 * K), fill=BLUE)
    text(f, "NGK", (.410, .545), .032, YELLOW, "ariblk.ttf", 1.15); text(f, "SPARK PLUGS", (.410, .518), .011, YELLOW, "arialbd.ttf", 1.0)
    pirelli(f, (-.560, .462), .175)
side(LEFT, 1); side(RIGHT, -1)

# --- From above ---
# This part of the texture lies mirrored on the car (seen from above, z to the right and x up), so lettering is turned over.
AHEAD, BEHIND = Image.TRANSVERSE, Image.TRANSPOSE
def words(s, at, height, c, how, name="ariblk.ttf", squeeze=1.0, slant=0.0): h = height * K; paste(stamp(s, name, h * natural(s, name) * squeeze, h, 0, slant).transpose(how), TOP(*at), c)
# Bonnet, read by whoever stands in front of the car: his left is the car's right
b = lambda u, v: TOP(-.625 + v * .275, .320 - u * .29)
crescent(b); figures(b, .28, [(.92, .80, .62), (1.40, .85, .54), (1.82, .88, .46)], .12, 0, AHEAD)
words("SUBARU", (-.588, -.110), .046, YELLOW, AHEAD, "arialbd.ttf", 1.35)
d.polygon([TOP(z, x) for z, x in ((-.215, .165), (-.215, -.165), (-.150, -.165), (-.150, .165))], fill=WHITE); words("3", (-.183, .010), .040, BLACK, AHEAD, "arialbd.ttf"); words("ap", (-.183, .105), .030, RED, AHEAD); words("RALLYE DE PORTUGAL", (-.183, -.090), .012, (90, 90, 96), AHEAD, "arial.ttf", .95)
# Roof panel, read from behind
d.polygon([TOP(z, x) for z, x in ((1.62, -.25), (1.62, .25), (2.02, .25), (2.02, -.25))], fill=WHITE); d.polygon([TOP(z, x) for z, x in ((2.02, -.25), (2.02, .25), (2.05, .25), (2.05, -.25))], fill=CYAN)
words("3", (1.83, 0), .210, BLACK, BEHIND, "arialbd.ttf", .84); words("ap", (1.665, -.09), .036, RED, BEHIND); words("PORTUGAL", (1.665, .05), .018, (90, 90, 96), BEHIND, "arial.ttf"); words("SG", (1.985, -.18), .034, BLACK, BEHIND)

# --- Front and rear ---
for x in (-.62, .62): pirelli(FRONT, (x, .464), .19)
for x in (-.505, .505): text(FRONT, "STi", (x, .312), .062, WHITE, "ariblk.ttf", 1.15, 0, .35)
x, y = FRONT(.33, .165); d.polygon([(x - .012 * K, y - .02 * K), (x + .012 * K, y - .02 * K), (x, y + .02 * K)], fill=YELLOW)
q = lambda u, v: REAR(-.250 + u * .275, .655 + v * .225); crescent(q); figures(q, .24, [(.86, .74, .70), (1.26, .92, .52), (1.58, 1.02, .41)], .12)
subaru(REAR, (.115, .628), .034)
for x in (-.450, .455): pirelli(REAR, (x, .385), .26)
x, y = REAR(-.52, .315); d.polygon([(x - .014 * K, y), (x + .014 * K, y), (x, y + .035 * K)], fill=YELLOW)

# --- Lettering cells, the same rectangles as in build_impreza.py ---
def cell(x, y, w, h, fill): d.rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), fill=fill)
def write(s, x, y, w, h, c, name="ariblk.ttf", slant=0.0): paste(stamp(s, name, w * SS, h * SS, 0, slant), (x * SS, y * SS), c)
cell(676, 0, 340, 44, (12, 16, 34)); write("SUBARU", 846, 22, 150, 25, (212, 216, 226), "arialbd.ttf"); write("555", 716, 22, 30, 17, (160, 168, 190), FIVE)
cell(676, 48, 340, 40, (12, 16, 34)); write("SUBARU", 846, 68, 150, 24, (212, 216, 226), "arialbd.ttf")
cell(676, 92, 120, 28, WHITE); write("R19 WRC", 736, 106, 100, 18, BLACK, "arialbd.ttf")
cell(676, 124, 160, 38, GOLD); write("R19 WRC", 756, 143, 134, 25, BLACK, "arialbd.ttf")
cell(676, 168, 150, 110, GLASS); d.ellipse((734 * SS, 172 * SS, 768 * SS, 196 * SS), fill=WHITE); write("66", 751, 184, 16, 11, BLACK, "arialbd.ttf")
write("McRae", 751, 212, 74, 21, WHITE, "arialbd.ttf"); write("Grist", 751, 238, 56, 21, WHITE, "arialbd.ttf")
fx, fy, fw, fh = 733, 254, 36, 20; d.rectangle((fx * SS, fy * SS, (fx + fw) * SS, (fy + fh) * SS), fill=(24, 40, 120))   # the flag of both
for c, t in ((WHITE, 4), (RED, 2)):
    for a, e in (((fx, fy), (fx + fw, fy + fh)), ((fx, fy + fh), (fx + fw, fy))): d.line([a[0] * SS, a[1] * SS, e[0] * SS, e[1] * SS], fill=c, width=t * SS)
for c, t in ((WHITE, 7), (RED, 4)): d.rectangle(((fx + fw / 2 - t / 2) * SS, fy * SS, (fx + fw / 2 + t / 2) * SS, (fy + fh) * SS), fill=c); d.rectangle((fx * SS, (fy + fh / 2 - t / 2) * SS, (fx + fw) * SS, (fy + fh / 2 + t / 2) * SS), fill=c)
cell(830, 168, 190, 34, (18, 20, 26)); write("SUBARU", 925, 185, 150, 22, (206, 210, 218), "arialbd.ttf")
cell(830, 206, 100, 100, BLUE)
for k, (s, f, w) in enumerate((("Hella", "arialbi.ttf", 34), ("KENWOOD", "arial.ttf", 54), ("sparco", "ariblk.ttf", 48), ("STANDOX", "ariblk.ttf", 56), ("IHI TURBO", "arialbi.ttf", 58), ("BILSTEIN", "ariblk.ttf", 58))): write(s, 880, 217 + k * 15.5, w, 10, WHITE, f)

img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT)
