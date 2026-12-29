"""Builds the Impreza WRC98 (two-door, 1998) and its wheels. Run with Blender:
     blender -b --factory-startup -P tools/build_impreza.py -- [preview_folder]
Coordinates are the game's: x right, y up, z backwards, in metres, with the front axle at z = 0 and the ground at y = 0.
The outline is measured from the side, front and rear drawing in reference/impreza (579 pixels to a metre from the side, 681 from
the ends), bumper and wing from the dimensions in FIA form A-5480, extensions 24/01 WR and 31/02 WR; details from the photos of R19 WRC.
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
from carkit import find_flicker, find_holes, preview, report, report_flicker

PX, SIZE = 150, 1024   # livery texture: pixels per metre, and its side length. tools/paint_impreza.py uses the same layout.
X0, TOPY, W = .95, 1.40, 666   # metres in front of the axle, highest point, length of the car in pixels

def livery_uv(panel, p):
    """Where a point on the car lands on the livery texture. Panels: left, right, top, front, rear."""
    along = (p.z + X0) * PX
    u, v = {"left": (along, (TOPY - p.y) * PX), "right": (W - along, 212 + (TOPY - p.y) * PX), "top": (along, 424 + (p.x + .93) * PX),
            "front": ((.93 - p.x) * PX, 706 + (.80 - p.y) * PX), "rear": (290 + (p.x + .93) * PX, 706 + (1.25 - p.y) * PX)}[panel]
    if panel == "front": v = min(max(v, 707), 820)
    return u / SIZE, 1 - v / SIZE

def panel_for(n, mid):
    if n.z < -.45 and mid.z < -.45 and mid.y < .66: return "front"
    if n.z > .30 and mid.z > 3.0 and mid.y < .93 and abs(n.x) < .75: return "rear"
    if abs(n.x) > .50: return "right" if n.x > 0 else "left"
    return "top" if mid.y > .60 else "front" if mid.z < 0 else "rear"

def paint_uv(n, mid, p): return livery_uv(panel_for(n, mid), p)

def cell(x, y, w, h):
    """Corners of a lettering cell on the texture, in pixels: bottom left, bottom right, top right, top left."""
    q = lambda a, b: (a / SIZE, 1 - b / SIZE); return [q(x, y + h), q(x + w, y + h), q(x + w, y), q(x, y)]
BANNER, REARSTRIP, PLATE_F, PLATE_R = cell(676, 0, 340, 44), cell(676, 48, 340, 40), cell(676, 92, 120, 28), cell(676, 124, 160, 38)
CREW, MAKERS, SPONSOR = cell(676, 168, 150, 110), cell(830, 168, 190, 34), cell(830, 206, 100, 100)
flip = lambda c: [c[1], c[0], c[3], c[2]]

AY = .325                    # axle height
FR, RR, RZ = .372, .375, 2.52  # arch radii, rear axle


def body():
    m = Mesh(paint_uv)
    def arch(z0, r, deg, x): a = math.radians(deg); return (x, AY + r * math.sin(a), z0 - r * math.cos(a))

    # Rows run from the centre line, over the wing, down the side: centre, bonnet edge, wing top, shoulder, crease, lower edge, floor.
    S = [
        [(0, .622, -.792), (.34, .626, -.775), (.58, .632, -.715), (.715, .626, -.625), (.790, .500, -.560), (.795, .360, -.545), (.70, .150, -.540)],
        [(0, .716, -.590), (.36, .722, -.585), (.605, .710, -.560), (.755, .668, -.520), (.815, .500, -.490), (.815, .330, -.480), (.72, .150, -.470)],
        [(0, .786, -.390), (.385, .791, -.390), (.625, .772, -.390), (.792, .712, -.390), arch(0, FR + .055, 13, .848), arch(0, FR, 0, .868), (.72, .150, -.390)],
        [(0, .815, -.240), (.40, .819, -.240), (.635, .800, -.240), (.816, .745, -.240), arch(0, FR + .055, 48, .870), arch(0, FR, 46, .884), None],
        [(0, .845, .000), (.425, .847, .000), (.650, .828, .000), (.832, .776, .000), arch(0, FR + .055, 90, .874), arch(0, FR, 90, .885), None],
        [(0, .862, .200), (.455, .861, .200), (.672, .838, .210), (.827, .792, .220), arch(0, FR + .055, 134, .866), arch(0, FR, 134, .880), None],
        [(0, .868, .300), (.490, .861, .330), (.692, .838, .360), (.819, .796, .360), arch(0, FR + .055, 167, .848), arch(0, FR, 180, .862), (.75, .150, .372)],
        [(0, .870, .395), (.60, .852, .450), (.725, .838, .545), (.818, .796, .545), (.840, .517, .500), (.812, .270, .500), (.76, .150, .500)],
        [(0, .880, 1.05), (.60, .860, 1.05), (.738, .856, 1.05), (.822, .812, 1.05), (.847, .520, 1.05), (.814, .270, 1.05), (.76, .150, 1.05)],
        [(0, .880, 1.65), (.60, .880, 1.65), (.742, .874, 1.65), (.824, .828, 1.65), (.850, .523, 1.65), (.817, .270, 1.65), (.76, .150, 1.65)],
        [(0, .880, 2.00), (.60, .890, 2.00), (.740, .886, 2.00), (.829, .838, 2.00), (.855, .530, 2.00), (.822, .280, 2.00), (.76, .150, 2.00)],
        [(0, .880, 2.13), (.60, .890, 2.13), (.737, .890, 2.13), (.833, .841, 2.13), arch(RZ, RR + .055, 13, .858), arch(RZ, RR, 0, .866), (.75, .150, 2.145)],
        [(0, .880, 2.27), (.60, .890, 2.27), (.731, .894, 2.27), (.838, .841, 2.27), arch(RZ, RR + .055, 48, .872), arch(RZ, RR, 46, .882), None],
        [(0, .880, 2.52), (.60, .900, 2.52), (.716, .900, 2.52), (.841, .834, 2.52), arch(RZ, RR + .055, 90, .876), arch(RZ, RR, 90, .885), None],
        [(0, .945, 2.77), (.60, .930, 2.77), (.702, .908, 2.77), (.836, .824, 2.77), arch(RZ, RR + .055, 134, .870), arch(RZ, RR, 134, .882), None],
        [(0, .950, 2.880), (.60, .938, 2.825), (.692, .912, 2.885), (.828, .815, 2.885), arch(RZ, RR + .055, 167, .858), arch(RZ, RR, 180, .866), (.74, .200, 2.897)],
        [(0, .954, 3.06), (.58, .944, 3.06), (.678, .915, 3.050), (.812, .800, 3.040), (.845, .560, 3.030), (.840, .400, 3.030), (.72, .220, 3.020)],
        [(0, .950, 3.28), (.54, .941, 3.262), (.650, .910, 3.225), (.768, .788, 3.190), (.815, .560, 3.170), (.810, .400, 3.160), (.70, .240, 3.160)],
        [(0, .916, 3.345), (.52, .908, 3.320), (.625, .880, 3.288), (.716, .780, 3.252), (.772, .560, 3.218), (.765, .420, 3.215), (.66, .260, 3.200)],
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
    F2, R2 = dense(F2, 0, FR, .055), dense(R2, RZ, RR, .055)
    S = S[:2] + F2 + S[7:11] + R2 + S[16:]

    m.shell = []         # numbers of the panels round the cabin; build_impreza_cockpit.py gives them an inner side
    deck = next(i for i, s in enumerate(S) if s[0][2] == 2.880)
    for i, (a, b) in enumerate(zip(S, S[1:])):
        cabin = a[0][2] >= .39 and i < deck
        for r in range(6):
            q = [a[r], a[r + 1], b[r + 1], b[r]]
            if None in q or (r < 2 and cabin): continue  # the cabin stands here
            if b[0][2] == .395 and r < 2: q = [a[0], a[1], (.36, .862, .372), (0, .8685, .322)] if r == 0 else [a[1], a[2], b[2], (.60, .852, .450), (.36, .862, .372)]   # the bonnet ends at the screen
            m.sym("paint", q, (0, .4, q[0][2] / 2 + q[3][2] / 2))
            if r in (2, 3, 4) and cabin: m.shell += [len(m.faces) - 2, len(m.faces) - 1]
        fa, fb = a[6] or (.42, .16, a[5][2]), b[6] or (.42, .16, b[5][2])
        m.sym("well", [(0, fa[1], fa[2]), fa, fb, (0, fb[1], fb[2])], (0, .6, fa[2]))

    # Dark wheel wells behind the arches
    for z0, rows in ((0, F2), (RZ, R2)):
        edge = [s[5] for s in rows]
        for a, b in zip(edge, edge[1:]): m.sym("well", [a, b, (.42, b[1], b[2]), (.42, a[1], a[2])], (.6, 2 * a[1], 2 * a[2] - z0))
        for end, floor in ((edge[0], ends[z0][0]), (edge[-1], ends[z0][1])): m.sym("well", [end, (.42, end[1], end[2]), (.42, .150, end[2]), floor], (.6, .3, z0), both=True)
        m.sym("well", [(.42, .16, edge[0][2])] + [(.42, e[1], e[2]) for e in edge] + [(.42, .16, edge[-1][2])], (.2, .5, z0))

    # Sill skirts, standing out from the doors and widening towards the wheels
    A, M1, M2, B = ([(.812, .285, z0), (x, .245, z1), (x - .008, .135, z1), (.76, .150, z0)] for z0, z1, x in ((.40, .42, .868), (.75, .75, .842), (1.85, 1.85, .846), (2.13, 2.11, .866)))
    for P0, P1 in ((A, M1), (M1, M2), (M2, B)):
        for i in range(3): m.sym("paint", [P0[i], P0[i + 1], P1[i + 1], P1[i]], (.7, .22, 1.2))
    m.sym("paint", A, (.8, .2, 1)); m.sym("paint", B, (.8, .2, 1))

    # --- Cabin ---
    first = len(m.faces)
    base = [(0, .8685, .322), (.36, .862, .372), (.60, .852, .450), (.725, .838, .545)]
    top = [(0, 1.264, 1.045), (.22, 1.260, 1.052), (.40, 1.245, 1.072), (.500, 1.214, 1.100)]
    for i in range(3): m.sym("glass", [base[i], base[i + 1], top[i + 1], top[i]], (0, .8, 1.3))
    for i in range(3):   # scuttle and black seal below the screen
        a, b = base[i], base[i + 1]; m.sym("black", [a, b, (b[0], b[1] - .012, b[2] - .050), (a[0], a[1] - .012, a[2] - .050)], (0, 0, a[2]))
        c, d = [tuple(u + (v - u) * .045 for u, v in zip(base[k], top[k])) for k in (i, i + 1)]; up = lambda p: (p[0], p[1] + .006, p[2] - .005); m.sym("black", [up(a), up(b), up(d), up(c)], (0, .8, 1.3))
    # Roof: edge points run along the drip rail
    R = [top,
         [(0, 1.310, 1.25), (.25, 1.306, 1.25), (.43, 1.290, 1.25), (.527, 1.254, 1.25)],
         [(0, 1.337, 1.53), (.26, 1.333, 1.53), (.45, 1.316, 1.53), (.543, 1.276, 1.53)],
         [(0, 1.338, 1.80), (.26, 1.334, 1.80), (.45, 1.317, 1.80), (.545, 1.276, 1.80)],
         [(0, 1.320, 2.05), (.26, 1.316, 2.05), (.445, 1.298, 2.05), (.537, 1.258, 2.05)],
         [(0, 1.284, 2.275), (.25, 1.280, 2.277), (.42, 1.263, 2.285), (.520, 1.222, 2.300)]]
    for A, B in zip(R, R[1:]):
        for i in range(3): m.sym("paint", [A[i], A[i + 1], B[i + 1], B[i]], (0, .8, 1.6))
    # The side of the cabin leans in from the belt to the roof. P gives a point on it: z at the belt, z at the roof, height 0 to 1.
    def along(rows, k, z): return next(tuple(u + (v - u) * (z - a[k][2]) / (b[k][2] - a[k][2]) for u, v in zip(a[k], b[k])) for a, b in zip(rows, rows[1:]) if a[k][2] <= z <= b[k][2] + 1e-6)
    belt, rail = lambda z: along(S, 2, z), lambda z: along(R, 3, z)
    def P(zb, zt, t):
        a, b = belt(zb), rail(zt); bow = .030 * 4 * t * (1 - t) * min(1, max(0, (zb - .55) / .35), max(0, (2.75 - zb) / .35))   # the side is a little rounded
        p = [u + (v - u) * t for u, v in zip(a, b)]; p[0] += bow; return tuple(p)
    def curve(zb, zt, t, far): q = P(zb, zt, t); return (q[0], q[1], q[2] + far * 4 * t * (1 - t))   # the same, with the edge bent to the back
    inside = (0, 1.0, 1.5); lo, hi = .06, .93
    low = lambda b0, b1: [s[2] for s in S if b0 + .002 < s[2][2] < b1 - .002]; high = lambda t0, t1: [s[3] for s in R if t0 + .002 < s[3][2] < t1 - .002]
    def post(mat, b0, t0, b1, t1, l=0.0, h=1.0):
        """A field of the side. Split at half height, so it follows the rounding."""
        cut = [t for t in (l, .06, .20, .33, .50, .66, .80, .93, h) if l <= t <= h]; cut = sorted(set(cut))
        for u, v in zip(cut, cut[1:]):
            m.sym(mat, [P(b0, t0, u)] + (low(b0, b1) if u == 0 else []) + [P(b1, t1, u), P(b1, t1, v)] + (high(t0, t1)[::-1] if v == 1 else []) + [P(b0, t0, v)], inside)
    post("paint", .545, 1.100, .575, 1.130); post("black", .575, 1.130, .610, 1.165)
    post("black", .610, 1.165, .740, 1.200, 0, .33)                                                   # corner that carries the mirror
    for u, v, mat in ((.33, .50, "glass"), (.50, .66, "glass"), (.66, .80, "glass"), (.80, hi, "glass"), (hi, 1, "black")): m.sym(mat, [P(.610, 1.165, u), P(.740, 1.200, u), P(.740, 1.200, v), P(.610, 1.165, v)], inside)
    for b0, t0, b1, t1, far in ((.740, 1.200, 1.690, 1.640, 0), (1.800, 1.750, 2.300, 2.000, .085)):    # door, rear side window
        l = lo if b0 < 1 else .20
        E = lambda t: curve(b1, t1, t, far)
        m.sym("black", [P(b0, t0, 0)] + low(b0, b1) + [P(b1, t1, 0), E(lo), P(b0, t0, lo)], inside)
        if l > lo: m.sym("black", [P(b0, t0, lo), E(lo), E(l), P(b0, t0, l)], inside)
        cut = [l] + [t for t in (.20, .33, .50, .66, .80) if t > l] + [hi]
        for u, v in zip(cut, cut[1:]): m.sym("glass", [P(b0, t0, u), E(u), E(v), P(b0, t0, v)], inside)
        m.sym("black", [P(b0, t0, hi), E(hi), P(b1, t1, 1)] + high(t0, t1)[::-1] + [P(b0, t0, 1)], inside)
    post("black", 1.690, 1.640, 1.800, 1.750)
    cut = [0, lo, .20, .33, .50, .66, .80, hi, 1]
    for u, v in zip(cut, cut[1:]):
        g, h_ = lambda t: curve(2.300, 2.000, t, .085), lambda t: curve(2.440, 2.075, t, .095)
        m.sym("black", [g(u)] + (low(2.300, 2.440) if u == 0 else []) + [h_(u), h_(v)] + (high(2.000, 2.075)[::-1] if v == 1 else []) + [g(v)], inside)
        m.sym("paint", [h_(u)] + (low(2.440, 2.825) if u == 0 else []) + [P(2.825, 2.300, u), P(2.825, 2.300, v)] + (high(2.075, 2.300)[::-1] if v == 1 else []) + [h_(v)], inside)   # the broad rear pillar
    # Rear screen, with a black border
    back = (0, .7, 1.8)
    g0, g1 = R[-1], [(0, .950, 2.880), (.30, .946, 2.868), (.52, .940, 2.845), (.60, .938, 2.825)]
    e = lambda i, t: tuple(u + (v - u) * t + (0, .012 * 4 * t * (1 - t), .012 * 4 * t * (1 - t))[k] for k, (u, v) in enumerate(zip(g0[i], g1[i])))
    for t0, t1, mat in ((0, .06, "black"), (.06, .34, "glass"), (.34, .67, "glass"), (.67, .93, "glass"), (.93, 1, "black")):
        for i in range(3): m.sym(mat if i < 2 or t1 < .1 else "glass", [e(i, t0), e(i + 1, t0), e(i + 1, t1), e(i, t1)], back)
    cut = [0, lo, .20, .33, .50, .66, .80, hi, 1]; at_e = {0: 1, lo: .93, .33: .67, .66: .34, hi: .06, 1: 0}      # from the screen to the pillar; both run at the same heights
    keys = sorted(at_e)
    for u, v in zip(keys, keys[1:]): m.sym("black", [e(3, at_e[u]), *[P(2.825, 2.300, t) for t in cut if u <= t <= v], e(3, at_e[v])], back)
    m.sym("paint", [(.60, .938, 2.825), belt(2.825), S[deck][2]], (0, .5, 2.6))
    m.shell += [k for k in range(first, len(m.faces)) if m.mats[k] in ("paint", "black")]

    # --- Tail ---
    T, T1, T2 = S[-1], S[-2], S[-3]; yb = .560
    m.sym("paint", [T[0], T[1], (.52, .770, 3.345), (0, .770, 3.368)], back); m.sym("paint", [T[1], T[2], T[3], (.52, .770, 3.345)], back)
    m.sym("paint", [(0, .770, 3.368), (.52, .770, 3.345), (.52, yb, 3.340), (0, yb, 3.366)], back); m.sym("paint", [(.52, .770, 3.345), T[3], T[4], (.52, yb, 3.340)], back)
    m.sym("paint", [(0, yb, 3.366), (.52, yb, 3.340), T[4], T[5], T[6], (0, .26, 3.300)], back)
    lerp = lambda a, b, t: tuple(u + (v - u) * t for u, v in zip(a, b))
    def lamp_at(k, y, out=.007):
        """A point on the lamps, which run round the corner of the tail: 0 to 4 from the inner end to the front end."""
        t = (y - .560) / .220
        if k < 2: x = (.352 + .018 * t, .52)[k]; return (x, y, (3.350, 3.341)[k] + .004 * t + out)
        a = {2: lerp(T[4], T[3], t), 3: lerp(T1[4], T1[3], t), 4: lerp(lerp(T1[4], T2[4], .85), lerp(T1[3], T2[3], .85 - .25 * t), t)}[k]
        n = {2: (.62, .1, .78), 3: (.95, .15, .28), 4: (.98, .15, .12)}[k]; return tuple(u + v * out * 2.2 for u, v in zip(a, n))
    for y0, y1, inner_mat in ((.568, .600, "red"), (.600, .642, "lamp"), (.642, .694, "amber"), (.694, .770, "red")):
        for k in range(4): m.sym(inner_mat if k < 2 else "red", [lamp_at(k, y0), lamp_at(k + 1, y0), lamp_at(k + 1, y1), lamp_at(k, y1)], (0, .66, 2.9))
    for y in (.568, .770): m.sym("black", [lamp_at(k, y) for k in range(5)] + [lamp_at(k, y, -.002) for k in range(4, -1, -1)], (.6, .67, 3.1))   # their casing
    for k in (0, 4): m.sym("black", [lamp_at(k, .568), lamp_at(k, .770), lamp_at(k, .770, -.002), lamp_at(k, .568, -.002)], (.6, .67, 3.2))
    for x in (.255,): m.box("metal", (x, .600, 3.350), (x + .008, .690, 3.366), True)                  # boot catches

    # --- Bumpers: a profile led around the corner. The length of the outward direction shrinks the profile towards the wheels ---
    def bumper(path, prof, mid):
        rows = [[(x + ox * o, y, z + oz * o) for o, y in prof] for x, z, ox, oz in path]
        for a, b in zip(rows, rows[1:]):
            for i in range(len(prof) - 1): m.sym("paint", [a[i], b[i], b[i + 1], a[i + 1]], mid)
            m.sym("well", [a[-1], b[-1], (0, b[-1][1], b[-1][2]), (0, a[-1][1], a[-1][2])], (0, 1, a[-1][2]))   # underside
        m.sym("paint", rows[-1], (.8, .35, 9 if path[0][1] > 0 else -9))                                  # end at the wheel arch
    fp = [(0, -.815, 0, -1), (.22, -.812, 0, -1), (.42, -.796, .06, -1), (.60, -.742, .30, -.92), (.72, -.665, .55, -.62), (.795, -.570, .45, -.30), (.838, -.470, .24, -.05), (.862, -.374, .15, 0)]
    front_prof = [(-.030, .506), (.040, .498), (.076, .478), (.078, .450), (.056, .432), (.048, .212), (.082, .200), (.094, .176), (.090, .132), (.040, .122), (-.080, .122)]
    bumper(fp, front_prof, (0, .30, -.2))
    rp = [(0, 3.372, 0, 1), (.30, 3.366, 0, 1), (.50, 3.342, .10, 1), (.66, 3.285, .35, .80), (.765, 3.200, .50, .45), (.822, 3.080, .35, .10), (.862, 2.896, .12, 0)]
    rear_prof = [(-.030, .585), (.066, .572), (.082, .552), (.080, .470), (.062, .436), (.056, .310), (.030, .235), (-.060, .205)]
    bumper(rp, rear_prof, (0, .40, 2.6))
    m.sym("well", [(.866, .330, -.369), (.720, .150, -.388), (.850, .124, -.371), (.864, .300, -.370)], both=True); m.sym("well", [(.864, .330, 2.892), (.740, .200, 2.894), (.852, .207, 2.892), (.862, .300, 2.892)], both=True)   # between bumper and wheel well
    def on(path, x, out):
        """The spot on a bumper at this distance from the middle, this far outside its path."""
        a, b = next((a, b) for a, b in zip(path, path[1:]) if a[0] <= x <= b[0] + 1e-9); t = (x - a[0]) / (b[0] - a[0]); q = [u + (v - u) * t for u, v in zip(a, b)]; return q[0] + q[2] * out, q[1] + q[3] * out
    def strip(mat, x0, x1, y0, y1, out=.054, n=3, path=fp, mid=(0, .3, 0), rim=True):
        """A patch that lies on the bumper."""
        P = lambda t, y, o, low: (lambda q: (q[0], y, q[1]))(on(path, x0 + (x1 - x0) * t, o))
        cut = sorted({k / n for k in range(n + 1)} | {(q[0] - x0) / (x1 - x0) for q in path if x0 + .01 < q[0] < x1 - .01})
        for a, b in zip(cut, cut[1:]): m.sym(mat, [P(a, y0, out, 1), P(b, y0, out, 1), P(b, y1, out, 0), P(a, y1, out, 0)], mid)
        if rim:
            for t in (0, 1) if x0 else (1,): m.sym(mat, [P(t, y0, out, 1), P(t, y1, out, 0), P(t, y1, out - .012, 0), P(t, y0, out - .012, 1)], (*on(path, (x0 + x1) / 2, 0)[:1], (y0 + y1) / 2, mid[2] + .0))
    strip("well", 0, .330, .220, .424, .060, 4)                                                       # intercooler opening
    for y in (.262, .304, .346, .388): strip("fan", 0, .322, y, y + .005, .064, 4, rim=False)
    m.face("paint", [(-.150, .388, -.888), (.150, .388, -.888), (.150, .450, -.898), (-.150, .450, -.898)], (0, .42, 0), uv=flip(PLATE_F))
    for s in (-1, 1):                                                                                 # covers over the lamp holes
        x, z = on(fp, .505, .060); m.tube("paint", (s * x, .312, z + .03), (s * x, .312, z - .010), .112, .106, 14); m.face("paint", [(s * (x + .106 * math.cos(math.tau * (i + .5) / 14)), .312 + .106 * math.sin(math.tau * (i + .5) / 14), z - .010 + .02 * math.cos(math.tau * (i + .5) / 14)) for i in range(14)], (s * x, .312, 0))
    strip("amber", .640, .795, .352, .412, .062, 3); strip("well", .650, .815, .235, .332, .062, 3)
    strip("black", 0, .60, .136, .140, .097, 3, rim=False)

    # --- Nose ---
    n = S[0]; ahead = (0, .55, 0); f0, f1, f2 = (0, .470, -.812), (.34, .470, -.795), (.58, .470, -.735)
    m.sym("paint", [n[0], n[1], f1, f0], ahead); m.sym("paint", [n[1], n[2], f2, f1], ahead); m.sym("paint", [n[2], n[3], n[4], f2], ahead)
    m.sym("paint", [f0, f1, f2, n[4], n[5], n[6], (0, .150, -.60)], ahead)
    gz = lambda y, o: -.790 - (.622 - y) * .145 - o
    m.sym("black", [(0, .606, gz(.606, .010)), (.322, .610, gz(.610, -.004)), (.262, .502, gz(.502, .000)), (0, .498, gz(.498, .010))], ahead)
    m.sym("paint", [(0, .622, gz(.622, .001)), (.336, .626, gz(.622, -.014)), (.322, .610, gz(.610, -.004)), (0, .606, gz(.606, .010))], (0, .3, 0))
    m.disc("metal", (0, .556, gz(.556, .016)), .038, (0, 0, -1), 10, squash=.62); m.disc("dash", (0, .556, gz(.556, .019)), .030, (0, 0, -1), 10, squash=.55)
    def head(k, y, out=.008):
        """A point on the headlamps, which run round the corner: 0 to 3 from the grille to the wing."""
        t = (.626 - y) / .126; low = (.626 - y) / .156
        if k == 0: return (.352, y, lerp(n[1], f1, low)[2] - out)
        if k == 1: return (.58, y, lerp(n[2], f2, low)[2] - out)
        a = lerp(n[3], n[4], t); c = lerp(S[1][3], S[1][4], (.668 - y) / .168)
        q = a if k == 2 else lerp(a, c, .80); d = (.62, .1, -.78) if k == 2 else (.93, .2, -.3); return tuple(u + v * out * 1.9 for u, v in zip(q, d))
    top_y, low_y = (.604, .614, .612, .602), (.508, .506, .508, .520)
    for k in range(3): m.sym("lamp", [head(k, low_y[k]), head(k + 1, low_y[k + 1]), head(k + 1, top_y[k + 1]), head(k, top_y[k])], (0, .56, 0))
    ring_ = [(k, top_y[k]) for k in range(4)] + [(k, low_y[k]) for k in range(3, -1, -1)]
    for (k, y), (j, w) in zip(ring_, ring_[1:] + ring_[:1]): m.sym("black", [head(k, y), head(j, w), head(j, w, -.004), head(k, y, -.004)], (.62, .56, -.60), both=True)
    m.sym("black", [head(2, .508, .0095), head(2, .612, .0095), lerp(head(2, .612, .0095), head(1, .612, .0095), .06), lerp(head(2, .508, .0095), head(1, .508, .0095), .06)], (0, .56, 0))

    # --- Bonnet: scoop, vents, catches ---
    def height(x, z):
        a, b = next((a, b) for a, b in zip(S, S[1:]) if a[0][2] <= z <= b[0][2]); t = (z - a[0][2]) / (b[0][2] - a[0][2]); c = [tuple(u + (v - u) * t for u, v in zip(a[k], b[k])) for k in range(4)]
        for p, q in zip(c, c[1:]):
            if p[0] <= x <= q[0]: return p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0])
    h = lambda x, z, up=0.0: (x, height(x, z) + up, z)
    m.sym("black", [h(0, -.090, 0), h(.255, -.090, 0), h(.292, -.086, .020), h(.262, -.080, .052), h(0, -.092, .056)], (0, .7, .4))
    m.sym("paint", [h(0, -.092, .056), h(.262, -.080, .052), h(.292, .060, .032), h(.292, .170, -.001), h(0, .180, -.001), h(0, .060, .046)], (0, .5, .1))
    m.sym("paint", [h(.262, -.080, .052), h(.292, -.086, .020), h(.315, -.040, -.001), h(.315, .110, -.001), h(.292, .170, -.001), h(.292, .060, .032)], (0, .7, .1))
    m.sym("paint", [h(.255, -.090, 0), h(.315, -.040, -.001), h(.292, -.086, .020)], (.1, .7, .2))
    for x in (.09, .18): m.box("paint", (x - .004, height(x, -.08), -.104), (x + .004, height(x, -.08) + .047, -.095), True)
    def vent(x0, x1, z0, z1, rows, slant=.10):
        for k in range(rows):
            z = z0 + (z1 - z0) * k / rows; d = (z1 - z0) / rows * .60; g = lambda x: z + slant * (x - x0)
            m.sym("black", [h(x0, g(x0), .003), h(x1, g(x1), .003), h(x1, g(x1) + d, .011), h(x0, g(x0) + d, .011)], (0, .3, z + .5), both=True)
            m.sym("paint", [h(x0, g(x0) + d, .012), h(x1, g(x1) + d, .012), h(x1, g(x1) + d * 1.6, .002), h(x0, g(x0) + d * 1.6, .002)], (0, .3, z))
    vent(.345, .600, -.215, -.085, 2)
    for x, z in ((.52, -.515),): m.box("metal", (x - .020, height(x, z), z - .012), (x + .020, height(x, z) + .010, z + .012), True)

    # --- Roof: two small scoops side by side, aerials ---
    top_at = lambda x, z: next(p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0]) for a, b in zip(R, R[1:]) if a[0][2] <= z <= b[0][2] for c in [[lerp(a[i], b[i], (z - a[0][2]) / (b[0][2] - a[0][2])) for i in range(4)]] for p, q in zip(c, c[1:]) if p[0] <= x <= q[0])
    r = lambda x, z, up=0.0: (x, top_at(x, z) + max(up, .009), z)
    x0, x1, z0, z1 = .095, .345, 1.130, 1.330
    m.sym("well", [r(x0, z0 + .012, .001), r(x1, z0 + .012, .001), r(x1, z0 + .012, .040), r(x0, z0 + .012, .040)], (.2, 1.2, 2))
    m.sym("paint", [r(x0, z0, .044), r(x1, z0, .044), r(x1, z1, .006), r(x0, z1, .006)], (.2, 1.0, 1.2)); m.sym("paint", [r(x0, z0, .040), r(x1, z0, .040), r(x1, z0, .044), r(x0, z0, .044)], (.2, 1.29, 2)); m.sym("black", [r(x0, z0, .040), r(x1, z0, .040), r(x1, z0 + .012, .040), r(x0, z0 + .012, .040)], (.2, 2, 1.2))
    for x in (x0, x1): m.sym("paint", [r(x, z0, .044), r(x, z1, .006), r(x, z1, 0), r(x, z0 + .012, .0)], (.22, 1.3, 1.2), both=True)
    m.sym("paint", [r(x0, z1, .006), r(x1, z1, .006), r(x1, z1, .0), r(x0, z1, .0)], (.2, 1.3, 1))
    for x, z in ((0, 1.24), (-.30, 1.76)): m.tube("black", (x, top_at(abs(x), z) + .005, z), (x, top_at(abs(x), z) + .050, z + .004), .011, .008, 6, cap="black"); m.tube("metal", (x, top_at(abs(x), z) + .05, z + .004), (x + .003, top_at(abs(x), z) + .42, z + .06), .003, .0015, 4)

    # --- Rear wing: 1330 mm wide, end plates standing on the boot, blade 185 mm deep ---
    o, i_ = .665, .622
    plate = [(2.945, .938), (3.160, 1.172), (3.215, 1.200), (3.372, 1.196), (3.342, 1.110), (3.250, .965), (3.262, .942)]
    lean = lambda y: .018 * (1.2 - y) / .26
    out_ = [(o - lean(y), y, z) for z, y in plate]; in_ = [(i_ - lean(y), y, z) for z, y in plate]
    m.sym("paint", out_, (.3, 1.05, 3.1)); m.sym("paint", in_, (.9, 1.05, 3.1))
    for k in range(len(plate)): j = (k + 1) % len(plate); m.sym("paint", [out_[k], out_[j], in_[j], in_[k]], (.64, 1.06, 3.18))
    blade = [(3.168, 1.150), (3.196, 1.166), (3.352, 1.186), (3.352, 1.176), (3.210, 1.140)]
    for k in range(len(blade)): j = (k + 1) % len(blade); m.sym("paint", [(0, blade[k][1], blade[k][0]), (i_ - .004, blade[k][1], blade[k][0]), (i_ - .004, blade[j][1], blade[j][0]), (0, blade[j][1], blade[j][0])], (.3, 1.163, 3.26))
    w0, w1 = (3.045, 1.000), (3.255, 1.075)                                                           # sponsors' names on the end plates
    for s, uv in ((-1, SPONSOR), (1, flip(SPONSOR))): m.face("paint", [(s * (o + .003 - lean(y)), y, z) for z, y in ((2.985, .958), (3.215, .958), (3.330, 1.185), (3.190, 1.185))], (0, 1.05, 3.1), uv=uv)

    # --- Small parts ---
    for s in (-1, 1):                                                                                 # carbon mirrors, pointed towards the front
        q = lambda x, y, z: (s * x, y, z); ring = [(.806 + .070 * math.cos(a), .932 + .060 * math.sin(a), .765) for a in (math.tau * (i + .5) / 8 for i in range(8))]; tip = (.780, .915, .600)
        for a, b in zip(ring, ring[1:] + ring[:1]): m.face("black", [q(*a), q(*b), q(*tip)], q(.80, .925, .72))
        m.face("black", [q(*a) for a in ring], q(.80, .93, .6)); m.face("metal", [q(.806 + (a[0] - .806) * .84, .930 + (a[1] - .930) * .84, .769) for a in ring], q(.80, .93, .6))
        m.face("black", [q(.735, .858, .66), q(.780, .895, .69), q(.780, .895, .74), q(.738, .864, .76)], both=True)
    for y0, y1, x, mat in ((.690, .738, .846, "black"), (.700, .728, .852, "paint")): m.sym(mat, [(x, y0, 1.535), (x, y0, 1.690), (x - .006, y1, 1.690), (x - .006, y1, 1.535)], (0, .7, 1.6))
    m.box("amber", (.800, .640, .395), (.856, .668, .455), True)
    def seam(p, q, w=.007):
        d = (V(q) - V(p)).normalized(); o = V((1, 0, 0)).cross(d) * w / 2; k = V((.003, .006, 0)) if p[1] + q[1] > 1.60 else V((.005, 0, 0))
        m.sym("seam", [tuple(V(p) + o + k), tuple(V(q) + o + k), tuple(V(q) - o + k), tuple(V(p) - o + k)])
    def edge_at(z, k0, t): return lerp(along(S, k0, z), along(S, k0 + 1, z), t)
    for path in ([edge_at(.548, 2, .02), edge_at(.548, 3, .02), edge_at(.548, 3, .5), edge_at(.548, 4, .02), edge_at(.560, 4, .92)],
                 [edge_at(1.800, 2, .02), edge_at(1.803, 3, .02), edge_at(1.815, 3, .5), edge_at(1.800, 4, .02), edge_at(1.740, 4, .90)]):
        for p, q in zip(path, path[1:]): seam(p, q)
    for k in range(10):                                                                               # bonnet shut line
        z_, w_ = -.560 + .098 * k, -.560 + .098 * (k + 1); x_ = lambda z: along(S, 2, max(z, -.559))[0] - .004
        m.sym("seam", [(x_(z) - d, height(x_(z) - d, z) + .008, z) for z, d in ((z_, .007), (z_, 0), (w_, 0), (w_, .007))] if w_ < .30 else [(x_(.29) - .007, height(x_(.29) - .007, .29) + .008, .29), (x_(.29), height(x_(.29), .29) + .008, .29), (x_(.296), height(x_(.296), .296) + .008, .296)], (0, 0, z_))
        if w_ >= .30: break
    m.tube("metal", (.315, .245, 3.02), (.330, .238, 3.485), .046, .046, 9, cap="well")                 # one wide exhaust, on the right
    for z, y1, z1 in ((.392, .062, .440), (2.915, .062, 2.985)): m.sym("black", [(.62, .36, z), (.878, .36, z), (.884, y1, z1), (.62, y1, z1)], both=True)   # mud flaps
    m.face("paint", [(-.262, .312, 3.442), (.262, .312, 3.442), (.262, .426, 3.442), (-.262, .426, 3.442)], (0, .36, 3), uv=PLATE_R)
    for x0_, x1_ in ((-.262, .262),): m.face("black", [(x0_ - .012, .300, 3.4395), (x1_ + .012, .300, 3.4395), (x1_ + .012, .438, 3.4395), (x0_ - .012, .438, 3.4395)], (0, .36, 3))
    def screen(x, y):
        """The spot on the windscreen at this width and height, a finger's breadth in front of it."""
        t, k = 0, abs(x)
        for _ in range(6):
            s = min(k / (1 - t * (1 - top[3][0] / base[3][0])), base[3][0]); i = next(i for i in range(3) if s <= base[i + 1][0] + 1e-9); f = (s - base[i][0]) / (base[i + 1][0] - base[i][0])
            (yb_, zb), (yt, zt) = ([u + (v - u) * f for u, v in zip(q[i][1:], q[i + 1][1:])] for q in (base, top)); t = (y - yb_) / (yt - yb_)
        return (x, y, zb + (zt - zb) * t - .034)
    for x in (.02, -.52):                                                                             # wipers
        w = [screen(x, .895), screen(x + .015, .893), screen(x + .46, .915), screen(x + .46, .903)]; m.face("black", [w[0], w[1], w[2]], (0, .5, 1), both=True); m.face("black", [w[0], w[2], w[3]], (0, .5, 1), both=True)

    # --- Lettering on glass: strips across the screens, the crew on the side windows ---
    def across(lines, t0, t1, rect, lift, away, back=False):
        q = lambda i, t: lines(i, t); cols = [(3, -1), (2, -1), (1, -1), (0, 1), (1, 1), (2, 1), (3, 1)]; span = q(3, (t0 + t1) / 2)[0]
        for (i, s), (j, t) in zip(cols, cols[1:]):
            U = lambda i, s: .5 + (1 if back else -1) * q(i, (t0 + t1) / 2)[0] * s / span / 2; uv = lambda u, v: (rect[0][0] + (rect[1][0] - rect[0][0]) * u, rect[0][1] + (rect[3][1] - rect[0][1]) * v)
            f = lambda i, s, t: (q(i, t)[0] * s, q(i, t)[1] + lift[0], q(i, t)[2] + lift[1]); lo_, hi_ = (t1, t0) if back else (t0, t1)
            m.face("paint", [f(i, s, lo_), f(j, t, lo_), f(j, t, hi_), f(i, s, hi_)], away, uv=[uv(U(i, s), 0), uv(U(j, t), 0), uv(U(j, t), 1), uv(U(i, s), 1)])
    across(lambda i, t: lerp(base[i], top[i], t), .83, .975, BANNER, (.007, -.006), (0, .9, 1.6))
    across(e, .075, .235, REARSTRIP, (.006, .006), (0, .8, 1.8), True)
    for s, uv in ((-1, CREW), (1, flip(CREW))):
        cut = (.235, .40, .56, .72, .88); L, R_ = (lambda t: lerp(P(1.835, 1.785, t), P(1.825, 1.780, t), t)), (lambda t: curve(2.215, 1.960, t, .055))
        for u, v in zip(cut, cut[1:]):
            q = [L(u), R_(u), R_(v), L(v)]; k = lambda t: (t - cut[0]) / (cut[-1] - cut[0]); c = [lerp(uv[0], uv[3], k(u)), lerp(uv[1], uv[2], k(u)), lerp(uv[1], uv[2], k(v)), lerp(uv[0], uv[3], k(v))]
            m.face("paint", [(s * (p[0] + .007), p[1] + .001, p[2]) for p in q], (0, 1, 2), uv=c)
    for s, uv in ((-1, MAKERS), (1, flip(MAKERS))):
        q = [P(1.835, 1.785, .035), P(2.290, 2.015, .035), P(2.290, 2.015, .185), P(1.835, 1.785, .185)]; m.face("paint", [(s * (p[0] + .009), p[1], p[2]) for p in q], (0, 1, 2), uv=uv)
    return m


def wheel(R=.725):
    """Gold six-spoke Speedline. Radius 1 and width 1; the game scales it to the fitted tyre. Outer face at +x. R: rim against tyre."""
    m = Mesh(); N = 24; tau = math.tau
    ring = lambda x, r, n=N, o=0.0: [(x, r * math.cos(tau * (i + o) / n), r * math.sin(tau * (i + o) / n)) for i in range(n)]
    rows = [ring(x, r) for x, r in [(-.5, R), (-.5, .93), (-.40, 1.0), (.40, 1.0), (.5, .93), (.5, R)]]
    for a, b in zip(rows, rows[1:]):
        for i in range(N): j = (i + 1) % N; m.face("tyre", [a[i], a[j], b[j], b[i]], (0, 0, 0))
    toward = lambda p: (sum(q[0] for q in p) / len(p) - .2, *(sum(q[k] for q in p) / len(p) for k in (1, 2)))
    lip, lip2, bed, well = ring(.5, R), ring(.47, R - .035), ring(.36, R - .050), ring(.02, R - .055)
    for a, b, mat in ((lip, lip2, "rim"), (lip2, bed, "rim"), (bed, well, "well")):
        for i in range(N): j = (i + 1) % N; p = [a[i], a[j], b[j], b[i]]; c = [sum(q[k] for q in p) / 4 for k in range(3)]; m.face(mat, p, (c[0] - (.2 if mat == "rim" and a is lip else 0), c[1] * 2, c[2] * 2))
    m.face("well", well, (-1, 0, 0)); m.face("well", ring(-.5, R), (1, 0, 0))
    m.face("metal", ring(.10, R * .86), (-1, 0, 0)); m.face("well", ring(.108, R * .50), (-1, 0, 0))     # brake disc and its bell
    m.box("fan", (.112, -.18, R * .48), (.21, .18, R * .90))                                             # caliper
    at = lambda x, r, a, w: (x, r * math.cos(a) - w * math.sin(a), r * math.sin(a) + w * math.cos(a))
    hub_r, end_r = .30 * R / .725, R - .045
    for i in range(6):
        a = tau * (i + .5) / 6; w0, w1, w2 = hub_r * .577, .085, .115
        P0, P1, P2 = [at(.34, hub_r, a, s * w0) for s in (-1, 1)], [at(.42, hub_r + (end_r - hub_r) * .55, a, s * w1) for s in (-1, 1)], [at(.44, end_r, a, s * w2) for s in (-1, 1)]
        for p in ([P0[0], P0[1], P1[1], P1[0]], [P1[0], P1[1], P2[1], P2[0]]): m.face("rim", p, toward(p))
        for s in (0, 1):                                                                                 # the sides of a spoke
            for u, v in ((P0[s], P1[s]), (P1[s], P2[s])): m.face("rim", [u, v, (v[0] - .10, *v[1:]), (u[0] - .10, *u[1:])], at(.3, .5, a, 0))
    m.face("rim", [at(.34, hub_r / math.cos(math.pi / 6), tau * i / 6, 0) for i in range(6)], (-1, 0, 0))
    m.disc("well", (.345, 0, 0), .070, (1, 0, 0), 8)
    for k in range(5): a = tau * k / 5; m.tube("fan", (.33, .145 * math.cos(a), .145 * math.sin(a)), (.385, .145 * math.cos(a), .145 * math.sin(a)), .030, .026, 5, cap="fan")
    return m


WHEELS = [(0, 1.510, .225, .325), (2.52, 1.510, .225, .325)]
SHOTS = [
    ("side", (-8, .66, 1.27), (0, .66, 1.27), dict(ortho=4.6, size=(1380, 480))), ("sideR", (8, .66, 1.27), (0, .66, 1.27), dict(ortho=4.6, size=(1380, 480))),
    ("top", (0, 8, 1.27), (0, 0, 1.271), dict(ortho=4.6, size=(960, 960))),
    ("evo_front", (-3.1, 1.25, -5.2), (-.05, .60, .85), dict(lens=62)), ("evo_rear", (-3.3, 1.85, 6.6), (-.05, .62, 1.75), dict(lens=60)),
    ("quarterR", (4.0, 1.35, 6.0), (.05, .62, 1.6), dict(lens=56)), ("front", (0, .9, -7), (0, .66, 0), dict(lens=90)), ("rear", (0, 1.2, 10), (0, .68, 2), dict(lens=95)),
]

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    models = os.path.join(ROOT, "game", "models")
    car, whl, gravel = body().build("Impreza"), wheel().build("ImprezaWheel", 25), wheel(.62).build("ImprezaWheelGravel", 25)
    gravel.hide_render = True
    for ob, name in ((gravel, "impreza_wheel_gravel"), (car, "impreza"), (whl, "impreza_wheel")): export(ob, os.path.join(models, name + ".glb"))
    report(find_holes(car, 1.27)); report_flicker("Impreza", find_flicker(car)); report_flicker("wheel", find_flicker(whl))
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args: preview(args[0], whl, WHEELS, SHOTS)
