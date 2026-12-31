"""Draws the paint of the Alfa Romeo GTA 1300 Junior as one texture: plain Alfa red with a white line along each side, the white cloverleaf on the front
wings and the white snake of Milan on the bonnet, without numbers or sponsors, as the player asked.  Needs Pillow:  python tools/paint_gta.py
The line comes from photos of Autodelta's chassis AR 775403, laid flat (reference/gta/tests/curves.py), and starts at the door as on the player's pictures.
Snake, cloverleaf and lettering were traced on a real red Group 2 car: gta_emblems.py.
Everything is placed in metres on the car (z back from the front axle, y up in the measuring frame of gta_shape.py, x to the right) and laid out
like livery_uv() in build_gta.py.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont
import gta_emblems as E
import gta_shape as K

PX, SIZE, SS, X0, TOPY, W, HALF = 400, 2048, 2, .70, 1.22, 1620, .86
WHITE, PAINT, LINE, RED, SILVER = (236, 236, 230), (172, 14, 20), (112, 8, 13), (208, 34, 34), (188, 190, 194)      # LINE: seams of the riveted wings
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_gta.png")
img = Image.new("RGB", (SIZE * SS, SIZE * SS), PAINT); d = ImageDraw.Draw(img); U = PX * SS

LEFT = lambda z, y: ((z + X0) * U, (TOPY - y) * U)
RIGHT = lambda z, y: (W * SS - (z + X0) * U, 432 * SS + (TOPY - y) * U)
TOP = lambda z, x: ((z + X0) * U, 864 * SS + (x + HALF) * U)
FRONT = lambda x, y: ((HALF - x) * U, 1556 * SS + (.71 - y) * U)
REAR = lambda x, y: (700 * SS + (x + HALF) * U, 1556 * SS + (.71 - y) * U)

def poly(f, c, pts): d.polygon([f(*p) for p in pts], fill=c)
def emblem(f, lines): [poly(f, PAINT if hole else WHITE, pts) for hole, pts in lines]
def dots(f, pts, gap=.077):
    """Rivets along a line."""
    left = 0.0
    for a, b in zip(pts, pts[1:]):
        L = math.dist(a, b); t = left
        while t < L: x, y = f(*(u + (v - u) * t / L for u, v in zip(a, b))); r = .0045 * U; d.ellipse((x - r, y - r, x + r, y + r), fill=LINE); d.ellipse((x - r * .5, y - r * .7, x + r * .5, y + r * .3), fill=(204, 74, 74)); t += gap
        left = t - L
def crack(f, pts): d.line([f(*p) for p in pts], fill=LINE, width=max(2, int(.0022 * U)), joint="curve")

STRIPE = [(.600, .6485), (1.000, .6485), (1.700, .6470), (2.000, .6430), (2.350, .6330), (2.600, .6150), (2.900, .5830), (3.196, .5440)]
def side(f):
    poly(f, WHITE, [(z, y + .0175) for z, y in STRIPE] + [(z, y - .0175) for z, y in STRIPE[::-1]])
    r = [(z, K.RIVETS(z)) for z in (-.55, -.42, -.30, -.14, 0, .15, .30, .45, .575)]; crack(f, r); dots(f, r); e = [(.575, .70), (.572, .60), (.574, .50), (.582, .40), (.596, .30), (.606, .19)]; crack(f, e); dots(f, e)
    r = [(z, K.RIVETS(z)) for z in (1.735, 2.0, 2.35, 2.6, 2.9, 3.1, 3.18)]; crack(f, r); dots(f, r); dots(f, [(1.737, .66), (1.738, .50), (1.735, .35), (1.728, .19)])
    emblem(f, E.CLOVER)
side(LEFT); side(RIGHT)

# --- From above. This part lies mirrored on the car (z to the right, x down) ---
emblem(TOP, E.SNAKE); emblem(TOP, E.JUNIOR)

# --- Front and rear ---
for s in (-1, 1):
    x, y = FRONT(s * .245, .307); q = .034 * U; w = .0045 * U; [d.line(l, fill=LINE, width=int(w * 2)) for l in ((x - q, y, x + q, y), (x, y - q * .8, x, y + q * .8))]   # the crosses pressed into the sheet
    crack(FRONT, [(s * .56, .440), (s * .50, .385), (s * .440, .345), (s * .415, .290), (s * .345, .186)]); dots(FRONT, [(s * .60, .445), (s * .545, .405), (s * .470, .365), (s * .430, .300), (s * .360, .190)], .052)
dots(FRONT, [(-.27, .418), (.28, .418)], .09); dots(FRONT, [(-.27, .322), (.28, .322)], .09); [dots(REAR, [(s * x, y) for x, y in ((.612, .57), (.594, .47), (.560, .39), (.530, .30), (.508, .25))], .055) for s in (-1, 1)]; [crack(REAR, [(s * x, y) for x, y, _ in K.CORNER[2:]]) for s in (-1, 1)]; dots(REAR, [(-.42, .366), (.43, .366)], .05); crack(REAR, [(-.44, .358), (.44, .358)])

# --- Cells: see build_gta.py ---
def fill(x, y, w, h, c): d.rectangle((x * SS, y * SS, (x + w) * SS - 1, (y + h) * SS - 1), fill=c)
def lamp(x, y, n, ribs, cross):
    fill(x, y, n, n, (140, 146, 152)); c = (x + n / 2) * SS, (y + n / 2) * SS
    for i in range(40): r = n / 2 * (1 - i / 40) * SS; v = int(150 + 92 * (i / 40) ** .7); d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=(v, v, min(255, v + 4)))
    for k in range(0, n, ribs): d.line(((x + k) * SS, y * SS, (x + k) * SS, (y + n) * SS), fill=(150, 156, 162), width=SS)
    if cross: d.line((x * SS, c[1], (x + n) * SS, c[1]), fill=(120, 126, 132), width=2 * SS); r = n * .16 * SS; d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=(204, 208, 210), outline=(110, 116, 122), width=2 * SS)
    else: r = n * .10 * SS; d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=(250, 250, 250), outline=(150, 156, 160), width=SS)
lamp(1640, 0, 200, 8, False); lamp(1844, 0, 200, 14, True)
def wires(x, y, w, h, step):
    fill(x, y, w, h, (16, 16, 18))
    for k in range(0, w, step): d.line(((x + k) * SS, y * SS, (x + k) * SS, (y + h) * SS - 1), fill=(112, 114, 118), width=SS)
    for k in range(0, h, step): d.line((x * SS, (y + k) * SS, (x + w) * SS - 1, (y + k) * SS), fill=(132, 134, 138), width=SS)
wires(1640, 204, 400, 64, 5); wires(1888, 406, 156, 44, 6)
for u in (.055, .925): fill(int(1640 + 400 * u), 204, 10, 64, (16, 16, 18))
gx = lambda x: 1640 + 400 * (.5 - x / 1.18)                                                                 # the bright frame of the grille, and the dark sheets beside the lamps
for s in (1, -1): a, b = sorted((gx(s * .575), gx(s * .325))); fill(int(a), 204, int(b - a), 64, (20, 20, 22))
for s in (1, -1): x = gx(s * .322); fill(int(x) - 1, 204, 3, 64, SILVER)
fill(int(gx(.322)), 204, int(gx(-.322) - gx(.322)), 3, SILVER); fill(int(gx(.322)), 262, int(gx(-.322) - gx(.322)), 6, SILVER)
x, y, w, h = 1640, 272, 180, 256; fill(x, y, w, h, SILVER); sx, sy = lambda v: (x + w * (.5 - v / .176)) * SS, lambda v: (y + h * (1 - (v - .3825) / .240)) * SS   # the shield: chrome rim, bars, badge
edge = [(.066, .606), (.0725, .592), (.070, .572), (.059, .528), (.042, .474), (.024, .430), (.010, .408)]; d.polygon([(sx(a), sy(b)) for a, b in edge] + [(sx(-a), sy(b)) for a, b in edge[::-1]], fill=(20, 20, 22))
for v, a in ((.585, .072), (.562, .068), (.538, .062), (.514, .055), (.490, .047), (.466, .040), (.440, .029)): d.rectangle((sx(a), sy(v + .0042), sx(-a), sy(v - .0042)), fill=(214, 216, 220)); d.rectangle((sx(a), sy(v - .0020), sx(-a), sy(v - .0042)), fill=(128, 130, 136))
c = sx(0), sy(.588); [d.ellipse((c[0] - r * SS, c[1] - r * SS, c[0] + r * SS, c[1] + r * SS), fill=q) for r, q in ((27, SILVER), (24, (30, 60, 130)), (15, (238, 238, 234)))]; d.rectangle((c[0] - 9 * SS, c[1] - 12 * SS, c[0] - 5 * SS, c[1] + 12 * SS), fill=RED); d.rectangle((c[0] - 14 * SS, c[1] - 2 * SS, c[0], c[1] + 2 * SS), fill=RED); d.line([(c[0] + 7 * SS, c[1] - 11 * SS), (c[0] + 4 * SS, c[1] - 4 * SS), (c[0] + 9 * SS, c[1] + 2 * SS), (c[0] + 5 * SS, c[1] + 11 * SS)], fill=(20, 120, 60), width=4 * SS, joint="curve")
x, y, w, h = 1824, 272, 220, 130; fill(x, y, w, h, (150, 16, 20)); fill(x, y, w, 58, (214, 112, 20)); d.line((x * SS, (y + 58) * SS, (x + w) * SS, (y + 58) * SS), fill=(80, 20, 14), width=2 * SS)                       # tail lamp from its inner end: amber over red, with the square reflector
for k in range(0, w, 7): d.line(((x + k) * SS, y * SS, (x + k) * SS, (y + 57) * SS), fill=(192, 94, 16), width=1); d.line(((x + k) * SS, (y + 60) * SS, (x + k) * SS, (y + h) * SS), fill=(128, 12, 16), width=1)
d.rounded_rectangle(((x + 22) * SS, (y + 36) * SS, (x + 96) * SS, (y + 84) * SS), radius=5 * SS, fill=(206, 34, 30), outline=(200, 160, 150), width=2 * SS)
x, y, w, h = 1824, 406, 60, 122; fill(x, y, w, h, (186, 190, 192)); fill(x, y + 66, w, 56, (206, 206, 200)); [d.line((x * SS, (y + k) * SS, (x + w) * SS, (y + k) * SS), fill=(150, 155, 158), width=SS) for k in range(0, h, 6)]
x, y, w, h = 1888, 454, 156, 74; fill(x, y, w, h, PAINT); [fill(x + k, y + 8, 3, h - 16, (30, 30, 32)) for k in range(3, w - 2, 6)]
img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT)
