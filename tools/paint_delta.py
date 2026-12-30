"""Draws the 1992 works livery of the Delta as one texture: car number 3, Auriol and Occelli, 1000 Lakes Rally 1992.
Needs Pillow:  python tools/paint_delta.py
Every stripe and sticker was projected from the photos in reference/delta/photos onto the measured body (reference/tests/delta_livery.py);
the start number panel is the one on the photo of the car at the 1000 Lakes. Everything is placed in metres on the car (z back from the
front axle, y up in the measuring frame of delta_shape.py, x to the right) and laid out like livery_uv() in build_delta.py.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont

PX, SIZE, SS, X0, TOPY, W = 300, 2048, 3, .80, 1.42, 1188
WHITE, NAVY, SKY, RED, BLACK = (241, 241, 238), (15, 19, 36), (88, 180, 228), (214, 34, 32), (18, 18, 22)
GOLD, BLUE, GLASS = (196, 160, 84), (22, 42, 104), (26, 34, 44)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_martini.png")
img = Image.new("RGB", (SIZE * SS, SIZE * SS), WHITE); d = ImageDraw.Draw(img); U = PX * SS

LEFT = lambda z, y: ((z + X0) * U, (TOPY - y) * U)
RIGHT = lambda z, y: (W * SS - (z + X0) * U, 424 * SS + (TOPY - y) * U)
TOP = lambda z, x: ((z + X0) * U, 848 * SS + (x + .93) * U)
FRONT = lambda x, y: ((.93 - x) * U, 1412 * SS + (.82 - y) * U)
REAR = lambda x, y: (580 * SS + (x + .93) * U, 1412 * SS + (1.36 - y) * U)

FONTS = {}
def font(name, px):
    if (name, px) not in FONTS: FONTS[(name, px)] = ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name), int(px))
    return FONTS[(name, px)]
def poly(f, c, pts): d.polygon([f(*p) for p in pts], fill=c)
def spline(pts, n=10):
    """A smooth line through the points."""
    p = [pts[0]] + list(pts) + [pts[-1]]; out = []
    for i in range(1, len(p) - 2):
        for k in range(n):
            t = k / n; a, b, c, e = p[i - 1:i + 3]
            out.append(tuple(.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3) for j in (0, 1)))
    return out + [pts[-1]]
def between(f, c, a, b): poly(f, c, spline(a) + spline(b)[::-1])
def stamp(s, name, w, h, turn=0):
    ft = font(name, 220); x0, y0, x1, y1 = ft.getbbox(s); t = Image.new("L", (x1 - x0, y1 - y0)); ImageDraw.Draw(t).text((-x0, -y0), s, fill=255, font=ft)
    t = t.resize((max(1, int(w)), max(1, int(h))), Image.LANCZOS); return t.rotate(turn, expand=True, resample=Image.BICUBIC) if turn else t
def wide(s, name, h): x0, y0, x1, y1 = font(name, 220).getbbox(s); return h * (x1 - x0) / (y1 - y0)
def text(f, s, at, height, c, name="ariblk.ttf", width=None):
    """Centred on a point, always reading left to right on the texture. width in metres, or as the font has it."""
    h = height * U; t = stamp(s, name, width * U if width else wide(s, name, h), h); x, y = f(*at); img.paste(c, (int(x - t.width / 2), int(y - t.height / 2)), t)
def box(f, at, w, h, fill, edge=None, r=.12, line=.004):
    x, y = f(*at); a, b = w * U / 2, h * U / 2; d.rounded_rectangle((x - a, y - b, x + a, y + b), radius=int(r * b), fill=fill, outline=edge, width=max(2, int(line * U)) if edge else 0)
def label(f, s, at, w, h, ink=NAVY, fill=WHITE, name="ariblk.ttf", edge=(120, 124, 134)): box(f, at, w, h, fill, edge, .25, .0025); text(f, s, at, h * .58, ink, name, w * .86)
def ball(f, at, r, c): x, y = f(*at); r *= U; d.ellipse((x - r, y - r, x + r, y + r), fill=c)

def emblem(w, h, ring=BLUE):
    """The Sportline belt with the maker's bar across a red ball, w by h pixels, as a picture with transparency."""
    k = 2; Wd, H = int(w * k), int(h * k); im = Image.new("RGBA", (Wd, H), (0, 0, 0, 0)); g = ImageDraw.Draw(im); X, Y = lambda u: Wd * (.5 + u), lambda v: H * (.465 - v); e = lambda rx, ry, c, cy=0.0: g.ellipse((X(-rx), Y(cy + ry), X(rx), Y(cy - ry)), fill=c)
    g.polygon([(X(-.075), Y(-.44)), (X(.075), Y(-.44)), (X(.075), Y(-.49)), (X(0), Y(-.532)), (X(-.075), Y(-.49))], fill=ring)
    e(.5, .463, ring); e(.366, .310, WHITE + (255,), .028)
    for i, ch in enumerate("SPORTLINE"):                                                                       # letters round the top
        a = 154 - i * 16; ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a)); lh = H * .095; lw = wide(ch, "ariblk.ttf", lh) * .92; t = stamp(ch, "ariblk.ttf", lw, lh); px, py = X(.434 * ca), Y(.014 + .386 * sa); turn = math.degrees(math.atan2(ca * H * .386, sa * Wd * .434)) * -1
        t = t.rotate(turn, expand=True, resample=Image.BICUBIC); im.paste(WHITE + (255,), (int(px - t.width / 2), int(py - t.height / 2)), t)
    g.line([(X(-.30), Y(-.262)), (X(-.05), Y(-.300)), (X(.22), Y(-.330)), (X(.36), Y(-.330))], fill=WHITE + (255,), width=max(2, int(H * .008)))
    for u, v in ((-.055, -.375), (.055, -.385), (.165, -.380)): g.ellipse((X(u) - H * .022, Y(v) - H * .022, X(u) + H * .022, Y(v) + H * .022), fill=WHITE + (255,)); g.ellipse((X(u) - H * .010, Y(v) - H * .010, X(u) + H * .010, Y(v) + H * .010), fill=ring)
    c, s = math.cos(math.radians(20)), math.sin(math.radians(20)); q = lambda a, b: (X(-.245) + (a * c - b * s) * H, Y(-.33) + (a * s + b * c) * H); g.line([q(-.055, -.09), q(.055, -.09), q(.055, .09), q(-.055, .09), q(-.055, -.09)], fill=WHITE + (255,), width=max(3, int(H * .018)), joint="curve"); g.line([q(0, -.05), q(0, .05)], fill=WHITE + (255,), width=max(2, int(H * .012)))
    R = H * .162; g.ellipse((X(0) - R * 1.05, Y(.025) - R * 1.05, X(0) + R * 1.05, Y(.025) + R * 1.05), fill=GOLD); g.ellipse((X(0) - R, Y(.025) - R, X(0) + R, Y(.025) + R), fill=RED)
    g.rectangle((X(-.335), Y(.112), X(.335), Y(-.066)), fill=GOLD); g.rectangle((X(-.327), Y(.101), X(.327), Y(-.055)), fill=BLACK); t = stamp("MARTINI", "ariblk.ttf", Wd * .60, H * .098); im.paste(WHITE + (255,), (int(X(0) - t.width / 2), int(Y(.023) - t.height / 2)), t)
    return im.resize((int(w), int(h)), Image.LANCZOS)
def put(im, f, at, how=None): im = im.transpose(how) if how is not None else im; x, y = f(*at); img.paste(im, (int(x - im.width / 2), int(y - im.height / 2)), im)

def man(f, at, h, left):
    """The tyre maker's figure, waving: rings drawn in thin lines."""
    x, y = f(*at); k = h * U; ink, w = (70, 74, 84), max(2, int(k * .012)); s = 1 if left else -1; o = lambda u, v, a, b: d.ellipse((x + u * s * k - a * k, y - v * k - b * k, x + u * s * k + a * k, y - v * k + b * k), fill=WHITE, outline=ink, width=w)
    for u, v, a, b in ((-.05, -.43, .10, .06), (.13, -.42, .10, .06), (-.05, -.33, .10, .07), (.12, -.32, .10, .07), (.03, -.20, .21, .09), (.03, -.10, .23, .09), (.03, .0, .22, .09), (.03, .10, .19, .08), (-.22, .08, .09, .07), (-.29, -.02, .08, .07), (-.22, -.10, .08, .06), (.24, .14, .09, .07), (.33, .22, .08, .07), (.36, .33, .07, .07), (.03, .22, .12, .07), (.03, .33, .13, .10)): o(u, v, a, b)
    for u in (-.02, .07): d.ellipse((x + u * s * k - k * .02, y - .35 * k - k * .025, x + u * s * k + k * .02, y - .35 * k + k * .025), fill=ink)
    d.arc((x + (.025 * s - .06) * k, y - .36 * k, x + (.025 * s + .06) * k, y - .27 * k), 20, 160, fill=ink, width=w)

def side(f, left):
    # Wing and doors: edges of the ribbon from top to bottom. The front half ends at the wheel, the rear half starts behind it.
    red = [(-.82, .770), (-.629, .781), (-.473, .797), (-.323, .799), (-.154, .792), (-.016, .779), (.038, .786), (.151, .824), (.284, .852), (.436, .869), (.719, .890), (1.10, .902), (1.470, .901), (1.747, .888), (2.001, .856), (2.240, .806), (2.399, .757), (2.520, .731), (2.618, .666), (2.685, .600)]
    navy_low_f = [(-.82, .708), (-.627, .721), (-.435, .732), (-.318, .729), (-.245, .713), (-.189, .674), (-.15, .60)]
    navy_low_b = [(.10, .60), (.166, .662), (.272, .722), (.440, .772), (.714, .812), (1.10, .826), (1.463, .826), (1.663, .818), (1.826, .777), (1.978, .725), (2.104, .642), (2.206, .561), (2.24, .50)]
    poly(f, RED, spline(red) + [(2.751, .600), *spline([(2.721, .731), (2.653, .812), (2.586, .915), (2.500, 1.019), (2.364, 1.159), (2.251, 1.302)]), (2.20, 1.40), (2.05, 1.40), (2.05, .945), (.505, .884), (.44, .884), (.36, .897), (-.82, .96)])
    poly(f, NAVY, spline(red) + [(2.685, .50), (2.24, .50)] + spline(navy_low_b)[::-1] + spline(navy_low_f)[::-1])
    between(f, SKY, [(-.82, .760), (-.630, .772), (-.484, .788), (-.330, .787), (-.198, .778), (-.030, .758), (.035, .759), (.157, .787), (.248, .819), (.446, .852), (.718, .872), (1.10, .882), (1.468, .880), (1.690, .871), (1.911, .847), (2.084, .802), (2.232, .763), (2.341, .738), (2.439, .681), (2.49, .64)],
            [(-.82, .746), (-.630, .758), (-.475, .766), (-.320, .764), (-.179, .754), (-.020, .739), (.044, .739), (.188, .775), (.278, .796), (.444, .831), (.717, .855), (1.10, .866), (1.466, .864), (1.688, .855), (1.909, .827), (2.071, .781), (2.229, .729), (2.314, .689), (2.367, .655), (2.42, .60)])
    between(f, SKY, [(-.82, .733), (-.631, .744), (-.433, .756), (-.320, .755), (-.201, .745), (-.117, .730), (-.060, .708)], [(-.82, .722), (-.631, .733), (-.434, .744), (-.286, .740), (-.202, .720), (-.135, .690), (-.10, .66)])
    between(f, SKY, [(.030, .690), (.055, .711), (.152, .746), (.276, .773), (.442, .809), (.716, .842), (1.10, .853), (1.465, .850), (1.687, .841), (1.907, .803), (2.079, .758), (2.163, .725), (2.247, .674), (2.297, .635), (2.33, .59)],
            [(.095, .66), (.126, .686), (.182, .712), (.296, .753), (.441, .788), (.715, .827), (1.10, .840), (1.464, .839), (1.686, .828), (1.883, .794), (2.034, .745), (2.139, .690), (2.222, .626), (2.255, .56)])
    # Rear quarter: the ribbon comes down from the roof and runs into the lamps
    q = lambda a: [(2 * a[0][0] - a[1][0], 2 * a[0][1] - a[1][1])] + a
    poly(f, NAVY, spline(q([(2.251, 1.302), (2.364, 1.159), (2.500, 1.019), (2.586, .915), (2.653, .812), (2.721, .731), (2.751, .600)])) + [(3.20, .600), (3.20, .80)] + spline(q([(2.363, 1.301), (2.553, 1.184), (2.716, 1.075), (2.860, .973), (2.967, .896), (3.04, .840)]))[::-1])
    between(f, SKY, q([(2.263, 1.302), (2.389, 1.169), (2.513, 1.029), (2.639, .879), (2.728, .775), (2.805, .716), (2.838, .600)]), q([(2.292, 1.301), (2.414, 1.180), (2.558, 1.027), (2.688, .910), (2.791, .794), (2.898, .716), (2.920, .600)]))
    between(f, SKY, q([(2.310, 1.302), (2.469, 1.166), (2.619, 1.047), (2.748, .929), (2.853, .824), (2.943, .741), (3.00, .640)]), q([(2.340, 1.302), (2.526, 1.163), (2.678, 1.055), (2.809, .948), (2.926, .831), (2.983, .772), (3.05, .690)]))
    poly(f, WHITE, [(2.70, .604), (3.4, .604), (3.4, .1), (2.70, .1)]); poly(f, WHITE, [(.35, .326), (2.14, .326), (2.14, .1), (.35, .1)])
    # Front wing
    text(f, "MICHELIN", (-.418, .656), .061, BLACK, "ariblk.ttf", .375)
    box(f, (-.505, .518), .190, .108, WHITE, (110, 114, 124), .15, .003); text(f, "MAGNETI", (-.505, .542), .036, NAVY, "ariblk.ttf", .158); text(f, "MARELLI", (-.505, .495), .036, NAVY, "ariblk.ttf", .158)
    label(f, "WEBER", (-.502, .423), .188, .060); label(f, "SELENIA", (-.497, .340), .192, .078, BLACK)
    label(f, "SKF", (.318, .684), .130, .046); label(f, "BILSTEIN", (.318, .634), .130, .046, NAVY, WHITE, "arialbd.ttf")
    for y in (.435, .378): ball(f, (.388, y), .021, (240, 208, 30)); text(f, "P", (.388, y), .020, BLACK, "arialbd.ttf")
    z = -.055
    for s, y in (("D. AURIOL", .846), ("B. OCCELLI", .814)): text(f, s, (z, y), .021, WHITE, "arialbd.ttf", .205)
    for i, c in enumerate(((34, 60, 160), WHITE, (206, 30, 34))): k = z + (-.155 + .013 * i if left else .129 + .013 * (2 - i) - .0); poly(f, c, [(k, .856), (k + .013, .856), (k + .013, .804), (k, .804)])
    # Door: small sponsors, then the start number panel
    box(f, (.571, .800), .118, .072, WHITE, (150, 154, 160), .1, .002); text(f, "A.8", (.571, .797), .040, BLACK, "arialbd.ttf")
    label(f, "ERG", (.570, .730), .166, .070, WHITE, BLUE, "arialbi.ttf", BLUE)
    for i, (s, n) in enumerate((("CECOMP", "ariblk.ttf"), ("SELENIA", "arialbi.ttf"), ("sparco", "ariblk.ttf"), ("brembo", "ariblk.ttf"), ("TRW Sabelt", "arialbd.ttf"), ("CHAMPION", "ariblk.ttf"))): label(f, s, (.571, .661 - i * .0555), .176, .051, NAVY, WHITE, n)
    n = (.984, .590); box(f, n, .480, .525, BLACK, None, 0); box(f, n, .464, .509, WHITE, None, 0); box(f, (n[0], .785), .464, .120, (40, 50, 84), None, 0)
    text(f, "OKOBANK", (n[0], .809), .036, WHITE, "arialbd.ttf", .27); text(f, "1000 LAKES '92", (n[0], .759), .038, WHITE, "arialbd.ttf", .40); text(f, "3", (n[0], .540), .265, BLACK, "arialbd.ttf", .135)
    for s in (-1, 1): ball(f, (n[0] + s * .180, .809), .019, WHITE); ball(f, (n[0] + s * .180, .809), .011, (40, 50, 84))
    put(emblem(.560 * U, .500 * U), f, (1.640, .580)); man(f, (2.035, .490), .205, left)

side(LEFT, True); side(RIGHT, False)

# --- From above ---
# This part of the texture lies mirrored on the car (seen from above, z to the right and x up), so lettering is turned over.
FROM_AHEAD = Image.TRANSVERSE
def words(s, at, height, c, name="ariblk.ttf", width=None): h = height * U; t = stamp(s, name, width * U if width else wide(s, name, h), h).transpose(FROM_AHEAD); x, y = TOP(*at); img.paste(c, (int(x - t.width / 2), int(y - t.height / 2)), t)
for s in (-1, 1):
    g = lambda z, x: TOP(z, x * s); red = [(-.82, .640), (-.579, .630), (-.378, .623), (-.096, .614), (.10, .590), (.30, .552), (.48, .50)]
    poly(g, RED, spline(red) + [(.48, .95), (-.82, .95)])
    nav = [(-.82, .580), (-.597, .568), (-.414, .534), (-.185, .491), (-.013, .422), (.12, .372), (.208, .329), (.34, .245), (.45, .17)]; between(g, NAVY, nav, red)
    between(g, SKY, [(-.82, .588), (-.593, .579), (-.292, .531), (-.10, .492), (.03, .446), (.175, .387), (.30, .320), (.45, .235)], [(-.82, .600), (-.592, .592), (-.386, .564), (-.182, .527), (-.02, .492), (.10, .460), (.198, .428), (.32, .378), (.45, .315)])
    between(g, SKY, [(-.82, .612), (-.587, .603), (-.366, .580), (-.175, .552), (.0, .528), (.15, .498), (.301, .455), (.45, .402)], [(-.82, .624), (-.585, .616), (-.377, .600), (-.126, .580), (.05, .562), (.18, .538), (.30, .508), (.45, .46)])
    words("MICHELIN", (-.605, .418 * s), .034, BLACK, "ariblk.ttf", .275)
    for z0, z1, c in ((2.080, 2.360, NAVY), (2.092, 2.112, SKY), (2.128, 2.150, SKY), (2.168, 2.266, RED), (2.284, 2.306, SKY), (2.322, 2.344, SKY)): poly(g, c, [(z0, 0), (z1, 0), (z1, .75), (z0, .75)])   # band across the end of the roof
put(emblem(.480 * U, .400 * U), TOP, (-.430, 0), FROM_AHEAD)
d.ellipse((*TOP(-.10, -.140), *TOP(.06, .140)), fill=NAVY); d.ellipse((*TOP(-.092, -.128), *TOP(.052, .128)), fill=WHITE); words("LANCIA", (-.020, 0), .042, NAVY, "georgiab.ttf", .20)                    # small badge near the screen
d.ellipse((*TOP(-.13, -.375), *TOP(.055, -.180)), fill=(150, 160, 190)); d.ellipse((*TOP(-.124, -.369), *TOP(.049, -.186)), fill=WHITE); words("1000", (-.055, -.278), .040, NAVY, "arialbd.ttf", .12); words("LAKES", (-.005, -.278), .026, NAVY, "arialbd.ttf", .12)

# --- Front and rear ---
for s in (-1, 1):
    text(FRONT, "TURBO", (s * .535, .578), .018, BLACK, "ariblk.ttf", .150); text(FRONT, "GARRETT", (s * .378, .578), .017, RED, "ariblk.ttf", .145); text(FRONT, "CARELLO", (s * .510, .466), .021, BLUE, "ariblk.ttf", .185)
    text(REAR, "MICHELIN", (s * .500, .545), .066, BLACK, "ariblk.ttf", .400)
    put(emblem(.285 * U, .185 * U), REAR, (s * .492, .908)); poly(REAR, (236, 190, 40), [(s * .484 - .040, .640), (s * .484 + .024, .640), (s * .484 + .040, .670), (s * .484 - .024, .670)]); text(REAR, "HF", (s * .484, .655), .016, RED, "arialbi.ttf", .034)
for s in (-1, 1):                                                                                             # wire mesh of the lower ducts
    x0, y0 = FRONT(max(s * .47, s * .59), .435); x1, y1 = FRONT(min(s * .47, s * .59), .33); d.rectangle((x0, y0, x1, y1), fill=(120, 124, 130))
    for k in range(int((x1 - x0) / SS / 3)): d.line((x0 + k * 3 * SS, y0, x0 + k * 3 * SS, y1), fill=(78, 82, 88), width=SS)
    for k in range(int((y1 - y0) / SS / 3)): d.line((x0, y0 + k * 3 * SS, x1, y0 + k * 3 * SS), fill=(78, 82, 88), width=SS)
text(FRONT, "TO 76571S", (0, .578), .016, (70, 74, 84), "arialbd.ttf", .230)
box(REAR, (0, .787), .72, .165, WHITE, None, 0); box(REAR, (0, .782), .545, .118, (226, 228, 226), (170, 172, 176), .08, .003); text(REAR, "TO", (-.192, .782), .080, BLACK, "arialbd.ttf", .100); text(REAR, "76571S", (.075, .782), .080, BLACK, "arialbd.ttf", .335)
for s in (-1, 1): box(REAR, (s * .318, .787), .050, .140, (150, 154, 158), (96, 98, 104), .05, .004); box(REAR, (s * .318, .787), .026, .120, (196, 200, 202), None, 0)
box(REAR, (0, .860), .56, .012, (60, 62, 68), None, 0)

# --- Lettering cells ---
def cell(s, x, y, w, h, ink, fill, name="ariblk.ttf", fw=.90, fh=.60):
    d.rectangle((x * SS, y * SS, (x + w) * SS - 1, (y + h) * SS - 1), fill=fill); t = stamp(s, name, w * SS * fw, h * SS * fh); img.paste(ink, (int((x + w / 2) * SS - t.width / 2), int((y + h / 2) * SS - t.height / 2)), t)
d.rectangle((1352 * SS, 0, 2032 * SS, 88 * SS - 1), fill=GLASS); t = stamp("MARTINI RACING", "ariblk.ttf", 540 * SS, 40 * SS); img.paste(WHITE, (int(1692 * SS - t.width / 2), 38 * SS), t)
for y in (96, 188): cell("MARTINI RACING", 1352, y, 680, 84, NAVY, WHITE, "arialbd.ttf", .92, .66)
cell("Fiat Lubrificanti", 1352, 280, 640, 30, NAVY, WHITE, "arialbi.ttf", .56, .84)

for k, c in enumerate(((40, 90, 190), WHITE, RED)): d.rectangle(((1800 + 160 * k / 3) * SS, 480 * SS, (1800 + 160 * (k + 1) / 3) * SS, 560 * SS), fill=c)      # the driver's colours on the roof flap

def lamp(x, y, S, ribs):
    """A round headlamp: reflector, bulb and ribbed glass."""
    c = S * SS / 2; X, Y = x * SS + c, y * SS + c; d.rectangle((x * SS, y * SS, (x + S) * SS - 1, (y + S) * SS - 1), fill=(120, 126, 132))
    for i in range(40): r = c * (1 - i / 40); k = i / 40; v = int(110 + 125 * k ** .8); d.ellipse((X - r, Y - r, X + r, Y + r), fill=(v, v + 4, v + 6))
    for i in range(-ribs, ribs + 1): h = math.sqrt(max(0, 1 - (i / (ribs + .5)) ** 2)) * c * .94; xx = X + i / (ribs + .5) * c * .94; d.line((xx, Y - h, xx, Y + h), fill=(168, 176, 182), width=SS)
    r = c * .26; d.ellipse((X - r, Y - r, X + r, Y + r), fill=(150, 157, 164)); r = c * .16; d.ellipse((X - r, Y - r, X + r, Y + r), fill=(244, 246, 240)); d.ellipse((X - c + SS, Y - c + SS, X + c - SS, Y + c - SS), outline=(84, 88, 94), width=2 * SS)
lamp(1352, 340, 160, 6); lamp(1520, 340, 160, 3)
x, y, w, h = 1352, 520, 128, 192                                                                              # tail lamp: red, amber, red, with ribs
for a, b, c in ((0, .24, (150, 20, 18)), (.24, .58, (226, 96, 22)), (.58, 1, (176, 18, 20))):
    d.rectangle((x * SS, (y + h * a) * SS, (x + w) * SS, (y + h * b) * SS), fill=c)
    for k in range(int(h * a) + 3, int(h * b) - 2, 6): d.line((x * SS, (y + k) * SS, (x + w) * SS, (y + k) * SS), fill=tuple(int(v * .82) for v in c), width=SS)
    d.line((x * SS, (y + h * b) * SS, (x + w) * SS, (y + h * b) * SS), fill=(60, 12, 12), width=2 * SS)
for a, b in ((.30, .12), (.45, .42), (.40, .80)): X, Y, r = (x + w * a) * SS, (y + h * b) * SS, 13 * SS; d.ellipse((X - r * 1.5, Y - r, X + r * 1.5, Y + r), fill=(250, 150, 60) if b == .42 else (236, 62, 44))
x, y, w, h = 1700, 340, 256, 128; d.rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), fill=(14, 14, 16))   # grille: upright bars
for k in range(0, w, 9): d.rectangle(((x + k) * SS, y * SS, (x + k + 2.4) * SS, (y + h) * SS), fill=(66, 68, 72))
for k in range(20, h, 36): d.line((x * SS, (y + k) * SS, (x + w) * SS, (y + k) * SS), fill=(40, 42, 46), width=SS)
x, y, S = 1700, 480, 80; c = (x + S / 2) * SS; Y = (y + S / 2) * SS; d.rectangle((x * SS, y * SS, (x + S) * SS, (y + S) * SS), fill=(186, 190, 196))
d.polygon([(c - 32 * SS, Y - 26 * SS), (c + 32 * SS, Y - 26 * SS), (c + 26 * SS, Y + 14 * SS), (c, Y + 34 * SS), (c - 26 * SS, Y + 14 * SS)], fill=(24, 50, 130)); d.ellipse((c - 24 * SS, Y - 24 * SS, c + 24 * SS, Y + 24 * SS), outline=(214, 218, 224), width=3 * SS)
t = stamp("LANCIA", "arialbd.ttf", 42 * SS, 12 * SS); img.paste((236, 238, 242), (int(c - t.width / 2), int(Y - t.height / 2)), t)

img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT)
