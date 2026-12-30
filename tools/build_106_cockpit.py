"""Builds the Group A cabin of the Peugeot 106 Rallye and its moving parts. Run with Blender:
     blender -b --factory-startup -P tools/build_106_cockpit.py
Left-hand drive. The dashboard keeps the moulding of the road car, as the rules of Group A ask for (photos in reference/106/cabin and FIA
form A-5505, page 18): a round hood over the instruments, beside it the centre stack turned to the driver, a tray before the co-driver.
In it sit the six-sided panel and the switch board of the works car (decal sheet, painted by paint_106_dash.py). The cage follows the
drawings on pages 22 and 57 of the form. Everything else is bare, painted metal; places without a photo are estimates.
Also writes game/data/cockpit_106.json.
"""
import bpy, json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
import build_106
from carkit import find_flicker, find_gaps, report_flicker, report_gaps

DX, DZ = -.340, .700                 # driver's centre line, dash face
EYE = (DX, 1.105, 1.255)
WHEEL, TILT = (DX, .690, .868), -23
LEVER = (.010, .440, .930)
CELL = {"panel": (0, 0, 600, 280), "board": (610, 0, 260, 330), "trip": (0, 290, 300, 130), "weave": (310, 340, 256, 256), "badge": (880, 0, 128, 128), "strip": (0, 430, 300, 40), "plate": (0, 480, 300, 60), "maker": (880, 140, 128, 40)}
PM = 1900                            # texture pixels per metre on the instrument panel
PW, PH = 600 / PM, 280 / PM; PX, PY = DX - PW / 2, .762     # its size and lower left corner
FLOOR = .190

def uv(name, u, v): x, y, w, h = CELL[name]; return (x + w * u) / 1024, 1 - (y + h * (1 - v)) / 1024
def patch(m, name, corners, away, mat="dial"):
    """One cell of the texture on four corners: lower left, lower right, upper right, upper left."""
    m.face(mat, corners, away, uv=[uv(name, 0, 0), uv(name, 1, 0), uv(name, 1, 1), uv(name, 0, 1)])
def normal(mesh, k):
    ps = [mesh.verts[i] for i in mesh.faces[k]]; n = V((0, 0, 0))
    for a, b in zip(ps, ps[1:] + ps[:1]): n += (a - ps[0]).cross(b - ps[0])
    return n.normalized() * .1

def cabin():
    m = Mesh(); w = .680; low = lambda L, d=.006: [(x, y - build_106.K.DROP - d, z) for x, y, z in L]
    # --- Dash top, running to the screen ---
    glass = low(build_106.K.SCREEN_BASE, 0) + [(.690, .828, .450)]; edge = [(x, y, DZ - .02 * (x > .5)) for x, y in ((0, .868), (.22, .868), (.40, .866), (.52, .862), (.620, .854), (.690, .846))]
    for i in range(5): m.sym("pad", [glass[i], glass[i + 1], edge[i + 1], edge[i]], (0, 0, .5))
    under = lambda p: (p[0], p[1] - .20, p[2] - .02)
    for i in range(5): m.sym("switch", [glass[i], glass[i + 1], under(glass[i + 1]), under(glass[i])], (0, .6, -1))
    # --- Its face: rolled edge, knee panel ---
    roll = lambda x: [(x, .868, DZ), (x, .858, DZ + .016), (x, .835, DZ + .020), (x, .770, DZ + .010), (x, .655, DZ + .004), (x, .640, DZ - .030), (x, .610, DZ - .20)]
    for x0, x1 in ((-w - .01, -.53), (-.150, -.128), (.142, w + .01)):
        A, B = roll(x0), roll(x1)
        for i in range(6): m.face("pad" if i < 3 else "dash", [A[i], B[i], B[i + 1], A[i + 1]], (0, .75, DZ - 1) if i < 5 else (0, 2, DZ))
    A, B = roll(-.53), roll(-.150)
    for i in range(3, 6): m.face("dash", [A[i], B[i], B[i + 1], A[i + 1]], (0, .75, DZ - 1) if i < 5 else (0, 2, DZ))
    # vents at both ends
    for s in (-1, 1):
        x0, x1 = (-.668, -.560) if s < 0 else (.560, .668); m.box("switch", (x0, .772, DZ), (x1, .846, DZ + .024)); [m.box("pad", (x0 + .008, .780 + k * .013, DZ + .024), (x1 - .008, .784 + k * .013, DZ + .030)) for k in range(5)]
    # --- Hood over the instruments: an arch, open towards the driver ---
    hood = [(-.196, .752), (-.196, .820), (-.176, .872), (-.134, .908), (-.070, .926), (0, .931), (.070, .926), (.134, .908), (.170, .872), (.186, .820), (.186, .752)]; inn = [(x * .905, .752 + (y - .752) * .925) for x, y in hood]; zf, zb = DZ + .062, DZ - .010
    P = lambda q, z: (DX + q[0], q[1], z)
    for a, b, c, e in zip(hood, hood[1:], inn, inn[1:]):
        mid = (DX, .82, DZ); m.face("pad", [P(a, zf), P(b, zf), P(b, zb - .10), P(a, zb - .10)], mid); m.face("pad", [P(a, zf), P(b, zf), P(e, zf + .004), P(c, zf + .004)], (DX, .8, 0)); c_ = P(((c[0] + e[0]) / 2, (c[1] + e[1]) / 2), DZ); m.face("switch", [P(c, zf + .004), P(e, zf + .004), P(e, zb), P(c, zb)], (c_[0] + (c_[0] - DX) * 3, c_[1] + (c_[1] - .80) * 3, DZ))
    m.face("switch", [P(q, zb) for q in inn], (DX, .8, 0)); m.face("pad", [P(hood[0], zf), P(hood[-1], zf), P(hood[-1], DZ), P(hood[0], DZ)], (DX, 1, DZ))
    six = [(0, 0), (1, 0), (1, .52), (.76, 1), (.24, 1), (0, .52)]; at = lambda u, v, z=DZ + .008: (PX + PW * u, PY + PH * v, z + .012 * (1 - v))                    # the works panel, leaning back
    m.face("dial", [at(*q) for q in six], (DX, .8, 0), uv=[uv("panel", *q) for q in six])
    for a, b in zip(six, six[1:] + six[:1]): m.face("metal", [at(*a), at(*b), at(*b, DZ + .003), at(*a, DZ + .003)], (DX, .82, DZ + .01))
    # --- Centre stack, turned to the driver, with the switch board ---
    bw, bh = .172, .218; ang = math.radians(16); cx, cy, zc = .008, .628, DZ + .050; S = lambda u, v, o=0.0: (cx + u * math.cos(ang) + o * -math.sin(ang), cy + v, zc + u * math.sin(ang) + o * math.cos(ang) - v * .10)
    box = [(-.108, -.03), (.108, -.03), (.108, .252), (-.108, .252)]
    m.face("dash", [S(*q) for q in box], (cx, .7, 0)); m.face("pad", [S(-.108, .252), S(.108, .252), (.142, .868, DZ - .02), (-.128, .868, DZ - .02)], (0, .5, DZ)); m.face("dash", [S(-.108, -.03), S(-.108, .252), (-.128, .868, DZ - .02), (-.128, .590, DZ - .02)], (.3, .7, DZ)); m.face("dash", [S(.108, -.03), S(.108, .252), (.142, .868, DZ - .02), (.142, .590, DZ - .02)], (-.3, .7, DZ)); m.face("well", [S(-.108, -.03), S(.108, -.03), (.142, .590, DZ - .02), (-.128, .590, DZ - .02)], (0, 2, DZ))
    patch(m, "board", [S(-bw / 2, 0, .004), S(bw / 2, 0, .004), S(bw / 2, bh, .004), S(-bw / 2, bh, .004)], (cx, .7, 0))
    tex = lambda px, py: S(-bw / 2 + bw * px / 260, bh * (1 - py / 330), .004)
    for px in (34, 84, 134): a = V(tex(px, 44)); m.tube("metal", tuple(a), tuple(a + V((-.004, -.007, .020))), .0035, .0045, 6, cap="metal")
    a = V(tex(208, 44)); m.tube("belt", tuple(a), tuple(a + V((0, 0, .012))), .012, .011, 10, cap="belt")
    # --- Before the co-driver: tray, trip meter, map lamp ---
    m.box("switch", (.190, .700, DZ - .02), (.540, .828, DZ + .026)); m.box("alu", (.240, .742, DZ + .024), (.412, .826, DZ + .058)); patch(m, "trip", [(.244, .747, DZ + .060), (.408, .747, DZ + .060), (.408, .821, DZ + .060), (.244, .821, DZ + .060)], (.32, .78, 0))
    patch(m, "plate", [(.434, .764, DZ + .028), (.534, .764, DZ + .028), (.534, .784, DZ + .028), (.434, .784, DZ + .028)], (.48, .77, 0))
    for a, b in (((.600, .862, DZ), (.585, .900, DZ + .05)), ((.585, .900, DZ + .05), (.520, .915, DZ + .10)), ((.520, .915, DZ + .10), (.480, .895, DZ + .13))): m.tube("switch", a, b, .005, .005, 6)
    m.tube("switch", (.480, .895, DZ + .13), (.462, .872, DZ + .145), .012, .020, 8, cap="switch")
    # --- Shell: the inside of the body itself, bare and painted. The very same corners, turned round, so there is no crack to look through ---
    hull = build_106.body()
    for k in hull.shell: m.face("lining" if hull.mats[k] != "black" else "pad", [tuple(hull.verts[i]) for i in reversed(hull.faces[k])], tuple(sum((hull.verts[i] for i in hull.faces[k]), V((0, 0, 0))) / len(hull.faces[k]) + normal(hull, k)))
    rows = [[(x, y - .05 - .022, z) for x, y, z in r] for r in ([(0, 1.352, .955), (.25, 1.349, .957), (.42, 1.338, .962), (.474, 1.326, .968)], [(0, 1.374, 1.20), (.25, 1.371, 1.20), (.42, 1.361, 1.20), (.476, 1.346, 1.20)], [(0, 1.378, 1.55), (.25, 1.375, 1.55), (.42, 1.364, 1.55), (.476, 1.347, 1.55)], [(0, 1.358, 1.98), (.25, 1.355, 1.98), (.42, 1.345, 1.98), (.472, 1.330, 1.98)], [(0, 1.326, 2.24), (.25, 1.323, 2.24), (.42, 1.314, 2.24), (.465, 1.304, 2.24)])]
    for A, B in zip(rows, rows[1:]):                                                                                             # the lining of the roof, the one soft thing left
        for i in range(3): m.sym("pad", [A[i], A[i + 1], B[i + 1], B[i]], (A[i][0] * .5, 3, A[i][2]))
    # The sun strip seen through the glass, lettering reversed
    row = lambda t: low(build_106.K.screen(t))[:4]; g0, g1 = row(.905), row(.958); span = g0[-1][0]
    for i in range(3):
        for s in (1, -1): f = [(s * p[0], p[1] - .002, p[2] + .012) for p in (g0[i], g0[i + 1], g1[i + 1], g1[i])]; u = lambda p: min(max(.5 + p[0] / span / 2 * 1.5, 0), 1); m.face("dial", f, (0, 1.5, .2), uv=[uv("strip", u(p), v) for p, v in zip(f, (0, 0, 1, 1))])
    a, b, c = (.488, .8795), (.647, 1.012), (.647, .8795); h = lambda p, q: ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
    for t in ((a, h(a, b), h(a, c)), (h(a, b), b, h(b, c)), (h(a, c), h(b, c), c), (h(a, b), h(b, c), h(a, c))): m.sym("pad", [(build_106.K.cabin_x(z, y) + .004, y - .05, z) for z, y in t], (3, .9, .6))   # behind the plate of the mirror
    X = lambda z, y, d: build_106.K.cabin_x(z, y) - d; post = [(1.522, 1.310), (1.608, 1.312), (1.608, .886), (1.522, .886)]; m.sym("pad", [(X(z, y, .007), y - .05, z) for z, y in post], (3, .9, 1.56))   # the post behind the door,
    m.sym("lining", [(.688, .640, 1.560), (.688, .640, 1.690), (.676, .838, 1.690), (.676, .838, 1.560)], (3, .7, 1.6))                    # and the back of the door handle's recess
    m.sym("lining", [(.706, .500, 1.950), (.706, .500, 2.620), (.690, .800, 2.600), (.690, .800, 1.950)], (3, .7, 2.3))                    # the side beside the rear wheel
    # Doors: a flat board with a strap to pull it shut, the frame bare
    for s in (-1, 1):
        k = lambda x, y, z: (s * x, y, z); away = (s * 3, .6, 1.0)
        m.face("dash", [k(.664, .800, .500), k(.664, .800, 1.500), k(.672, .330, 1.500), k(.672, .330, .500)], away); m.face("pad", [k(.664, .800, .500), k(.664, .800, 1.500), k(.684, .842, 1.52), k(.686, .842, .48)], (s * .67, .3, 1.0))
        m.tube("belt", k(.662, .700, .860), k(.640, .640, 1.000), .011, .011, 6); m.tube("belt", k(.640, .640, 1.000), k(.662, .620, 1.150), .011, .011, 6); m.tube("switch", k(.662, .560, 1.10), k(.640, .560, 1.10), .018, .016, 8, cap="switch"); m.tube("switch", k(.641, .560, 1.10), k(.634, .500, 1.125), .008, .007, 5); m.tube("switch", k(.637, .500, 1.125), k(.608, .500, 1.125), .010, .010, 7, cap="switch")
        m.box("switch", (min(s * .640, s * .664), .735, .905), (max(s * .640, s * .664), .755, 1.0))
    # Floor, tunnel, bulkhead, luggage space
    m.sym("floor", [(0, FLOOR, .28), (.66, FLOOR, .28), (.66, FLOOR, 2.02), (0, FLOOR, 2.02)], (0, 0, 1)); zs = (.28, .40, .55, .80, 1.10, 1.40, 1.70, 2.02); edge_ = lambda z: (build_106.K.SIDE.at(z, .305)[0] if z > .37 else .70, .255, z)
    for a, b in zip(zs, zs[1:]): m.sym("lining", [(.66, FLOOR, a), edge_(a), edge_(b), (.66, FLOOR, b)], (.9, 0, (a + b) / 2))
    m.sym("lining", [(0, FLOOR, 2.02), (.70, FLOOR, 2.02), (.70, .290, 2.06), (0, .290, 2.06)], (0, .2, 9))
    m.sym("floor", [(0, .290, 2.06), (.70, .290, 2.06), (.70, .290, 2.68), (0, .290, 2.72)], (0, 0, 2.4)); m.sym("lining", [(0, .290, 2.72), (.70, .290, 2.66), (.66, .835, 2.62), (0, .800, 2.79)], (0, .5, 9)); m.face("lining", [(-.70, .15, .30), (.70, .15, .30), (.70, .87, .36), (-.70, .87, .36)], (0, .5, -1))
    m.box("lining", (-.095, FLOOR, .30), (.095, .330, 2.02)); m.box("lining", (.46, FLOOR, .28), (.70, .52, .46), True); m.box("lining", (.43, .28, 2.03), (.705, .555, 2.66), True)
    patch(m, "weave", [(.130, FLOOR + .004, .86), (.600, FLOOR + .004, .86), (.600, FLOOR + .10, .40), (.130, FLOOR + .10, .40)], (.4, 0, .5), "weave"); patch(m, "weave", [(-.600, FLOOR + .004, .90), (-.120, FLOOR + .004, .90), (-.120, FLOOR + .004, .50), (-.600, FLOOR + .004, .50)], (-.4, 0, .5), "weave")
    m.box("switch", (.200, .250, .555), (.520, .285, .590)); m.tube("tyre", (0, .300, 2.36), (0, .460, 2.36), .275, .275, 14, cap="tyre"); m.tube("rim", (0, .462, 2.36), (0, .464, 2.36), .19, .19, 14, cap="rim"); m.tube("belt", (-.26, .480, 2.36), (.26, .480, 2.36), .010, .010, 6)
    # --- Roll cage ---
    A, T, H, F_ = (.640, .845, .500), (.478, 1.235, .985), (.482, 1.262, 1.455), (.632, FLOOR, 1.455); bars = [(A, T, .021), ((.645, FLOOR, .520), A, .021), (T, H, .021), (H, (.640, .800, 1.455), .023), ((.640, .800, 1.455), F_, .023), (H, (.520, .545, 2.300), .020), ((.640, .560, .505), (.640, .345, 1.455), .019), ((.640, .345, .515), (.640, .560, 1.455), .019)]
    for a, b, r in bars: m.tube("tube", a, b, r, r, 8, True)
    m.tube("tube", (-H[0], H[1], H[2]), H, .023, .023, 8); m.tube("tube", (-T[0], T[1], T[2]), T, .019, .019, 8); m.tube("tube", (-.482, 1.255, 1.455), (.632, .230, 1.455), .020, .020, 7); m.tube("tube", (-.640, .760, 1.455), (.640, .760, 1.455), .018, .018, 7); m.tube("tube", (-.520, .545, 2.300), (.482, 1.255, 1.462), .018, .018, 6)
    # --- Seats and harnesses ---
    for x in (DX, -DX):
        for s in (-1, 1):
            C = lambda a, y, z: (x + s * a, y - .045, z - .135); seat = m.face
            seat("cloth", [C(0, .455, 1.02), C(.18, .475, 1.02), C(.18, .435, 1.42), C(0, .405, 1.42)], (x, 0, 1.1)); seat("cloth", [C(.18, .475, 1.02), C(.235, .560, 1.06), C(.235, .600, 1.42), C(.18, .435, 1.42)], (x + s, .2, 1.1))
            seat("switch", [C(.235, .560, 1.06), C(.245, .240, 1.06), C(.245, .240, 1.52), C(.235, .600, 1.42)], (x, .4, 1.1)); seat("cloth", [C(0, .405, 1.42), C(.18, .435, 1.42), C(.20, .88, 1.545), C(0, .88, 1.565)], (x, .6, 2.2))
            seat("cloth", [C(.18, .435, 1.42), C(.235, .600, 1.42), C(.25, .90, 1.480), C(.20, .88, 1.545)], (x + s, .6, 1.9)); seat("cloth", [C(0, .88, 1.565), C(.20, .88, 1.545), C(.145, 1.160, 1.590), C(0, 1.175, 1.600)], (x, 1.0, 2.2))
            seat("cloth", [C(.20, .88, 1.545), C(.25, .90, 1.480), C(.180, 1.140, 1.535), C(.145, 1.160, 1.590)], (x + s, 1.0, 1.9)); seat("switch", [C(0, .24, 1.60), C(.245, .24, 1.52), C(.25, .90, 1.485), C(.180, 1.140, 1.540), C(0, 1.175, 1.605)], (x, .8, 1.0))
            seat("belt", [C(.050, .90, 1.548), C(.108, .90, 1.542), C(.062, .52, 1.416), C(.012, .52, 1.416)], (x, .5, 2.2)); seat("belt", [C(.02, .492, 1.330), C(.02, .480, 1.385), C(.225, .590, 1.410), C(.225, .600, 1.355)], (x, 0, 1.2))
        m.face("cloth", [(x - .18, .430, .885), (x + .18, .430, .885), (x + .20, .215, .895), (x - .20, .215, .895)], (x, .4, 2)); m.tube("switch", (x, .455, 1.240), (x, .483, 1.220), .034, .032, 10, cap="switch")
    # --- Pedals, footrest, lever, handbrake ---
    for x, tall, tilt in ((-.560, .10, 0), (-.440, .075, 0), (-.335, .075, 0), (-.235, .115, .02)):
        P_ = lambda u, t: (x - .030 + .060 * u + tilt * t, .305 + tall * t, .545 - .034 * t); m.face("alu", [P_(0, 0), P_(1, 0), P_(1, 1), P_(0, 1)], (x, .31, 0)); m.tube("metal", (x, .32 + tall, .505), (x, .62, .50), .008, .008, 5)
        for u in (.25, .75):
            for t in (.2, .5, .8): c = P_(u, t); m.disc("well", (c[0], c[1] + .003, c[2] + .002), .006, (0, .3, 1), 6)
    x, y, z = LEVER; m.box("switch", (x - .060, .330, z - .080), (x + .060, .404, z + .080)); [m.tube("switch", (x, .404 + k * .010, z), (x, .411 + k * .010, z), .044 - k * .008, .044 - k * .008, 12, cap="switch") for k in range(4)]
    m.tube("metal", (.070, .330, 1.080), (.080, .560, .960), .010, .010, 7); m.tube("switch", (.080, .560, .960), (.084, .680, .905), .016, .016, 8, cap="switch"); m.box("metal", (.050, .330, 1.050), (.096, .372, 1.130)); m.tube("belt", (.072, .345, 1.22), (.072, .375, 1.22), .020, .020, 8, cap="belt")   # hydraulic handbrake (FIA 05/04 VO), and the screw for the rear brakes (04/03 VO)
    m.tube("switch", (DX, .640, .58), (DX, .703, .840), .034, .030, 9); [m.tube("switch", (DX, .705, .79), (DX + s * .150, .738, .775), .007, .010, 6, cap="switch") for s in (-1, 1)]; m.tube("metal", (DX, .703, .838), (DX, .708, .853), .026, .026, 9)
    m.tube("belt", (.150, FLOOR + .06, 1.62), (.560, FLOOR + .06, 1.62), .060, .060, 10, cap="belt")                              # fire extinguisher behind the seats
    return m

def steering_wheel():
    """Faces +z, toward the driver. Black suede rim with a yellow mark at the top, three flat spokes, the badge in the middle."""
    m = Mesh(); R, r, N, K_ = .170, .016, 28, 7
    P = lambda i, k: ((R + r * math.cos(math.tau * k / K_)) * math.cos(math.tau * i / N), (R + r * math.cos(math.tau * k / K_)) * math.sin(math.tau * i / N), r * math.sin(math.tau * k / K_))
    for i in range(N):
        c = (R * math.cos(math.tau * (i + .5) / N), R * math.sin(math.tau * (i + .5) / N), 0)
        for k in range(K_): m.face("switch", [P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1)], c)
    m.box("gold", (-.006, R - .0175, -.0175), (.006, R + .0175, .0175))
    for a in (0, math.pi, -math.pi / 2):
        c, s = math.cos(a), math.sin(a); q = lambda l, w, z: (l * c - w * s, l * s + w * c, z)
        for l0, l1, w0, w1, z0, z1 in ((.030, .090, .024, .017, -.030, -.014), (.090, R - .006, .017, .020, -.014, 0)): m.face("tube", [q(l0, -w0, z0), q(l0, w0, z0), q(l1, w1, z1), q(l1, -w1, z1)], (0, 0, -1), both=True)
        for l, h in ((.105, .0075), (.130, .0075)): p = q(l, 0, -.0085 if l < .12 else -.005); m.disc("well", (p[0], p[1], p[2] + .002), h, (0, 0, 1), 9)
    ring = [(math.cos(math.tau * i / 16), math.sin(math.tau * i / 16)) for i in range(16)]; m.tube("switch", (0, 0, -.045), (0, 0, -.012), .036, .033, 16)
    m.face("dial", [(a * .033, b * .033, -.012) for a, b in ring], (0, 0, -1), uv=[uv("badge", .5 + a * .5, .5 + b * .5) for a, b in ring])
    return m

def lever():
    """A thin steel rod with a white ball."""
    m = Mesh(); m.tube("metal", (0, 0, 0), (.0026, .190, -.030), .008, .0065, 8); c = V((.003, .212, -.033)); r = .026
    rows = [[(c.x + r * math.sin(math.pi * i / 6) * math.cos(math.tau * k / 10), c.y + r * math.cos(math.pi * i / 6), c.z + r * math.sin(math.pi * i / 6) * math.sin(math.tau * k / 10)) for k in range(10)] for i in range(7)]
    for a, b in zip(rows, rows[1:]):
        for k in range(10): m.face("white", [a[k], a[(k + 1) % 10], b[(k + 1) % 10], b[k]], tuple(c))
    return m

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, mesh, deg, file in (("Peugeot106Cockpit", cabin(), 30, "106_cockpit"), ("Peugeot106SteeringWheel", steering_wheel(), 60, "106_steering_wheel"), ("Peugeot106GearLever", lever(), 60, "106_gear_lever")):
        ob = mesh.build(name, deg); export(ob, os.path.join(ROOT, "game", "models", file + ".glb")); report_flicker(name, find_flicker(ob))
        if name == "Peugeot106Cockpit": report_gaps(find_gaps(ob, build_106.body().build("Hull"), EYE))
    def spot(px, py): v = 1 - py / 280; return [PX + px / PM, PY + PH * v, DZ + .008 + .012 * (1 - v) + .004]           # a place on the instrument panel, in texture pixels
    json.dump({"eye": EYE, "wheel": WHEEL, "wheelTilt": TILT, "lever": LEVER, "gauges": [
        dict(name="rev", at=spot(300, 116), length=.040, start=220, end=-40, min=0, max=10000),
        dict(name="oiltemp", at=spot(106, 186), length=.024, start=210, end=-30, min=0, max=150), dict(name="water", at=spot(494, 186), length=.024, start=210, end=-30, min=0, max=130)]},
        open(os.path.join(ROOT, "game", "data", "cockpit_106.json"), "w"), indent=1)
