"""Builds the Alfa Romeo Giulia GTA 1300 Junior (Group 2, 1969) and its wheels. Run with Blender:
     blender -b --factory-startup -P tools/build_gta.py -- [preview_folder]
Coordinates are the game's: x right, y up, z backwards, in metres, with the front axle at z = 0 and the ground at y = 0.
The surfaces are in gta_shape.py. The outlines cut out of them here (windows, lamps, grille, doors) were traced on photos laid flat through the
same cameras (reference/gta/tests/curves.py); tools/match_photos.py lays the finished car over the photos to check it. The car on the photos has
no rally lamps: the two pairs under the headlamps are placed after the model of the 1969 Tour de Corse car.
Heights in this file are those of the measuring frame; the last step of body() lifts the car by -DROP.
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
from carkit import find_flicker, find_holes, preview, report, report_flicker
from patchkit import Region, band, both, dense, panel, rounded, weld
import gta_shape as K
from shapekit import clamp, lerp, smooth

PX, SIZE = 400, 2048            # livery texture: pixels per metre, and its side length. tools/paint_gta.py uses the same layout.
X0, TOPY, W, HALF = .70, 1.22, 1620, .86   # metres in front of the axle, highest point, length of the car in pixels, half its width in metres
BASE = K.BASE

def livery_uv(panel, p):
    """Where a point on the car (heights of the measuring frame) lands on the livery texture. Panels: left, right, top, front, rear."""
    along = (p[2] + X0) * PX; x, y = p[0], p[1]
    u, v = {"left": (along, (TOPY - y) * PX), "right": (W - along, 432 + (TOPY - y) * PX), "top": (along, 864 + (x + HALF) * PX),
            "front": ((HALF - x) * PX, 1556 + (.71 - y) * PX), "rear": (700 + (x + HALF) * PX, 1556 + (.71 - y) * PX)}[panel]
    if panel in ("front", "rear"): v = min(max(v, 1557), 1780)
    if panel in ("left", "right"): lo = 0 if panel == "left" else 432; v = min(max(v, lo + 1), lo + 430)
    return u / SIZE, 1 - v / SIZE
def flank(p, s): return livery_uv("right" if s > 0 else "left", p)
def on(name): return lambda p, s: livery_uv(name, p)
def paint_uv(n, mid, p):        # for loose parts: the panel that faces the same way
    p = (p[0], p[1] + K.DROP, p[2])
    if abs(n.x) > .6: return livery_uv("right" if n.x > 0 else "left", p)
    return livery_uv("top" if abs(n.y) > .6 else "front" if n.z < 0 else "rear", p)

def cell(x, y, w, h):
    """Corners of a cell on the texture, in pixels: bottom left, bottom right, top right, top left."""
    q = lambda a, b: (a / SIZE, 1 - b / SIZE); return [q(x, y + h), q(x + w, y + h), q(x + w, y), q(x, y)]
HEADLAMP, SPOT, GRILLE, SCUDETTO = cell(1640, 0, 200, 200), cell(1844, 0, 200, 200), cell(1640, 204, 400, 64), cell(1640, 272, 180, 256)
TAILLAMP, INDICATOR, MESH, VENTS = cell(1824, 272, 220, 130), cell(1824, 406, 60, 122), cell(1888, 406, 156, 44), cell(1888, 454, 156, 74)
def spread(c, u, v): return c[0][0] + (c[1][0] - c[0][0]) * u, c[0][1] + (c[3][1] - c[0][1]) * v

def clear(lines, outline, flat, near):
    """The same lines without their points close to the edge of a panel, where they would only make splinters."""
    rim = [tuple(flat(p)) for p in outline]; segs = list(zip(rim, rim[1:] + rim[:1])); out = []
    def off(p):
        best = 9
        for a, b in segs:
            dx, dy = b[0] - a[0], b[1] - a[1]; L = dx * dx + dy * dy or 1; t = clamp(((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / L); best = min(best, math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dy))
        return best
    for l in lines:
        run = []
        for p in l:
            if off(p) > near: run.append(p); continue
            if len(run) > 1: out.append(run)
            run = []
        if len(run) > 1: out.append(run)
    return out

LAMP, LAMP_R = (.435, .498), .093                           # middle of the headlamps and radius of their chrome rings
SPOTS, SPOT_R = ((.330, .352), (.540, .358)), .078          # the rally lamps


def body():
    m = Mesh(paint_uv); m.shell = []        # numbers of the panels round the cabin; build_gta_cockpit.py gives them an inner side
    S = K.SIDE; flat_side = lambda p: S.flat(p[2], p[1]); from_side = S.place; q = lambda loop: [S.flat(*p) for p in loop]
    core = lambda p: (p[0] * .5, .46, min(max(p[2], -.15), 2.75)); inward = lambda p: V((-1, 0, 0)); middle = lambda k: sum((m.verts[i] for i in m.faces[k]), V((0, 0, 0))) / len(m.faces[k])
    ring = lambda a, b, r, n, s=1.0: [(a + r * math.cos(math.tau * (k + .5) / n), b + r * s * math.sin(math.tau * (k + .5) / n)) for k in range(n)]

    # --- Lines that two panels share ---
    ridge = [K.LIP[-1]] + [S.row(0, z) for z in (-.579, -.568, -.553, -.533, -.510, -.483, -.45, -.40, -.34, -.27, -.19, -.10, 0, .10, .20, .30, .40, .50, .60, .70)] + [K.gutter(.785)]
    belt = [K.gutter(.785)] + [S.row(0, z) for z in (.88, .98, 1.10, 1.25, 1.40, 1.55, 1.70, 1.85, 2.00, 2.12, 2.22, 2.32, 2.42, 2.52, 2.62)]; hip = [S.row(0, z) for z in (2.62, 2.70, 2.78, 2.86, 2.93, 3.00, 3.05, 3.09, 3.125, 3.16, 3.187)]
    screen = [(x, y, K.screen_z(x, y)) for x, y in K.SCREEN]; rear = [(x, y, K.rear_z(x, y)) for x, y in K.REAR]; SL, SU, RL, RU = 5, 10, K.REAR_LOW, K.REAR_HIGH      # where the pillars meet them: lower and upper corner
    pillar = [K.gutter(z) for z in (.785, .835, .895, .950, .985, 1.015)]; rail = [K.gutter(z) for z in (1.015, 1.05, 1.10, 1.20, 1.32, 1.45, 1.58, 1.70, 1.82, 1.94, 2.04, 2.12, 2.18)] + [rear[RU]]
    nose = [(x, y, K.nose_z(x, y)) for x, y in dense(K.NOSE_EDGE, .035)]; chin = [(x, y, K.nose_z(x, y)) for x, y in dense(K.CHIN, .06)]
    nose[0] = K.LIP[-1]; low = [S.row(7, z) for z in (-.400, -.390)]; at_ = lambda L: [S.at(z, y) for z, y in L]
    arch_f, arch_r = at_(dense(K.FRONT_ARCH, .045)), at_(dense(K.REAR_ARCH, .045)); sill = [S.row(7, z) for z in (1.85, 1.70, 1.55, 1.40, 1.25, 1.10, .95, .80, .65, .55)]; under = [S.row(7, z) for z in (3.070, 3.02, 2.95, 2.88, 2.81)]

    # --- Flanks: wings and doors in one sweep, with the rows of the shape as lines of the mesh ---
    lines = [[(z / 100, h) for z in range(-53, 312, 8)] for h in S.h[1:-1]] + [[(z, h) for h in S.h[:-1]] for z in (-.37, 3.03, 3.08)]
    lines += [[(p[2], S.h[-1] + o) for p in edge] for edge in (nose[2:], K.CORNER[4:]) for o in (.030, .085)]                          # both ends of the flank are straight in its own coordinates: without rows beside them they would fill with splinters
    outline = ridge + belt[1:] + hip[1:] + K.CORNER[1:] + under + arch_r + sill + arch_f + low[::-1] + nose[::-1][:-1]
    made = panel(m, outline, flat_side, from_side, [Region("seam", band(q(dense(K.DOOR, .06)), .0075)), Region("seam", q(ring(1.665, .720, .013, 10))), Region("amber", q(rounded([(-.300, .6095), (-.205, .6155), (-.207, .5985), (-.302, .593)], .005)))], clear(lines, outline, flat_side, .009), .075, core, flank, sink=inward)
    m.shell += [k for k in made if .30 < middle(k).z < 2.90 and middle(k).y > .20]
    H = lambda z, y, o: (S.at(z, y)[0] + o, y, z)                                                                                  # lock and handle
    m.tube("metal", H(1.665, .720, -.002), H(1.665, .720, .016), .013, .011, 10, True, cap="metal")
    m.tube("metal", H(1.635, .723, 0), H(1.625, .725, .020), .008, .006, 6, True); m.tube("metal", H(1.627, .725, .020), H(1.570, .719, .012), .0075, .005, 6, True); m.tube("metal", H(1.572, .719, .012), H(1.564, .718, .002), .005, .005, 6, True, cap="metal")

    # --- Cabin sides: chrome round the windows, the quarter light in the door, the post, and the rear pillar that runs out into the wing ---
    cab = lambda p: (p[2], p[1]); from_cab = lambda z, y: (K.cabin_x(z, y), y, z); cab_core = lambda p: (0, p[1] - .10, min(max(p[2], .9), 2.1))
    door_ = [(.838, .8335), (.880, .893), (.930, .962), (.975, 1.026), (1.015, 1.078), (1.050, 1.103), (1.095, 1.114), (1.25, 1.121), (1.45, 1.120), (1.640, 1.113), (1.668, .8335)]
    quart = [(1.698, .8330), (1.677, 1.111), (1.80, 1.099), (1.90, 1.084), (2.00, 1.059), (2.10, 1.019), (2.19, .965), (2.265, .902), (2.310, .850), (2.322, .826), (2.303, .817), (2.00, .8245)]
    def inset(loop, d):
        """The same closed line, this much further in."""
        c = (sum(p[0] for p in loop) / len(loop), sum(p[1] for p in loop) / len(loop)); out = []; n = len(loop)
        for i, p in enumerate(loop):
            a, b = loop[i - 1], loop[(i + 1) % n]; u = [(b[k] - p[k]) / (math.dist(b, p) or 1) - (a[k] - p[k]) / (math.dist(a, p) or 1) for k in (0, 1)]; l = math.hypot(*u) or 1; nx, ny = -u[1] / l, u[0] / l
            if (c[0] - p[0]) * nx + (c[1] - p[1]) * ny < 0: nx, ny = -nx, -ny
            e = [(b[k] - p[k]) / (math.dist(b, p) or 1) for k in (0, 1)]; s = max(abs(nx * -e[1] + ny * e[0]), .45); out.append((p[0] + nx * d / s, p[1] + ny * d / s))
        return out
    D1, Q1 = rounded(door_, [.006, 0, 0, 0, 0, 0, 0, 0, 0, .010, .006]), rounded(quart, [.006, .010, 0, 0, 0, 0, 0, 0, .008, .008, .008, 0]); vent = [(1.103, 1.125), (1.030, .825)]
    gutter = [(z, y - .006) for z, (_, y) in K.GUTTER[1:12]]
    made = panel(m, belt[::-1] + pillar[1:] + rail[1:] + rear[RU - 1:RL - 1:-1], cab, from_cab,
                 [Region("metal", band(gutter, .009)), Region("metal", inset(D1, -.009)), Region("metal", inset(Q1, -.009)), Region("black", inset(D1, .003)), Region("black", inset(Q1, .003)), Region("glass", inset(D1, .011)), Region("glass", inset(Q1, .011)), Region("metal", band(vent, .013))],
                 [[(z, K.SIDE.row(0, z)[1] + h) for z in (2.36, 2.42, 2.48, 2.54)] for h in (.03, .07)], .070, cab_core, flank)
    m.shell += [k for k in made if m.mats[k] != "glass"]
    for a, b, c, d in zip(screen[SL:SU + 1], screen[SL + 1:SU + 1], pillar, pillar[1:]): m.shell += both(m, "paint", [a, b, d, c], lambda p: (0, .85, p[2] + .3), flank)      # front pillar

    # --- Roof ---
    high = lambda p: (p[0], 0, p[2]); flat_top = lambda p: (p[0], p[2])
    m.shell += panel(m, screen[:SU - 1:-1] + rail + rear[RU + 1:], flat_top, lambda x, z: (x, K.roof_y(x, z), z), [], [[(x, z / 100) for z in range(108, 212, 13)] for x in (.30, .41, .47)], .10, high, on("top"))

    # --- Windscreen and rear window, each with its bright frame ---
    flat_glass = lambda p: (p[0], p[1])
    def pane(edge, zf, away, frame, seal):
        loop = [(x, y) for x, y, _ in edge]; full = loop + [(-x, y) for x, y in loop[-2:0:-1]]; half = lambda d: [(max(x, -.02), y) if x > -.02 else (-.02, y) for x, y in inset(full, d)[:len(loop)]]
        cut = lambda d: (lambda h: [(-.02, h[0][1])] + h[1:-1] + [(-.02, h[-1][1])])(half(d)); mid = [(0.0, y, zf(0, y)) for y in [loop[-1][1] + (loop[0][1] - loop[-1][1]) * k / 5 for k in range(1, 5)]]
        return panel(m, list(edge) + mid, flat_glass, lambda x, y: (x, y, zf(x, y)), [Region("black", cut(.0005)), Region("metal", cut(seal)), Region("black", cut(seal + frame)), Region("glass", cut(seal + frame + .010))], (), .085, away)
    m.shell += [k for k in pane(screen, K.screen_z, lambda p: (0, .55, p[2] + 1), .010, .004) if m.mats[k] != "glass"]
    m.shell += [k for k in pane(rear, K.rear_z, lambda p: (0, .55, p[2] - 1), .012, .010) if m.mats[k] != "glass"]

    # --- Bonnet with the tops of the wings: the small step of the lid, the slots in front of the windscreen ---
    hood = lambda x, z: (x, K.hood_y(x, z), z); X = lambda z: K.ridge(max(z, -.592))[0]
    lid = [(-.02, -.5005)] + K.LID; slots = lambda p, s: spread(VENTS, clamp(.5 - p[0] / .56), clamp((.446 - p[2]) / .046))
    vents = [(-.02, .400), (.270, .4035), (.285, .448), (-.02, .4445)]; seam_ = band([(-.02, -.5005), (.4700, -.5005)] + K.LID[1:], .008); cross = band([(-.02, .392), (.30, .4005), (.440, .4375)], .006)
    rows = [[(X(z) * k / 12, z + .036 * (k / 12) ** 6) for k in range(12)] for z in (-.608, -.594, -.572, -.545, -.515, -.480, -.44)] + [[(X(z) * f, z) for z in (-.45, -.35, -.25, -.15, -.05, .05, .15, .25, .35, .45, .55)] for f in (.62, .77, .90)]
    m.shell += [k for k in panel(m, K.LIP + ridge[1:] + screen[SL::-1], flat_top, hood, [Region("seam", seam_), Region("seam", cross), Region("paint", vents, slots)], clear(rows, K.LIP + ridge[1:] + screen[SL::-1], flat_top, .010), .075, high, on("top")) if middle(k).z > .30]
    for x in (.23,): m.tube("black", (x, .842, .395), (x, .856, .392), .012, .010, 8, True, cap="black")                               # spindles of the wipers
    for x, z in ((.415, .285),): y = K.hood_y(x, z); m.tube("metal", (x - .030, y + .006, z - .03), (x + .015, y + .008, z + .03), .008, .008, 6, True, cap="metal"); m.tube("metal", (x, y - .005, z), (x, y + .018, z), .012, .010, 7, True, cap="metal")

    # --- Nose: one curved sheet from the lip to the chin. Cut into it: the grille with the lamps, the two low openings ---
    flat_nose = lambda p: (p[0], p[1]); N = lambda x, y: (x, y, K.nose_z(x, y)); ahead = lambda p: (p[0] * .70, p[1], p[2] + 1); deep = lambda p: V((0, 0, 1)); cx, cy = LAMP
    bowl = [(cx + .112 * math.cos(a), cy + .112 * math.sin(a)) for a in (math.radians(d) for d in (-28, -50, -72, -94, -116, -138, -152))]
    mouth = rounded([(-.02, .6035), (.574, .6005), (.569, .4525), (cx + .112 * math.cos(math.radians(-24)), .4525)], [0, .010, .008, 0]) + bowl + [(.325, .4415), (-.02, .4405)]
    mesh = lambda p, s: spread(GRILLE, clamp(.5 - p[0] / 1.18), clamp((p[1] - .436) / .172)); lattice = lambda p, s: spread(MESH, clamp((abs(p[0]) - .030) / .245), clamp((p[1] - .335) / .070))
    oval = rounded([(.036, .402), (.268, .402), (.268, .336), (.036, .336)], .0325, 6); blink = rounded([(.580, .5800), (.6415, .5745), (.6400, .4600), (.5905, .4555)], [.016, .020, .020, .014]); cased = rounded([(.5755, .5850), (.6460, .5795), (.6445, .4550), (.5860, .4505)], [.018, .022, .022, .016])
    glow = lambda p, s: spread(INDICATOR, clamp((abs(p[0]) - .580) / .062), clamp((p[1] - .455) / .126))
    towed = Region("well", ring(.352, .318, .014, 9), None, .02)
    panel(m, K.LIP + nose[1:] + chin[1:] + [(0.0, y, K.nose_z(0, y)) for y in (.21, .24, .27, .30, .33, .36, .39, .42, .46, .50, .54, .58)], flat_nose, N,
          [Region("paint", mouth, mesh, .055, "black"), Region("paint", oval, lattice, .022, "black"), Region("black", cased), Region("paint", blink, glow), towed], [[(x / 20, y) for x in range(0, 12)] for y in (.215, .255, .305, .425)], .060, ahead, on("front"), sink=deep)
    for side in (1, -1):                                                                                                                  # headlamps: bucket, chrome ring, glass
        z0 = -.592; at = lambda r, a, z: (side * (cx + r * math.cos(a)), cy + r * math.sin(a), z); n = 20; A = [math.tau * (k + .5) / n for k in range(n)]
        for a, b in zip(A, A[1:] + A[:1]):
            c = (side * cx, cy, -.50); f = lambda mat, r0, z0_, r1, z1, back: m.face(mat, [at(r0, a, z0_), at(r0, b, z0_), at(r1, b, z1), at(r1, a, z1)], back)
            f("paint", .108, -.545, .100, -.578, c); f("metal", .100, -.545, LAMP_R + .004, z0, c); f("metal", LAMP_R + .004, z0, LAMP_R - .004, z0 - .006, (c[0], c[1], 0)); f("metal", LAMP_R - .004, z0 - .006, .079, z0 + .004, (side * cx, cy, 0))
            m.face("lens", [at(.079, a, z0 + .004), at(.079, b, z0 + .004), at(.040, b, z0 - .012), at(.040, a, z0 - .012)], (side * cx, cy, 0), uv=[spread(HEADLAMP, .5 + r * math.cos(t), .5 + r * math.sin(t)) for r, t in ((.5, a), (.5, b), (.25, b), (.25, a))])
            m.face("lens", [at(.040, a, z0 - .012), at(.040, b, z0 - .012), (side * cx, cy, z0 - .017)], (side * cx, cy, 0), uv=[spread(HEADLAMP, .5 + r * math.cos(t), .5 + r * math.sin(t)) for r, t in ((.25, a), (.25, b), (0, 0))])
        for x, y in SPOTS:                                                                                                                # rally lamps: a round bowl on a bracket
            zf = K.nose_z(x, y) - .135; o = lambda r, a, z: (side * x + r * math.cos(a), y + r * math.sin(a), z); c = (side * x, y, zf + .05); B = [math.tau * (k + .5) / 16 for k in range(16)]
            for a, b in zip(B, B[1:] + B[:1]):
                for (r0, z0_), (r1, z1), mat in (((SPOT_R, zf), (SPOT_R, zf + .022), "metal"), ((SPOT_R, zf + .022), (SPOT_R * .86, zf + .055), "black"), ((SPOT_R * .86, zf + .055), (SPOT_R * .45, zf + .086), "black")): m.face(mat, [o(r0, a, z0_), o(r0, b, z0_), o(r1, b, z1), o(r1, a, z1)], c)
                m.face("black", [o(SPOT_R * .45, a, zf + .086), o(SPOT_R * .45, b, zf + .086), (c[0], y, zf + .092)], c); m.face("metal", [o(SPOT_R, a, zf), o(SPOT_R, b, zf), o(SPOT_R * .90, b, zf - .004), o(SPOT_R * .90, a, zf - .004)], (c[0], y, zf + 1))
                m.face("spot", [o(SPOT_R * .90, a, zf - .004), o(SPOT_R * .90, b, zf - .004), (c[0], y, zf - .012)], (c[0], y, zf + 1), uv=[spread(SPOT, .5 + r * math.cos(t) * side, .5 + r * math.sin(t)) for r, t in ((.5, a), (.5, b), (0, 0))])
            m.tube("black", (side * x, y - SPOT_R * .7, zf + .04), (side * x, y - SPOT_R - .012, K.nose_z(x, y - SPOT_R - .012) + .01), .010, .010, 6)
    shield = [(0, .6185), (.058, .6185), (.076, .612), (.083, .597), (.081, .575), (.070, .528), (.052, .470), (.032, .422), (.014, .392), (0, .3865)]; zs = lambda y: -.668 + (.6185 - y) * .235                      # the shield of the grille
    for (x0, y0), (x1, y1) in zip(shield, shield[1:]):
        both(m, "metal", [(x0, y0, zs(y0)), (x1, y1, zs(y1)), (x1, y1, zs(y1) + .050), (x0, y0, zs(y0) + .050)], lambda p: (p[0] * .3, .52, p[2]))
        both(m, "paint", [(0, y0, zs(y0)), (x0, y0, zs(y0)), (x1, y1, zs(y1)), (0, y1, zs(y1))], lambda p: (p[0], p[1], 1), lambda p, s: spread(SCUDETTO, .5 - p[0] / .176, clamp((p[1] - .3825) / .240)))
    for a, b in zip(chin, chin[1:]): both(m, "well", [a, b, (b[0] * .97, .160, -.36), (a[0] * .97, .160, -.36)], lambda p: (p[0], 1, p[2])); both(m, "well", [a, b, (b[0] * .97, .160, -.36), (a[0] * .97, .160, -.36)], lambda p: (p[0], -1, p[2]))

    # --- Rear deck with the boot lid, and the tail with its lip, the scoop between the lamps and the fold under it ---
    deck = lambda x, z: (x, K.deck_y(x, z), z); X = lambda z: K.ridge(min(z, 3.187))[0]
    edge_ = rear[:RL + 1] + hip + K.BOOT_EDGE[-2::-1]; boot = band(K.BOOT + [(-.02, 2.866)], .0075); rows = [[(X(z) * f, z) for z in (2.82, 2.90, 2.98, 3.06, 3.13)] for f in (.70, .86)] + [[(x, 3.299 - K._fall(x) - o) for x in (0, .10, .20, .30, .37, .433, .47, .50, .525)] for o in (.022, .055)]
    panel(m, edge_, flat_top, deck, [Region("seam", boot)], clear(rows, edge_, flat_top, .016), .075, high, on("top"))
    ends = {tuple(p): (1.0, p[1]) for p in K.CORNER} | {tuple(p): (min(K.tail_u(p[0], p[1]), .999), p[1]) for p in K.BOOT_EDGE[:-1]}
    flat_tail = lambda p: ends.get(tuple(p)) or (K.tail_u(p[0], p[1]) if p[0] > 1e-6 else 0.0, p[1]); T = lambda pts: [(K.tail_u(x, y) if x > 0 else -.02, y) for x, y in pts]; behind = lambda p: (p[0] * .6, p[1], 2.4)
    lamp = [(.363, .5690), (.5650, .5660), (.5640, .530), (.5520, .478), (.5300, .4500), (.500, .4440), (.366, .4430), (.359, .455)]; glass = [(.371, .5615), (.5570, .5585), (.5555, .530), (.5440, .481), (.5250, .4570), (.498, .4515), (.373, .4505), (.367, .460)]
    shine = lambda p, s: spread(TAILLAMP, clamp((abs(p[0]) - .366) / .192) if s > 0 else clamp((abs(p[0]) - .366) / .192), clamp((p[1] - .449) / .114))
    hem = [K.tail(k / 12, .222 + .004 * (k / 12) ** 2) for k in range(11, -1, -1)]; mid_ = [(0.0, y, K.tail(0, y)[2]) for y in (.25, .28, .32, .36, .40, .422, .44, .47, .50, .53, .56, .585)]
    made = panel(m, K.BOOT_EDGE[:-1] + K.CORNER + hem + mid_, flat_tail, K.tail, [Region("metal", T(rounded(lamp, [.012, .020, 0, 0, 0, 0, .012, .006]))), Region("taillens", T(rounded(glass, [.008, .014, 0, 0, 0, 0, .008, .004])), shine), Region("seam", T([(-.02, .5975), (.425, .5965), (.425, .5905), (-.02, .5915)]))],
                 [[(k / 12, y) for k in range(13)] for y in (.587, .560, .520, .475, .440, .422, .405, .36, .30, .25)], .065, behind, on("rear"), sink=lambda p: V((0, 0, -1)))
    for x in (.300,):                                                                                                                      # rubber straps that hold the lid
        a, b = (x, .600, 3.303), (x, .505, 3.274); m.tube("black", a, b, .008, .006, 6, True, cap="black"); m.tube("metal", (x, .606, 3.27), (x, .614, 3.302), .012, .010, 6, True, cap="metal"); m.tube("metal", (x, .500, 3.255), (x, .500, 3.276), .010, .008, 7, True, cap="metal")
    for x, y in ((.450, .345),): z = K.tail(K.tail_u(x, y), y)[2]; m.tube("belt", (x - .035, y, z + .020), (x + .035, y, z + .020), .007, .007, 6, cap="belt"); m.tube("metal", (x, y, z - .01), (x, y, z + .022), .010, .010, 7, cap="metal")   # towing eye
    m.box("paint", (-.115, .318, 3.235), (.115, .356, 3.300), taper=1); m.tube("metal", (-.075, .356, 3.275), (-.075, .372, 3.275), .012, .008, 7, cap="metal"); m.tube("metal", (.075, .356, 3.275), (.075, .372, 3.275), .012, .008, 7, cap="metal")       # lamps of the number plate
    for a, b in zip(hem, hem[1:]): t = lambda p: (p[0] * .96, .235, p[2] - .10); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0], 1, p[2])); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0], -1, p[2]))

    # --- Mirror on the left, wipers, aerial ---
    g, mz = (-.735, .868), .800; m.tube("metal", (-.668, .806, .790), (-.725, .846, .785), .008, .007, 6); B = [math.tau * k / 14 for k in range(14)]; rim = lambda r, z: [(g[0] + r * math.cos(a), g[1] + r * math.sin(a), z) for a in B]
    for (r0, z0), (r1, z1) in (((.054, mz), (.052, mz - .022)), ((.052, mz - .022), (.036, mz - .050)), ((.036, mz - .050), (.010, mz - .064))):
        for a, b, c, d in zip(rim(r0, z0), rim(r0, z0)[1:] + rim(r0, z0)[:1], rim(r1, z1), rim(r1, z1)[1:] + rim(r1, z1)[:1]): m.face("metal", [a, b, d, c], (*g, mz - .01))
    m.face("metal", rim(.010, mz - .064), (*g, 1)); m.face("black", rim(.054, mz), (*g, 0)); m.face("mirror", rim(.048, mz + .0015), (*g, 0))
    def wipe(x, y): return (x, y, K.screen_z(x, y) - .022)
    for x, d in ((.23, -.30), (-.23, -.30)):                                                                                                # in short pieces, to follow the curve of the glass
        for k in range(5): a, b = k / 5, (k + 1) / 5; w = [wipe(x + d * a, .862 + .022 * a), wipe(x + d * a, .850 + .022 * a), wipe(x + d * b, .850 + .022 * b), wipe(x + d * b, .862 + .022 * b)]; m.face("black", w[:3], (0, .5, 1), both=True); m.face("black", [w[0], *w[2:]], (0, .5, 1), both=True)

    # --- Sills, wheel wells, floor ---
    for edge in (chin[::-1] + low + [arch_f[-1]], [arch_f[0]] + sill[::-1] + [arch_r[-1]], [arch_r[0]] + under[::-1] + K.CORNER[-1:-4:-1]):               # the inner side of the skirts, for looks from low down across the car
        for a, b in zip(edge, edge[1:]): t = lambda p: (p[0] - .016, p[1] + .13, p[2] + (.03 if p[2] < 0 else -.03 if p[2] > 3.05 else 0)); g = lambda p: (p[0] - .003, p[1], p[2] + (.004 if p[2] < 0 else 0)); both(m, "well", [g(a), g(b), t(b), t(a)], lambda p: (p[0] * 3, p[1], p[2] + (-3 if p[2] < -.4 else 3 if p[2] > 3.05 else 0)))
    for za, zb in zip((.462, .55, .65, .95, 1.25, 1.55), (.55, .65, .95, 1.25, 1.55, 1.85)):
        prof = lambda z: [S.row(7, z), (S.row(7, z)[0] - .030, S.row(7, z)[1] - .012, z), (.60, .160, z)]; A, B_ = prof(za), prof(zb)
        for i in range(2): both(m, "paint" if i == 0 else "well", [A[i], A[i + 1], B_[i + 1], B_[i]], lambda p: (.60, .34, p[2]), flank)
    both(m, "well", [S.row(7, 1.85), arch_r[-1], (.60, .160, 1.962), (.60, .160, 1.85)], lambda p: (.60, .34, p[2])); yf = .160
    for lip, z0 in ((arch_f, 0), (arch_r, BASE)):
        inner = [(p[0] - .022, p[1] + .004, p[2]) for p in lip]
        for a, b, c, d in zip(lip, lip[1:], inner, inner[1:]):
            hub = lambda p, z0=z0: (p[0], 2 * p[1] - .29, 2 * p[2] - z0); both(m, "paint", [a, b, d, c], hub, flank); both(m, "well", [c, d, (.40, d[1], d[2]), (.40, c[1], c[2])], hub)
        both(m, "well", [(.40, yf, min(p[2] for p in lip)), *sorted(((.40, p[1], p[2]) for p in lip), key=lambda p: p[2]), (.40, yf, max(p[2] for p in lip))], lambda p: (0, .3, p[2]))
    for x, a, b in ((.40, -.36, .462), (.60, .462, 1.962), (.40, 1.962, 2.752)): both(m, "well", [(0, yf, a), (x, yf, a), (x, yf, b), (0, yf, b)], lambda p: (0, 1, p[2]))
    for z, x1, o in ((.462, S.row(7, .462)[0] - .03, -1), (1.962, S.row(7, 1.962)[0] - .03, 1)): both(m, "well", [(.40, yf, z), (.60, yf, z), (x1, .19, z), (x1, .30, z), (.40, .30, z)], lambda p, o=o: (.6, .2, p[2] - o))
    for o in (1, -1): both(m, "well", [(.40, .24, -.385), (.72, .22, -.375), (.72, .52, -.36), (.40, .52, -.36)], lambda p, o=o: (.5, .3, p[2] + o)); both(m, "well", [(.40, .19, 2.76), (.735, .20, 2.755), (.72, .50, 2.76), (.40, .50, 2.76)], lambda p, o=o: (.5, .3, p[2] + o))
    both(m, "well", [(0, .235, 3.095), (.47, .235, 3.03), (.69, .205, 2.90), (.72, .200, 2.76), (.40, .200, 2.752), (0, .200, 2.752)], lambda p: (p[0], 1, p[2])); both(m, "well", [(0, yf, 2.752), (.40, yf, 2.752), (.40, .21, 2.752), (0, .21, 2.752)], lambda p: (p[0], .2, 2.4))
    m.tube("metal", (-.40, .125, 1.05), (-.655, .118, 1.165), .034, .034, 12); m.tube("metal", (-.655, .118, 1.165), (-.735, .118, 1.165), .040, .040, 12); m.mouth("metal", (-.655, .118, 1.165), (-.735, .118, 1.165), .035, .040, 12)            # the pipe ends under the left door
    m.mudflap((.510, .300, 2.700), (.760, .300, 2.700), (.770, .060, 2.760), (.505, .060, 2.760), free=.200)
    print("WELDED", weld(m), "corners")
    for p in m.verts: p.y -= K.DROP
    return m


def wheel(R=.655):
    """The magnesium wheel of the GTA, 14 inches: a broad rim, twelve oval holes round a dish, a raised hub with four nuts. Radius 1 and width 1; the game
    scales it to the fitted tyre. Outer face at +x."""
    m = Mesh(); N = 24; ring = lambda x, r, n=N, o=0.0: [(x, r * math.cos(math.tau * (i + o) / n), r * math.sin(math.tau * (i + o) / n)) for i in range(n)]
    def skirt(mat, a, b, back):
        for i in range(len(a)): j = (i + 1) % len(a); m.face(mat, [a[i], a[j], b[j], b[i]], back(a[i]))
    rows = [ring(x, r) for x, r in [(-.5, R), (-.5, .93), (-.37, 1.0), (.37, 1.0), (.5, .93), (.5, R + .02)]]
    for a, b in zip(rows, rows[1:]): skirt("tyre", a, b, lambda p: (0, 0, 0))
    out = lambda p: (p[0] - 1, p[1], p[2]); into = lambda p: (p[0], p[1] * 3, p[2] * 3)
    prof = [(.5, R + .02), (.52, R - .005), (.49, R - .035), (.30, R - .060), (.235, R - .085), (.225, .500)]                                   # flange, barrel, then the dish
    for (x0, r0), (x1, r1) in zip(prof, prof[1:]): skirt("rim", ring(x0, r0), ring(x1, r1), out if abs(r0 - r1) > abs(x0 - x1) * .8 else into)
    skirt("rim", ring(.225, .500), ring(.236, .335), out)                                                                                   # the dish; its holes are dark ovals just in front of it
    for k in range(12):
        a = math.tau * k / 12; hole = lambda x, w, h: [(x, (.417 + h * math.cos(t)) * math.cos(a) - w * math.sin(t) * math.sin(a), (.417 + h * math.cos(t)) * math.sin(a) + w * math.sin(t) * math.cos(a)) for t in (math.tau * i / 10 for i in range(10))]
        m.face("alu", hole(.240, .058, .072), (-1, 0, 0)); m.face("well", hole(.246, .046, .060), (-1, 0, 0))
    skirt("rim", ring(.236, .335), ring(.250, .270), out); skirt("rim", ring(.250, .270), ring(.300, .245), lambda p: (0, 0, 0)); m.face("rim", ring(.300, .245), (-1, 0, 0)); m.face("well", ring(-.5, R), (1, 0, 0))
    m.tube("rim", (.300, 0, 0), (.330, 0, 0), .095, .085, 12, cap="well")
    for k in range(4): a = math.tau * (k + .5) / 4; m.tube("metal", (.300, .165 * math.cos(a), .165 * math.sin(a)), (.345, .165 * math.cos(a), .165 * math.sin(a)), .030, .024, 6, cap="metal")
    return m


WHEELS = [(0, 1.390, .200, .290), (BASE, 1.360, .200, .290)]
SHOTS = [
    ("side", (-8, .65, 1.30), (0, .65, 1.30), dict(ortho=4.15, size=(1290, 480))), ("top", (0, 8, 1.30), (0, 0, 1.301), dict(ortho=4.15, size=(960, 960))),
    ("f34", (-3.0, 1.5, -3.6), (0, .52, .7), dict(lens=50)), ("r34", (-3.0, 1.5, 5.9), (0, .55, 1.6), dict(lens=50)),
    ("front", (0, .8, -7), (0, .60, 0), dict(lens=90)), ("rear", (0, 1.0, 9.6), (0, .62, 2), dict(lens=90)), ("nose", (-1.5, 1.0, -2.0), (-.15, .50, -.4), dict(lens=50)), ("tail", (-1.7, 1.2, 4.7), (-.1, .60, 2.9), dict(lens=50)),
]

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    car, whl = body().build("AlfaGTA", 44), wheel().build("AlfaGTAWheel", 30)
    export(car, os.path.join(ROOT, "game", "models", "gta.glb")); export(whl, os.path.join(ROOT, "game", "models", "gta_wheel.glb"))
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "quick" not in args: report(find_holes(car, 1.30)); report_flicker("gta", find_flicker(car))
    if args and args[0] != "quick": preview(args[0], whl, WHEELS, SHOTS)
