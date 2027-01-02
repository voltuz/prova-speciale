"""Builds the cabin of the Citroen Xsara Kit Car and its moving parts. Run with Blender:
     blender -b --factory-startup -P tools/build_xsara_cockpit.py
Left-hand drive. The dashboard keeps the moulding of the road car (photo X on page 18 of FIA form A-5583): one wide hood over instruments and
middle vents, a plain half before the co-driver. What the works team put in follows photos of a car built to the same rules
(reference/xsara/photos/f55718041645, f55717825519): a screen instead of dials, an aluminium board with switches, a tall lever for the
sequential gearbox beside the steering wheel, black seats with red belts, door panels of carbon. The silver cage follows pages 22 and 63 of the form
and f52356946420, which shows the boot of the very car with its spare wheel. What the screen shows is an estimate.
The flat parts are painted by paint_xsara_dash.py. Also writes game/data/cockpit_xsara.json, with the fields of the screen that the game lights up.
"""
import bpy, json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
import build_xsara, xsara_shape as K
from carkit import find_flicker, find_gaps, report_flicker, report_gaps
from shapekit import smooth

DX, DZ = -.370, .735                 # driver's centre line, dash face
EYE = (DX, 1.072, 1.335)
WHEEL, TILT = (DX, .806, .895), -22
LEVER = (-.085, .345, .905)
CELL = {"screen": (0, 0, 560, 240), "board": (570, 0, 300, 250), "trip": (0, 250, 300, 130), "weave": (310, 260, 256, 256), "badge": (880, 0, 128, 128), "strip": (0, 390, 300, 40), "plate": (0, 440, 300, 60), "label": (880, 140, 128, 50), "vent": (570, 260, 200, 110)}
PW, PH = .224, .096; PX, PY, PZ = DX - PW / 2, .7985, DZ - .020     # the screen: size, lower left corner, distance
LEAN = .012                          # its top lies further away
FLOOR = .185

# Fields of the screen that light up: corners as shares of it (across, up): top left, top right, lower left, lower right
def row(u0, u1, n, over, under, gap=.16): d = (u1 - u0) / n; return [[u0 + d * k, over(k / n), u0 + d * (k + 1 - gap), over((k + 1) / n), u0 + d * k, under(k / n), u0 + d * (k + 1 - gap), under((k + 1) / n)] for k in range(n)]
BARS = [dict(name="rev", **{"from": 2000, "to": 9000}, colour="ffc23c", quads=row(.05, .95, 35, lambda t: .66 + .20 * min(t / .55, 1) ** .8, lambda t: .52)),
        dict(name="shift", **{"from": 8000, "to": 8700}, colour="ff3a24", quads=row(.30, .70, 7, lambda t: .975, lambda t: .905, .30)),
        dict(name="water", **{"from": 40, "to": 120}, colour="57d2c8", quads=row(.05, .30, 10, lambda t: .28, lambda t: .17)), dict(name="oiltemp", **{"from": 40, "to": 140}, colour="57d2c8", quads=row(.375, .625, 10, lambda t: .28, lambda t: .17)), dict(name="oil", **{"from": 0, "to": 90}, colour="57d2c8", quads=row(.70, .95, 10, lambda t: .28, lambda t: .17))]

def uv(name, u, v): x, y, w, h = CELL[name]; return (x + w * u) / 1024, 1 - (y + h * (1 - v)) / 1024
def patch(m, name, corners, away, mat="dial"):
    """One cell of the texture on four corners: lower left, lower right, upper right, upper left."""
    m.face(mat, corners, away, uv=[uv(name, 0, 0), uv(name, 1, 0), uv(name, 1, 1), uv(name, 0, 1)])
def normal(mesh, k):
    ps = [mesh.verts[i] for i in mesh.faces[k]]; n = V((0, 0, 0))
    for a, b in zip(ps, ps[1:] + ps[:1]): n += (a - ps[0]).cross(b - ps[0])
    return n.normalized() * .1

def cabin():
    m = Mesh()
    # --- Dash: one sheet from the screen to a rolled edge, higher over the instruments, then down to the knees ---
    rim = [(-.744, .834, .492)] + [(-x, y, z) for x, y, z in K.SCREEN_BASE[:0:-1]] + K.SCREEN_BASE + [(.744, .834, .492)]        # the very corners of the glass, so that nothing shows between them
    def glass(x):
        a, b = next((a, b) for a, b in zip(rim, rim[1:]) if x <= b[0] + 1e-9); t = (x - a[0]) / (b[0] - a[0]); return (a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t)
    top = smooth([(-.745, .800), (-.700, .838), (-.620, .880), (-.520, .902), (-.370, .910), (-.150, .906), (.020, .897), (.130, .876), (.210, .862), (.450, .858), (.620, .848), (.700, .826), (.745, .798)])
    deep = lambda x: DZ - .010 * (abs(x) > .60)
    xs = [-.744, -.699, -.64, -.58, -.50, -.42, -.37, -.29, -.22, -.15, -.08, 0, .07, .13, .18, .22, .32, .42, .50, .58, .64, .699, .744]
    G = lambda x: (x, *glass(x)); mid = lambda x: (x, glass(x)[0] + (top(x) - glass(x)[0]) * .75 + .004, glass(x)[1] + (deep(x) - glass(x)[1]) * .5); E_ = lambda x, dz=0.0, dy=0.0: (x, top(x) + dy, deep(x) + dz)
    for a, b in zip(xs, xs[1:]):
        m.face("pad", [G(a), G(b), mid(b), mid(a)], (0, 0, .5)); m.face("pad", [mid(a), mid(b), E_(b), E_(a)], (0, 0, .5)); m.face("switch", [G(a), G(b), (b, .60, glass(b)[1] + .02), (a, .60, glass(a)[1] + .02)], (0, .6, -1))
    face = lambda x: [E_(x), E_(x, .014, -.010), E_(x, .018, -.034), (x, .742, deep(x) + .012), (x, .640, deep(x) + .002), (x, .600, deep(x) - .040), (x, .585, deep(x) - .22)]
    HL, HR, VL, VR = -.560, -.180, -.172, .122                                # instruments between HL and HR, middle vents and board between VL and VR
    for a, b in zip(xs, xs[1:]):
        A, B = face(a), face(b)
        for i in range(6):
            if i in (1, 2) and a < HR and b > HL: continue                       # open under the hood
            if i in (2, 3, 4, 5) and a < VR - .03 and b > VL + .03: continue
            m.face("pad" if i < 3 else "dash", [A[i], B[i], B[i + 1], A[i + 1]], (0, .78, DZ - 1) if i < 5 else (0, 2, DZ))
    # the hollow under the hood, and the screen in it
    ends = [x for x in xs if HL - .03 <= x <= HR + .05]; x0, x1 = -.580, -.150; back = DZ - .045; lid = [x for x in xs if x0 <= x <= x1]
    for a, b in zip(lid, lid[1:]): m.face("switch", [E_(a, .014, -.010), E_(b, .014, -.010), (b, top(b) - .022, back), (a, top(a) - .022, back)], (DX, 2, DZ)); m.face("switch", [(a, top(a) - .022, back), (b, top(b) - .022, back), (b, .748, back), (a, .748, back)], (DX, .8, 0))
    m.face("switch", [(x0, .748, back), (x1, .748, back), (x1, .742, DZ + .012), (x0, .742, DZ + .012)], (DX, 0, DZ))
    for x in (x0, x1): m.face("switch", [(x, .742, DZ + .012), E_(x, .018, -.034), E_(x, .014, -.010), (x, top(x) - .022, back), (x, .748, back)], (x + (.3 if x == x1 else -.3), .8, DZ))
    at = lambda u, v, z=0.0: (PX + PW * u, PY + PH * v, PZ + z - LEAN * v); frame = [(-.035, -.07), (1.035, -.07), (1.035, 1.06), (-.035, 1.06)]
    patch(m, "screen", [at(0, 0), at(1, 0), at(1, 1), at(0, 1)], (DX, .8, 0)); m.face("switch", [at(*q, -.002) for q in frame], (DX, .8, 0))
    for a, b in zip(frame, frame[1:] + frame[:1]): m.face("switch", [at(*a, -.002), at(*b, -.002), at(*b, -.022), at(*a, -.022)], (DX, PY + PH / 2, PZ))
    # vents at both ends and in the middle
    for s in (-1, 1): x0, x1 = (-.700, -.610) if s < 0 else (.610, .700); patch(m, "vent", [(x0, .725, DZ + .018), (x1, .725, DZ + .018), (x1, .812, DZ + .016), (x0, .812, DZ + .016)], (0, .75, 0), "weave")
    # --- Middle: vents above, the board with the switches below, turned to the driver ---
    ang = math.radians(11); cx, zc = (VL + VR) / 2, DZ + .030; S = lambda u, y, o=0.0: (cx + u * math.cos(ang) - o * math.sin(ang), y, zc + u * math.sin(ang) + o * math.cos(ang) - (y - .52) * .085 + .018); h = (VR - VL) / 2
    m.face("dash", [S(-h, .470), S(h, .470), S(h, .850), S(-h, .850)], (cx, .7, 0)); m.face("pad", [S(-h, .850), S(h, .850), E_(VR, .018, -.034), E_(VL, .018, -.034)], (cx, .5, DZ))
    for s in (-1, 1): m.face("dash", [S(s * h, .470), S(s * h, .850), E_(VL if s < 0 else VR, .018, -.034), (VL if s < 0 else VR, .600, DZ - .10), (VL if s < 0 else VR, .470, DZ - .10)], (cx, .7, DZ))
    m.face("well", [S(-h, .470), S(h, .470), (VR, .470, DZ - .10), (VL, .470, DZ - .10)], (cx, 2, DZ))
    patch(m, "vent", [S(-.125, .752, .003), S(.125, .752, .003), S(.125, .838, .003), S(-.125, .838, .003)], (cx, .7, 0), "weave"); bw, bh, by = .256, .213, .525
    patch(m, "board", [S(-bw / 2, by, .004), S(bw / 2, by, .004), S(bw / 2, by + bh, .004), S(-bw / 2, by + bh, .004)], (cx, .7, 0), "weave"); tex = lambda px, py, o: S(-bw / 2 + bw * px / 300, by + bh * (1 - py / 250), .004 + o)
    for r in range(2):
        for k in range(6): m.tube("metal", tex(30 + 48 * k, 62 + 66 * r, 0), (lambda p: (p[0], p[1] - .008, p[2]))(tex(30 + 48 * k, 62 + 66 * r, .020)), .0032, .0042, 6, cap="metal")
    m.tube("belt", tex(262, 200, 0), tex(262, 200, .014), .013, .012, 10, cap="belt"); m.tube("switch", tex(40, 200, 0), tex(40, 200, .012), .011, .010, 9, cap="switch")
    # --- Before the co-driver: trip meter on a bracket, name plate, reading lamp, footboard ---
    m.box("switch", (.245, .745, DZ + .004), (.445, .842, DZ + .050)); patch(m, "trip", [(.252, .750, DZ + .0515), (.438, .750, DZ + .0515), (.438, .837, DZ + .0515), (.252, .837, DZ + .0515)], (.34, .78, 0))
    patch(m, "plate", [(.470, .700, DZ + .0135), (.590, .700, DZ + .0135), (.590, .724, DZ + .0155), (.470, .724, DZ + .0155)], (.5, .71, 0))
    for a, b in (((.560, .850, DZ), (.550, .890, DZ + .05)), ((.550, .890, DZ + .05), (.500, .910, DZ + .10)), ((.500, .910, DZ + .10), (.460, .892, DZ + .14))): m.tube("switch", a, b, .005, .005, 6)
    m.tube("switch", (.460, .892, DZ + .14), (.442, .868, DZ + .155), .012, .020, 8, cap="switch")
    # --- Shell: the inside of the body itself. The very same corners, turned round, so there is no crack to look through ---
    hull = build_xsara.body()
    for k in hull.shell:
        mat = "pad" if hull.mats[k] == "black" else "lining"; m.face(mat, [tuple(hull.verts[i]) for i in reversed(hull.faces[k])], tuple(sum((hull.verts[i] for i in hull.faces[k]), V((0, 0, 0))) / len(hull.faces[k]) + normal(hull, k)))
    rows = [[(x * s, K.roof_y(x * s, z) - .022, z) for x in (0, .26, .42, .50)] for z, s in ((1.075, .98), (1.25, .99), (1.55, 1), (1.85, 1), (2.15, .98), (2.42, .94))]
    for A, B in zip(rows, rows[1:]):
        for i in range(3): m.sym("lining", [A[i], A[i + 1], B[i + 1], B[i]], (A[i][0] * .5, 3, A[i][2]))
    m.sym("pad", [(.699, .863, .425), (.734, .868, .440), (.744, .834, .492)], (1.2, 1.0, .2))
    for a, b in zip(K.SCREEN_TOP, K.SCREEN_TOP[1:]): q = lambda p: (p[0] * .98, K.roof_y(p[0] * .98, 1.075) - .020, 1.075); m.sym("pad", [(a[0], a[1] - .002, a[2]), (b[0], b[1] - .002, b[2]), q(b), q(a)], (a[0] * .5, 3, 1.0))
    line = lambda t: K.screen(t); g0, g1 = line(.805), line(.955); span = g0[-1][0]                                                                                           # the dark band across the top of the screen
    for i in range(len(g0) - 1):
        for s in (1, -1): f = [(s * p[0], p[1] - .004, p[2] + .010) for p in (g0[i], g0[i + 1], g1[i + 1], g1[i])]; u = lambda p: min(max(.5 + p[0] / span / 2 * 1.9, 0), 1); m.face("weave", f, (0, 1.5, .2), uv=[uv("strip", u(p), v) for p, v in zip(f, (0, 0, 1, 1))])
    X = lambda z, y, d: K.cabin_x(z, y) - d; m.sym("pad", [(X(z, y, .008), y, z) for z, y in ((1.560, .890), (1.645, 1.255), (1.845, 1.262), (1.800, .905))], (3, .9, 1.7))           # the post between the side windows
    m.sym("pad", [(X(z, y, .006), y, z) for z, y in ((.500, .846), (.690, .965), (.690, .826), (.560, .814))], (3, .9, .6))                                                         # behind the plate of the mirror
    # Doors: carbon with a strap, the frame above it bare
    for s in (-1, 1):
        k = lambda x, y, z: (s * x, y, z); away = (s * 3, .6, 1.0); c = [k(.722, .270, .500), k(.722, .270, 1.620), k(.730, .795, 1.640), k(.730, .775, .540)]
        m.face("weave", c, away, uv=[uv("weave", u, v) for u, v in ((0, 0), (1, 0), (1, 1), (0, 1))]); m.face("pad", [c[3], c[2], k(.758, .862, 1.640), k(.768, .812, .550)], (s * .74, .3, 1.0))
        for a, b in ((k(.722, .700, .900), k(.690, .600, 1.000)), (k(.690, .600, 1.000), k(.722, .560, 1.130))): m.tube("switch", a, b, .012, .012, 6)
        m.box("switch", (min(s * .700, s * .728), .690, 1.330), (max(s * .700, s * .728), .715, 1.450))
    # Floor, tunnel, bulkhead, boot
    m.sym("floor", [(0, FLOOR, .30), (.70, FLOOR, .30), (.70, FLOOR, 2.24), (0, FLOOR, 2.24)], (0, 0, 1)); zs = (.40, .60, .90, 1.20, 1.50, 1.80, 2.05, 2.24); edge_ = lambda z: (K.SIDE.at(z, .262)[0] - .004, .262, z)
    for a, b in zip(zs, zs[1:]): m.sym("lining", [(.70, FLOOR, a), edge_(a), edge_(b), (.70, FLOOR, b)], (.9, 0, (a + b) / 2))
    m.sym("lining", [(0, FLOOR, 2.24), (.80, FLOOR, 2.24), (.80, .330, 2.30), (0, .330, 2.30)], (0, .2, 9)); m.sym("floor", [(0, .330, 2.30), (.80, .330, 2.30), (.80, .330, 2.98), (.66, .330, 3.12), (0, .330, 3.18)], (0, 0, 2.6))
    m.sym("lining", [(0, .330, 3.18), (.66, .330, 3.12), (.64, .640, 3.14), (0, .640, 3.225)], (0, .5, 9)); m.sym("lining", [(.66, .330, 3.12), (.80, .330, 2.98), (.80, .640, 2.97), (.64, .640, 3.14)], (2, .5, 9)); m.face("lining", [(-.76, .15, .31), (.76, .15, .31), (.76, .852, .38), (-.76, .852, .38)], (0, .5, -1))
    m.box("lining", (-.105, FLOOR, .32), (.105, .315, 2.24)); m.box("lining", (.52, FLOOR, .30), (.76, .60, .46), True); m.box("lining", (.52, .28, 2.24), (.80, .690, 2.90), True); m.sym("lining", [(.800, .330, 2.88), (.800, .330, 2.99), (.790, .700, 2.99), (.790, .700, 2.88)], (3, .5, 2.9))
    m.sym("lining", [(.800, .15, .33), (.800, .15, .52), (.770, .815, .52), (.770, .860, .33)], (3, .5, .4))
    for s in (1, -1): m.face("weave", [(s * .15, FLOOR + .004, .92), (s * .66, FLOOR + .004, .92), (s * .66, FLOOR + .085, .46), (s * .15, FLOOR + .085, .46)], (s * .4, 0, .5), uv=[uv("weave", u, v) for u, v in ((0, 0), (1, 0), (1, 1), (0, 1))])
    m.tube("tyre", (0, .340, 2.70), (0, .545, 2.70), .310, .310, 18, cap="tyre"); m.tube("white", (0, .5465, 2.70), (0, .5480, 2.70), .225, .225, 17, cap="white"); m.tube("well", (0, .5490, 2.70), (0, .5500, 2.70), .060, .060, 10, cap="well")                       # the spare wheel
    for a in range(8): t = math.tau * a / 8; m.disc("well", (.150 * math.cos(t), .5505, 2.70 + .150 * math.sin(t)), .030, (0, 1, 0), 7)
    for a in (0, math.tau / 3, math.tau * 2 / 3): m.tube("belt", (0, .556, 2.70), (.33 * math.cos(a), .548, 2.70 + .33 * math.sin(a)), .008, .008, 5)
    # --- Roll cage, silver ---
    A, T, H, F_ = (.690, .835, .530), (.515, 1.185, 1.070), (.505, 1.240, 1.600), (.690, FLOOR, 1.600); M = (.668, .860, 1.600); D0, D1, D2, D3 = (.700, .640, .560), (.690, .300, 1.560), (.700, .300, .600), (.690, .690, 1.590)
    for a, b, r in ((A, T, .020), ((.690, FLOOR, .560), A, .020), (T, H, .020), (H, M, .021), (M, F_, .021), (H, (.560, .560, 2.760), .020), (D0, D1, .019), (D2, D3, .019), ((.560, .560, 2.760), (.560, .330, 2.780), .020)): m.tube("tube", a, b, r, r, 9, True)
    for a, b, r in (((-H[0], H[1], H[2]), H, .021), ((-T[0], T[1], T[2]), T, .019), ((-T[0], T[1], T[2]), H, .018), ((-.505, 1.235, 1.605), (.680, .260, 1.605), .020), ((-.500, 1.225, 1.640), (.560, .570, 2.740), .020), ((-.668, .760, 1.600), (.668, .760, 1.600), .019), ((-.58, .800, 2.34), (.58, .800, 2.34), .018)): m.tube("tube", a, b, r, r, 9)
    m.tube("pad", (.497, 1.222, 1.590), (.520, 1.150, 1.601), .034, .034, 8, True)
    # --- Seats and harnesses ---
    for x in (DX, -DX):
        for s in (-1, 1):
            C = lambda a, y, z: (x + s * a, y - .070, z - .055); seat = m.face
            seat("cloth", [C(0, .435, 1.00), C(.18, .455, 1.00), C(.18, .415, 1.42), C(0, .385, 1.42)], (x, 0, 1.1)); seat("cloth", [C(.18, .455, 1.00), C(.240, .560, 1.04), C(.240, .610, 1.42), C(.18, .415, 1.42)], (x + s, .2, 1.1))
            seat("switch", [C(.240, .560, 1.04), C(.250, .240, 1.04), C(.250, .240, 1.53), C(.240, .610, 1.42)], (x, .4, 1.1)); seat("cloth", [C(0, .385, 1.42), C(.18, .415, 1.42), C(.20, .88, 1.560), C(0, .88, 1.580)], (x, .6, 2.2))
            seat("cloth", [C(.18, .415, 1.42), C(.240, .610, 1.42), C(.255, .90, 1.490), C(.20, .88, 1.560)], (x + s, .6, 1.9)); seat("cloth", [C(0, .88, 1.580), C(.20, .88, 1.560), C(.150, 1.190, 1.610), C(0, 1.205, 1.620)], (x, 1.0, 2.2))
            seat("cloth", [C(.20, .88, 1.560), C(.255, .90, 1.490), C(.200, 1.160, 1.510), C(.150, 1.190, 1.610)], (x + s, 1.0, 1.9)); seat("switch", [C(0, .24, 1.62), C(.250, .24, 1.53), C(.255, .90, 1.495), C(.200, 1.160, 1.515), C(.150, 1.190, 1.615), C(0, 1.205, 1.625)], (x, .8, 1.0))
            seat("belt", [C(.050, .90, 1.562), C(.112, .90, 1.556), C(.064, .50, 1.424), C(.012, .50, 1.424)], (x, .5, 2.2)); seat("belt", [C(.02, .472, 1.320), C(.02, .460, 1.380), C(.230, .590, 1.410), C(.230, .600, 1.350)], (x, 0, 1.2))
        m.face("cloth", [(x - .18, .385, .945), (x + .18, .385, .945), (x + .20, .200, .955), (x - .20, .200, .955)], (x, .4, 2)); m.tube("switch", (x, .425, 1.265), (x, .452, 1.245), .034, .032, 10, cap="switch"); patch(m, "label", [(x - .045, 1.040, 1.5385), (x + .045, 1.040, 1.5385), (x + .045, 1.075, 1.543), (x - .045, 1.075, 1.543)], (x, 1.05, 2.2), "weave")
    # --- Pedals, footrest, column, lever's foot, handbrake ---
    for x, tall, tilt in ((-.600, .11, 0), (-.470, .075, 0), (-.365, .075, 0), (-.262, .120, .02)):
        P_ = lambda u, t: (x - .032 + .064 * u + tilt * t, .300 + tall * t, .575 - .036 * t); m.face("alu", [P_(0, 0), P_(1, 0), P_(1, 1), P_(0, 1)], (x, .31, 0)); m.tube("metal", (x, .30, .540), (x, .215, .50), .008, .008, 5)
        for u in (.25, .75):
            for t in (.2, .5, .8): c = P_(u, t); m.disc("well", (c[0], c[1] + .003, c[2] + .002), .006, (0, .3, 1), 6)
    m.tube("switch", (DX, .736, .60), (DX, .800, .868), .034, .030, 9); [m.tube("switch", (DX, .792, .815), (DX + s * .155, .824, .800), .007, .010, 6, cap="switch") for s in (-1, 1)]; m.tube("metal", (DX, .801, .871), (DX, .806, .880), .026, .026, 10)
    x, y, z = LEVER; m.box("metal", (x - .035, .300, z - .060), (x + .035, y, z + .060)); m.tube("switch", (x, y - .004, z), (x, y + .016, z), .030, .020, 10, cap="switch")
    m.box("metal", (-.018, .310, 1.060), (.034, .352, 1.150)); m.tube("metal", (.008, .335, 1.095), (.010, .575, 1.020), .010, .010, 7); m.tube("switch", (.010, .575, 1.020), (.011, .700, .982), .016, .016, 8, cap="switch")                                                           # hydraulic handbrake (04/02 VO, photo 26)
    m.tube("belt", (.160, FLOOR + .07, 1.70), (.600, FLOOR + .07, 1.70), .065, .065, 10, cap="belt")
    return m

def steering_wheel():
    """Faces +z, toward the driver. Black suede rim with a yellow mark at the top, three flat spokes, the double chevron in the middle."""
    m = Mesh(); R, r, N, K_ = .168, .0165, 28, 7
    P = lambda i, k: ((R + r * math.cos(math.tau * k / K_)) * math.cos(math.tau * i / N), (R + r * math.cos(math.tau * k / K_)) * math.sin(math.tau * i / N), r * math.sin(math.tau * k / K_))
    for i in range(N):
        c = (R * math.cos(math.tau * (i + .5) / N), R * math.sin(math.tau * (i + .5) / N), 0)
        for k in range(K_): m.face("suede", [P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1)], c)
    m.box("gold", (-.007, R - .0182, -.0182), (.007, R + .0182, .0182))
    for a in (0, math.pi, -math.pi / 2):
        c, s = math.cos(a), math.sin(a); q = lambda l, w, z: (l * c - w * s, l * s + w * c, z)
        for l0, l1, w0, w1, z0, z1 in ((.034, .095, .026, .018, -.038, -.018), (.095, R - .006, .018, .022, -.018, 0)): m.face("switch", [q(l0, -w0, z0), q(l0, w0, z0), q(l1, w1, z1), q(l1, -w1, z1)], (0, 0, -1), both=True)
        for l, h in ((.108, .0075), (.132, .0075)): p = q(l, 0, -.0125 if l < .12 else -.0075); m.disc("well", (p[0], p[1], p[2] + .002), h, (0, 0, 1), 9)
    ring = [(math.cos(math.tau * i / 16), math.sin(math.tau * i / 16)) for i in range(16)]; m.tube("switch", (0, 0, -.055), (0, 0, -.014), .040, .037, 16)
    m.face("weave", [(a * .037, b * .037, -.014) for a, b in ring], (0, 0, -1), uv=[uv("badge", .5 + a * .5, .5 + b * .5) for a, b in ring])
    return m

def lever():
    """The tall lever of the sequential gearbox: pull for the next gear, push for the one below. Yellow tape under the grip."""
    m = Mesh(); a, b, c, d = (0, 0, 0), (-.012, .250, -.018), (-.014, .290, -.020), (-.018, .385, -.022)
    m.tube("switch", a, b, .009, .008, 8); m.tube("gold", b, c, .0135, .0135, 9, cap="gold"); m.tube("switch", c, d, .017, .019, 10, cap="switch"); return m

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, mesh, deg, file in (("XsaraCockpit", cabin(), 30, "xsara_cockpit"), ("XsaraSteeringWheel", steering_wheel(), 60, "xsara_steering_wheel"), ("XsaraGearLever", lever(), 60, "xsara_gear_lever")):
        ob = mesh.build(name, deg); export(ob, os.path.join(ROOT, "game", "models", file + ".glb")); report_flicker(name, find_flicker(ob))
        if name == "XsaraCockpit": report_gaps(find_gaps(ob, build_xsara.body().build("Hull"), EYE))
    place = lambda quads: [[round(c, 5) for i in range(0, 8, 2) for c in (PX + PW * q[i], PY + PH * q[i + 1])] for q in quads]
    json.dump({"eye": EYE, "wheel": WHEEL, "wheelTilt": TILT, "lever": LEVER, "gauges": [], "barsAt": PZ + .0015, "barsLean": [PY, LEAN / PH], "bars": [{**b, "quads": place(b["quads"])} for b in BARS]}, open(os.path.join(ROOT, "game", "data", "cockpit_xsara.json"), "w"), indent=1)
