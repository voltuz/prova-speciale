"""Draws the livery of the Alfa Romeo GTA 1300 Junior as one texture: Autodelta's chassis AR 775403, registered MI H87925, with start number 71 as
Enrico Pinto and Jacques Santonacci drove it in the 1969 Tour de Corse.  Needs Pillow:  python tools/paint_gta.py
Stripe, plates and lettering come from photos of the car itself, laid flat (reference/gta/tests/curves.py); the snake was traced on the bonnet of a
sister car; numbers, sponsors and the red front arches come from the scale model of the Corsican car (reference/gta/photos/model71.jpg), which shows
it from the left and above. Its right side and tail are estimates after that.
Everything is placed in metres on the car (z back from the front axle, y up in the measuring frame of gta_shape.py, x to the right) and laid out
like livery_uv() in build_gta.py.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont
import gta_shape as K

PX, SIZE, SS, X0, TOPY, W, HALF = 400, 2048, 2, .70, 1.22, 1620, .86
WHITE, GREEN, RED, BLACK, YELLOW, BLUE, ORANGE, SILVER = (241, 241, 236), (0, 122, 66), (208, 34, 34), (18, 18, 22), (248, 208, 40), (34, 78, 160), (196, 66, 34), (188, 190, 194)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_gta.png")
img = Image.new("RGB", (SIZE * SS, SIZE * SS), WHITE); d = ImageDraw.Draw(img); U = PX * SS

LEFT = lambda z, y: ((z + X0) * U, (TOPY - y) * U)
RIGHT = lambda z, y: (W * SS - (z + X0) * U, 432 * SS + (TOPY - y) * U)
TOP = lambda z, x: ((z + X0) * U, 864 * SS + (x + HALF) * U)
FRONT = lambda x, y: ((HALF - x) * U, 1556 * SS + (.71 - y) * U)
REAR = lambda x, y: (700 * SS + (x + HALF) * U, 1556 * SS + (.71 - y) * U)

FONTS = {}
def font(name, px):
    if (name, px) not in FONTS: FONTS[(name, px)] = ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name), int(px))
    return FONTS[(name, px)]
def poly(f, c, pts): d.polygon([f(*p) for p in pts], fill=c)
def stamp(s, name, w, h, how=None):
    ft = font(name, 220); x0, y0, x1, y1 = ft.getbbox(s); t = Image.new("L", (x1 - x0, y1 - y0)); ImageDraw.Draw(t).text((-x0, -y0), s, fill=255, font=ft); t = t.resize((max(1, int(w)), max(1, int(h))), Image.LANCZOS); return t.transpose(how) if how is not None else t
def wide(s, name, h): x0, y0, x1, y1 = font(name, 220).getbbox(s); return h * (x1 - x0) / (y1 - y0)
def text(f, s, at, height, c, name="ariblk.ttf", width=None, how=None):
    """Centred on a point. width in metres, or as the font has it."""
    h = height * U; t = stamp(s, name, width * U if width else wide(s, name, h), h, how); x, y = f(*at); img.paste(c, (int(x - t.width / 2), int(y - t.height / 2)), t)
def box(f, at, w, h, fill, edge=None, r=0, line=.004): x, y = f(*at); a, b = w * U / 2, h * U / 2; d.rounded_rectangle((x - a, y - b, x + a, y + b), radius=int(r * U), fill=fill, outline=edge, width=max(2, int(line * U)) if edge else 0)
def put(im, f, at, how=None): im = im.transpose(how) if how is not None else im; x, y = f(*at); img.paste(im, (int(x - im.width / 2), int(y - im.height / 2)), im if im.mode == "RGBA" else None)
def sheet(w, h, c=(0, 0, 0, 0)): im = Image.new("RGBA", (int(w * U), int(h * U)), c); return im, ImageDraw.Draw(im), im.width, im.height
def write(im, s, name, cx, cy, w, h, c): t = stamp(s, name, w * im.width, h * im.height); im.paste(c + (255,), (int(cx * im.width - t.width / 2), int(cy * im.height - t.height / 2)), t)

def pecten(r):
    """The oil maker's shell on its red square, r metres in radius."""
    k = 2; R = r * U * k; im = Image.new("RGBA", (int(R * 2.3), int(R * 2.3)), RED + (255,)); g = ImageDraw.Draw(im); c, b = R * 1.15, R * 1.85
    fan = [(c + R * .92 * math.cos(a), R * 1.12 - R * .88 * math.sin(a)) for a in (math.radians(-28 + 236 * i / 60) for i in range(61))]; g.polygon(fan + [(c - R * .38, b), (c + R * .38, b)], fill=YELLOW + (255,))
    for i in range(-3, 4): a = math.radians(90 - i * 27); g.line([(c + i * R * .05, b - R * .08), (c + R * .74 * math.cos(a), R * 1.12 - R * .70 * math.sin(a))], fill=RED + (255,), width=int(R * .055))
    return im.resize((im.width // k, im.height // k), Image.LANCZOS)
def chequers(g, x, y, w, h, n, m, a=BLACK, b=(250, 250, 250)):
    for i in range(n):
        for j in range(m): g.rectangle((x + w * i / n, y + h * j / m, x + w * (i + 1) / n, y + h * (j + 1) / m), fill=(a if (i + j) % 2 else b) + (255,))
def number(w=.375, h=.350):
    im, g, a, b = sheet(w, h, (247, 247, 244, 255)); g.rectangle((0, 0, a - 1, b - 1), outline=(120, 160, 200, 255), width=int(.004 * U)); g.rectangle((.011 * U, .011 * U, a - .011 * U, b - .011 * U), outline=(120, 160, 200, 255), width=int(.004 * U))
    write(im, "71", "framd.ttf" if os.path.exists(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", "framd.ttf")) else "arialbd.ttf", .50, .50, .66, .70, BLACK); return im
def cibie(): im, g, a, b = sheet(.260, .062, YELLOW + (255,)); write(im, "CIBIÉ", "ariblk.ttf", .40, .50, .62, .62, BLACK); g.ellipse((a * .77, b * .14, a * .95, b * .86), fill=BLACK + (255,)); g.ellipse((a * .80, b * .24, a * .92, b * .76), fill=YELLOW + (255,)); g.polygon([(a * .84, b * .30), (a * .90, b * .50), (a * .84, b * .70)], fill=BLACK + (255,)); return im
def ferodo(left): im, g, a, b = sheet(.265, .075); write(im, "FERODO", "ariblk.ttf", .32 if left else .68, .60, .60, .40, RED); x = a * (.68 if left else .02); chequers(g, x, b * .10, a * .29, b * .72, 6, 5); g.rectangle((x, b * .10, x + a * .012, b), fill=BLACK + (255,)); return im
def flag(): im, g, a, b = sheet(.185, .125, RED + (255,)); chequers(g, a * .40, b * .12, a * .52, b * .42, 6, 4); g.rectangle((a * .06, b * .62, a * .94, b * .92), fill=BLACK + (255,)); write(im, "MARCHAL", "ariblk.ttf", .50, .77, .78, .18, (250, 250, 250)); write(im, "GP", "ariblk.ttf", .21, .33, .24, .34, BLACK); return im
def rally():
    """The plate of the Tour de Corse."""
    im, g, a, b = sheet(.330, .215); g.pieslice((a * .22, 0, a * .78, b * 1.05), 180, 360, fill=(250, 250, 247, 255), outline=RED + (255,), width=int(.006 * U)); write(im, "71", "arialbd.ttf", .50, .30, .17, .24, BLACK)
    g.rectangle((0, b * .50, a - 1, b - 1), fill=(250, 250, 247, 255), outline=RED + (255,), width=int(.006 * U)); write(im, "TOUR DE CORSE", "ariblk.ttf", .50, .68, .90, .19, RED); write(im, "8 - 9 NOVEMBRE 1969", "arialbd.ttf", .50, .88, .78, .10, BLACK); return im
def delta(): im, g, a, b = sheet(.080, .058); g.polygon([(a * .5, 0), (a - 1, b - 1), (0, b - 1)], fill=(120, 176, 220, 255)); g.polygon([(a * .5, b * .20), (a * .83, b * .90), (a * .17, b * .90)], fill=(28, 46, 110, 255)); return im
def snake():
    """The snake of Milan as Autodelta wore it on the bonnet. Traced in pixels of the flattened photo, 900 to the metre: tail to the front, head to the windscreen."""
    body = [(440, 835), (446, 808), (462, 790), (484, 782), (508, 786), (526, 802), (538, 845), (552, 884), (562, 893), (572, 885), (575, 830), (584, 778), (604, 752), (640, 734), (676, 731), (706, 742), (723, 770), (722, 850), (731, 850), (738, 765), (754, 716), (790, 686), (850, 674), (900, 684), (930, 712), (937, 745), (930, 780), (920, 792), (917, 875), (926, 876), (938, 795), (948, 690),
            (958, 690), (972, 738), (994, 700), (1022, 694), (1030, 712), (974, 788), (984, 792), (1046, 710), (1050, 720), (1049, 760), (1095, 757), (1095, 770), (1066, 775), (1066, 797), (1093, 796), (1093, 811), (1066, 814), (1066, 838), (1092, 836), (1092, 850), (1066, 853), (1066, 874), (1090, 873), (1090, 887), (1040, 890), (1024, 936), (990, 976), (945, 994), (900, 998), (864, 978), (844, 930), (841, 860), (832, 838), (820, 845),
            (814, 896), (792, 946), (752, 975), (700, 983), (656, 966), (635, 922), (638, 835), (633, 820), (628, 830), (622, 896), (606, 928), (580, 948), (552, 952), (522, 932), (502, 884), (488, 830), (474, 822), (452, 832)]
    at = lambda p: TOP(-1.656 + (p[0] / 900 + .906) * .93, -1.339 + (2.089 - p[1] / 900) * .93);   # the photo was laid flat 6 cm below the bonnet
    d.polygon([at(p) for p in body], fill=GREEN); a, b = at((984, 640)), at((1056, 684)); d.ellipse((min(a[0], b[0]), min(a[1], b[1]), max(a[0], b[0]), max(a[1], b[1])), fill=GREEN)
    for l in ([(956, 633), (950, 680), (1000, 688)], [(1030, 690), (1080, 700), (1104, 660)]): d.line([at(p) for p in l], fill=GREEN, width=int(.014 * U), joint="curve")
    a, b = at((976, 838)), at((1008, 872)); d.ellipse((min(a[0], b[0]), min(a[1], b[1]), max(a[0], b[0]), max(a[1], b[1])), fill=WHITE)
def dots(f, pts, gap=.077):
    """Rivets along a line."""
    left = 0.0
    for a, b in zip(pts, pts[1:]):
        L = math.dist(a, b); t = left
        while t < L: x, y = f(*(u + (v - u) * t / L for u, v in zip(a, b))); r = .0045 * U; d.ellipse((x - r, y - r, x + r, y + r), fill=(150, 152, 156)); d.ellipse((x - r * .5, y - r * .7, x + r * .5, y + r * .3), fill=(214, 215, 217)); t += gap
        left = t - L
def crack(f, pts): d.line([f(*p) for p in pts], fill=(196, 196, 192), width=max(2, int(.0022 * U)), joint="curve")

STRIPE = [(.560, .6485), (1.000, .6485), (1.700, .6470), (2.000, .6430), (2.350, .6330), (2.600, .6150), (2.900, .5830), (3.196, .5440)]
def side(f, left):
    poly(f, GREEN, [(z, y + .0175) for z, y in STRIPE] + [(z, y - .0175) for z, y in STRIPE[::-1]])
    arch = K.FRONT_ARCH; out = []                                                                          # the front arches, which had just been widened and were still in primer red
    for i, (z, y) in enumerate(arch): a, b = arch[max(i - 1, 0)], arch[min(i + 1, len(arch) - 1)]; dx, dy = b[0] - a[0], b[1] - a[1]; l = math.hypot(dx, dy); w = .062 * (1 - .35 * abs(i / (len(arch) - 1) * 2 - 1) ** 3); out.append((z + dy / l * -w * -1, y - dx / l * w))
    poly(f, ORANGE, arch + out[::-1])
    r = [(z, K.RIVETS(z)) for z in (-.55, -.42, -.30, -.14, 0, .15, .30, .45, .575)]; crack(f, r); dots(f, r); e = [(.575, .70), (.572, .60), (.574, .50), (.582, .40), (.596, .30), (.606, .19)]; crack(f, e); dots(f, e)
    r = [(z, K.RIVETS(z)) for z in (1.735, 2.0, 2.35, 2.6, 2.9, 3.1, 3.18)]; crack(f, r); dots(f, r); dots(f, [(1.737, .66), (1.738, .50), (1.735, .35), (1.728, .19)])
    put(number(), f, (1.130, .512)); x, y = f(.795, .455); q = .043 * U; d.ellipse((x - q, y - q, x + q, y + q), fill=RED); text(f, "5", (.795, .455), .052, WHITE, "arialbd.ttf")
    put(cibie(), f, (-.285, .652)); put(ferodo(left), f, (.105, .652)); put(pecten(.055), f, (.400, .665)); put(flag(), f, (1.930, .738)); im, g, a, b = sheet(.125, .072, BLUE + (255,)); g.ellipse((a * .45, 0, a - 1, b - 1), fill=YELLOW + (255,)); g.arc((a * .55, b * .2, a * .9, b * .8), 40, 320, fill=BLACK + (255,), width=int(.005 * U)); put(im, f, (2.480, .716))
side(LEFT, True); side(RIGHT, False)

# --- From above. This part lies mirrored on the car (z to the right, x down), so lettering is turned over ---
AHEAD, BEHIND = Image.TRANSVERSE, Image.TRANSPOSE              # to be read by someone standing in front of the car, and behind it
snake(); put(rally(), TOP, (-.270, .245), AHEAD); put(rally(), TOP, (3.060, .230), BEHIND); put(delta(), TOP, (-.542, .0), AHEAD)
t = "GTA 1300 Junior"; text(TOP, t, (3.190, -.190), .034, GREEN, "segoesc.ttf" if os.path.exists(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", "segoesc.ttf")) else "ariali.ttf", .330, BEHIND)

# --- Front and rear ---
def plate(f, at, w, h, rows): box(f, at, w, h, (20, 20, 24), (170, 170, 172), .006, .003); n = len(rows); [text(f, s, (at[0], at[1] + h * (.5 - (i + .5) / n)), h / n * .66, (238, 238, 234), "arialbd.ttf", w * k) for i, (s, k) in enumerate(rows)]
plate(FRONT, (0, .262), .255, .054, [("H87925 MI", .86)]); plate(REAR, (0, .478), .272, .198, [("MI H8", .82), ("7925", .84)])
for s in (-1, 1):
    x, y = FRONT(s * .245, .307); q = .034 * U; w = .0045 * U; [d.line(l, fill=(214, 214, 209), width=int(w * 2)) for l in ((x - q, y, x + q, y), (x, y - q * .8, x, y + q * .8))]   # the crosses pressed into the sheet
    crack(FRONT, [(s * .56, .440), (s * .50, .385), (s * .440, .345), (s * .415, .290), (s * .345, .186)]); dots(FRONT, [(s * .60, .445), (s * .545, .405), (s * .470, .365), (s * .430, .300), (s * .360, .190)], .052)
dots(FRONT, [(-.27, .418), (.28, .418)], .09); dots(FRONT, [(-.27, .322), (.28, .322)], .09); [dots(REAR, [(s * x, y) for x, y in ((.612, .57), (.594, .47), (.560, .39), (.530, .30), (.508, .25))], .055) for s in (-1, 1)]; [crack(REAR, [(s * x, y) for x, y, _ in K.CORNER[2:]]) for s in (-1, 1)]; dots(REAR, [(-.42, .366), (.43, .366)], .05); crack(REAR, [(-.44, .358), (.44, .358)])
x, y = REAR(.235, .500); d.polygon([(x, y - .055 * U), (x + .062 * U, y + .045 * U), (x - .062 * U, y + .045 * U)], fill=(246, 242, 206))                                          # the cloverleaf on its triangle
for a in (45, 135, 225, 315): q = .0165 * U; cx, cy = x + math.cos(math.radians(a)) * .016 * U, y + .008 * U + math.sin(math.radians(a)) * .016 * U; d.ellipse((cx - q, cy - q, cx + q, cy + q), fill=(0, 86, 48))
d.line((x, y + .01 * U, x - .032 * U, y + .042 * U), fill=(0, 86, 48), width=int(.005 * U))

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
x, y, w, h = 1888, 454, 156, 74; fill(x, y, w, h, WHITE); [fill(x + k, y + 8, 3, h - 16, (30, 30, 32)) for k in range(3, w - 2, 6)]
img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT)
