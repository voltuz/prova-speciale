"""Builds the Delta HF Integrale Evoluzione (Group A, 1992) and its wheel. Run with Blender:
     blender -b --factory-startup -P tools/build_delta.py -- [preview_folder]
Coordinates are the game's: x right, y up, z backwards, in metres, with the front axle at z = 0 and the ground at y = 0.
The outline is measured from the side and plan drawings on pages 10-2 and 10-3 of FIA form A-5448; details from the
photos in reference/delta.
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
from carkit import find_flicker, find_holes, preview, report, report_flicker

PX, SIZE = 150, 1024   # livery texture: pixels per metre, and its side length. tools/paint_delta.py uses the same layout.
X0, TOPY, W = .80, 1.42, 594   # metres in front of the axle, highest point, length of the car in pixels

def livery_uv(panel, p):
    """Where a point on the car lands on the livery texture. Panels: left, right, top, front, rear."""
    along = (p.z + X0) * PX
    u, v = {"left": (along, (TOPY - p.y) * PX), "right": (W - along, 214 + (TOPY - p.y) * PX), "top": (along, 428 + (p.x + .93) * PX),
            "front": ((.93 - p.x) * PX, 710 + (.92 - p.y) * PX), "rear": (290 + (p.x + .93) * PX, 710 + (1.36 - p.y) * PX)}[panel]
    if panel == "front": v = min(max(v, 711), 850)
    return u / SIZE, 1 - v / SIZE

def panel_for(n, mid):
    if n.z < -.45 and mid.z < -.45 and n.y < .6: return "front"
    if n.z > .30 and mid.z > 2.45 and mid.y > .2 and abs(n.x) < .75: return "rear"
    if abs(n.x) > .50: return "right" if n.x > 0 else "left"
    return "top" if mid.y > .63 else "front" if mid.z < 0 else "rear"   # ledges of the bumpers belong to the ends

def paint_uv(n, mid, p): return livery_uv(panel_for(n, mid), p)

def cell(x, y, w, h):
    """Corners of a lettering cell on the texture, in pixels: bottom left, bottom right, top right, top left."""
    q = lambda a, b: (a / SIZE, 1 - b / SIZE); return [q(x, y + h), q(x + w, y + h), q(x + w, y), q(x, y)]
BOARD_REAR, BOARD_FRONT, BANNER, LIP, PLATE = cell(620, 0, 330, 54), cell(620, 56, 330, 54), cell(620, 112, 360, 44), cell(620, 160, 280, 26), cell(620, 188, 120, 26)

AY = .315                    # axle height
FR, RR, RZ = .372, .368, 2.48  # arch radii, rear axle


def body():
    m = Mesh(paint_uv)
    def arch(z0, r, deg, x): a = math.radians(deg); return (x, AY + r * math.sin(a), z0 - r * math.cos(a))

    # Rows run from the centre line, over the wing, down the side: centre, bonnet edge, wing top, shoulder, crease, lower edge, floor.
    S = [
        [(0, .797, -.690), (.36, .796, -.684), (.60, .790, -.668), (.735, .772, -.640), (.768, .600, -.628), (.772, .400, -.620), (.70, .240, -.600)],
        [(0, .848, -.500), (.42, .846, -.500), (.655, .828, -.500), (.768, .792, -.495), (.808, .600, -.490), (.806, .330, -.480), (.72, .236, -.470)],
        [(0, .886, -.355), (.46, .884, -.355), (.675, .858, -.355), (.780, .820, -.355), arch(0, FR + .060, 13, .832), arch(0, FR, 0, .850), (.72, .232, -.372)],
        [(0, .910, -.240), (.49, .908, -.240), (.685, .880, -.240), (.786, .842, -.245), arch(0, FR + .060, 48, .852), arch(0, FR, 46, .876), None],
        [(0, .940, .000), (.55, .936, .000), (.700, .908, .000), (.792, .866, .000), arch(0, FR + .058, 90, .862), arch(0, FR, 90, .885), None],
        [(0, .962, .200), (.62, .957, .200), (.712, .924, .215), (.797, .874, .225), arch(0, FR + .060, 134, .854), arch(0, FR, 134, .876), None],
        [(0, .972, .330), (.66, .962, .330), (.722, .931, .350), (.800, .877, .370), arch(0, FR + .060, 167, .834), arch(0, FR, 180, .850), (.75, .200, .372)],
        [(0, .976, .400), (.70, .960, .400), (.742, .934, .470), (.803, .878, .480), (.812, .620, .490), (.800, .330, .490), (.76, .195, .490)],
        [(0, .980, 1.00), (.70, .960, 1.00), (.756, .938, 1.00), (.808, .880, 1.00), (.816, .625, 1.00), (.803, .330, 1.00), (.76, .195, 1.00)],
        [(0, .980, 1.50), (.70, .960, 1.50), (.760, .942, 1.50), (.811, .882, 1.50), (.820, .628, 1.50), (.805, .330, 1.50), (.76, .195, 1.50)],
        [(0, .980, 1.95), (.70, .960, 1.95), (.760, .945, 1.95), (.812, .883, 1.95), (.826, .632, 1.95), (.808, .330, 1.95), (.76, .195, 1.95)],
        [(0, .980, 2.10), (.70, .960, 2.10), (.759, .946, 2.10), (.813, .883, 2.10), arch(RZ, RR + .060, 13, .832), arch(RZ, RR, 0, .842), (.75, .200, 2.112)],
        [(0, .980, 2.22), (.70, .960, 2.22), (.757, .946, 2.22), (.813, .882, 2.22), arch(RZ, RR + .060, 48, .846), arch(RZ, RR, 46, .860), None],
        [(0, .980, 2.48), (.70, .960, 2.48), (.752, .942, 2.48), (.811, .879, 2.48), arch(RZ, RR + .058, 90, .850), arch(RZ, RR, 90, .8675), None],
        [(0, .960, 2.70), (.70, .940, 2.70), (.744, .930, 2.70), (.805, .874, 2.70), arch(RZ, RR + .060, 134, .845), arch(RZ, RR, 134, .860), None],
        [(0, .930, 2.84), (.70, .925, 2.84), (.736, .918, 2.84), (.796, .868, 2.84), arch(RZ, RR + .060, 167, .828), arch(RZ, RR, 180, .842), (.74, .255, 2.848)],
        [(0, .900, 3.00), (.68, .900, 3.00), (.724, .900, 3.00), (.780, .858, 2.99), (.800, .610, 2.985), (.798, .400, 2.98), (.72, .270, 2.98)],
        [(0, .884, 3.100), (.40, .884, 3.098), (.680, .880, 3.085), (.742, .850, 3.070), (.760, .610, 3.066), (.758, .420, 3.060), (.70, .285, 3.040)],
    ]
    # Rounder arches: add a station halfway between each pair around the wheels.
    def between(a, b, z0, R, lip):
        ang = lambda p: math.atan2(p[1] - AY, z0 - p[2])
        out = [tuple((u + v) / 2 for u, v in zip(a[k], b[k])) for k in range(4)]
        for k, rad in ((4, R + lip), (5, R)):
            t = math.degrees((ang(a[k]) + ang(b[k])) / 2); out.append(arch(z0, rad, t, (a[k][0] + b[k][0]) / 2 + .002))
        return out + [None]
    F2, R2 = S[2:7], S[11:16]
    ends = {0: (F2[0][6], F2[-1][6]), RZ: (R2[0][6], R2[-1][6])}
    dense = lambda rows, z0, R, lip: sum([[a, between(a, b, z0, R, lip)] for a, b in zip(rows, rows[1:])], []) + [rows[-1]]
    F2, R2 = dense(F2, 0, FR, .058), dense(R2, RZ, RR, .058)
    S = S[:2] + F2 + S[7:11] + R2 + S[16:]

    m.shell = []         # numbers of the panels round the cabin; build_delta_cockpit.py gives them an inner side
    for a, b in zip(S, S[1:]):
        for r in range(6):
            q = [a[r], a[r + 1], b[r + 1], b[r]]
            if None in q or (r < 2 and a[0][2] >= .39): continue  # the cabin and the tailgate stand here
            if r == 0 and b[0][2] == .400: q[3] = (0, .9725, .336)  # the bonnet ends at the screen, which comes further forward in the middle
            m.sym("paint", q, (0, .5, q[0][2] / 2 + q[3][2] / 2))
            if r in (2, 3, 4) and a[0][2] >= .39: m.shell += [len(m.faces) - 2, len(m.faces) - 1]
        fa, fb = a[6] or (.42, .20, a[5][2]), b[6] or (.42, .20, b[5][2])
        m.sym("well", [(0, fa[1], fa[2]), fa, fb, (0, fb[1], fb[2])], (0, .6, fa[2]))

    # Dark wheel wells behind the arches
    for z0, rows in ((0, F2), (RZ, R2)):
        edge = [s[5] for s in rows]
        for a, b in zip(edge, edge[1:]): m.sym("well", [a, b, (.42, b[1], b[2]), (.42, a[1], a[2])], (.6, 2 * a[1], 2 * a[2] - z0))
        for end, floor in ((edge[0], ends[z0][0]), (edge[-1], ends[z0][1])): m.sym("well", [end, (.42, end[1], end[2]), (.42, .190, end[2]), floor], (.6, .3, z0), both=True)
        m.sym("well", [(.42, .20, edge[0][2])] + [(.42, e[1], e[2]) for e in edge] + [(.42, .20, edge[-1][2])], (.2, .5, z0))

    # Sill skirts, standing out from the doors
    A, B = [(.800, .345, .40), (.838, .315, .44), (.832, .215, .44), (.76, .195, .40)], [(.806, .345, 2.08), (.842, .315, 2.06), (.836, .215, 2.06), (.76, .195, 2.08)]
    for i in range(3): m.sym("paint", [A[i], A[i + 1], B[i + 1], B[i]], (.7, .27, 1.2))
    m.sym("paint", A, (.8, .27, 1)); m.sym("paint", B, (.8, .27, 1))

    # The corners between the bonnet and the screen, where the wing rises to the pillar
    m.sym("paint", [(.70, .960, .400), (.742, .934, .470), (.728, .938, .470), (.60, .962, .410), (.52, .9632, .3835)], (.6, 0, .43))

    # --- Cabin ---
    first = len(m.faces)
    base = [(0, .982, .335), (.36, .978, .360), (.60, .962, .410), (.728, .938, .470)]
    top = [(0, 1.336, .985), (.25, 1.334, .988), (.43, 1.324, .995), (.532, 1.303, 1.008)]
    for i in range(3): m.sym("glass", [base[i], base[i + 1], top[i + 1], top[i]], (0, .9, 1.2))
    for i in range(3):   # scuttle and black seal below the screen
        a, b = base[i], base[i + 1]; m.sym("black", [a, b, (b[0], b[1] - .010, b[2] - .050), (a[0], a[1] - .010, a[2] - .050)], (0, 0, a[2]))
    # Roof: edge points run along the drip rail
    R = [[(0, 1.336, .985), (.25, 1.334, .988), (.43, 1.324, .995), (.532, 1.303, 1.008)],
         [(0, 1.354, 1.18), (.27, 1.351, 1.18), (.46, 1.340, 1.18), (.548, 1.316, 1.18)],
         [(0, 1.371, 1.63), (.27, 1.368, 1.63), (.47, 1.355, 1.63), (.556, 1.328, 1.63)],
         [(0, 1.364, 2.08), (.27, 1.361, 2.08), (.465, 1.349, 2.08), (.552, 1.322, 2.08)],
         [(0, 1.342, 2.44), (.27, 1.339, 2.44), (.455, 1.327, 2.44), (.538, 1.300, 2.44)]]
    for A, B in zip(R, R[1:]):
        for i in range(3): m.sym("paint", [A[i], A[i + 1], B[i + 1], B[i]], (0, .8, 1.6))
    # The side of the cabin leans in from the belt to the roof. P gives a point on it: z at the belt, z at the roof, height 0 to 1.
    def belt(z): return next(tuple(u + (v - u) * (z - a[2][2]) / (b[2][2] - a[2][2]) for u, v in zip(a[2], b[2])) for a, b in zip(S, S[1:]) if a[2][2] <= z <= b[2][2])
    def rail(z): return next(tuple(u + (v - u) * (z - a[3][2]) / (b[3][2] - a[3][2]) for u, v in zip(a[3], b[3])) for a, b in zip(R, R[1:]) if a[3][2] <= z <= b[3][2] + 1e-6)
    def P(zb, zt, t): a, b = belt(zb), rail(zt); return tuple(u + (v - u) * t for u, v in zip(a, b))
    inside = (0, 1.05, 1.5)
    lo, hi = .06, .93
    # Belt and roof bend a little between their stations; the frames follow, or slivers of daylight stay open.
    low = lambda b0, b1: [s[2] for s in S if b0 + .002 < s[2][2] < b1 - .002]; high = lambda t0, t1: [s[3] for s in R if t0 + .002 < s[3][2] < t1 - .002]
    post = lambda mat, b0, t0, b1, t1, l=0.0, h=1.0: m.sym(mat, [P(b0, t0, l)] + (low(b0, b1) if l == 0 else []) + [P(b1, t1, l), P(b1, t1, h)] + (high(t0, t1)[::-1] if h == 1 else []) + [P(b0, t0, h)], inside)
    m.sym("paint", [base[3], top[3], P(.60, 1.075, 1), P(.60, 1.075, 0)], inside)                      # A pillar
    m.sym("paint", [base[3], P(.60, 1.075, 0), S[-1][2] and belt(.48)], inside)
    post("black", .60, 1.075, .640, 1.105)
    for b0, t0, b1, t1 in ((.640, 1.105, 1.440, 1.430), (1.545, 1.520, 2.120, 1.985), (2.150, 2.010, 2.330, 2.135)):  # front door, rear door, quarter light
        post("glass", b0, t0, b1, t1, lo, hi); post("black", b0, t0, b1, t1, 0, lo); post("black", b0, t0, b1, t1, hi, 1)
    post("black", 1.440, 1.430, 1.545, 1.520); post("black", 2.120, 1.985, 2.150, 2.010); post("black", 2.330, 2.135, 2.365, 2.165)
    # C pillar with the vent slats of the Evoluzione, then the broad rear quarter
    post("paint", 2.365, 2.165, 2.560, 2.330)
    for k in range(3):
        b0, t0 = 2.405 + k * .050, 2.200 + k * .043; q = [P(b0, t0, .05), P(b0 + .022, t0 + .019, .05), P(b0 + .022, t0 + .019, .92), P(b0, t0, .92)]
        m.sym("seam", [(p[0] + .004, p[1] + .001, p[2]) for p in q], inside)
    HT, HB = (.530, 1.262, 2.545), (.690, .888, 3.075)      # corners of the tailgate opening
    m.sym("paint", [P(2.560, 2.330, 1), rail(2.44), HT, P(2.560, 2.330, .86)], inside)
    m.sym("paint", [P(2.560, 2.330, 0), P(2.560, 2.330, .86), HT, HB, belt(3.0), belt(2.84), belt(2.70)], inside)
    m.sym("paint", [HB, belt(3.0), S[-1][2]], (0, .5, 2.6))

    # --- Tailgate ---
    back = (0, .7, 1.8)
    t0, t1 = [(0, 1.342, 2.44), (.27, 1.339, 2.44), (.455, 1.327, 2.44), (.538, 1.300, 2.44)], [(0, 1.290, 2.530), (.27, 1.288, 2.530), (.44, 1.280, 2.535), HT]
    for i in range(3): m.sym("paint", [t0[i], t0[i + 1], t1[i + 1], t1[i]], back)
    e = lambda x, t: (x, t1[0][1] + (.884 - t1[0][1]) * t - .012 * (x / .6) ** 2, t1[0][2] + (3.100 - t1[0][2]) * t - .010 * (x / .6) ** 2)  # a point on the sloping back
    g0, g1 = .07, .74
    edge = lambda t: tuple(u + (v - u) * t for u, v in zip(HT, HB))
    m.sym("glass", [e(0, g0), e(.46, g0), e(.590, g1), e(0, g1)], back)
    m.sym("black", [e(.46, g0), (lambda q: (q[0] - .035, q[1], q[2]))(edge(g0)), (lambda q: (q[0] - .045, q[1], q[2]))(edge(g1)), e(.590, g1)], back)
    m.sym("paint", [t1[0], t1[1], t1[2], e(.46, g0), e(0, g0)], back); m.sym("paint", [t1[2], HT, edge(g0), (edge(g0)[0] - .035, *edge(g0)[1:]), e(.46, g0)], back)
    m.sym("paint", [edge(g0), edge(g1), (edge(g1)[0] - .045, *edge(g1)[1:]), (edge(g0)[0] - .035, *edge(g0)[1:])], back)
    m.sym("paint", [e(0, g1), e(.590, g1), (edge(g1)[0] - .045, *edge(g1)[1:]), edge(g1), HB, S[-1][2], S[-1][1], S[-1][0]], back)

    m.shell += [k for k in range(first, len(m.faces)) if m.mats[k] in ("paint", "black")]

    # --- Tail ---
    T = S[-1]; yb = .600
    m.sym("paint", [T[0], T[1], (.555, .882, 3.092), (.555, yb, 3.092), (0, yb, 3.100)], back)
    m.sym("paint", [(.40, .600, 3.070), T[4], T[5], T[6], (.40, .285, 3.040)], back)                    # behind the bumper
    m.sym("well", [(.555, .882, 3.092), T[2], T[3], T[4], (.555, yb, 3.092)], back)
    # Lamp clusters wrap round the corner: red, amber, red
    for y0, y1, c in ((.625, .690, "red"), (.690, .765, "amber"), (.765, .872, "red")):
        m.sym(c, [(.560, y0, 3.106), (.722, y0, 3.099), (.712, y1, 3.101), (.560, y1, 3.106)], back)
        m.sym(c, [(.722, y0, 3.099), (.784, y0, 3.052), (.770, y1, 3.054), (.712, y1, 3.101)], (.5, .7, 2.9))
    for y, x1, x2, z1, z2 in ((.625, .722, .784, 3.099, 3.052), (.872, .712, .770, 3.101, 3.054)): m.sym("black", [(.560, y, 3.106), (x1, y, z1), (x2, y, z2), (x2 - .045, y, 3.035), (.560, y, 3.035)], (.65, .75, 3.05))   # their casing
    m.sym("black", [(.784, .625, 3.052), (.770, .872, 3.054), (.725, .872, 3.035), (.739, .625, 3.035)], (.5, .75, 3.04)); m.sym("black", [(.560, .625, 3.106), (.560, .872, 3.106), (.560, .872, 3.035), (.560, .625, 3.035)], (.7, .75, 3.06))
    m.face("paint", [(-.17, .675, 3.106), (.17, .675, 3.106), (.17, .755, 3.106), (-.17, .755, 3.106)], back, uv=PLATE)
    for s in (-1, 1): m.box("metal", (s * .205 - .018, .655, 3.095), (s * .205 + .018, .775, 3.110))
    m.box("black", (-.060, .620, 3.095), (.060, .652, 3.115))

    # --- Bumpers: a profile led around the corner ---
    def bumper(path, prof, mid):
        """path: (x, z) with outward direction; prof: (outset, y) from top to bottom."""
        rows = []
        for x, z, ox, oz in path: rows.append([(x + ox * o, y, z + oz * o) for o, y in prof])
        for a, b in zip(rows, rows[1:]):
            for i in range(len(prof) - 1): m.sym("paint", [a[i], b[i], b[i + 1], a[i + 1]], mid)
        return rows
    fp = [(0, -.735, 0, -1), (.42, -.728, 0, -1), (.66, -.690, .30, -.95), (.755, -.630, .8, -.6), (.790, -.520, 1, -.1), (.802, -.400, 1, 0)]
    bumper(fp, [(-.055, .612), (.012, .604), (.030, .585), (.030, .425), (.012, .405), (.002, .285), (-.050, .238)], (0, .42, 0))
    rp = [(0, 3.095, 0, 1), (.44, 3.088, 0, 1), (.68, 3.060, .30, .95), (.760, 3.005, .8, .6), (.780, 2.930, 1, .1), (.786, 2.852, 1, 0)]
    bumper(rp, [(-.055, .608), (.010, .604), (.038, .585), (.040, .450), (.020, .415), (-.020, .290), (-.070, .262)], (0, .42, 2.4))
    fz = lambda x: -.767 + (0 if x < .42 else (x - .42) ** 2 * .62)     # face of the front bumper
    def strip(mat, x0, x1, y0, y1, out=.004, n=1, dz=0):
        for k in range(n):
            a, b = x0 + (x1 - x0) * k / n, x0 + (x1 - x0) * (k + 1) / n
            m.sym(mat, [(a, y0, fz(a) - out + dz), (b, y0, fz(b) - out + dz), (b, y1, fz(b) - out + dz), (a, y1, fz(a) - out + dz)], (0, .45, 0))
        for x in () if dz else (x0, x1) if x0 else (x1,): m.sym(mat, [(x, y0, fz(x) - out + dz), (x, y1, fz(x) - out + dz), (x, y1, fz(x) + .015 + dz), (x, y0, fz(x) + .015 + dz)], ((x0 + x1) / 2, (y0 + y1) / 2, fz(x)))   # its ends
    strip("well", 0, .285, .445, .570)                                                                # intercooler opening and its bars
    for x in (.0, .145): m.box("paint", (x - .010, .440, -.778), (x + .010, .575, -.764)); m.box("paint", (-x - .010, .440, -.778), (-x + .010, .575, -.764)) if x else None
    strip("well", .325, .535, .468, .552, n=2); strip("amber", .535, .660, .466, .554, .007, 3)       # brake ducts and indicators
    m.disc("lamp", (.440, .510, fz(.44) - .007), .026, (0, 0, -1), 8, True)
    strip("well", 0, .400, .300, .392, .004, 1, .020); strip("well", .440, .560, .298, .392, .004, 2, .022)
    for y in (.322, .345, .368): strip("paint", 0, .400, y, y + .009, .008, 1, .020)
    m.box("paint", (-.390, .205, -.735), (.390, .245, -.715))                                          # splitter with its lettering
    m.face("paint", [(-.370, .206, -.738), (.370, .206, -.738), (.370, .244, -.738), (-.370, .244, -.738)], (0, .22, 0), uv=[LIP[1], LIP[0], LIP[3], LIP[2]])

    # --- Nose ---
    n = S[0]; front = (0, .7, 0)
    m.sym("paint", [n[0], n[1], (.36, .782, -.700), (0, .783, -.706)], front); m.sym("paint", [n[1], n[2], n[3], (.735, .765, -.655), (.60, .775, -.684), (.36, .782, -.700)], front)
    m.sym("well", [(0, .783, -.706), (.36, .782, -.700), (.60, .775, -.684), (.735, .765, -.655), (.755, .598, -.640), (0, .600, -.706)], front)
    m.sym("paint", [n[3], (.735, .765, -.655), (.755, .598, -.640), n[4]], (.5, .7, -.5))
    rim = [(0, .775), (.292, .775), (.268, .612), (0, .612)]
    for p, q in zip(rim, rim[1:]): m.sym("metal", [(*p, -.712), (*q, -.712), (*q, -.68), (*p, -.68)], (.13, .69, -.70))
    # Grille: bright frame, red line, black mesh, bar and badge in the middle
    g = lambda x, y, o=0.0: (x, y, -.712 - o)
    m.sym("metal", [g(0, .775), g(.292, .775), g(.268, .612), g(0, .612)], front)
    m.sym("belt", [g(.022, .762, .004), g(.272, .762, .004), g(.252, .626, .004), g(.052, .626, .004)], front)
    m.sym("black", [g(.028, .756, .008), g(.264, .756, .008), g(.246, .632, .008), g(.057, .632, .008)], front)
    m.disc("black", (0, .738, -.722), .026, (0, 0, -1), 8); m.disc("metal", (0, .738, -.720), .032, (0, 0, -1), 8)
    for x, z, r, d in ((.382, -.713, .062, 0), (.565, -.704, .070, .12)):                              # four round lamps
        m.tube("black", (x - d * .05, .692, z + .05), (x, .692, z + .0005), r + .006, r + .006, 14, True)
        m.disc("metal", (x, .692, z), r + .006, (d, 0, -1), 14, True); m.disc("lamp", (x, .692, z - .005), r, (d, 0, -1), 14, True)
    # Plate number on the bumper edge
    m.face("paint", [(-.17, .578, -.7705), (.17, .578, -.7705), (.17, .601, -.7625), (-.17, .601, -.7625)], (0, .5, 0), uv=[PLATE[1], PLATE[0], PLATE[3], PLATE[2]])

    # --- Bonnet vents: two wide rows and a small one on each wing ---
    def height(x, z):
        a, b = next((a, b) for a, b in zip(S, S[1:]) if a[0][2] <= z <= b[0][2]); t = (z - a[0][2]) / (b[0][2] - a[0][2]); c = [tuple(u + (v - u) * t for u, v in zip(a[k], b[k])) for k in range(4)]
        for p, q in zip(c, c[1:]):
            if p[0] <= x <= q[0]: return p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0])
    def vent(x0, x1, z0, z1, rows):
        for k in range(rows):
            z = z0 + (z1 - z0) * k / rows; d = (z1 - z0) / rows * .62
            m.sym("black", [(x0, height(x0, z) + .003, z), (x1, height(x1, z) + .003, z), (x1, height(x1, z + d) + .009, z + d), (x0, height(x0, z + d) + .009, z + d)], (0, .3, z + .5), both=True)
    vent(0, .400, -.490, -.375, 4); vent(0, .435, .040, .200, 5); vent(.535, .650, -.470, -.350, 4)

    # --- Roof: hatch scoop and the raised spoiler with the team's name ---
    m.sym("black", [(0, 1.352, 1.075), (.215, 1.350, 1.075), (.215, 1.392, 1.090), (0, 1.396, 1.090)], (0, 1.3, 1.5))
    m.sym("paint", [(0, 1.396, 1.090), (.215, 1.392, 1.090), (.225, 1.356, 1.420), (0, 1.359, 1.420)], (0, 1.2, 1.2)); m.sym("paint", [(.215, 1.340, 1.075), (.215, 1.392, 1.090), (.225, 1.356, 1.420), (.225, 1.350, 1.420)], (0, 1.3, 1.2))
    lo0, hi0 = (.500, 1.345, 2.480), (.530, 1.505, 2.610)
    f = lambda p, o, s=1: (p[0] * s, p[1] + o * .6, p[2] - o)                                           # o: towards the front
    def board(o, uv, away):
        m.face("paint", [f(lo0, o, -1), f(lo0, o), f(hi0, o), f(hi0, o, -1)], away, uv=uv)
    board(0, BOARD_REAR, (0, 1.6, 2.0)); board(.020, [BOARD_FRONT[1], BOARD_FRONT[0], BOARD_FRONT[3], BOARD_FRONT[2]], (0, 1.2, 3.2))
    m.sym("white", [(0, 1.505, 2.610), hi0, f(hi0, .020), (0, 1.517, 2.590)], (0, 1.0, 2.6)); m.sym("black", [(0, 1.345, 2.480), lo0, f(lo0, .020), (0, 1.357, 2.460)], (0, 2, 2.4))
    w = [(.505, 1.314, 2.420), (.525, 1.262, 2.565), (.552, 1.505, 2.640), (.545, 1.520, 2.575), (.515, 1.360, 2.430)]
    for i, j, k in ((0, 1, 4), (1, 2, 4), (2, 3, 4)): m.sym("white", [w[i], w[j], w[k]], both=True)
    m.sym("white", [lo0, hi0, f(hi0, .020), f(lo0, .020)], (0, 1.42, 2.54))
    m.sym("black", [(.490, 1.316, 2.460), (.510, 1.262, 2.548), (.505, 1.350, 2.500)], both=True)

    # --- Small parts ---
    m.box("white", (.800, .955, .705), (.925, 1.055, .775), True, .8); m.box("black", (.812, .965, .772), (.915, 1.046, .778), True)     # mirrors
    m.sym("black", [(.745, .945, .66), (.815, .985, .72), (.815, .965, .76), (.750, .940, .76)], both=True)
    for z in (1.300, 2.055): m.box("black", (.806, .800, z), (.836, .848, z + .120), True)               # door handles
    m.box("black", (.808, .640, .505), (.822, .730, .535), True); m.box("amber", (.796, .815, .280), (.806, .840, .320), True)
    def seam(p, q, w=.007):
        d = (V(q) - V(p)).normalized(); o = V((1, 0, 0)).cross(d) * w / 2; k = V((.004, 0, 0))
        m.sym("seam", [tuple(V(p) + o + k), tuple(V(q) + o + k), tuple(V(q) - o + k), tuple(V(p) - o + k)])
    for path in ([(.742, .934, .475), (.804, .878, .520), (.813, .620, .560), (.801, .345, .585)], [(.760, .942, 1.490), (.811, .882, 1.495), (.820, .628, 1.490), (.805, .345, 1.460)],
                 [(.757, .946, 2.300), (.813, .882, 2.180), (.828, .760, 2.140)]):
        for p, q in zip(path, path[1:]): seam(p, q)
    shut = lambda t: (.641 - .225 * t, .30 - .90 * t)                                                   # bonnet shut line, in pieces that follow the curve
    for k in range(12):
        (x0, z0), (x1, z1) = shut(k / 12), shut((k + 1) / 12); m.sym("seam", [(x, height(x, z) + .004, z) for x, z in ((x0, z0), (x0 + .007, z0), (x1 + .007, z1), (x1, z1))], (0, 0, z0))
    m.tube("metal", (.02, 1.362, 1.30), (.02, 1.60, 1.55), .004, .002, 5)                               # aerial
    def screen(x, y):
        """The spot on the windscreen at this width and height, a finger's breadth in front of it."""
        t, k = 0, abs(x)
        for _ in range(6):
            s = min(k / (1 - t * (1 - top[3][0] / base[3][0])), base[3][0]); i = next(i for i in range(3) if s <= base[i + 1][0] + 1e-9); f = (s - base[i][0]) / (base[i + 1][0] - base[i][0])
            (yb, zb), (yt, zt) = ([u + (v - u) * f for u, v in zip(e[i][1:], e[i + 1][1:])] for e in (base, top)); t = (y - yb) / (yt - yb)
        return (x, y, zb + (zt - zb) * t - .034)
    for x in (.10, -.42):                                                            # wipers
        w = [screen(x, .988), screen(x + .015, .988), screen(x + .43, 1.040), screen(x + .43, 1.026)]; m.face("black", [w[0], w[1], w[2]], (0, .5, 1), both=True); m.face("black", [w[0], w[2], w[3]], (0, .5, 1), both=True)
    m.tube("metal", (-.46, .285, 2.75), (-.46, .280, 3.165), .036, .036, 8, cap="well")                 # one wide exhaust, on the left
    # Red mud flaps
    m.sym("belt", [(.63, .36, .385), (.875, .36, .385), (.880, .115, .430), (.63, .115, .430)], both=True)
    m.sym("belt", [(.60, .40, 2.870), (.858, .40, 2.870), (.870, .115, 2.950), (.60, .115, 2.950)], both=True)
    # Sun strip across the top of the screen
    s0, s1 = .80, .965
    q = lambda i, t: tuple(u + (v - u) * t for u, v in zip(base[i], top[i]))
    xs = [-q(3, .8)[0], -q(2, .8)[0], q(2, .8)[0], q(3, .8)[0]]
    lift = lambda p, s: (p[0] * s, p[1] + .006, p[2] - .006)
    cols = [(3, -1), (2, -1), (1, -1), (0, 1), (1, 1), (2, 1), (3, 1)]; span = q(3, .9)[0]
    for (i, s), (j, t) in zip(cols, cols[1:]):
        # seen from the front, left on the picture is the car's right side
        ua, ub = .5 - q(i, .9)[0] * s / span / 2, .5 - q(j, .9)[0] * t / span / 2
        uv = lambda u, v: (BANNER[0][0] + (BANNER[1][0] - BANNER[0][0]) * u, BANNER[0][1] + (BANNER[3][1] - BANNER[0][1]) * v)
        m.face("paint", [lift(q(i, s0), s), lift(q(j, s0), t), lift(q(j, s1), t), lift(q(i, s1), s)], (0, .9, 1.4), uv=[uv(ua, 0), uv(ub, 0), uv(ub, 1), uv(ua, 1)])
    return m


def wheel():
    """White multi-spoke Speedline. Radius 1 and width 1; the game scales it to the fitted tyre. Outer face at +x."""
    m = Mesh(); N = 18; R = .75
    ring = lambda x, r, n=N, o=0.0: [(x, r * math.cos(math.tau * (i + o) / n), r * math.sin(math.tau * (i + o) / n)) for i in range(n)]
    rows = [ring(x, r) for x, r in [(-.5, R), (-.5, .94), (-.38, 1.0), (.38, 1.0), (.5, .94), (.5, R)]]
    for a, b in zip(rows, rows[1:]):
        for i in range(N): j = (i + 1) % N; m.face("tyre", [a[i], a[j], b[j], b[i]], (0, 0, 0))
    lip, bed, hub, well = ring(.5, R), ring(.40, R - .035), ring(.36, .20), ring(.05, R - .04)
    toward = lambda p: tuple(sum(q[k] for q in p) / 4 - (.2 if k == 0 else 0) for k in range(3))
    for i in range(N): j = (i + 1) % N; p = [lip[i], lip[j], bed[j], bed[i]]; c = [sum(q[k] for q in p) / 4 for k in range(3)]; m.face("rim", p, (c[0] - .2, c[1] * 2, c[2] * 2))
    for i in range(N): j = (i + 1) % N; m.face("well", [bed[i], bed[j], well[j], well[i]], (.3, bed[i][1] * 3, bed[i][2] * 3))
    m.face("well", well, (-1, 0, 0)); m.face("well", ring(-.5, R), (1, 0, 0))
    # Spokes: narrow at the hub, wider at the rim, with a slot between each pair
    at = lambda x, r, a: (x, r * math.cos(a), r * math.sin(a))
    for i in range(N):
        a = math.tau * (i + .5) / N; w0, w1 = math.tau / N * .36, math.tau / N * .30
        p = [at(.36, .27, a - w0), at(.36, .27, a + w0), at(.42, R - .10, a + w1), at(.42, R - .10, a - w1)]
        m.face("rim", p, toward(p))
    r0, r1, r2 = ring(.42, R - .105), ring(.40, R - .034), ring(.36, .30)
    for i in range(N):
        j = (i + 1) % N
        for a, b in ((r0, r1), (hub, r2)): p = [a[i], a[j], b[j], b[i]]; m.face("rim", p, toward(p))
    m.face("rim", hub, (-1, 0, 0)); m.face("metal", ring(.41, .075, 8), (-1, 0, 0))
    for k in range(5): a = math.tau * k / 5; m.disc("amber", at(.40, .135, a), .022, (1, 0, 0), 5)
    return m


def fan_wheel():
    """The front wheel with its brake cooling fan, as in photo 20: black blades behind a flat ring that stands out from the rim."""
    m = wheel(); at = lambda x, r, a: (x, r * math.cos(a), r * math.sin(a)); N = 22; X = .66
    for i in range(N):
        a, b = math.tau * i / N, math.tau * (i + 1) / N; mid = lambda p, x: (x, sum(q[1] for q in p) / 4, sum(q[2] for q in p) / 4)
        ring = [at(X, .30, a), at(X, .30, b), at(X, .57, b), at(X, .57, a)]; m.face("fan", ring, mid(ring, X - 1)); m.face("fan", [(X - .02, *q[1:]) for q in ring], mid(ring, X + 1))
        edge = [at(X, .57, a), at(X, .57, b), at(X - .02, .57, b), at(X - .02, .57, a)]; m.face("fan", edge, (X, 0, 0)); rim = [at(X, .30, a), at(X, .30, b), at(X - .02, .30, b), at(X - .02, .30, a)]; m.face("fan", rim, (X, rim[0][1] * 3, rim[0][2] * 3))
        t = a + math.tau / N * .45                                                   # the blades lean, like a turbine's
        m.face("fan", [at(X - .02, .45, a), at(X - .02, .57, a), at(.42, .61, t), at(.42, .46, t)], (.5, math.cos(a + 1.5) * 2, math.sin(a + 1.5) * 2), both=True)
    for k in range(3):                                                               # white three-armed carrier in the middle
        a = math.tau * k / 3 + .3; c, d = math.cos(a), math.sin(a); q = lambda x, r, w: (x, r * c - w * d, r * d + w * c)
        m.face("rim", [q(X - .03, .06, -.055), q(X - .03, .06, .055), q(X - .03, .34, .040), q(X - .03, .34, -.040)], (-1, 0, 0), both=True)
    m.face("rim", [at(X - .025, .115, math.tau * i / 10) for i in range(10)], (-1, 0, 0)); m.tube("metal", (.38, 0, 0), (X + .01, 0, 0), .050, .045, 8, cap="metal")
    return m


WHEELS = [(0, 1.540, .235, .315), (2.48, 1.530, .235, .315)]
SHOTS = [
    ("side", (-8, .68, 1.185), (0, .68, 1.185), dict(ortho=4.3, size=(1290, 480))), ("sideR", (8, .68, 1.185), (0, .68, 1.185), dict(ortho=4.3, size=(1290, 480))),
    ("top", (0, 8, 1.185), (0, 0, 1.186), dict(ortho=4.3, size=(960, 960))),
    ("p23", (3.0, 1.95, -4.6), (.1, .62, .55), dict(lens=50)), ("p27", (3.4, 1.55, 6.6), (.0, .66, 1.75), dict(lens=56)),
    ("p30", (-4.0, 1.15, -4.0), (-.05, .66, .95), dict(lens=50)), ("front", (0, 1.0, -7), (0, .68, 0), dict(lens=90)), ("rear", (0, 1.3, 9.5), (0, .72, 2), dict(lens=90)),
]

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    car, whl, front = body().build("Delta"), wheel().build("DeltaWheel", 25), fan_wheel().build("DeltaWheelFront", 25)
    front.hide_render = True
    export(front, os.path.join(ROOT, "game", "models", "delta_wheel_front.glb"))
    export(car, os.path.join(ROOT, "game", "models", "delta.glb"))
    export(whl, os.path.join(ROOT, "game", "models", "delta_wheel.glb"))
    report(find_holes(car, 1.185)); report_flicker("Delta", find_flicker(car))
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args: preview(args[0], whl, WHEELS, SHOTS)
