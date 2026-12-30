"""Draws the 1994 works livery of the Peugeot 106 Rallye as one texture: car number 27, Doenlen and Sauvage, first in class A5 on the Tour
de Corse 1994.  Needs Pillow:  python tools/paint_106.py
Places and sizes come from the scale views and the transfers of a decal sheet for that very car (reference/106/works). Everything is placed in
metres on the car (z back from the front axle, y up in the measuring frame of p106_shape.py, x to the right) and laid out like livery_uv()
in build_106.py.
"""
import math, os
from PIL import Image, ImageDraw, ImageFont

PX, SIZE, SS, X0, TOPY, W, HALF = 400, 2048, 2, .68, 1.40, 1440, .82
WHITE, NAVY, RED, BLACK, YELLOW, GREY = (240, 240, 237), (30, 44, 112), (214, 34, 36), (18, 18, 22), (246, 206, 44), (128, 132, 140)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_106.png")
img = Image.new("RGB", (SIZE * SS, SIZE * SS), WHITE); d = ImageDraw.Draw(img); U = PX * SS

LEFT = lambda z, y: ((z + X0) * U, (TOPY - y) * U)
RIGHT = lambda z, y: (W * SS - (z + X0) * U, 472 * SS + (TOPY - y) * U)
TOP = lambda z, x: ((z + X0) * U, 944 * SS + (x + HALF) * U)
FRONT = lambda x, y: ((HALF - x) * U, 1602 * SS + (.75 - y) * U)
REAR = lambda x, y: (660 * SS + (x + HALF) * U, 1602 * SS + (1.36 - y) * U)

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

LION = ([(.28, .16), (.36, .06), (.55, .04), (.74, .10), (.84, .24), (.82, .40), (.72, .54), (.66, .66), (.74, .78), (.90, .82), (.92, .95), (.66, .93), (.54, .76)],
        [(.28, .16), (.42, .22), (.40, .32), (.22, .26), (.08, .30), (.14, .38), (.34, .44), (.30, .52), (.12, .56), (.10, .66), (.30, .64), (.42, .58), (.40, .72), (.26, .84), (.20, .96), (.40, .95), (.54, .76)], [(.82, .40), (.95, .46), (.98, .30), (.91, .20)])
def lion(w, h, c, thick):
    """The maker's lion, drawn as an outline."""
    im = Image.new("RGBA", (int(w), int(h)), (0, 0, 0, 0)); g = ImageDraw.Draw(im); m = thick
    for l in LION: g.line([(m + x * (w - 2 * m), m + y * (h - 2 * m)) for x, y in l], fill=c + (255,), width=int(thick), joint="curve")
    return im
def pecten(r):
    """The oil maker's shell, r metres in radius."""
    k = 2; R = r * U * k; im = Image.new("RGBA", (int(R * 2.2), int(R * 2.1)), (0, 0, 0, 0)); g = ImageDraw.Draw(im); c, b = R * 1.1, R * 1.75
    for q, col in ((1.0, RED), (.86, YELLOW)):
        fan = [(c + R * q * 1.02 * math.cos(a) * (1 + .03 * math.cos(a * 14)), R * 1.02 - R * q * .95 * math.sin(a)) for a in (math.radians(-28 + 236 * i / 60) for i in range(61))]; g.polygon(fan + [(c - R * .42 * q, b + R * .16 * (q - .5)), (c + R * .42 * q, b + R * .16 * (q - .5))], fill=col + (255,))
    for i in range(-3, 4): a = math.radians(90 - i * 27); g.line([(c + i * R * .055, b - R * .04), (c + R * .80 * math.cos(a), R * 1.02 - R * .76 * math.sin(a))], fill=RED + (255,), width=int(R * .055))
    return im.resize((im.width // k, im.height // k), Image.LANCZOS)
def facom(f, at, w, h): x, z = at; box(f, at, w, h, BLACK); s = w * .34; X, Y = f(*at); d.rectangle((X - w * U / 2, Y - h * U / 2, X - w * U / 2 + s * U, Y + h * U / 2), fill=RED); t = stamp("FACOM", "ariblk.ttf", (w - s) * U * .86, h * U * .56); img.paste(WHITE, (int(X + s * U / 2 - t.width / 2), int(Y - t.height / 2)), t); d.ellipse((X - w * U / 2 + s * U * .18, Y - h * U * .26, X - w * U / 2 + s * U * .82, Y + h * U * .26), outline=WHITE, width=int(h * U * .10))
def panel(w, h, ink=True):
    """The start number with the names of the rally's sponsors above it."""
    Wd, H = int(w * U), int(h * U); im = Image.new("RGB", (Wd, H), WHITE); g = ImageDraw.Draw(im); g.rounded_rectangle((0, 0, Wd - 1, H - 1), radius=int(.012 * U), fill=WHITE, outline=BLACK, width=int(.009 * U))
    def put_(s, name, cy, tw, th, c): t = stamp(s, name, tw * Wd, th * H); im.paste(c, (int(Wd / 2 - t.width / 2), int(cy * H - t.height / 2)), t)
    put_("Collectivité Territoriale", "arialbd.ttf", .075, .66, .052, BLACK); put_("de Corse", "arialbd.ttf", .145, .24, .045, BLACK); g.ellipse((Wd * .06, H * .05, Wd * .12, H * .13), fill=NAVY); put_("infotec", "arialbi.ttf", .245, .56, .088, RED); put_("27", "ariblk.ttf", .625, .74, .55, BLACK); return im
def rally(w, h):
    """The plate of the rally."""
    Wd, H = int(w * U), int(h * U); im = Image.new("RGBA", (Wd, H), (0, 0, 0, 0)); g = ImageDraw.Draw(im); g.pieslice((Wd * .17, 0, Wd * .83, H * .80), 180, 360, fill=WHITE + (255,), outline=RED + (255,), width=int(.005 * U)); g.rounded_rectangle((0, H * .34, Wd - 1, H - 1), radius=int(.012 * U), fill=WHITE + (255,), outline=RED + (255,), width=int(.005 * U))
    for s, n, cy, tw, th, c in (("27", "ariblk.ttf", .20, .16, .20, NAVY), ("RALLYE DE FRANCE", "ariblk.ttf", .52, .68, .15, NAVY), ("38e TOUR DE CORSE", "ariblk.ttf", .80, .90, .20, RED)): t = stamp(s, n, tw * Wd, th * H); im.paste(c + (255,), (int(Wd / 2 - t.width / 2), int(cy * H - t.height / 2)), t)
    for x in (.075, .925): g.ellipse((Wd * x - H * .10, H * .42, Wd * x + H * .10, H * .62), fill=BLACK + (255,))
    return im

def side(f, left):
    poly(f, NAVY, [(.366, .822), (2.735, .840), (2.735, .640), (.508, .636)]); poly(f, RED, [(.142, .822), (.350, .822), (.692, .386), (.466, .386)])
    poly(f, RED, [(.436, .800), (.540, .800), (.560, .730), (.470, .730)] if left else [(.44, .80), (.44, .80), (.44, .80)]); left and text(f, "A-5", (.500, .765), .038, WHITE, "arialbd.ttf", .070)
    text(f, "EURODATACAR", (.000, .772), .028, NAVY, "ariblk.ttf", .300)
    for k in range(12): a = math.tau * (k + .5) / 12; x, y = f(.13 * math.cos(a), .772 + .040 * math.sin(a)); abs(math.sin(a)) > .3 and d.ellipse((x - .0045 * U, y - .0045 * U, x + .0045 * U, y + .0045 * U), fill=NAVY)
    facom(f, (.830, .587), .320, .046); text(f, "MICHELIN", (.846, .526), .027, BLACK, "ariblk.ttf", .285); text(f, "eKtor", (.878, .462), .062, BLACK, "arialbi.ttf", .220); text(f, "Shell", (.914, .403), .032, BLACK, "ariblk.ttf", .130)
    put(panel(.500, .540), f, (1.268, .597))
    t = 1.905 if left else 2.135; text(f, "PEUGEOT", (t, .787), .060, WHITE, "arialbi.ttf", .500); box(f, (t, .733), .510, .008, YELLOW); text(f, "SPORT", (t + .07 * (1 if left else -1), .685), .050, RED, "arialbi.ttf", .330)
    for z in (2.468, 2.668): box(f, (z, .738), .005, .198, WHITE)
    put(lion(.140 * U, .172 * U, WHITE, .008 * U), f, (2.566, .738)); put(pecten(.082), f, (2.452, 1.010))
    if not left: x, y = f(1.737, .740); d.ellipse((x - .040 * U, y - .040 * U, x + .040 * U, y + .040 * U), fill=GREY, outline=WHITE, width=int(.006 * U)); d.ellipse((x - .018 * U, y - .018 * U, x + .018 * U, y + .018 * U), fill=WHITE)
    for i, (s, b) in enumerate((("F. DOENLEN", "B+"), ("H. SAUVAGE", "A+"))):                                # the crew on the door, under the window
        text(f, f"{s} {b}", (.610 + .270 * i, .857), .018, BLACK, "arialbd.ttf", .150); k = .610 + .270 * i; k += -.105 if left else .105
        for j, c in enumerate(((36, 60, 150), WHITE, RED)): box(f, (k + (j - 1) * .010 * (1 if left else -1), .857), .010, .018, c)
side(LEFT, True); side(RIGHT, False)

# --- From above. This part lies mirrored on the car (z to the right, x down), so lettering is turned over ---
AHEAD, BEHIND = Image.TRANSVERSE, Image.TRANSPOSE              # to be read by someone standing in front of the car, and behind it
words = lambda s, at, h, c, name="ariblk.ttf", width=None, how=AHEAD: text(TOP, s, at, h, c, name, width, how)
words("Shell", (-.500, 0), .100, BLACK, "ariblk.ttf", .560)
sq = Image.new("RGBA", (int(.360 * U), int(.410 * U)), NAVY + (255,)); g = ImageDraw.Draw(sq); a, b = sq.size; g.polygon([(a * .70, b * .44), (a * 1.0, b * .44), (a * .66, b), (a * .36, b)], fill=RED + (255,)); t = stamp("PEUGEOT", "arialbi.ttf", a * .56, b * .07); sq.paste(WHITE + (255,), (int(a * .05), int(b * .04)), t); t = stamp("SPORT", "arialbi.ttf", a * .28, b * .07); sq.paste(RED + (255,), (int(a * .66), int(b * .04)), t)
L_ = lion(a * .60, b * .72, WHITE, .011 * U); sq.paste(L_, (int(a * .18), int(b * .19)), L_); put(sq, TOP, (-.060, 0), AHEAD); put(rally(.400, .200), TOP, (.070, -.420), AHEAD)
put(panel(.420, .440).convert("RGBA"), TOP, (1.180, 0), BEHIND)

# --- Front and rear ---
for s in (-1, 1): text(FRONT, "MICHELIN", (s * .515, .524), .032, BLACK, "ariblk.ttf", .330); text(REAR, "MICHELIN", (s * .520, .540), .034, BLACK, "ariblk.ttf", .340)
def number(f, y, w): box(f, (0, y), w, .098, BLACK, (206, 206, 206), .006, .003); text(f, "467 KVD 75", (0, y), .062, WHITE, "arialbd.ttf", w * .88)
number(FRONT, .484, .500); number(REAR, .488, .500); facom(FRONT, (0, .330), .300, .044); facom(REAR, (.0, .345), .300, .040); poly(FRONT, RED, [(-.440, .372), (-.420, .330), (-.460, .330)])
text(REAR, "PEUGEOT", (-.430, .845), .026, GREY, "ariblk.ttf", .230); text(REAR, "Shell", (0, .848), .036, BLACK, "ariblk.ttf", .170); text(REAR, "106 RALLYE", (.430, .845), .030, RED, "arialbi.ttf", .270)
box(REAR, (0, .752), .800, .098, NAVY); put(lion(.066 * U, .080 * U, WHITE, .005 * U), REAR, (-.350, .752)); box(REAR, (-.300, .752), .004, .098, WHITE); text(REAR, "PEUGEOT", (-.100, .760), .048, WHITE, "arialbi.ttf", .340); text(REAR, "SPORT", (.215, .760), .044, RED, "arialbi.ttf", .230); box(REAR, (.030, .718), .620, .007, YELLOW)
put(rally(.390, .175), REAR, (-.500, .400))

# --- Cells: see build_106.py ---
def fill(x, y, w, h, c): d.rectangle((x * SS, y * SS, (x + w) * SS - 1, (y + h) * SS - 1), fill=c)
def mark(s, x, y, w, h, c, name="ariblk.ttf"): t = stamp(s, name, w * SS, h * SS); img.paste(c, (int(x * SS - t.width / 2), int(y * SS - t.height / 2)), t)
fill(1444, 0, 600, 80, WHITE); fill(1594, 0, 300, 80, NAVY); mark("PEUGEOT", 1744, 36, 262, 40, WHITE, "arialbi.ttf"); fill(1610, 66, 262, 5, YELLOW); mark("le Provençal", 1518, 40, 128, 34, RED, "arialbi.ttf"); mark("la Corse", 1968, 40, 112, 34, RED, "arialbi.ttf")
def glass(x, y, w, h, bulbs, tint=(0, 0, 0), ribs=5):
    """Clear lamp glass: a bright reflector behind upright ribs."""
    fill(x, y, w, h, (150, 157, 164))
    for cx, r in bulbs:
        for i in range(30): q = r * (1 - i / 30); v = int(158 + 84 * (i / 30) ** .8); X, Y = (x + w * cx) * SS, (y + h * .5) * SS; d.ellipse((max(X - q * h * 1.3 * SS, x * SS), max(Y - q * h * SS, y * SS), min(X + q * h * 1.3 * SS, (x + w) * SS - 1), min(Y + q * h * SS, (y + h) * SS - 1)), fill=tuple(min(255, max(0, v + t)) for t in tint))
    for k in range(0, w, ribs): d.line(((x + k) * SS, y * SS, (x + k) * SS, (y + h) * SS - 1), fill=(132, 139, 146), width=1)
    d.rectangle((x * SS, y * SS, (x + w) * SS - 1, (y + h) * SS - 1), outline=(96, 100, 106), width=2 * SS)
glass(1444, 90, 300, 110, ((.42, .52), (.74, .34))); glass(1750, 90, 120, 110, ((.55, .5),), (20, -6, -50)); glass(1880, 90, 160, 100, ((.5, .5),), (6, 0, -10))
x, y, w, h = 1444, 210, 280, 144; fill(x, y, w, h, (150, 18, 22))                                        # tail lamp, from its inner end (left) to the corner of the car: red, above dark red and amber, below the clear glass of the reversing lamp
fill(x + 84, y, w - 84, 82, (112, 16, 24)); fill(x + 84, y + 84, w - 84, 60, (150, 150, 146)); d.polygon([((x + 84) * SS, (y + 144) * SS), ((x + 112) * SS, (y + 84) * SS), ((x + 84) * SS, (y + 84) * SS)], fill=(150, 18, 22)); fill(x + 190, y, 90, 82, (158, 22, 24))
for k in range(0, w, 7): d.line(((x + k) * SS, y * SS, (x + k) * SS, (y + h) * SS - 1), fill=(110, 14, 18) if k < 84 else (92, 14, 20), width=1) if k < 84 else d.line(((x + k) * SS, y * SS, (x + k) * SS, (y + 82) * SS), fill=(92, 14, 20), width=1)
d.line(((x + 84) * SS, (y + 83) * SS, (x + w) * SS, (y + 83) * SS), fill=(40, 10, 12), width=2 * SS); d.line(((x + 84) * SS, y * SS, (x + 84) * SS, (y + h) * SS), fill=(70, 10, 14), width=SS)
fill(1750, 210, 80, 96, (16, 16, 18)); b_ = lion(58 * SS, 78 * SS, (206, 210, 216), 4.5 * SS); img.paste(b_, (1761 * SS, 219 * SS), b_)
fill(1840, 210, 200, 110, WHITE); d.rectangle((1840 * SS, 210 * SS, 2040 * SS - 1, 320 * SS - 1), outline=(150, 150, 150), width=2 * SS); mark("DOENLEN", 1940, 230, 120, 16, RED)
for cx in (1880, 2000): d.ellipse(((cx - 14) * SS, 252 * SS, (cx + 14) * SS, 286 * SS), fill=(196, 160, 134)); d.rectangle(((cx - 18) * SS, 288 * SS, (cx + 18) * SS, 306 * SS), fill=(60, 64, 80))
mark("SAUVAGE", 1940, 296, 66, 12, RED); mark("38e TdC", 1940, 268, 64, 14, BLACK)
img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT)
