"""Draws the livery of the Citroen Xsara Kit Car as one texture: 22 BJM 92, start number 16, with which Philippe Bugalski and Jean-Paul Chiaroni
won the 1999 Rally Catalunya.  Needs Pillow and numpy:  python tools/paint_xsara.py
Places, sizes and lettering were traced on photos of the car laid flat (reference/xsara/tests/flatten.py and emblems.py); the lines are in
xsara_emblems.py. Everything is placed in metres on the car (z back from the front axle, y up, x to the right) and laid out like livery_uv() and
unrolled() in build_xsara.py.
"""
import math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont
import xsara_emblems as E
import xsara_shape as K

PX, SIZE, SS, X0, TOPY, HIGH, W, HALF = 380, 2048, 2, .95, 1.36, 486, 1654, .95
TOP0, LOW0, SIDE0, FRONTY, REARY = 2 * HIGH, 2 * HIGH + 722, 1034, .62, 1.05
# The game lays sky and road over the paint, which makes red pale: so this is darker than on the photos.
RED, ORANGE, YELLOW, WHITE, BLACK, BLUE, GLASS = (188, 14, 3), (232, 92, 4), (250, 192, 8), (240, 240, 238), (18, 18, 21), (22, 58, 168), (34, 44, 55)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "models", "livery_xsara.png"); U = PX * SS

# --- Colours: the sides run from red through orange and yellow into the white of the roof, lower in front than behind ---
base = np.empty((SIZE * SS, SIZE * SS, 3), np.float32); base[:] = RED
zz = np.arange(W * SS) / U - X0; yy = TOPY - np.arange(HIGH * SS) / U; Z, Y = np.meshgrid(zz, yy)
def blend(h, stops): return np.stack([np.interp(h, [s[0] for s in stops], [s[1][c] for s in stops]) for c in range(3)], -1)
front = blend(Y, [(.950, RED), (1.025, ORANGE), (1.095, YELLOW), (1.150, YELLOW), (1.205, WHITE)])
rear = blend(Y - np.interp(zz, [1.9, 2.2, 2.5, 2.7, 2.96], [1.285, 1.262, 1.238, 1.205, 1.170]), [(-.190, RED), (-.135, ORANGE), (-.085, YELLOW), (-.045, YELLOW), (.005, WHITE)])
flank = np.where((Z < 1.5)[..., None], front, rear); base[:HIGH * SS, :W * SS] = flank; base[HIGH * SS:2 * HIGH * SS, :W * SS] = flank[:, ::-1]
base[int(TOP0 * SS + (HALF - .62) * U):int(TOP0 * SS + (HALF + .62) * U), int((.80 + X0) * U):int((2.56 + X0) * U)] = WHITE       # the roof only: ledges and boot further back use this part too
img = Image.fromarray(base.astype(np.uint8)); d = ImageDraw.Draw(img)

LEFT = lambda z, y: ((z + X0) * U, (TOPY - y) * U)
RIGHT = lambda z, y: (W * SS - (z + X0) * U, HIGH * SS + (TOPY - y) * U)
TOP = lambda z, x: ((z + X0) * U, TOP0 * SS + (x + HALF) * U)
NOSE = lambda x, y: (SIDE0 * SS + (HALF - x) * U, LOW0 * SS + (FRONTY - y) * U)
TAIL = lambda x, y: (SIDE0 * SS + (x + HALF) * U, (LOW0 + 75) * SS + (REARY - y) * U)
FRONT = lambda u, y: ((K.FRONT.S - u) * U, LOW0 * SS + (.475 - y) * U)          # u: metres along the bumper from its middle, to the car's right
REAR = lambda u, y: ((K.REAR.S + u) * U, (LOW0 + 136) * SS + (.612 - y) * U)
def arc(B, x): return next(s for s in (B.S * k / 2000 for k in range(2001)) if B.way(s)[0] >= x - 1e-6)

def stamp(lines, f, colour):
    """Closed lines in metres, through the layout f, holes left open."""
    p = [(hole, [f(*q) for q in l]) for hole, l in lines]; xs, ys = [x for _, l in p for x, _ in l], [y for _, l in p for _, y in l]; x0, y0 = int(min(xs)) - 2, int(min(ys)) - 2; m = Image.new("L", (int(max(xs)) - x0 + 3, int(max(ys)) - y0 + 3), 0); g = ImageDraw.Draw(m)
    for hole, l in p: g.polygon([(x - x0, y - y0) for x, y in l], fill=0 if hole else 255)
    img.paste(colour, (x0, y0), m)
def word(name, f, at, right, up, colour=WHITE, size=None):
    """A traced word centred on a point. right and up: where its reading direction and its top point to, as (first, second) coordinates of f."""
    w, h, L = getattr(E, name); w, h = size or (w, h); stamp([(hole, [(at[0] + right[0] * (x - .5) * w + up[0] * (y - .5) * h, at[1] + right[1] * (x - .5) * w + up[1] * (y - .5) * h) for x, y in l]) for hole, l in L], f, colour)
def poly(f, c, pts): d.polygon([f(*p) for p in pts], fill=c)
FONTS = {}
def font(name, px): return FONTS.setdefault((name, px), ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name), int(px)))
def ink(s, name, w, h):
    ft = font(name, 200); x0, y0, x1, y1 = ft.getbbox(s); t = Image.new("L", (x1 - x0, y1 - y0)); ImageDraw.Draw(t).text((-x0, -y0), s, fill=255, font=ft); return t.resize((max(1, int(w)), max(1, int(h))), Image.LANCZOS)
def text(f, s, at, h, c, name="arialbd.ttf", width=None, how=None):
    """Centred on a point; sizes in metres."""
    ft = font(name, 200); b = ft.getbbox(s); t = ink(s, name, (width or h * (b[2] - b[0]) / (b[3] - b[1])) * U, h * U); t = t.transpose(how) if how is not None else t; x, y = f(*at); img.paste(c, (int(x - t.width / 2), int(y - t.height / 2)), t)

def side(f, left):
    s = 1 if left else -1; across = (s, 0); slope = .158                                          # s: reading goes from the front to the rear on the left, the other way on the right
    word("CITROEN", f, (2.225, .8260), (s, s * s * s * slope), (0, 1))
    for n, z, y in (("FACOM", 1.868, .446), ("VALEO", 1.560, .441), ("MAGNETI", 1.505, .320), ("AIS", 1.7155, .333), ("FINANCE", 1.969, .344), ("MAN", .508, .298)): word(n, f, (z, y), across, (0, 1))
    Q = [(.650, .785), (1.156, .800), (1.181, .310), (.679, .281)] if left else [(.622, .785), (1.075, .797), (1.098, .310), (.648, .281)]                                # the board with the start number
    B = lambda u, v: tuple(Q[3][c] + (Q[2][c] - Q[3][c]) * u + ((Q[0][c] - Q[3][c]) * (1 - u) + (Q[1][c] - Q[2][c]) * u) * v for c in (0, 1))
    poly(f, WHITE, [B(0, 0), B(1, 0), B(1, 1), B(0, 1)]); poly(f, BLUE, [B(0, .875), B(1, .875), B(1, 1), B(0, 1)]); poly(f, YELLOW, [B(0, 0), B(1, 0), B(1, .145), B(0, .145)])
    a, b = (.36, .66) if left else (.64, .34)
    text(f, "Movi", B(a, .937), .044, (126, 196, 240), "arialbi.ttf", .140); text(f, "Star", B(b, .937), .044, YELLOW, "arialbi.ttf", .140); text(f, "RACC", B(a, .072), .044, BLACK, "ariblk.ttf", .200); text(f, "CLUB", B(b + .12 * s, .050), .022, BLACK, "arialbd.ttf", .080)
    for k in range(3): z, y = B(b + (.05 + .07 * k) * s, .108); poly(f, BLUE, [(z - .012, y - .007), (z + .004, y + .007), (z + .012, y + .007), (z - .004, y - .007)])
    word("SIXTEEN", f, ((.902 if left else .862), .540), (s, 0), (0, 1), BLACK)
    if left: poly(f, WHITE, [(.544, .610), (.645, .612), (.642, .785), (.542, .782)]); poly(f, YELLOW, [(.543, .717), (.643, .719), (.642, .785), (.542, .782)]); text(f, "RACC", (.593, .759), .020, BLACK, "ariblk.ttf", .080); text(f, "A", (.594, .663), .072, BLACK, "arialbd.ttf", .066)
    else: x, y = f(1.885, .640); [d.ellipse((x - r * U, y - r * U, x + r * U, y + r * U), fill=c) for r, c in ((.047, (120, 120, 122)), (.045, (206, 206, 202)), (.018, (150, 150, 150)))]                # the fuel filler
    w, h, L = E.TOTAL; w0, w1 = (-36.5, 1.5) if left else (1.5, -36.5)                            # on the wing, bent round the wheel
    def bent(x, y): t = math.radians(w0 + (w1 - w0) * x); r = .386 + .047 * y; return (r * math.sin(t), .310 + r * math.cos(t) * 1.02)
    stamp([(hole, [bent(*p) for p in l]) for hole, l in L], f, WHITE)
    for k, n in enumerate(("P. BUGALSKI O+", "JP. CHIARONI O-")): text(f, n, (.215, .806 - .024 * k), .013, WHITE, "arialbd.ttf", .170)
side(LEFT, True); side(RIGHT, False)

# --- From above. On this part z runs to the right and x down. In front of the car one sees +x on the left, behind it on the right ---
AHEAD, BEHIND = Image.TRANSVERSE, Image.TRANSPOSE
word("TOTAL", TOP, (-.690, 0), (0, -1), (1, 0)); word("CHEVRONS", TOP, (-.053, 0), (0, -1), (1, 0))
q = [(-.312, -.252), (-.312, .252), (.206, .252), (.206, -.252)]; d.line([TOP(*p) for p in q + q[:2]], fill=WHITE, width=int(.0085 * U), joint="curve")
poly(TOP, BLUE, [(-.575, -.222), (-.575, .222), (-.452, .222), (-.452, -.222)]); x0, y0 = TOP(-.545, -.145); x1, y1 = TOP(-.365, .145); d.ellipse((x0, y0, x1, y1), fill=BLUE); poly(TOP, YELLOW, [(-.527, -.222), (-.527, .222), (-.517, .222), (-.517, -.222)])      # the rally plate
text(TOP, "35", (-.480, .183), .046, YELLOW, "ariblk.ttf", .060, AHEAD); text(TOP, "Rallye", (-.458, .085), .020, WHITE, "arialbi.ttf", .090, AHEAD); text(TOP, "Movi", (-.455, -.010), .026, (126, 196, 240), "arialbi.ttf", .075, AHEAD); text(TOP, "Star", (-.455, -.090), .026, YELLOW, "arialbi.ttf", .075, AHEAD)
text(TOP, "Catalunya - Costa Brava", (-.495, -.030), .024, WHITE, "arialbi.ttf", .340, AHEAD); text(TOP, "Lloret", (-.552, .165), .024, YELLOW, "arialbi.ttf", .085, AHEAD); poly(TOP, YELLOW, [(-.568, -.205), (-.568, -.075), (-.538, -.075), (-.538, -.205)]); text(TOP, "RACC", (-.553, -.125), .020, BLACK, "ariblk.ttf", .080, AHEAD)
for k in range(5): z, x = -.405 - abs(k - 2) * .010, (k - 2) * .036; poly(TOP, (126, 196, 240), [(z + math.cos(math.radians(36 * i)) * (.011 if i % 2 == 0 else .0045), x + math.sin(math.radians(36 * i)) * (.011 if i % 2 == 0 else .0045)) for i in range(10)])
x, y = TOP(.205, -.400); d.ellipse((x - .052 * U, y - .052 * U, x + .052 * U, y + .052 * U), fill=WHITE); text(TOP, "E", (.205, -.400), .060, RED, "ariblk.ttf", .060, AHEAD)
poly(TOP, WHITE, [(.145, -.478), (.145, -.632), (.300, -.540)] if False else [(.148, -.548 + .078), (.148, -.548 - .078), (.290, -.548)]); poly(TOP, (96, 170, 216), [(.158, -.548 + .062), (.158, -.548 - .062), (.272, -.548)]); poly(TOP, RED, [(.235, -.546), (.200, -.556), (.205, -.546), (.172, -.552), (.205, -.538), (.200, -.546)])
poly(TOP, RED, [(1.845, -.300), (1.845, .300), (2.435, .300), (2.435, -.300)]); word("CHEVRONS", TOP, (2.140, 0), (0, 1), (-1, 0), WHITE, (.500, .490))                      # on the roof, to be read from behind
word("SIXTEEN", TOP, (1.560, 0), (0, 1), (-1, 0), BLACK, (.340, .270)); poly(TOP, BLUE, [(1.300, -.215), (1.300, .215), (1.365, .215), (1.365, -.215)]); text(TOP, "Movi", (1.333, -.085), .034, (126, 196, 240), "arialbi.ttf", .120, BEHIND); text(TOP, "Star", (1.333, .060), .034, YELLOW, "arialbi.ttf", .120, BEHIND)
poly(TOP, YELLOW, [(1.735, -.215), (1.735, .215), (1.795, .215), (1.795, -.215)]); text(TOP, "RACC", (1.765, -.060), .034, BLACK, "ariblk.ttf", .170, BEHIND)

# --- Bumpers, unrolled, and the tail ---
for s in (-1, 1):
    a, b = arc(K.FRONT, .602), arc(K.FRONT, .872); word("MICHELIN", FRONT, (s * (a + b) / 2, .351), (-1, 0), (0, 1), WHITE, (b - a + .008, .056)); word("OZ", FRONT, (s * arc(K.FRONT, .805), .224), (-1, 0), (0, 1), WHITE, (.190, .080))
    a, b = arc(K.REAR, .572), arc(K.REAR, .866); word("MICHELIN", REAR, (s * (a + b) / 2, .480), (1, 0), (0, 1), WHITE, (b - a + .01, .056)); word("TOTAL", REAR, (s * (arc(K.REAR, .592) + arc(K.REAR, .842)) / 2, .350), (1, 0), (0, 1), WHITE, (arc(K.REAR, .842) - arc(K.REAR, .592), .088))
x0, y0 = FRONT(.181, .376); x1, y1 = FRONT(-.181, .288); d.rounded_rectangle((x0, y0, x1, y1), radius=int(.004 * U), fill=WHITE); q = .006 * U; d.rectangle((x0 + q, y0 + q, x1 - q, y1 - q), outline=BLACK, width=int(.0022 * U)); text(FRONT, "22 BJM 92", (0, .332), .047, BLACK, "arialbd.ttf", .300)
x0, y0 = TAIL(-.252, .775); x1, y1 = TAIL(.252, .678); d.rounded_rectangle((x0, y0, x1, y1), radius=int(.006 * U), fill=(246, 190, 20)); q = .006 * U; d.rectangle((x0 + q, y0 + q, x1 - q, y1 - q), outline=BLACK, width=int(.002 * U)); text(TAIL, "22 BJM 92", (0, .7265), .056, BLACK, "arialbd.ttf", .405)
word("CITROEN", TAIL, (-.462, .922), (1, 0), (0, 1), (70, 20, 24), (.172, .036)); word("CITROEN", TAIL, (-.463, .924), (1, 0), (0, 1), (196, 196, 198), (.170, .034)); word("XSARA", TAIL, (.500, .921), (1, 0), (0, 1), (60, 18, 22), (.150, .034)); word("XSARA", TAIL, (.499, .923), (1, 0), (0, 1), (190, 190, 192), (.150, .034))
poly(TAIL, (120, 8, 12), [(-.400, .8005), (.400, .8005), (.392, .788), (-.392, .788)])            # shadow under the handle of the boot lid

# --- Cells: see build_xsara.py ---
def fill(x, y, w, h, c): d.rectangle((x * SS, y * SS, (x + w) * SS - 1, (y + h) * SS - 1), fill=c)
CELL = lambda x, y, w, h: lambda a, b: ((x + w * a) * SS, (y + h * (1 - b)) * SS)
fill(1664, 0, 380, 60, (20, 20, 23)); word("XSARA", CELL(1664, 0, 380, 60), (.5, .52), (1, 0), (0, 1), WHITE, (.50, .80))
x, y, w, h = 1664, 70, 380, 130; fill(x, y, w, h, (150, 158, 166))                                # headlamp from its inner end: full beam, dipped beam, the clear glass of the indicator
for cx, cy, r in ((.20, .34, .30), (.50, .48, .44), (.86, .50, .30)):
    for i in range(36): q = r * (1 - i / 36); v = int(150 + 96 * (i / 36) ** .75); X, Y_ = (x + w * cx) * SS, (y + h * (1 - cy)) * SS; d.ellipse((X - q * h * 1.25 * SS, Y_ - q * h * SS, X + q * h * 1.25 * SS, Y_ + q * h * SS), fill=(v, min(255, v + 3), min(255, v + 7)))
for k in range(0, w, 7): d.line(((x + k) * SS, y * SS, (x + k) * SS, (y + h) * SS - 1), fill=(138, 146, 154), width=1)
for a in (.35, .735): d.line(((x + w * a) * SS, y * SS, (x + w * (a + .02)) * SS, (y + h) * SS - 1), fill=(112, 120, 128), width=2 * SS)
x, y, w, h = 1664, 210, 300, 190; fill(x, y, w, h, (168, 16, 20)); L = CELL(x, y, w, h)           # tail lamp from its inner end: red, with the smoked block of fog and reversing lamp
for k in range(0, h, 7): d.line((x * SS, (y + k) * SS, (x + w) * SS, (y + k) * SS), fill=(118, 8, 14), width=SS)
d.polygon([L(.62, 1), L(.74, 1), L(.70, 0), L(.50, 0)], fill=(112, 8, 14)); d.polygon([L(0, .40), L(.56, .40), L(.50, .02), L(0, .02)], fill=(136, 12, 16)); d.polygon([L(.02, .36), L(.34, .36), L(.34, .10), L(.02, .10)], fill=(190, 26, 26))
a, b = L(.10, .78), L(.64, .44); d.rounded_rectangle((a[0], a[1], b[0], b[1]), radius=14 * SS, fill=(58, 44, 44), outline=(28, 16, 18), width=2 * SS); c = L(.36, .78); d.line((c[0], a[1], c[0], b[1]), fill=(26, 18, 20), width=3 * SS)
for k in range(4, 44, 5): d.line((a[0] + k * 3 * SS, a[1] + 6 * SS, a[0] + k * 3 * SS, b[1] - 6 * SS), fill=(78, 62, 60), width=1)
x, y, n = 1664, 410, 160; fill(x, y, n, n, (244, 244, 242)); S = CELL(x, y, n, n)                 # the oil maker's sign on the end plates
for row, v in ((0, .68), (1, .07)):
    for k, c in enumerate(((36, 62, 168), (214, 30, 34), (240, 110, 30))): a = .12 + k * .265 + .03 * (1 - row); d.polygon([S(a, v), S(a + .22, v), S(a + .245, v + .25), S(a + .025, v + .25)], fill=c)
word("TOTAL", S, (.5, .505), (1, 0), (0, 1), (214, 24, 30), (.88, .29)); fill(1840, 410, 60, 60, (250, 206, 24))
for (x, y), names in (((1664, 580), ("P. Bugalski O+", "JP. Chiaroni O-")), ((1664, 690), ("JP. Chiaroni O-", "P. Bugalski O+"))):
    fill(x, y, 340, 100, GLASS)
    for k, s in enumerate(names):
        cy = y + 27 + 46 * k; [fill(x + 8 + 13 * j, cy - 15, 13, 30, c) for j, c in enumerate(((34, 64, 168), WHITE, (214, 30, 34)))]; t = ink(s, "arialbd.ttf", 272 * SS, 29 * SS); img.paste(WHITE, ((x + 56) * SS, int((cy - 14.5) * SS)), t)
img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT); print("PAINTED", OUT, "bumpers", round(2 * K.FRONT.S * PX), round(2 * K.REAR.S * PX))
