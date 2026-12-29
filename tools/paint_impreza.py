"""Draws the livery of the Impreza WRC98 as one texture: car number 3, McRae and Grist, winners of Rally Portugal 1998 (R19 WRC).
Needs Pillow:  python tools/paint_impreza.py
Everything is placed in metres on the car (z back from the front axle, y up, x to the right) and laid out like livery_uv()
in build_impreza.py. The places and outlines were measured on photos in reference/impreza/photos, through the same cameras as the body;
the bonnet and the nose follow McRae's car in Australia 1997, the sides and the tail the restored R19 WRC.
"""
import math, os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

PX, SIZE, SS, X0, TOPY, W = 300, 2048, 2, .95, 1.40, 1332
BLUE, YELLOW, CYAN, WHITE, BLACK, RED = (22, 50, 150), (243, 240, 30), (40, 168, 226), (244, 244, 242), (16, 16, 20), (206, 32, 38)
GLASS, GOLD = (38, 50, 62), (240, 176, 40)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_555.png")
img = Image.new("RGB", (SIZE * SS, SIZE * SS), BLUE); d = ImageDraw.Draw(img); K = PX * SS

LEFT = lambda z, y: ((z + X0) * K, (TOPY - y) * K)
RIGHT = lambda z, y: (W * SS - (z + X0) * K, 424 * SS + (TOPY - y) * K)
TOP = lambda z, x: ((z + X0) * K, 848 * SS + (x + .93) * K)
FRONT = lambda x, y: ((.93 - x) * K, 1412 * SS + (.80 - y) * K)
REAR = lambda x, y: (580 * SS + (x + .93) * K, 1412 * SS + (1.25 - y) * K)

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
def pirelli(f, at, w, c=YELLOW, turn=None, h=None):
    """The long P that reaches over the other letters."""
    h = h or w * .215; tile = Image.new("L", (int(w * K), int(h * K))); q = ImageDraw.Draw(tile); a, b = tile.size
    q.rounded_rectangle((0, 0, a, b * .34), radius=b * .16, fill=255); q.rectangle((0, 0, a * .06, b), fill=255); q.rectangle((a * .02, 0, a * .115, b), fill=255); q.rectangle((a * .115, b * .11, a * .93, b * .20), fill=0); q.rounded_rectangle((a * .12, b * .34, a * .21, b * .56), radius=b * .08, fill=255)
    t = stamp("IRELLI", "ariblk.ttf", a * .74, b * .52); tile.paste(255, (int(a * .23), int(b * .46)), t); tile = tile.transpose(turn) if turn is not None else tile; paste(tile, f(*at), c)

# --- The two shapes of the emblem, traced from the photo ---
G5 = [(1018, 705), (1062, 675), (1112, 648), (1128, 660), (1131, 690), (1114, 727), (1085, 752), (1074, 792), (1100, 762), (1140, 740), (1185, 735), (1225, 752), (1253, 795), (1265, 850), (1257, 920), (1230, 982), (1185, 1030), (1135, 1053), (1088, 1046),
      (1057, 1015), (1050, 968), (1060, 922), (1086, 890), (1118, 882), (1142, 900), (1149, 938), (1142, 975), (1160, 985), (1181, 960), (1191, 910), (1186, 862), (1165, 831), (1130, 823), (1096, 838), (1069, 874), (1050, 926), (1039, 870), (1028, 790)]
G5 = [((x - 1018) / 247, (1053 - y) / 405) for x, y in G5]
def five_outline():
    """Sharp corners at the flag and the foot of the stem, round everywhere else."""
    bowl = spline(G5[7:20], 5); ball = spline(G5[19:35], 5); return G5[:2] + spline(G5[1:3], 3) + G5[3:7] + bowl + ball + G5[35:]
FIVE = five_outline()
def five(f, x0, x1, y0, y1, shade=(.030, -.036), c=YELLOW, back=CYAN):
    """One five between these corners, with its light blue shadow. f takes (to the right, up) in metres."""
    at = lambda dx, dy: [f(x0 + (x1 - x0) * u + dx, y0 + (y1 - y0) * v + dy) for u, v in FIVE]
    if back:
        for k in range(13): d.polygon(at(shade[0] * k / 12, shade[1] * k / 12), fill=back)
    d.polygon(at(0, 0), fill=c)
def sickle(f, outer, inner): d.polygon([f(*p) for p in spline(outer) + spline(inner)[1:]], fill=YELLOW)

def sti(f, at, w):
    """The badge of the works team, as strokes traced from the photo."""
    X = lambda x, y: f(at[0] + (x - 846.5) / 79 * w, at[1] + (1045 - y) / 79 * w); t = int(w * K * 5.1 / 79)
    for line in ([(879.5, 1039), (883.5, 1031.3), (872.5, 1030.6), (868.5, 1037.2), (821, 1034.3), (815.5, 1035.8), (813.2, 1040), (814.5, 1045.5), (820, 1048.6), (831, 1049.2)], [(819, 1040.8), (844.5, 1042), (844.5, 1060.3)],
                 [(831, 1041.6), (836, 1044), (837.8, 1049), (836.5, 1054), (832, 1057), (807.5, 1055.6)], [(853.5, 1060.6), (853.5, 1043), (867.5, 1043.8), (858.4, 1060.8)], [(876.5, 1041.8), (866.4, 1061.4)]):
        q = [X(*p) for p in line]; d.line(q, fill=WHITE, width=t, joint="curve")

def side(f, sign):
    """sign: 1 on the left, where the front is on the left of the picture; -1 on the right."""
    # Start number panel on the door: event strip on top, blue edge at the back and below
    P = lambda *pts: [f(*p) for p in pts]; c = .838; to = lambda z: c + sign * (z - c); z0, z1 = .586, 1.092
    d.polygon(P((z0, .792), (z1, .802), (z1, .262), (z0, .262)), fill=WHITE)
    if sign > 0: d.polygon(P((z1, .802), (1.120, .790), (1.120, .262), (z1, .262)), fill=CYAN)
    else: d.polygon(P((z0, .792), (z0 - .028, .780), (z0 - .028, .262), (z0, .262)), fill=CYAN)
    d.polygon(P((z0, .300), (z1, .300), (z1, .262), (z0, .262)), fill=CYAN); d.polygon(P((z0, .346), (z1, .346), (z1, .302), (z0, .302)), fill=(24, 24, 30))
    for k in range(26):                                                                              # dots into which the black fades
        for j in range(5): x, y = f(to(.90 + k * .0072), .3065 + j * .0085); r = K * .0036 * (k / 26) ** .8; d.ellipse((x - r, y - r, x + r, y + r), fill=WHITE)
    a0, a1 = (z0, .664) if sign > 0 else (z1 - .078, z1); d.polygon(P((a0, .794), (a1, .796), (a1, .702), (a0, .702)), fill=(250, 206, 52)); text(f, "A", ((a0 + a1) / 2, .745), .056, BLACK, "arial.ttf")
    text(f, "ap", (to(.745), .744), .036, RED, "ariblk.ttf", 1.0, 0, .2); text(f, "AIR", (to(.808), .762), .015, (70, 70, 74), "arial.ttf"); text(f, "PORTUGAL", (to(.866), .742), .015, (70, 70, 74), "arial.ttf")
    b0, b1 = (1.000, z1) if sign > 0 else (z0, .678); d.polygon(P((b0, .800), (b1, .802), (b1, .784), (b0, .782)), fill=(20, 110, 70)); d.polygon(P((b0, .782), (b1, .784), (b1, .757), (b0, .755)), fill=RED); d.polygon(P((to(.990), .717), (to(1.088), .717), (to(1.088), .713), (to(.990), .713)), fill=(20, 90, 70))
    text(f, "3", (c, .536), .292, BLACK, "arialbd.ttf", .80); text(f, "SG", (to(.672), .323), .032, WHITE, "ariblk.ttf", 1.25, 0, .2)
    # The emblem from the door to the shoulder over the rear wheel. On the right it reads towards the front, so it is moved along
    # until it covers the same stretch.
    lo, hi = 1.240, 2.560; g = (lambda x, y: f(x, y)) if sign > 0 else (lambda x, y: f(lo + hi - x, y))
    sickle(g, [(1.540, .738), (1.415, .686), (1.302, .620), (1.250, .568), (1.240, .535), (1.260, .498), (1.324, .458), (1.437, .421), (1.596, .398), (1.760, .389), (1.906, .383), (2.060, .381)], [(2.060, .381), (1.855, .411), (1.735, .445), (1.632, .496), (1.574, .546), (1.545, .600), (1.533, .665), (1.540, .738)])
    if sign > 0: five(g, 1.708, 2.056, .502, .830); five(g, 2.004, 2.292, .676, .856, (.028, -.028)); five(g, 2.250, 2.480, .757, .869, (.024, -.016))
    else: five(g, 1.708, 2.056, .502, .815); five(g, 2.006, 2.300, .640, .815, (.034, -.034)); five(g, 2.260, 2.500, .735, .835, (.030, -.024))
    # Front wing
    pirelli(f, (.306, .744), .150)
    x, y = f(.412, .745); r = .021 * K; d.ellipse((x - r, y - r, x + r, y + r), outline=YELLOW, width=3); text(f, "105", (.412, .745), .013, YELLOW, "arialbd.ttf", .9)
    text(f, "Beta", (.358 + sign * .022, .640), .034, YELLOW, "ariblk.ttf", 1.0); x, y = f(.358 - sign * .060, .640); d.rectangle((x - .018 * K, y - .018 * K, x + .018 * K, y + .018 * K), fill=YELLOW); d.ellipse((x - .011 * K, y - .014 * K, x + .011 * K, y + .006 * K), fill=BLUE)
    text(f, "NGK", (.382, .589), .024, YELLOW, "ariblk.ttf", 1.35); text(f, "SPARK PLUGS", (.382, .5705), .009, YELLOW, "arialbd.ttf", 1.0)
side(LEFT, 1); side(RIGHT, -1)

# --- From above ---
# This part of the texture lies mirrored on the car (seen from above, z to the right and x up), so lettering is turned over.
AHEAD, BEHIND = Image.TRANSVERSE, Image.TRANSPOSE
def words(s, at, height, c, how, name="ariblk.ttf", squeeze=1.0, slant=0.0, width=None): h = height * K; paste(stamp(s, name, width * K if width else h * natural(s, name) * squeeze, h, 0, slant).transpose(how), TOP(*at), c)
# Bonnet, read by whoever stands in front of the car: his left is the car's right
b = lambda x, y: TOP(-y, -x)
sickle(b, [(-.284, .468), (-.385, .535), (-.432, .582), (-.440, .614), (-.424, .646), (-.369, .680), (-.250, .703), (-.140, .714), (-.052, .720)], [(-.052, .720), (-.056, .706), (-.130, .688), (-.209, .650), (-.262, .588), (-.281, .530), (-.284, .468)])
def bonnet_five(x0, x1, z0, z1): five(lambda x, y: b(x, z1 + z0 - y), x0, x1, z0, z1, (.016, -.018))
bonnet_five(-.192, .020, .405, .632); bonnet_five(.008, .198, .398, .600); bonnet_five(.176, .350, .385, .565)
words("SUBARU", (-.676, -.160), .070, YELLOW, AHEAD, "arialbd.ttf", 1, 0, .394)
d.polygon([TOP(z, x) for z, x in ((-.345, .165), (-.345, -.165), (-.262, -.165), (-.262, .165))], fill=WHITE); d.polygon([TOP(z, x) for z, x in ((-.345, -.105), (-.345, -.165), (-.262, -.165), (-.262, -.105))], fill=(20, 110, 70)); d.polygon([TOP(z, x) for z, x in ((-.330, -.040), (-.330, -.165), (-.262, -.165), (-.262, -.075))], fill=RED)
words("3", (-.290, .000), .036, BLACK, AHEAD, "arialbd.ttf"); words("ap", (-.312, .125), .028, RED, AHEAD); words("PORTUGAL", (-.326, .030), .013, (90, 90, 96), AHEAD, "arial.ttf", .95)
# Roof panel, read from behind
d.polygon([TOP(z, x) for z, x in ((1.69, -.262), (1.69, .262), (2.205, .262), (2.205, -.262))], fill=WHITE); d.polygon([TOP(z, x) for z, x in ((2.205, -.262), (2.205, .262), (2.27, .262), (2.27, -.262))], fill=CYAN)
d.polygon([TOP(z, x) for z, x in ((1.69, -.262), (1.69, -.150), (1.735, -.150), (1.735, -.262))], fill=(20, 110, 70)); d.polygon([TOP(z, x) for z, x in ((1.735, -.262), (1.735, -.150), (1.785, -.150), (1.785, -.262))], fill=RED)
words("3", (1.985, .0), .270, BLACK, BEHIND, "arialbd.ttf", .80); words("ap", (1.735, -.05), .040, RED, BEHIND); words("PORTUGAL", (1.735, .085), .018, (90, 90, 96), BEHIND, "arial.ttf"); words("SG", (2.165, -.185), .046, BLACK, BEHIND, "ariblk.ttf", 1.2)
for k in range(24):
    for j in range(7): x, y = TOP(2.145 + j * .0085, .055 + k * .0085); r = K * .0036 * (1 - k / 24); d.ellipse((x - r, y - r, x + r, y + r), fill=BLACK)
for x in (-.445,): d.polygon([TOP(z, q) for z, q in ((1.385, x - .03), (1.385, x + .03), (1.615, x + .03), (1.615, x - .03))], fill=WHITE); words("3", (1.50, x), .040, BLACK, BEHIND, "arialbd.ttf"); d.polygon([TOP(z, q) for z, q in ((1.385, x - .03), (1.385, x + .03), (1.415, x + .03), (1.415, x - .03))], fill=(20, 110, 70)); d.polygon([TOP(z, q) for z, q in ((1.415, x - .03), (1.415, x + .03), (1.445, x + .03), (1.445, x - .03))], fill=RED)

# --- Front and rear ---
for x in (-.501, .499): pirelli(FRONT, (x, .4555), .206, h=.050)
for x in (-.506, .506): sti(lambda u, v, x=x: FRONT(x - u, v), (0, .318), .150)
x, y = FRONT(.250, .2300); r = .008 * K; d.ellipse((x - r, y - r, x + r, y + r), fill=YELLOW)
sickle(REAR, [(-.171, .806), (-.259, .775), (-.309, .736), (-.327, .704), (-.308, .672), (-.247, .642), (-.150, .619), (-.071, .609), (-.004, .604)], [(-.004, .604), (-.017, .625), (-.080, .645), (-.143, .689), (-.174, .742), (-.171, .806)])
five(REAR, -.100, .066, .692, .855, (.013, -.018)); five(REAR, .054, .222, .736, .873, (.013, -.017)); five(REAR, .196, .347, .762, .874, (.012, -.015))
paste(stamp("SUBARU", "arialbd.ttf", .306 * K, .036 * K), REAR(.157, .622), YELLOW)
pirelli(REAR, (-.430, .4175), .290, h=.066); pirelli(REAR, (.476, .4175), .290, h=.066)
q = lambda u, v: REAR(-.508 + u, .345 + v); d.polygon([q(-.006, .027), q(.006, .027), q(.004, -.008), q(.018, -.008), q(-.003, -.029), q(-.020, -.008), q(-.007, -.008)], fill=YELLOW)

# --- Lettering cells, the same rectangles as in build_impreza.py ---
def cell(x, y, w, h, fill): d.rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), fill=fill)
def write(s, x, y, w, h, c, name="ariblk.ttf", slant=0.0): paste(stamp(s, name, w * SS, h * SS, 0, slant), (x * SS, y * SS), c)
cell(1352, 0, 680, 88, (12, 16, 34)); write("SUBARU", 1692, 42, 396, 50, (226, 230, 238), "arialbd.ttf")
cell(1352, 96, 680, 80, (12, 16, 34)); write("SUBARU", 1698, 138, 404, 42, (212, 216, 226), "arialbd.ttf")
cell(1352, 184, 260, 28, WHITE); write("R19 WRC", 1482, 198, 220, 20, BLACK, "arialbd.ttf")
cell(1352, 248, 380, 80, GOLD); write("R19 WRC", 1542, 282, 296, 54, BLACK, "arialbd.ttf"); write("PRODRIVE", 1542, 322, 44, 6, BLACK, "arial.ttf")
for x in (1366, 1718): d.ellipse(((x - 5) * SS, 283 * SS, (x + 5) * SS, 293 * SS), fill=(214, 150, 30))

# The rear side window: z from 1.745 to 2.41 m, y from .895 to 1.28 m
# Once for each side, because on the right the car's front is on the right of the picture. cz is the middle of the text there.
RIGHTHAND = False
def pane(z, y): return (1352 + ((z - 1.745) / .665 if not RIGHTHAND else 1 - (2 * 2.02 - z - 1.745) / .665) * 520, (1220 if RIGHTHAND else 336) + (1.28 - y) / .385 * 300)
sz = lambda w, h: (w / .665 * 520, h / .385 * 300)
def put(s, z0, z1, y0, y1, c, name="arialbd.ttf", slant=0.0): x, y = pane((z0 + z1) / 2, (y0 + y1) / 2); write(s, x, y, *sz(z1 - z0, y1 - y0), c, name, slant)
def flag(z0, z1, y0, y1):
    (a, b_), (a1, b1) = pane(z0, y1), pane(z1, y0); w, h = int((a1 - a) * SS), int((b1 - b_) * SS); t = Image.new("RGB", (w, h), (24, 40, 120)); q = ImageDraw.Draw(t); u = h / 30
    for c, k in ((WHITE, 6), (RED, 2.4)): q.line((0, 0, w, h), fill=c, width=max(1, int(k * u))); q.line((0, h, w, 0), fill=c, width=max(1, int(k * u)))
    for c, k in ((WHITE, 10), (RED, 6)): q.rectangle((w / 2 - k * u / 2, 0, w / 2 + k * u / 2, h), fill=c); q.rectangle((0, h / 2 - k * u / 2, w, h / 2 + k * u / 2), fill=c)
    img.paste(t, (int(a * SS), int(b_ * SS)))
for RIGHTHAND in (False, True):
    y0 = pane(1.745, .998)[1]; top_ = 1220 if RIGHTHAND else 336; cell(1352, top_, 520, 300, GLASS); cell(1352, y0, 520, top_ + 300 - y0, (17, 19, 24))
    x, y = pane(1.970, 1.212); w, h = sz(.069, .039); d.ellipse(((x - w) * SS, (y - h) * SS, (x + w) * SS, (y + h) * SS), fill=WHITE); put("66", 1.938, 2.002, 1.197, 1.227, BLACK, "arialbi.ttf")
    put("McRae", 1.880, 2.100, 1.122, 1.161, WHITE, "ariblk.ttf", .1); put("Grist", 1.917, 2.074, 1.061, 1.100, WHITE, "ariblk.ttf", .1)
    flag(1.954, 2.048, 1.003, 1.050); put("SUBARU", 1.868, 2.282, .935, .981, (226, 230, 224)); put("STEVE ROCKINGHAM", 1.938, 2.152, .9045, .925, WHITE, "arialbd.ttf"); flag(2.164, 2.208, .906, .932)

# The outside of the wing's end plates: z from 2.910 to 3.355 m, y from .940 to 1.195 m
for left, X in ((True, 1700), (False, 1352)):
    cell(X, 1000, 340, 208, BLUE); at = lambda z: X + ((z - 2.910) / .445 if left else 1 - (z - 2.910) / .445) * 340
    for s, f, z, y, w, h in (("Hella", "arialbi.ttf", 3.200, 1.152, .108, .026), ("KENWOOD", "arial.ttf", 3.155, 1.117, .170, .022), ("sparco", "ariblk.ttf", 3.110, 1.083, .150, .024), ("STANDOX", "ariblk.ttf", 3.075, 1.047, .172, .022), ("IHI TURBO", "arialbi.ttf", 3.045, 1.020, .170, .018), ("BILSTEIN", "ariblk.ttf", 3.030, .991, .170, .023)):
        write(s, at(z + .018), 1000 + (1.195 - y) / .255 * 208, w / .445 * 340, h / .255 * 208, WHITE, f)
    x, y = at(3.128), 1000 + (1.195 - 1.0675) / .255 * 208; d.rectangle(((x - 57) * SS, (y - 1) * SS, (x + 57) * SS, (y + 1) * SS), fill=WHITE)

# --- Lamps: glass over reflectors, seen from the front and from behind ---
def lampglass(x0, y0, outer_right):
    """The main lamp takes the 72% next to the grille, the clear indicator with the maker's name the rest."""
    w, h = 336, 112; t = Image.new("RGB", (w * SS, h * SS)); q = ImageDraw.Draw(t); S = SS; cut = .72 * w
    for j in range(h * S): v = j / (h * S); q.line((0, j, w * S, j), fill=tuple(int(a + (b - a) * v) for a, b in zip((206, 216, 222), (128, 138, 144))))
    q.rectangle((.10 * w * S, .16 * h * S, .60 * w * S, .84 * h * S), fill=(92, 104, 108))                                               # the dark bowl behind the glass
    q.ellipse((.12 * w * S, .10 * h * S, .42 * w * S, .92 * h * S), fill=(118, 132, 136)); q.ellipse((.20 * w * S, .30 * h * S, .34 * w * S, .72 * h * S), fill=(190, 202, 206)); q.ellipse((.40 * w * S, .16 * h * S, .60 * w * S, .86 * h * S), fill=(140, 154, 158)); q.ellipse((.455 * w * S, .34 * h * S, .545 * w * S, .66 * h * S), fill=(198, 208, 210))
    for i in range(5, 96): x = i / 96 * .66 * w * S; q.line((x, .14 * h * S, x, .88 * h * S), fill=(168, 180, 184) if i % 2 else (104, 116, 120), width=1)       # ribs in the glass
    q.rectangle((.61 * w * S, 0, .70 * w * S, h * S), fill=(206, 214, 212)); q.polygon([(0, h * S), (0, .55 * h * S), (.07 * w * S, .20 * h * S), (.10 * w * S, h * S)], fill=(214, 220, 216)); q.rectangle((0, .87 * h * S, .70 * w * S, h * S), fill=(214, 222, 220)); q.rectangle((.10 * w * S, .02 * h * S, .60 * w * S, .13 * h * S), fill=(232, 240, 244))
    q.rectangle((cut * S, 0, w * S, h * S), fill=(196, 210, 222)); q.polygon([(cut * S, 0), (w * S, 0), (w * S, .30 * h * S), (cut * S, .52 * h * S)], fill=(226, 236, 244)); q.rectangle((.70 * w * S, 0, cut * S, h * S), fill=(24, 26, 28))
    if not outer_right: t = t.transpose(Image.FLIP_LEFT_RIGHT)
    img.paste(t, (x0 * SS, y0 * SS)); write("Hella", x0 + w * (.875 if outer_right else .125), y0 + h * .72, w * .155, h * .24, (18, 22, 44), "arialbi.ttf")
lampglass(1352, 640, True); lampglass(1700, 640, False)
def tailglass(x0, y0):
    """Outer end on the left: red round the corner, amber above, clear below with the reversing lamp at the inner end."""
    w, h = 336, 130; t = Image.new("RGB", (w * SS, h * SS), (150, 16, 18)); q = ImageDraw.Draw(t); P = lambda *p: [(x * w * SS, y * h * SS) for x, y in p]
    q.polygon(P((0, .35), (.12, .50), (.20, 1), (0, 1)), fill=(206, 86, 70)); q.polygon(P((.22, .14), (.97, .09), (.97, .60), (.17, .60)), fill=(244, 146, 26)); q.polygon(P((.24, .19), (.94, .15), (.94, .50), (.21, .52)), fill=(252, 184, 44))
    q.polygon(P((.17, .62), (.98, .60), (.98, .95), (.10, .95)), fill=(224, 152, 132)); q.polygon(P((.66, .64), (.975, .63), (.975, .92), (.655, .92)), fill=(236, 214, 200)); q.polygon(P((.72, .70), (.93, .69), (.93, .84), (.72, .85)), fill=(250, 240, 230))
    for i in range(1, 64): x = (.12 + i / 64 * .52) * w * SS; q.line((x, .64 * h * SS, x, .94 * h * SS), fill=(208, 124, 106), width=1)
    q.line(P((.16, .61), (1, .60)), fill=(120, 12, 14), width=3); q.line(P((.655, .60), (.65, .96)), fill=(150, 60, 50), width=3); q.line(P((0, .02), (1, .02)), fill=(120, 10, 12), width=6); q.line(P((0, .985), (1, .985)), fill=(120, 10, 12), width=5); img.paste(t, (x0 * SS, y0 * SS))
cell(1700, 760, 256, 128, (14, 14, 17))                                                                 # wire mesh in front of the coolers
for k in range(-32, 64): d.line(((1700 + k * 8) * SS, 760 * SS, (1700 + k * 8 + 64) * SS, 888 * SS), fill=(46, 47, 52), width=2); d.line(((1700 + k * 8 + 64) * SS, 760 * SS, (1700 + k * 8) * SS, 888 * SS), fill=(46, 47, 52), width=2)
tailglass(1352, 760)
d.rectangle((1956 * SS, 760 * SS, 2048 * SS, 888 * SS), fill=BLUE)
cell(1964, 760, 72, 48, (150, 158, 170)); d.ellipse((1967 * SS, 763 * SS, 2033 * SS, 805 * SS), fill=(20, 44, 120))                    # the badge with its six stars
for x, y, r in ((1986, 779, 9), (2010, 774, 5), (2020, 784, 5), (2004, 788, 5), (1994, 794, 5), (2014, 795, 5)):
    d.polygon([((x + r * (1 if k % 2 == 0 else .35) * math.cos(math.pi * k / 4)) * SS, (y + r * (1 if k % 2 == 0 else .35) * math.sin(math.pi * k / 4)) * SS) for k in range(8)], fill=(232, 236, 244))

img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT)
