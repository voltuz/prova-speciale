"""Builds the cabin of the Impreza WRC98 and its moving parts. Run with Blender:
     blender -b --factory-startup -P tools/build_impreza_cockpit.py
Left-hand drive. Follows the three cabin photos of R19 WRC in reference/impreza/photos (evo_cabin_side, evo_cabin_driver, evo_screen);
steering wheel to brake pedal and heights over the seats from page 20 of FIA form A-5480, the cage from extension 33/21 VO.
The flat parts are painted by paint_impreza_dash.py. Also writes game/data/cockpit_impreza.json, with the bars of the screen that the
game lights up.
"""
import bpy, json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
import build_cockpit as kit
import build_impreza
from carkit import find_flicker, find_gaps, report_flicker, report_gaps
from build_cockpit import inner

DX, DZ = -.36, .800                 # driver's centre line, dash face
EYE = (DX, 1.095, 1.420)
WHEEL, TILT = (DX, .792, .985), -23
LEVER = (.000, .425, 1.070)
kit.CENTRE = (0, .90, 1.45)
CELL = {"left": (0, 0, 138, 186), "right": (144, 0, 138, 186), "screen": (290, 0, 384, 288), "breakers": (0, 192, 270, 142), "trip": (680, 0, 200, 104), "lcd": (680, 110, 110, 66),
        "radio": (680, 182, 200, 60), "carbon": (890, 0, 128, 128), "strip": (300, 300, 200, 40), "maker": (510, 300, 160, 46), "warning": (800, 110, 60, 60), "net": (890, 134, 128, 100), "seat": (680, 250, 160, 40)}
PM = 1200                           # texture pixels per metre on the dash; the screen has more
SCREEN = (DX - .078, .748, .156, .117)   # lower left corner and size

def uv(name, u, v): x, y, w, h = CELL[name]; return (x + w * u) / 1024, 1 - (y + h * (1 - v)) / 1024
def patch(m, name, x, y, z, w=None, h=None, tilt=0.0, mat="dial"):
    """One cell of the texture facing the driver, lower left corner at x, y. tilt moves the top away. "dial" glows with the headlights,
    "weave" is the same texture without that."""
    W, H = CELL[name][2] / PM if w is None else w, CELL[name][3] / PM if h is None else h
    m.face(mat, [(x, y, z), (x + W, y, z), (x + W, y + H, z - tilt), (x, y + H, z - tilt)], (x + W / 2, y + H / 2, z - 1), uv=[uv(name, 0, 0), uv(name, 1, 0), uv(name, 1, 1), uv(name, 0, 1)])
    return W, H
def carbon(m, pts, away):
    """A piece of carbon fibre: the weave keeps about the same size everywhere."""
    o = V(pts[0]); a = (V(pts[1]) - o).normalized(); n = a.cross(V(pts[2]) - o).normalized(); b = n.cross(a); q = [((V(p) - o).dot(a), (V(p) - o).dot(b)) for p in pts]
    lo = [min(k[i] for k in q) for i in (0, 1)]; size = max(max(k[i] for k in q) - lo[i] for i in (0, 1)); f = min(1, size / .16) / size
    m.face("weave", pts, away, uv=[uv("carbon", (x - lo[0]) * f, (y - lo[1]) * f) for x, y in q])
def frame(m, mat, x, y, w, h, z0, z1, t=.012):
    """A raised border around a rectangle."""
    for lo, hi in (((x - t, y - t, z0), (x + w + t, y, z1)), ((x - t, y + h, z0), (x + w + t, y + h + t, z1)), ((x - t, y, z0), (x, y + h, z1)), ((x + w, y, z0), (x + w + t, y + h, z1))): m.box(mat, lo, hi)
def knob(m, mat, x, y, z, r, l, cap=None): m.tube("switch", (x, y, z), (x, y, z + l), r, r * .9, 9); m.disc(cap or mat, (x, y, z + l), r * .9, (0, 0, 1), 9)
def toggle(m, x, y, z): m.tube("belt", (x, y, z), (x, y, z + .008), .0105, .0105, 8, cap="belt"); m.tube("alu", (x, y, z + .008), (x - .010, y + .006, z + .030), .003, .0045, 5, cap="alu")
def vent(m, x0, y0, x1, y1, z, n=6):
    m.box("switch", (x0, y0, z - .02), (x1, y1, z)); frame(m, "pad", x0, y0, x1 - x0, y1 - y0, z - .01, z + .006, .005)
    for k in range(n): y = y0 + (y1 - y0) * (k + .5) / n; m.box("pad", (x0 + .002, y - .002, z), (x1 - .002, y + .003, z + .005))

def normal(mesh, k):
    ps = [mesh.verts[i] for i in mesh.faces[k]]; n = V((0, 0, 0))
    for a, b in zip(ps, ps[1:] + ps[:1]): n += (a - ps[0]).cross(b - ps[0])
    return n.normalized() * .1

# --- What the screen shows: every bar as four corners, from the lower left of the glass in shares of its size ---
def steps(xs, v): return next(a[1] + (b[1] - a[1]) * (v - a[0]) / (b[0] - a[0]) for a, b in zip(xs, xs[1:]) if a[0] <= v <= b[0])
REV, SPEED = [(3000, .017), (4000, .105), (5000, .215), (6000, .330), (7000, .465), (8000, .625)], [(0, .015), (50, .105), (100, .225), (150, .365), (200, .525), (230, .605)]
def sweep(xs, lo, hi, n, over, under):
    """Bars that climb along a curve: over and under give the height of its two edges."""
    out = []
    for k in range(n):
        a, b = (steps(xs, lo + (hi - lo) * t / n) for t in (k, k + 1)); a, b = a + (b - a) * .10, b - (b - a) * .10; out.append([a, over(a), b, over(b), a, under(a), b, under(b)])
    return out
def wedge(u, v, n=10, w=.185, h=.045): return [[u + w * (k + .08) / n, v + h * (.25 + .75 * k / n), u + w * (k + .92) / n, v + h * (.25 + .75 * (k + 1) / n), u + w * (k + .08) / n, v, u + w * (k + .92) / n, v] for k in range(n)]
curve = lambda x, x1, y0, y1, p: y0 + (y1 - y0) * math.sin(math.pi / 2 * min(1, max(0, x / x1)) ** p)
BARS = [
    dict(name="rev", **{"from": 3000, "to": 8000}, quads=sweep(REV, 3000, 8000, 25, lambda u: curve(u, .62, .585, .885, .85), lambda u: curve(u, .34, .455, .690, 1.0))),
    dict(name="speed", **{"from": 0, "to": 230}, quads=sweep(SPEED, 0, 230, 23, lambda u: curve(u, .62, .240, .470, .8), lambda u: curve(u, .55, .150, .335, .9))),
    dict(name="shift", **{"from": 5900, "to": 7150}, quads=[[u, .955, u + .046, .955, u, .900, u + .046, .900] for u in (.375 + .052 * k for k in range(5))]),
    dict(name="boost", **{"from": 0, "to": 2}, quads=wedge(.045, .845)), dict(name="water", **{"from": 40, "to": 120}, quads=wedge(.640, .590)),
    dict(name="oil", **{"from": 0, "to": 80}, quads=wedge(.640, .475)), dict(name="oiltemp", **{"from": 40, "to": 140}, quads=wedge(.640, .360)),
]

def cabin():
    m = Mesh(); w = .712
    glass = [(0, .8685, .322), (.36, .862, .372), (.60, .852, .450), (.725, .838, .545)]                 # the lower edge of the screen
    # --- Dash top, running to the screen ---
    base = [(0, .853, .358), (.36, .847, .408), (.60, .838, .486), (.710, .824, .575)]; edge = [(x, .893, DZ) for x in (0, .36, .60, .710)]
    for i in range(3):
        m.sym("pad", [base[i], base[i + 1], edge[i + 1], edge[i]], (0, 0, .6)); under = lambda p: (p[0], p[1] - .030, p[2] - .130); m.sym("switch", [base[i], base[i + 1], under(base[i + 1]), under(base[i])], (0, 0, .6))
        over = lambda p: (p[0], p[1] + .0015, p[2] - .002); m.sym("pad", [base[i], base[i + 1], over(glass[i + 1]), over(glass[i])], (base[i][0], 0, .3))
    m.face("lining", [(-w, .893, DZ - .024), (w, .893, DZ - .024), (w, .640, DZ - .024), (-w, .640, DZ - .024)], (0, .8, 0)); m.face("pad", [(-w, .893, DZ), (w, .893, DZ), (w, .880, DZ - .024), (-w, .880, DZ - .024)], (0, 2, DZ))
    # --- Hood over the instruments, one flat arch ---
    N = 12; arc = lambda t, drop=0.0: (DX + (.262 - drop) * -math.cos(math.pi * t), .846 + (.098 - drop) * math.sin(math.pi * t) ** .55); hood = [arc(i / N) for i in range(N + 1)]; lip = [arc(i / N, .013) for i in range(N + 1)]
    for i in range(N):
        (x0, y0), (x1, y1), (u0, v0), (u1, v1) = hood[i], hood[i + 1], lip[i], lip[i + 1]; f = lambda x, y: (x, max(.872, min(y, .884)), .620)
        m.face("pad", [f(x0, y0), f(x1, y1), (x1, y1, .862), (x0, y0, .862)], (DX, .5, .75)); m.face("pad", [(x0, y0, .862), (x1, y1, .862), (u1, v1, .862), (u0, v0, .862)], (DX, .8, 0)); m.face("switch", [(u0, v0, .862), (u1, v1, .862), (u1, v1, DZ - .020), (u0, v0, DZ - .020)], (DX, 3, .82))
    # --- Instruments: a panel of switches on each side of a deep well with the screen ---
    low = .728; top_ = lambda x: next(v0 + (v1 - v0) * (x - u0) / (u1 - u0) for (u0, v0), (u1, v1) in zip(lip, lip[1:]) if u0 <= x <= u1 + 1e-9)
    sx, sy, sw, sh = SCREEN; x0, x1 = DX - .110, DX + .110; zs, zf = DZ - .012, DZ + .022
    carbon(m, [(x0, low, zs - .002), (x1, low, zs - .002), (x1, top_(x1), zs - .002), (DX, top_(DX), zs - .002), (x0, top_(x0), zs - .002)], (DX, .8, 0)); patch(m, "screen", sx, sy, zs + .002, sw, sh); frame(m, "switch", sx, sy, sw, sh, zs - .004, zs + .008, .006)
    for s, name in ((-1, "left"), (1, "right")):
        a, b = DX + s * .110, DX + s * .232; xs = [a + (b - a) * k / 5 for k in range(6)]; ring = [(x, top_(x) - .002) for x in xs]
        carbon(m, [(a, low, zf), (b, low, zf)] + [(x, y, zf) for x, y in ring[::-1]], ((a + b) / 2, .8, 0))
        for p, q in zip([(b, low), (a, low)] + ring, [(a, low)] + ring[:1] + ring[1:] + [(b, low)]): carbon(m, [(*p, zf), (*q, zf), (*q, zs - .004), (*p, zs - .004)], ((a + b) / 2, .79, zf - .02)) if p != q else None
        c = min(a, b) + (.004 if s < 0 else .003); patch(m, name, c, low + .004, zf + .003, .115, .148)
        at = lambda px, py: (c + px / 138 * .115, low + .004 + (186 - py) / 186 * .148, zf + .0035)
        if s < 0:
            for px, py in ((58, 40), (104, 40)): knob(m, "belt", *at(px, py), .0095, .020, "belt")
            knob(m, "switch", *at(38, 92), .0135, .010, "pad"); toggle(m, *at(98, 88)); toggle(m, *at(38, 146)); toggle(m, *at(98, 146))
        else:
            for px, py in ((36, 60), (90, 60)): knob(m, "white", *at(px, py), .0115, .020, "white")
            for px, py in ((36, 112), (90, 112)): knob(m, "belt", *at(px, py), .0115, .020, "belt")
            for px, c_ in ((26, "belt"), (66, "belt"), (106, "gold")): x, y, z = at(px, 158); m.tube("alu", (x, y, z), (x, y, z + .006), .0085, .0085, 8); m.disc(c_, (x, y, z + .0065), .0068, (0, 0, 1), 8)
    # Carbon surround, stalk and steering column
    for s in (-1, 1): carbon(m, [(DX + s * .232, low - .030, DZ + .004), (DX + s * .262, low - .030, DZ + .004), (DX + s * .262, .850, DZ + .004), (DX + s * .232, .880, DZ + .004)], (DX, .8, 0))
    carbon(m, [(DX - .262, low, DZ + .004), (DX + .262, low, DZ + .004), (DX + .262, low - .034, DZ + .012), (DX - .262, low - .034, DZ + .012)], (DX, .8, 0)); carbon(m, [(DX - .262, low - .034, DZ + .012), (DX + .262, low - .034, DZ + .012), (DX + .262, low - .040, DZ - .022), (DX - .262, low - .040, DZ - .022)], (DX, 2, DZ))
    for k, x in enumerate((.080, .115, .150)): m.tube("switch", (DX + x, low - .016, DZ + .008), (DX + x, low - .016, DZ + .020), .007, .006, 7, cap="belt" if k else "alu")
    m.tube("fan", (DX, .715, .70), (DX, .762, .935), .034, .030, 9); carbon(m, [(DX - .055, .748, .80), (DX + .055, .748, .80), (DX + .045, .778, .915), (DX - .045, .778, .915)], (DX, .5, .86)); m.tube("switch", (DX - .030, .772, .905), (DX - .150, .788, .890), .009, .012, 7, cap="switch"); m.tube("alu", (DX, .7625, .9365), (DX, .789, .974), .027, .025, 9)
    # Left end of the dash with its vent
    m.box("pad", (-w, .700, DZ - .024), (DX - .262, .893, DZ + .006)); vent(m, -.695, .780, -.632, .862, DZ + .008)
    for k in range(9): x = -.56 + .028 * k; m.tube("switch", (x, .690, DZ - .03), (x + .02, .640 - .012 * (k % 3), DZ - .10), .006, .006, 4)      # the loom that hangs open below
    # --- Centre console of carbon: vents, knobs, breakers, radio ---
    cw = .118; z0, z1 = DZ + .034, DZ + .062; lean = lambda y: z1 + (z0 - z1) * (y - .46) / .43
    carbon(m, [(-cw, .46, z1), (cw, .46, z1), (cw, .890, z0), (-cw, .890, z0)], (0, .7, 0)); carbon(m, [(-cw, .890, z0), (cw, .890, z0), (cw, .893, DZ), (-cw, .893, DZ)], (0, .5, z0))
    for s in (-1, 1): carbon(m, [(s * cw, .46, z1), (s * cw, .890, z0), (s * cw, .890, DZ - .03), (s * cw, .46, DZ - .03)], (0, .7, DZ))
    for x in (-.094, .012): vent(m, x, .788, x + .082, .872, lean(.83) + .004, 7)
    knob(m, "belt", -.070, .752, lean(.752), .021, .020, "belt"); m.disc("white", (-.070, .752, lean(.752) + .0212), .011, (0, 0, 1), 8); m.tube("switch", (.002, .752, lean(.752)), (.002, .752, lean(.752) + .006), .019, .018, 12, cap="pad"); knob(m, "switch", .072, .752, lean(.752), .021, .024, "switch"); m.box("alu", (.070, .752, lean(.752) + .024), (.074, .770, lean(.752) + .026))
    bw, bh = .214, .1125; by = .606; patch(m, "breakers", -bw / 2, by, lean(by) + .004, bw, bh, (z1 - z0) * bh / .43)
    for row in (0, 1):
        for k in range(8): x = -bw / 2 + bw * (22 + k * 32) / 270; y = by + bh * (142 - (48 if row == 0 else 108)) / 142; m.tube("switch", (x, y, lean(y) + .003), (x, y, lean(y) + .012), .0068, .0062, 7, cap="switch" if (k * 5 + row * 3) % 7 == 0 else "belt")
    m.box("switch", (-.086, .528, lean(.55) - .01), (.086, .586, lean(.55) + .026)); patch(m, "radio", -.083, .531, lean(.55) + .028, .166, .052)
    m.box("white", (-.060, .474, lean(.49)), (-.036, .506, lean(.49) + .020)); m.box("belt", (-.060, .484, lean(.49) + .020), (-.036, .496, lean(.49) + .022)); patch(m, "warning", .022, .472, lean(.49) + .003, .044, .044, mat="weave")
    m.box("switch", (cw + .002, .560, DZ + .000), (cw + .040, .640, DZ + .050), False, .8)                                                       # handset with its coiled lead
    lead = [(cw + .020 - .085 * math.sin(math.pi * t) * .4 + .010 * math.sin(t * 56), .560 - .150 * math.sin(math.pi * t) - .06 * t, DZ + .055 + .045 * t + .010 * math.cos(t * 56)) for t in (i / 24 for i in range(25))]
    for a, b in zip(lead, lead[1:]): m.tube("switch", a, b, .005, .005, 4)
    # --- Co-driver's side: padded roll with a carbon board in the hollow of the airbag ---
    zb = DZ + .036; px0, px1, py0, py1 = .205, .590, .735, .850
    m.box("pad", (cw + .016, .690, DZ - .024), (w, .868, zb)); m.face("pad", [(cw + .016, .868, zb), (w, .868, zb), (w, .893, DZ), (cw + .016, .893, DZ)], (0, .5, DZ))
    frame(m, "pad", px0, py0, px1 - px0, py1 - py0, zb - .01, zb + .016, .018); carbon(m, [(px0, py0, zb + .002), (px1, py0, zb + .002), (px1, py1, zb + .002), (px0, py1, zb + .002)], (.4, .8, 0))
    for k in range(5): m.tube("switch", (.226 + k * .020, .788, zb), (.226 + k * .020, .788, zb + .014), .0068, .006, 7, cap="belt" if k in (2, 3) else "switch")
    for x, y in ((.216, .840), (.580, .840), (.580, .746), (.300, .746)): m.tube("alu", (x, y, zb), (x, y, zb + .005), .004, .004, 6, cap="alu")
    m.box("switch", (.352, .764, zb), (.524, .852, zb + .040)); patch(m, "trip", .355, .767, zb + .042, .166, .082); m.box("switch", (.420, .702, zb), (.516, .760, zb + .034)); patch(m, "lcd", .423, .705, zb + .036, .090, .052)
    m.tube("switch", (.555, .745, zb), (.555, .745, zb + .022), .010, .010, 8, cap="alu"); m.box("amber", (cw + .024, .700, zb), (cw + .052, .752, zb + .018))                 # orange escape hammer
    m.box("lining", (.200, .640, DZ - .02), (.610, .652, DZ + .125)); m.face("white", [(.215, .654, DZ + .04), (.595, .654, DZ + .04), (.595, .654, DZ + .120), (.215, .654, DZ + .120)], (.4, 0, DZ))
    for x in (.198, .612): m.face("switch", [(x, .638, DZ + .037), (x, .690, DZ + .037), (x, .660, DZ + .127), (x, .638, DZ + .127)], both=True)
    # --- Shell ---
    # The inside of the body itself, painted blue like the outside: window frames, pillars, roof, sides. The very same corners, turned
    # round, so there is no crack to look through.
    hull = build_impreza.body()
    for k in hull.shell: m.face("tube", [tuple(hull.verts[i]) for i in reversed(hull.faces[k])], tuple(sum((hull.verts[i] for i in hull.faces[k]), V((0, 0, 0))) / len(hull.faces[k]) + normal(hull, k)))
    gt = [(0, 1.264, 1.045), (.22, 1.260, 1.052), (.40, 1.245, 1.072), (.500, 1.214, 1.100)]              # the sun strip seen through the glass, lettering reversed
    q = lambda i, t: tuple(u + (v - u) * t for u, v in zip(glass[abs(i)], gt[abs(i)])); sx_ = lambda i, t: ((-1 if i < 0 else 1) * q(i, t)[0], q(i, t)[1] - .006, q(i, t)[2] + .006); span = q(3, .95)[0]
    for i in range(-3, 3): u = lambda p: min(max(.5 + p[0] / span / 2, 0), 1); m.face("weave", [sx_(i, .905), sx_(i + 1, .905), sx_(i + 1, .985), sx_(i, .985)], (0, 1.6, .2), uv=[uv("strip", u(p), v) for p, v in ((sx_(i, .945), 0), (sx_(i + 1, .945), 0), (sx_(i + 1, .945), 1), (sx_(i, .945), 1))])
    inner(m, "tube", [(.704, .840, .552), (.482, 1.206, 1.108), (.494, 1.208, 1.145), (.720, .842, .605)])   # windscreen pillars
    # Doors: grey rail and card, carbon below, with a net; behind them bare blue metal
    for s in (-1, 1):
        k = lambda x, y, z: (s * x, y, z); away = (s * 3, .6, 1.2)
        m.face("dash", [k(.722, .842, .600), k(.726, .868, 1.780), k(.748, .800, 1.780), k(.748, .790, .600)], away); m.face("cloth", [k(.748, .790, .600), k(.748, .800, 1.780), k(.762, .620, 1.780), k(.762, .610, .600)], away)
        carbon(m, [k(.762, .610, .600), k(.762, .620, 1.780), k(.745, .200, 1.780), k(.745, .200, .600)], away); m.face("weave", [k(.752, .590, .86), k(.752, .590, 1.10), k(.746, .420, 1.10), k(.746, .420, .86)], away, uv=[uv("net", 0, 1), uv("net", 1, 1), uv("net", 1, 0), uv("net", 0, 0)])
        m.box("switch", (min(s * .728, s * .760), .690, .760), (max(s * .728, s * .760), .745, .900)); m.tube("switch", k(.735, .660, 1.080), k(.735, .650, 1.420), .026, .026, 8, cap="switch"); m.face("dash", [k(.722, .842, .600), k(.748, .790, .600), k(.745, .200, .600), k(.715, .200, .560), k(.712, .820, .575)], (s * .73, .5, 3))
        m.face("tube", [k(.726, .868, 1.780), k(.748, .800, 1.780), k(.762, .620, 1.780), k(.745, .200, 1.780), k(.80, .200, 1.785), k(.80, .860, 1.785)], (s * .76, .5, 3))
    m.sym("tube", [(0, .932, 2.855), (.30, .930, 2.845), (.60, .925, 2.800), (.700, .885, 2.790), (.800, .55, 2.780), (.745, .190, 2.780), (0, .190, 2.780)], (0, .6, 9)); m.sym("tube", [(0, .932, 2.855), (.30, .930, 2.845), (.60, .925, 2.800), (.60, .937, 2.826), (.52, .9392, 2.846), (.30, .9452, 2.869), (0, .9492, 2.881)], (0, 0, 2.7))
    m.sym("floor", [(0, .190, .48), (.76, .190, .48), (.76, .190, 2.78), (0, .190, 2.78)], (0, 0, 1)); [m.sym("tube", [(.745, .190, a), (x, .279, a), (y, .279, b), (.745, .190, b)], (.90, 0, a)) for (a, x), (b, y) in (lambda k: zip(k, k[1:]))([(.48, .811), (1.05, .813), (1.65, .816), (2.00, .821), (2.14, .821), (2.78, .800)])]
    m.face("tube", [(-.80, .19, .505), (.80, .19, .505), (.80, .84, .555), (-.80, .84, .555)], (0, .5, -1)); m.sym("tube", [(.80, .19, .505), (.80, .84, .555), (.712, .82, .60), (.715, .19, .60)], (.9, .5, .3), both=True)
    m.box("tube", (-.112, .190, .50), (.112, .372, 2.50)); m.box("lining", (.50, .19, .50), (.74, .52, .70), True); m.box("tube", (.45, .19, 2.06), (.84, .765, 2.79), True)          # tunnel, wheel arches
    carbon(m, [(.13, .194, .98), (.70, .194, .98), (.70, .200, .74), (.13, .200, .74)], (.4, 0, .9)); carbon(m, [(.13, .200, .74), (.70, .200, .74), (.70, .52, .575), (.13, .52, .575)], (.4, .2, 0))                                                  # co-driver's foot board
    for x in (.24, .33): m.tube("switch", (x, .31, .690), (x, .322, .706), .014, .013, 8, cap="switch")
    m.tube("tyre", (0, .33, 2.40), (0, .52, 2.40), .31, .31, 14, cap="tyre"); m.tube("belt", (.215, .262, 1.000), (.500, .262, 1.000), .055, .055, 10, cap="belt"); m.tube("alu", (.300, .262, 1.000), (.316, .262, 1.000), .0565, .0565, 10); m.tube("switch", (.180, .262, 1.000), (.215, .262, 1.000), .018, .030, 7, cap="switch")
    # --- Roll cage, blue; padded beside the heads ---
    for a, b, r in (((.688, .800, .625), (.486, 1.203, 1.125), .021), ((.486, 1.203, 1.125), (.508, 1.240, 1.640), .021), ((.508, 1.240, 1.640), (.690, .840, 1.660), .021), ((.690, .840, 1.660), (.715, .200, 1.670), .021), ((.688, .800, .625), (.700, .200, .690), .021),
                    ((.500, 1.236, 1.660), (.610, .720, 2.520), .019), ((.700, .560, .660), (.708, .300, 1.650), .019), ((.700, .300, .680), (.708, .620, 1.650), .019)): m.tube("tube", a, b, r, r, 8, True)
    for a, b, r in (((-.486, 1.205, 1.125), (-.27, 1.246, 1.120), .018), ((-.27, 1.246, 1.120), (.27, 1.246, 1.120), .018), ((.27, 1.246, 1.120), (.486, 1.205, 1.125), .018), ((-.508, 1.244, 1.640), (.508, 1.244, 1.640), .021), ((-.690, .800, 1.662), (.690, .800, 1.662), .019), ((-.500, 1.225, 1.652), (.705, .330, 1.668), .019), ((-.705, .330, 1.668), (.500, 1.225, 1.652), .019), ((-.500, 1.225, 1.665), (.600, .720, 2.520), .017), ((-.600, .720, 2.520), (.500, 1.225, 1.665), .017)): m.tube("tube", a, b, r, r, 8)
    m.tube("pad", (.518, 1.218, 1.6411), (.650, .928, 1.6556), .040, .040, 8, True, cap="pad"); m.tube("pad", (.500, 1.206, 1.250), (.505, 1.222, 1.520), .034, .034, 8, True, cap="pad")
    # --- Seats and harnesses ---
    dy, dz = -.045, .030
    for x in (DX, -DX):
        for s in (-1, 1):
            C = lambda a, y, z: (x + s * a, y + dy, z + dz); seat = m.face
            seat("cloth", [C(0, .455, 1.02), C(.18, .475, 1.02), C(.18, .435, 1.42), C(0, .405, 1.42)], (x, 0, 1.2))
            seat("cloth", [C(.18, .475, 1.02), C(.245, .560, 1.06), C(.245, .600, 1.42), C(.18, .435, 1.42)], (x + s, .2, 1.2))
            carbon(m, [C(.245, .560, 1.06), C(.258, .260, 1.06), C(.258, .260, 1.52), C(.245, .600, 1.42)], (x, .4, 1.2))
            seat("cloth", [C(0, .405, 1.42), C(.18, .435, 1.42), C(.205, .88, 1.585), C(0, .88, 1.610)], (x, .6, 2.2))
            seat("cloth", [C(.18, .435, 1.42), C(.245, .600, 1.42), C(.265, .90, 1.510), C(.205, .88, 1.585)], (x + s, .6, 2.0))
            seat("cloth", [C(0, .88, 1.610), C(.205, .88, 1.585), C(.150, 1.170, 1.625), C(0, 1.185, 1.635)], (x, 1.0, 2.2))
            seat("cloth", [C(.205, .88, 1.585), C(.265, .90, 1.510), C(.185, 1.150, 1.570), C(.150, 1.170, 1.625)], (x + s, 1.0, 2.0))
            carbon(m, [C(0, .26, 1.60), C(.258, .26, 1.52), C(.265, .90, 1.515), C(.185, 1.150, 1.575), C(0, 1.185, 1.640)], (x, .8, 1.0))
            seat("belt", [C(.050, .90, 1.592), C(.112, .90, 1.586), C(.062, .52, 1.416), C(.012, .52, 1.416)], (x, .5, 2.2)); seat("belt", [C(.02, .492, 1.330), C(.02, .480, 1.385), C(.235, .590, 1.410), C(.235, .600, 1.355)], (x, 0, 1.3))
            if x < 0: seat("gold", [C(.09, .5330, 1.341), C(.09, .5210, 1.392), C(.15, .5520, 1.400), C(.15, .5640, 1.347)], (x, 0, 1.3))
        m.face("cloth", [(x - .18, .475 + dy, 1.02 + dz), (x + .18, .475 + dy, 1.02 + dz), (x + .20, .26 + dy, 1.03 + dz), (x - .20, .26 + dy, 1.03 + dz)], (x, .4, 2)); m.tube("alu", (x, .500 + dy, 1.375 + dz), (x, .528 + dy, 1.355 + dz), .034, .032, 10, cap="alu")
        patch(m, "seat", x - .060, 1.075, 1.642, .120, .030, -.004, "weave")
    # --- Pedals, foot rests, lever and handbrake ---
    for x, tall, tilt in ((-.580, .120, 0), (-.465, .070, 0), (-.365, .070, 0), (-.275, .110, .02)):   # rest, clutch, brake, throttle
        P = lambda u, t: (x - .030 + .060 * u + tilt * t, .33 + tall * t, .665 - .034 * t); m.face("alu", [P(0, 0), P(1, 0), P(1, 1), P(0, 1)], (x, .33, 0)); m.tube("switch", (x, .35 + tall, .625), (x, .66, .64), .008, .008, 5)
        for u in (.25, .75):
            for t in (.2, .5, .8): c = P(u, t); m.disc("well", (c[0], c[1] + .003, c[2] + .002), .006, (0, .3, 1), 6)
    A = lambda u, t: (-.218 + .085 * u, .24 + .26 * t, .775 - .06 * t); m.face("alu", [A(0, 0), A(1, 0), A(1, 1), A(0, 1)], (-.17, .3, 0))                                         # drilled plate beside the tunnel
    for i in range(2):
        for j in range(5): c = A(.27 + .46 * i, .12 + .19 * j); m.disc("well", (c[0], c[1] + .001, c[2] + .004), .012, (0, .23, .97), 8)
    x, y, z = LEVER
    for k in range(6): r = .072 - .0098 * k; m.tube("dash", (x, .372 + k * .012, z), (x, .381 + k * .012, z), r, r - .003, 10); m.tube("pad", (x, .381 + k * .012, z), (x, .384 + k * .012, z), r - .003, r - .0098, 10)
    m.tube("switch", (.070, .400, 1.500), (.064, .428, 1.340), .013, .013, 7, cap="switch"); m.tube("alu", (.066, .420, 1.390), (.064, .432, 1.310), .017, .017, 8); m.tube("switch", (.064, .428, 1.340), (.058, .560, 1.150), .012, .016, 8, cap="switch"); m.box("metal", (.040, .372, 1.330), (.092, .402, 1.520))   # hydraulic handbrake
    return m

def steering_wheel():
    """Faces +z, toward the driver. Suede rim and a dark plate with three spokes."""
    m = Mesh(); R, r, N, K = .172, .0165, 28, 7
    P = lambda i, k: ((R + r * math.cos(math.tau * k / K)) * math.cos(math.tau * i / N), (R + r * math.cos(math.tau * k / K)) * math.sin(math.tau * i / N), r * math.sin(math.tau * k / K))
    for i in range(N):
        c = (R * math.cos(math.tau * (i + .5) / N), R * math.sin(math.tau * (i + .5) / N), 0)
        for k in range(K): m.face("switch", [P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1)], c)
    e = R - .010
    for s in (-1, 1):
        m.face("fan", [(s * .058, .034, -.026), (s * e, .030, 0), (s * e, -.018, 0), (s * .062, -.030, -.026)], (0, 0, -1), both=True); m.face("switch", [(s * .118, .0325, -.0085), (s * e, .032, .002), (s * e, -.020, .002), (s * .118, -.0255, -.0085)], (0, 0, -1))
    m.face("fan", [(-.058, .034, -.026), (0, .045, -.026), (.058, .034, -.026), (.062, -.030, -.026), (.034, -.062, -.026), (-.034, -.062, -.026), (-.062, -.030, -.026)], (0, 0, -1), both=True)
    m.face("fan", [(-.034, -.062, -.026), (.034, -.062, -.026), (.024, -e, 0), (-.024, -e, 0)], (0, 0, -1), both=True); m.face("switch", [(-.0285, -.118, -.0085), (.0285, -.118, -.0085), (.026, -e, .002), (-.026, -e, .002)], (0, 0, -1))
    m.face("dial", [(-.006, -.0650, -.0215), (.030, -.0650, -.0215), (.030, -.0530, -.0215), (-.006, -.0530, -.0215)], (0, 0, -1), uv=[uv("maker", 0, 0), uv("maker", 1, 0), uv("maker", 1, 1), uv("maker", 0, 1)])
    for i in range(6): a = math.tau * (i + .5) / 6; m.disc("switch", (.040 * math.cos(a), .040 * math.sin(a), -.0235), .0045, (0, 0, 1), 6)
    m.tube("switch", (0, 0, -.034), (0, 0, -.016), .030, .026, 12, cap="well"); m.tube("alu", (0, 0, -.016), (0, 0, -.004), .011, .011, 6, cap="alu")
    return m

def lever():
    """A tall steel shaft with the ring that frees reverse, and a black ball with a turquoise cap."""
    m = Mesh(); m.tube("switch", (0, 0, 0), (0, .150, -.018), .010, .009, 8); m.tube("switch", (0, .140, -.017), (0, .146, -.0175), .020, .020, 10, cap="switch"); m.tube("alu", (0, .150, -.018), (0, .205, -.025), .008, .008, 7); m.tube("alu", (0, .188, -.0228), (0, .198, -.0241), .012, .012, 6, cap="alu")
    c = V((0, .240, -.029)); r = .029; rows = [[(c.x + r * math.sin(math.pi * i / 6) * math.cos(math.tau * k / 10), c.y + 1.12 * r * math.cos(math.pi * i / 6), c.z + r * math.sin(math.pi * i / 6) * math.sin(math.tau * k / 10)) for k in range(10)] for i in range(7)]
    for a, b in zip(rows, rows[1:]):
        for k in range(10): m.face("switch", [a[k], a[(k + 1) % 10], b[(k + 1) % 10], b[k]], tuple(c))
    m.disc("tape", (0, c.y + 1.12 * r + .001, c.z), .014, (0, 1, 0), 9)
    return m

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, mesh, deg, file in (("ImprezaCockpit", cabin(), 30, "impreza_cockpit"), ("ImprezaSteeringWheel", steering_wheel(), 60, "impreza_steering_wheel"), ("ImprezaGearLever", lever(), 60, "impreza_gear_lever")):
        ob = mesh.build(name, deg); export(ob, os.path.join(ROOT, "game", "models", file + ".glb")); report_flicker(name, find_flicker(ob))
        if name == "ImprezaCockpit": report_gaps(find_gaps(ob, build_impreza.body().build("Hull"), EYE))
    sx, sy, sw, sh = SCREEN; place = lambda quads: [[round((sx + sw * v) if i % 2 == 0 else (sy + sh * v), 5) for i, v in enumerate(q)] for q in quads]
    json.dump({"eye": EYE, "wheel": WHEEL, "wheelTilt": TILT, "lever": LEVER, "gauges": [], "barsAt": DZ - .012 + .0032, "bars": [{**b, "quads": place(b["quads"])} for b in BARS]},
              open(os.path.join(ROOT, "game", "data", "cockpit_impreza.json"), "w"))
