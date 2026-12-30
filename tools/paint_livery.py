"""Draws the Alitalia works livery of the Stratos as one texture. Needs Pillow:  python tools/paint_livery.py
Every stripe and sticker was projected from the photos in reference/stratos/photos onto the measured body (reference/tests/stratos_livery.py).
Everything is placed in metres on the car (z back from the front axle, y up, x to the right) and laid out like livery_uv() in build_stratos.py.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont
from stratos_shape import LEAD

PX, SIZE, SS, X0, TOPY, W = 300, 2048, 3, .95, 1.20, 1200
GREEN, RED, WHITE, BLACK = (0, 104, 56), (208, 28, 34), (242, 241, 236), (22, 22, 24)
YELLOW, OCHRE, NAVY, BLUE = (240, 214, 50), (222, 160, 32), (24, 42, 96), (44, 138, 190)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_alitalia.png")
img = Image.new("RGB", (SIZE * SS, SIZE * SS), WHITE); d = ImageDraw.Draw(img); U = PX * SS

LEFT = lambda z, y: ((z + X0) * U, (TOPY - y) * U)
RIGHT = lambda z, y: (W * SS - (z + X0) * U, 370 * SS + (TOPY - y) * U)
TOP = lambda z, x: ((z + X0) * U, 740 * SS + (x + .93) * U)
FRONT = lambda x, y: ((.93 - x) * U, 1304 * SS + (.50 - y) * U)
REAR = lambda x, y: (580 * SS + (x + .93) * U, 1304 * SS + (.95 - y) * U)

FONTS = {}
def font(name, px):
    if (name, px) not in FONTS: FONTS[(name, px)] = ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name), int(px))
    return FONTS[(name, px)]
def poly(f, c, *pts): d.polygon([f(*p) for p in pts], fill=c)
def stamp(s, name, w, h, bold=0):
    ft = font(name, 220); x0, y0, x1, y1 = ft.getbbox(s, stroke_width=bold); t = Image.new("L", (int(x1 - x0), int(y1 - y0))); ImageDraw.Draw(t).text((-x0, -y0), s, fill=255, font=ft, stroke_width=bold); return t.resize((max(1, int(w)), max(1, int(h))), Image.LANCZOS)
def word(s, name, w, h, c, bold=0):
    """Lettering w by h pixels as a picture with transparency."""
    t = stamp(s, name, w, h, bold); im = Image.new("RGBA", t.size, c + (0,)); im.putalpha(t); return im
def put(im, at, turn=0, how=None):
    """Lays a picture down with its middle on a point given in pixels."""
    if turn: im = im.rotate(turn, expand=True, resample=Image.BICUBIC)
    if how is not None: im = im.transpose(how)
    img.paste(im, (int(at[0] - im.width / 2), int(at[1] - im.height / 2)), im)
def text(f, s, at, w, h, c, name="arialbd.ttf", turn=0): put(word(s, name, w * U, h * U, c), f(*at), turn)

def alitalia(w, h):
    """The airline's wordmark, drawn: a long slanted A with a red triangle, then upright letters."""
    k = 3; im = Image.new("RGBA", (int(w * k), int(h * k)), (255, 255, 255, 0)); g = ImageDraw.Draw(im); X, Y = lambda u: (u - 250) / 997 * w * k, lambda v: (v - 530) / 185 * h * k; G, R = GREEN + (255,), RED + (255,)
    g.polygon([(X(250), Y(707)), (X(366), Y(556)), (X(380), Y(540)), (X(398), Y(531)), (X(475), Y(530)), (X(475), Y(707)), (X(427), Y(707)), (X(427), Y(554)), (X(305), Y(707))], fill=G); g.polygon([(X(330), Y(707)), (X(410), Y(600)), (X(410), Y(707))], fill=R)
    for a, b, y0, y1 in ((507, 554, 536, 710), (583, 631, 578, 711), (583, 631, 537, 565), (949, 1001, 542, 713), (1024, 1078, 585, 714), (1024, 1078, 543, 571)): g.rectangle((X(a), Y(y0), X(b), Y(y1)), fill=G)
    g.polygon([(X(660), Y(552)), (X(710), Y(552)), (X(710), Y(580)), (X(752), Y(580)), (X(752), Y(611)), (X(710), Y(611)), (X(710), Y(668)), (X(722), Y(676)), (X(752), Y(676)), (X(752), Y(711)), (X(700), Y(711)), (X(676), Y(704)), (X(660), Y(684))], fill=G)
    for x in (768, 1090):                                                                                       # the letter a: a bowl with an open top
        s = lambda u: X(x + u); g.rounded_rectangle((s(2), Y(579), s(154), Y(660)), radius=int(Y(568)), fill=G); g.rounded_rectangle((s(0), Y(624), s(153), Y(716)), radius=int(Y(568)), fill=G); g.rectangle((s(104), Y(612), s(154), Y(713)), fill=G)
        g.rectangle((s(-1), Y(619), s(50), Y(634)), fill=(255, 255, 255, 0)); g.rounded_rectangle((s(48), Y(607), s(106), Y(626)), radius=int(Y(536)), fill=(255, 255, 255, 0)); g.rounded_rectangle((s(50), Y(652), s(106), Y(692)), radius=int(Y(546)), fill=(255, 255, 255, 0)); g.rectangle((s(40), Y(619), s(60), Y(634)), fill=G) if False else None
    return im.resize((int(w), int(h)), Image.LANCZOS)

def hf(w, h):
    """The squad's badge: white letters edged in black, four red elephants running across."""
    k = 3; im = Image.new("RGBA", (int(w * k), int(h * k)), (255, 255, 255, 0)); g = ImageDraw.Draw(im); q = lambda pts, dx=0, dy=0: [((u + .035 * (1 - v) + dx) * w * k * .95, (v + dy) * h * k * .97) for u, v in pts]
    H = [(0, 0), (.20, 0), (.20, .36), (.32, .36), (.32, 0), (.52, 0), (.52, 1), (.32, 1), (.32, .62), (.20, .62), (.20, 1), (0, 1)]; F = [(.56, 0), (1.0, 0), (1.0, .22), (.76, .22), (.76, .38), (.96, .38), (.96, .60), (.76, .60), (.76, 1), (.56, 1)]
    for L in (H, F): g.polygon(q(L, .014, .03), fill=BLACK + (255,)); g.polygon(q(L), fill=(255, 255, 255, 255)); g.line(q(L + L[:1]), fill=BLACK + (255,), width=int(h * k * .028), joint="curve")
    for i in range(4):
        x, y = (.09 + i * .235) * w * k, (.47 + i * .008) * h * k; a = h * k * .075; g.ellipse((x, y - a * .8, x + a * 2, y + a * .7), fill=RED + (255,)); g.ellipse((x + a * 1.5, y - a, x + a * 2.7, y + a * .2), fill=RED + (255,)); g.line((x + a * 2.5, y - a * .4, x + a * 3.1, y - a * 1.0), fill=RED + (255,), width=int(a * .35))
        for u in (.2, .9, 1.4): g.line((x + a * u, y + a * .3, x + a * (u - .3), y + a * 1.2), fill=RED + (255,), width=int(a * .45))
    return im.resize((int(w), int(h)), Image.LANCZOS)

def side(f, left):
    s = 1 if left else -1                                                                                       # reading direction against the car's length
    # Green above the window line, white edge below the roof
    belt = [(-.74, .807), (.694, .807), (1.105, .823), (1.296, .837), (1.491, .852), (1.723, .866), (1.879, .873), (2.042, .874), (2.203, .866), (2.398, .845), (2.577, .821), (2.711, .796), (2.785, .780)]
    poly(f, GREEN, (.60, 1.2), (.60, .807), *belt[1:], (2.80, 1.2)); poly(f, WHITE, (1.30, 1.063), (1.70, 1.042), (1.70, 1.2), (1.30, 1.2)); poly(f, WHITE, (.952, 1.048), (.966, 1.036), (1.0, 1.062), (.985, 1.09)); poly(f, RED, (.968, 1.066), (.985, 1.054), (1.02, 1.09), (1.0, 1.2))
    # Nose, sill, and the airline's A over the door and the engine cover
    poly(f, GREEN, (-.95, .411), (-.28, .411), (-.28, .287), (-.95, .287))
    poly(f, GREEN, (.30, .441), (1.362, .434), (1.275, .315), (.30, .3185))
    poly(f, WHITE, (1.348, .434), (1.385, .458), (1.30, .315), (1.262, .315))
    poly(f, GREEN, (1.824, .830), (1.690, .828), (1.662, .823), (1.645, .815), (1.629, .798), (1.606, .768), (1.443, .570), (1.280, .3145), (1.431, .3145), (1.708, .706), (1.716, .315), (1.829, .301), (1.827, .612))
    poly(f, WHITE, (1.708, .706), (1.431, .3145), (1.716, .3145)); poly(f, RED, (1.690, .645), (1.456, .3155), (1.700, .3155))
    put(alitalia(.568 * U, .080 * U), f(2.257, .768)); put(alitalia(.248 * U, .052 * U), f(-.418, .531), 19 if left else -17)
    # Badges on the pillar and the door
    text(f, "BERTONE", (1.612, .896), .108, .015, WHITE); x, y = f(1.615, .950); r = .030 * U
    d.line([(x - r * .9, y - r * 1.15), (x - r * .45, y - r * 1.15), (x - r * .1, y + r * .55), (x + r * .75, y + r * .75), (x + r * .85, y - r * .35), (x + r * .1, y - r * .35)], fill=WHITE, width=int(r * .32), joint="curve")
    poly(f, YELLOW, (1.535, .853), (1.705, .853), (1.705, .826), (1.535, .826)); text(f, "Britax", (1.610, .842), .118, .017, BLACK, "arialbi.ttf"); text(f, "CINTURE DI SICUREZZA", (1.635, .830), .10, .005, BLACK)
    for k, c in enumerate(((0, 140, 80), WHITE, (206, 36, 42))): z = .546 - s * .113 + s * .0753 * k; poly(f, c, (z, .712), (z + s * .0753, .712), (z + s * .0753, .657), (z, .657))
    put(hf(.222 * U, .125 * U), f(.546, .589))
    n = "10"; text(f, n, (1.010, .622), .235, .190, BLACK, "arialbd.ttf")
    z, h = .547, .056; poly(f, (150, 40, 130), (z - s * .150, .506), (z + s * .175, .506), (z + s * .150, .450), (z - s * .175, .450)); poly(f, (226, 130, 40), (z - s * .153, .501), (z + s * .172, .501), (z + s * .153, .455), (z - s * .172, .455)); poly(f, WHITE, (z - s * .156, .494), (z + s * .169, .494), (z + s * .156, .462), (z - s * .169, .462)); text(f, "CAMPAGNOLO", (z + s * .012, .478), .262, .021, BLACK, "georgiab.ttf")
    for row, (letters, y, z0) in enumerate((("OLIO", .409, .601), ("FIAT", .350, .553))):
        for k, ch in enumerate(letters): z = z0 + s * (k - 1.5) * .071; poly(f, OCHRE, (z - s * .025, y + .026), (z + s * .043, y + .026), (z + s * .025, y - .026), (z - s * .043, y - .026)); text(f, ch, (z, y), .026 if ch != "I" else .006, .032, NAVY, "arialbi.ttf")
    x, y = f(.905, .374); t = word("PIRELLI", "arialbd.ttf", .300 * U, .038 * U, WHITE); put(t, (x + .006 * U, y + .006 * U)); d.rectangle((x - .160 * U, y - .026 * U, x + .160 * U, y - .017 * U), fill=WHITE); text(f, "WORLD RALLY CHAMPIONS", (.905, .330), .300, .012, WHITE)
    x, y = f(1.172, .376); a, b = .108 * U, .047 * U; d.polygon([(x + a * math.copysign(abs(math.cos(t)) ** .9, math.cos(t)) * (1.0), y + b * math.sin(t) * (1 if abs(math.cos(t)) < .75 else .80)) for t in (math.tau * i / 48 for i in range(48))], fill=WHITE)
    text(f, "MAGNETI", (1.172, .391), .150, .024, NAVY, "ariblk.ttf"); text(f, "MARELLI", (1.172, .360), .150, .024, NAVY, "ariblk.ttf")
    # Behind the rear wheel
    poly(f, BLUE, (2.648, .594), (2.762, .598), (2.762, .492), (2.648, .486)); text(f, "BILSTEIN", (2.705, .545), .102, .024, WHITE, "arialbd.ttf")
    x, y = f(2.590, .547); r = .057 * U; d.ellipse((x - r, y - r, x + r, y + r), fill=BLACK); r *= .94; d.ellipse((x - r, y - r, x + r, y + r), fill=YELLOW); d.rectangle((x - r * .62, y - r * .35, x - r * .22, y + r * .75), fill=BLACK); d.ellipse((x - r * .60, y - r * .85, x - r * .24, y - r * .45), outline=BLACK, width=int(r * .10)); d.rectangle((x - r * .56, y - r * .10, x - r * .28, y + r * .02), fill=WHITE); d.rectangle((x - r * .52, y + r * .35, x - r * .32, y + r * .75), fill=WHITE)
    for k, w_ in enumerate((.95, .55, .85)): d.rectangle((x - r * .10, y - r * .16 + k * r * .20, x - r * .10 + r * w_ * .8, y - r * .09 + k * r * .20), fill=BLACK)
    text(f, "PUBBLI AUTO", (2.738, .652), .088, .011, NAVY); text(f, "TORINO", (2.738, .636), .046, .008, NAVY)
side(LEFT, True); side(RIGHT, False)

# --- From above ---
for s in (-1, 1):
    P = lambda c, *pts: poly(TOP, c, *[(z, x * s) for z, x in pts])
    # Bonnet: green fan with a red wedge in each half, edged in white
    P(GREEN, (-.875, .010), (-.875, .30), (-.60, .352), (-.334, .398), (-.20, .432), (-.06, .468), (.10, .505), (.25, .540), (.383, .566), (.55, .592), (.72, .600), (.80, .56), (.80, .010))
    P(WHITE, (-.875, .143), (-.36, .143), (.40, .140), (.40, .420), (.231, .352), (-.145, .247), (-.299, .190), (-.36, .168), (-.875, .164)); P(RED, (-.345, .164), (.40, .162), (.40, .395), (.202, .324), (-.180, .219), (-.291, .184))
    # Roof, slats and hoop share their stripes: green, white, red, white, green
    P(GREEN, (.78, 0), (2.24, 0), (2.24, .209), (.78, .209)); P(WHITE, (.78, .209), (2.24, .209), (2.24, .251), (.78, .251)); P(RED, (.78, .251), (2.24, .251), (2.24, .490), (.78, .56))
    P(RED, (.78, .40), (1.66, .40), (1.66, .60), (.78, .60)); P(WHITE, (1.16, .53), (1.30, .505), (1.66, .505), (1.66, .60), (1.16, .60)); P(WHITE, (1.66, .470), (2.24, .490), (2.24, .60), (1.66, .60)); P(GREEN, (1.66, .505), (1.80, .512), (2.24, .536), (2.24, .80), (1.66, .80))
    # Deck: a red wedge again, and the white field that opens towards the spoiler
    P(GREEN, (2.20, 0), (2.20, .80), (2.70, .80), (2.785, .742), (2.812, .708), (2.812, .504), (2.561, .294), (2.308, .094), (2.225, .040), (2.225, 0))
    P(WHITE, (2.20, .205), (2.32, .335), (2.553, .523), (2.20, .512)); P(RED, (2.20, .251), (2.30, .345), (2.452, .485), (2.20, .478))
    if s < 0: pass
    P(WHITE, (-.95, 0), (2.225, 0), (2.225, .010), (-.95, .010))
    # Name on the edge of the nose: every column of the lettering starts a finger's breadth behind the edge, which curves back
    t = stamp("LANCIA", "georgiab.ttf", 400, 100, 8); x0, x1 = .700, .450
    for r in range(int(TOP(0, min(x0 * s, x1 * s))[1]), int(TOP(0, max(x0 * s, x1 * s))[1])):
        x = (r - 740 * SS) / U - .93; k = (x0 - abs(x)) / (x0 - x1); k = k if s > 0 else 1 - k; z = LEAD(abs(x)) + .012; w_ = int(.074 * U)
        col = t.crop((min(int(k * 400), 399), 0, min(int(k * 400), 399) + 1, 100)).transpose(Image.ROTATE_270).resize((w_, 1), Image.LANCZOS); img.paste(BLACK, (int(TOP(z, 0)[0]), r), col)
# --- Front and rear ---
poly(FRONT, GREEN, (-.93, .411), (.93, .411), (.93, .2865), (-.93, .2865))
put(word("LANCIA", "georgiab.ttf", .464 * U, .104 * U, BLACK, 9), REAR(-.308, .784)); put(alitalia(.587 * U, .109 * U), REAR(.246, .786))

# --- Cells: lamp cover, lamps, hoop ---
x0, y0, w, h = 1352, 0, 680, 224; d.rectangle((x0 * SS, y0 * SS, (x0 + w) * SS - 1, (y0 + h) * SS - 1), fill=WHITE); K_ = w / .90 * SS; at = lambda x, y: ((x0 + w * (.5 - x / .90)) * SS, (y0 + h * (1 - (y - .380) / .300)) * SS)
put(alitalia(.549 * K_, .106 * K_), at(.016, .449)); [put(word("CARELLO", "ariblk.ttf", .196 * K_, .024 * K_, BLACK), at(x, .522)) for x in (.300, -.300)]
def lamp(x, y, S, ribs, bulb=.28, tone=0):
    """A round lamp: reflector, bulb and ribbed glass."""
    c = S * SS / 2; X, Y = x * SS + c, y * SS + c; d.rectangle((x * SS, y * SS, (x + S) * SS - 1, (y + S) * SS - 1), fill=(120, 126, 132))
    for i in range(40): r = c * (1 - i / 40); v = int(120 + 115 * (i / 40) ** .8) + tone; d.ellipse((X - r, Y - r, X + r, Y + r), fill=(v, v + 4, v + 5))
    for i in range(-ribs, ribs + 1): h_ = math.sqrt(max(0, 1 - (i / (ribs + .5)) ** 2)) * c * .94; xx = X + i / (ribs + .5) * c * .94; d.line((xx, Y - h_, xx, Y + h_), fill=(170, 178, 184), width=SS)
    r = c * bulb; d.ellipse((X - r, Y - r, X + r, Y + r), fill=(150, 157, 164)); r *= .6; d.ellipse((X - r, Y - r, X + r, Y + r), fill=(244, 246, 240)); d.ellipse((X - c + SS, Y - c + SS, X + c - SS, Y + c - SS), outline=(84, 88, 94), width=2 * SS)
lamp(1352, 240, 192, 8); lamp(1560, 240, 192, 7, .22)
x, y, S = 1768, 240, 160; c = S * SS / 2; X, Y = x * SS + c, y * SS + c; d.rectangle((x * SS, y * SS, (x + S) * SS, (y + S) * SS), fill=(150, 18, 16)); d.rectangle((x * SS, y * SS, (x + S) * SS, Y - c * .06), fill=(236, 120, 20))
for k in range(6, S, 7): d.line((x * SS, (y + k) * SS, (x + S) * SS, (y + k) * SS), fill=(206, 100, 18) if k < S * .47 else (122, 14, 14), width=SS)
d.rounded_rectangle((X - c * .55, Y - c * .22, X + c * .55, Y + c * .34), radius=int(c * .1), fill=(196, 26, 22)); d.ellipse((X - c * .25, Y - c * .72, X + c * .25, Y - c * .34), fill=(250, 172, 70)); d.ellipse((X - c * .3, Y + c * .46, X + c * .3, Y + c * .82), fill=(216, 40, 30)); d.ellipse((X - c + SS, Y - c + SS, X + c - SS, Y + c - SS), outline=(60, 16, 12), width=3 * SS)
x, y, w, h = 1352, 448, 128, 72; d.rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), fill=(214, 218, 220))
for k in range(0, w + h, 6): d.line(((x + k) * SS, y * SS, (x + k - h) * SS, (y + h) * SS), fill=(168, 174, 180), width=SS); d.line(((x + k - h) * SS, y * SS, (x + k) * SS, (y + h) * SS), fill=(168, 174, 180), width=SS)
d.rectangle((1330 * SS, y * SS, x * SS - 1, (y + h) * SS), fill=WHITE); d.rectangle(((x + w) * SS + 1, y * SS, 1498 * SS, (y + h) * SS), fill=WHITE)
x, y, w, h = 1500, 448, 520, 40; q = lambda m: .5 * m / .835; d.rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), fill=GREEN)
for a, b, c_ in ((0, .012, WHITE), (.209, .249, WHITE), (.249, .497, RED), (.497, .540, WHITE)):
    for s in (-1, 1): p, r = sorted((.5 + s * q(a), .5 + s * q(b))); d.rectangle(((x + w * p) * SS, y * SS, (x + w * r) * SS, (y + h) * SS), fill=c_)

img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT)
