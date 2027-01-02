"""Builds the Citroen Xsara Kit Car (F2, 1999) and its wheel. Run with Blender:
     blender -b --factory-startup -P tools/build_xsara.py -- [preview_folder]
Coordinates are the game's: x right, y up, z backwards, in metres, with the front axle at z = 0 and the ground at y = 0.
The surfaces are in xsara_shape.py. The outlines cut out of them here (windows, lamps, grille, vents, doors) were traced on photos laid flat through
the same cameras (reference/xsara/tests/flatten.py); tools/match_photos.py lays the finished car over the photos to check it.
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
from carkit import find_flicker, find_holes, preview, report, report_flicker
from patchkit import Region, band, both, dense, panel, rounded, weld
import xsara_shape as K
from shapekit import clamp, lerp, smooth

PX, SIZE = 380, 2048            # livery texture: pixels per metre, and its side length. tools/paint_xsara.py uses the same layout.
X0, TOPY, HIGH, W, HALF = .95, 1.36, 486, 1654, .95   # metres in front of the axle, highest point, height of the sides and length of the car in pixels, half its width in metres
TOP0, LOW0 = 2 * HIGH, 2 * HIGH + 722; SIDE0, FRONTY, REARY = 1034, .62, 1.05   # below the top: both bumpers unrolled, one under the other, beside them nose and tail
BASE = 2.555

def livery_uv(panel, p):
    """Where a point on the car lands on the livery texture. Panels: left, right, top, front, rear."""
    along = (p[2] + X0) * PX; x, y = p[0], p[1]
    u, v = {"left": (along, (TOPY - y) * PX), "right": (W - along, HIGH + (TOPY - y) * PX), "top": (along, TOP0 + (x + HALF) * PX),
            "front": (SIDE0 + (HALF - x) * PX, LOW0 + (FRONTY - y) * PX), "rear": (SIDE0 + (x + HALF) * PX, LOW0 + 75 + (REARY - y) * PX)}[panel]
    if panel == "front": v = min(max(v, LOW0 + 1), LOW0 + 73)
    if panel == "rear": v = min(max(v, LOW0 + 77), LOW0 + 75 + 180)
    if panel in ("left", "right"): lo = 0 if panel == "left" else HIGH; v = min(max(v, lo + 1), lo + HIGH - 1)
    return u / SIZE, 1 - v / SIZE
def flank(p, s): return livery_uv("right" if s > 0 else "left", p)
def on(name): return lambda p, s: livery_uv(name, p)
WAY = {B: [(B.S * k / 300, *B.way(B.S * k / 300)) for k in range(301)] for B in (K.FRONT, K.REAR)}
def unrolled(B):
    """For a bumper: its texture runs along it, from one wheel round the nose or tail to the other."""
    def uv(p, s):
        u = min(WAY[B], key=lambda w: (w[1] - abs(p[0])) ** 2 + (w[2] - p[2]) ** 2)[0]; x, v = (B.S - s * u, LOW0 + (.475 - p[1]) * PX) if B is K.FRONT else (B.S + s * u, LOW0 + 136 + (.612 - p[1]) * PX)
        return x * PX / SIZE, 1 - v / SIZE
    return uv
def paint_uv(n, mid, p):        # for loose parts: the panel that faces the same way
    if abs(n.x) > .6: return livery_uv("right" if n.x > 0 else "left", p)
    return livery_uv("top" if abs(n.y) > .6 else "front" if n.z < 0 else "rear", p)

def cell(x, y, w, h):
    """Corners of a cell on the texture, in pixels: bottom left, bottom right, top right, top left."""
    q = lambda a, b: (a / SIZE, 1 - b / SIZE); return [q(x, y + h), q(x + w, y + h), q(x + w, y), q(x, y)]
BANNER, HEADLAMP, TAILLAMP = cell(1664, 0, 380, 60), cell(1664, 70, 380, 130), cell(1664, 210, 300, 190)
TOTAL, YELLOW, CREW_L, CREW_R = cell(1664, 410, 160, 160), cell(1840, 410, 60, 60), cell(1664, 580, 340, 100), cell(1664, 690, 340, 100)
def spread(c, u, v): return c[0][0] + (c[1][0] - c[0][0]) * u, c[0][1] + (c[3][1] - c[0][1]) * v

LENS, TAILGLASS, grow = K.LENS, K.TAILGLASS, K.grow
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

def body():
    m = Mesh(paint_uv); m.shell = []        # numbers of the panels round the cabin; build_xsara_cockpit.py gives them an inner side
    S = K.SIDE; flat_side = lambda p: S.flat(p[2], p[1]); from_side = S.place; q = lambda loop: [S.flat(*p) for p in loop]; at_ = lambda z, y: S.at(z, y)
    core = lambda p: (p[0] * .5, .45, min(max(p[2], -.15), 2.7)); inward = lambda p: V((-1, 0, 0)); ahead = lambda p: (p[0] * .75, p[1] - .02, p[2] + 1)
    middle = lambda k: sum((m.verts[i] for i in m.faces[k]), V((0, 0, 0))) / len(m.faces[k]); ring = lambda z, y, r, n: [(z + r * math.cos(math.tau * (k + .5) / n), y + r * math.sin(math.tau * (k + .5) / n)) for k in range(n)]
    high = lambda p: (p[0], 0, p[2]); flat_top = lambda p: (p[0], p[2])

    # --- Lines that two panels share ---
    PZ = (.440, .462, .545, .650, .755, .860, .965, 1.050, 1.080); pillar = [K.drip(z) for z in PZ]
    shut = [K.LIP[-1]] + [S.row(0, z) for z in (-.60, -.56, -.50, -.45, -.40, -.35, -.30, -.225, -.15, -.075, 0, .075, .15, .22, .29, .34, K.EDGE, K.STEP)] + [pillar[0]]
    belt = [pillar[0]] + [S.row(0, z) for z in (.462, .49, .52, .55, .62, .70, .84, 1.0, 1.15, 1.30, 1.45, 1.58, 1.69, 1.80, 1.90, 2.0, 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 2.8, 2.88, 2.961)]
    corner = [belt[-1]] + [K.tail1(1, v) for v in K.CORNER_V]                      # where side and tail meet
    tail_edge = [K.drip(2.456)] + [(K.cabin_x(z, y), y, z) for z, y in K.TAIL_EDGE]; tail_edge[-1] = belt[-1]
    lip3 = lambda L: [(x, y, z) for z, y, x in L]; rear_j, front_j = 13, 4                                                         # the numbers of the lips' points where the bumpers begin
    arch_r, arch_f = lip3(K.REAR_LIP[:rear_j + 1])[::-1], lip3(K.FRONT_LIP[front_j:])[::-1]
    bumper_r = [lerp(corner[-1], arch_r[0], k / 3) for k in (1, 2)]; bumper_f = [at_(z, y) for z, y in ((-.40, .4685), (-.46, .4645), (-.51, .4655), (-.545, .4725))]
    sill = [S.row(8, z) for z in (2.1, 2.0, 1.9, 1.8, 1.69, 1.5, 1.3, 1.15, 1.0, .85, .70, .62, .55, .49, K.STEP, K.EDGE)]

    # --- Flanks ---
    grip = rounded([(1.446, .722), (1.604, .737), (1.606, .692), (1.448, .678)], .020)
    lines = [[(-.60 + k * .07, h) for k in range(51)] for h in S.h[1:-1]] + [[S.flat(z, y) for y in (.845, .80, .74, .67, .59, .50, .40, .30, .222, .16)] for z in (.33, K.EDGE, K.STEP)] + S.edges()
    outline = shut + belt[1:] + corner[1:] + bumper_r + arch_r + sill + arch_f + bumper_f + K.BROW[::-1]
    lines = clear(lines, outline, flat_side, .022)
    made = panel(m, outline, flat_side, from_side, [Region("seam", band(q(K.STRIP + K.STRIP[:1]), .0035)), Region("seam", band(q(dense(K.DOOR, .10)), .007)), Region("black", q(grip), None, .012, "black"), Region("metal", q(ring(1.560, .633, .012, 10))),
        Region("well", q(ring(2.108, .210, .013, 9))), Region("well", q(ring(.402, .150, .012, 9))), Region("amber", q(rounded([(.322, .800), (.368, .806), (.368, .780), (.322, .776)], .006)))], lines, .080, core, flank, sink=inward)
    m.shell += [k for k in made if .44 < middle(k).z < 2.955 and middle(k).y > .20]
    for a, b in (((1.462, .717), (1.592, .729)),): p0, p1 = at_(*a), at_(*b); c = [(p0[0] + .002, p0[1], p0[2]), (p1[0] + .002, p1[1], p1[2]), (p1[0] + .002, p1[1] - .022, p1[2]), (p0[0] + .002, p0[1] - .022, p0[2])]; both(m, "seam", c, lambda p: (0, .7, 1.5))   # the handle itself

    # --- Cabin sides: everything round the windows is black ---
    above, under = (lambda z, d: (z, S.row(0, z)[1] + d)), (lambda z, d: (z, K.drip(z)[1] - d))
    frame = [(.538, .8165), (.566, .8095)] + [above(z, .005) for z in (.70, 1.0, 1.3, 1.69, 1.9, 2.1, 2.3, 2.5)] + [(2.565, .994), (2.601, 1.006), (2.607, 1.020), (2.590, 1.045), (2.540, 1.082), (2.450, 1.134), (2.350, 1.178), (2.235, 1.214), (2.108, 1.239), (1.950, 1.256), (1.751, 1.266)] + [under(z, .005) for z in (1.56, 1.374, 1.25, 1.16, 1.08, 1.0, .90, .80, .70, .635)] + [(.600, .905), (.570, .862)]
    glass_f = rounded([(.682, .830), (.696, .957), (.80, 1.027), (.90, 1.090), (1.0, 1.147), (1.08, 1.184), (1.20, 1.213), (1.374, 1.229), (1.50, 1.238), (1.658, 1.248), (1.574, .893), (1.3, .873), (1.0, .847)], [.006, .006, 0, 0, 0, 0, 0, 0, 0, .012, .008, 0, 0])
    glass_r = rounded([(1.796, .914), (1.832, 1.236), (1.95, 1.222), (2.10, 1.190), (2.22, 1.150), (2.34, 1.100), (2.44, 1.048), (2.498, 1.010), (2.500, .992), (2.46, .981), (2.2, .950)], [.010, .012, 0, 0, 0, 0, 0, .006, .008, 0, 0])
    cab = lambda p: (p[2], p[1]); from_cab = lambda z, y: (K.cabin_x(z, y), y, z); cab_core = lambda p: (0, p[1] - .10, min(max(p[2], .9), 2.3)); rail = [K.drip(z) for z, _ in K.RAIL]
    made = panel(m, belt[::-1] + pillar[1:] + rail + tail_edge[1:-1], cab, from_cab, [Region("black", frame), Region("glass", glass_f), Region("glass", glass_r), Region("seam", band([(1.6905, .8825), (1.720, 1.080), (1.7515, 1.274)], .007))], (), .085, cab_core, flank)
    m.shell += [k for k in made if m.mats[k] != "glass"]
    lift = lambda z, y: (K.cabin_x(z, y) + .005, y, z); crew = [(1.835, .935), (2.340, .982), (2.320, 1.108), (1.850, 1.062)]                                      # the names on the rear side window
    def crew_uv(p, s): u = clamp((p[2] - 1.835) / .505); v = clamp((p[1] - .935 - .0931 * (p[2] - 1.835)) / .127); return spread(CREW_R if s > 0 else CREW_L, 1 - u if s > 0 else u, v)
    panel(m, [lift(*p) for p in dense(crew, .09, True)], cab, lift, [], (), .10, cab_core, crew_uv)
    edge = [K.screen(t)[-1] for t in (0, .035, .167, .333, .5, .667, .833, .965, 1)]                                                                                # front pillar between screen and door
    for a, b, c, d in zip(edge, edge[1:], pillar, pillar[1:]): m.shell += both(m, "paint", [a, b, d, c], lambda p: (0, .80, p[2] + .3), flank)

    # --- Roof and its low scoop ---
    m.shell += panel(m, K.SCREEN_TOP + [pillar[-1]] + rail + K.ROOF_REAR[-2::-1], flat_top, lambda x, z: (x, K.roof_y(x, z), z), [], (), .10, high, on("top"))
    R_ = lambda x, z, d=0.0: (x, K.roof_y(x, z) + d, z); hump = smooth([(.985, .030), (1.06, .034), (1.12, .024), (1.18, .010), (1.215, .0)]); zs = (.985, 1.03, 1.075, 1.12, 1.17, 1.215); wide = lambda z: .136 - .03 * clamp((z - 1.05) / .16)
    for a, b in zip(zs, zs[1:]):
        for (xa, da), (xb, db) in (((0, 1), (.6, 1)), ((.6, 1), (.9, .8)), ((.9, .8), (1.0, -.05))): both(m, "paint", [R_(xa * wide(a), a, hump(a) * da), R_(xb * wide(a), a, hump(a) * db), R_(xb * wide(b), b, hump(b) * db), R_(xa * wide(b), b, hump(b) * da)], high, on("top"))
    both(m, "well", [R_(0, .992, .0), R_(.130, .992, .0), R_(.118, .990, hump(.99) * .8), R_(.08, .990, hump(.99)), R_(0, .990, hump(.99))], lambda p: (p[0], p[1], 2))

    # --- Windscreen: rows of glass with a black edge, and the black band with the name across its top ---
    ts = [0, .035, .167, .333, .5, .667, .833, .965, 1]; rows = [K.screen(t) for t in ts]
    for (t0, a), (t1, b) in zip(zip(ts, rows), list(zip(ts, rows))[1:]):
        for i in range(len(a) - 1):
            part = lambda t: .76 - .12 * t; u, v = lerp(a[i], a[i + 1], part(t0)), lerp(b[i], b[i + 1], part(t1)); last = i == len(a) - 2; dark = "black" if t1 < .05 or t0 > .95 else "glass"
            for mat, f in ((dark, [a[i], u, v, b[i]] if last else [a[i], a[i + 1], b[i + 1], b[i]]), ("black", [u, a[i + 1], b[i + 1], v] if last else None)):
                if f: k = both(m, mat, f, lambda p: (0, .65, 1.6)); m.shell += k if mat == "black" else []
    for t0, t1 in ((.800, .833), (.833, .900), (.900, .958)):
        g = lambda r: r[:-1] + [lerp(r[-2], r[-1], .60)]; A, B = g(K.screen(t0)), g(K.screen(t1)); span = A[-1][0]
        for i in range(len(A) - 1):
            f = [A[i], A[i + 1], B[i + 1], B[i]]
            for s in (1, -1): m.face("paint", [(s * p[0], p[1] + .004, p[2] - .003) for p in f], (0, .65, 1.6), uv=[spread(BANNER, clamp(.5 - s * p[0] / span / 2), v) for p, v in zip(f, ((t0 - .800) / .158,) * 2 + ((t1 - .800) / .158,) * 2)])

    # --- Bonnet with its two vents (sizes from the form); behind it the dark hollow with the wipers ---
    cowl = [K.SCREEN_BASE[k] for k in range(len(K.SCREEN_BASE) - 1, -1, -1)]; hood = lambda x, z: (x, K.bonnet_y(x, z), z); side_ = lambda z: S.row(0, z)[0]
    gap = [(-.02, .240), (.20, .248), (.40, .290), (.55, .340), (.64, .385), (.694, .424), (.760, .46), (.760, .60), (-.02, .60)]; vent = rounded([(.3715, -.042), (.566, -.026), (.522, -.246), (.500, -.266), (.3665, -.205)], [.022, .022, .012, .010, .025])
    lid = [(.634, -.626)] + [(side_(z) - .004, z) for z in (-.60, -.50, -.40, -.30, -.15, 0, .15, .29, K.EDGE)] + [(.700, .418)]
    follow = [[(x, z + d) for x, _, z in K.LIP] for d in (.012, .030, .060)]
    panel(m, K.LIP + shut[1:] + cowl, flat_top, hood, [Region("black", gap), Region("seam", band(lid, .007)), Region("well", vent, None, .022, "paint")], follow, .080, high, on("top"), sink=lambda p: V((0, -1, 0)))
    for x, z in ((.295, .063),): y = K.bonnet_y(x, z); m.tube("black", (x, y - .003, z), (x, y + .008, z - .002), .008, .006, 6, True, cap="black")                                    # washer jets
    x, z = .370, -.596; y = K.bonnet_y(x, z); m.tube("metal", (x, y - .004, z), (x, y + .005, z - .002), .020, .019, 9, True, cap="metal"); m.tube("metal", (x, y + .009, z - .004), (x + .004, y - .006, z - .056), .006, .005, 6, True, cap="metal")   # catches

    # --- Nose: lamps, and the grille with the two chevrons ---
    flat_nose = lambda p: (p[0], p[1]); N = lambda x, y, d=0.0: (x, y, K.nose_z(x, y) - d)
    base = [N(x, K.FRONT.high(x)) for x in (0, .10, .20, .30, .42, .52, .60, .66, .70, .727)]
    glow = lambda c, x0, x1, y0, y1: lambda p, s: spread(c, clamp((abs(p[0]) - x0) / (x1 - x0)), clamp((p[1] - y0) / (y1 - y0)))        # from the inner end of a lamp to the outer one
    upper, lower = rounded([(-.02, .526), (.292, .525), (.264, .4985), (-.02, .4985)], [0, .004, .006, 0]), rounded([(-.02, .4825), (.236, .4825), (.212, .464), (-.02, .463)], [0, .003, .006, 0])
    panel(m, K.LIP + K.BROW + base[::-1], flat_nose, K.nose, [Region("seam", band([(-.02, .5485), (.318, .5455), (.329, .538), (.326, .526), (.276, .446)], .0045)), Region("well", upper, None, .030, "paint"), Region("well", lower, None, .030, "paint"), Region("black", grow(LENS, .0055)), Region("lens", LENS, glow(HEADLAMP, .324, .742, .457, .573))], (), .055, ahead, on("front"), sink=lambda p: V((0, 0, 1)))
    bar = lambda x, y, d: N(x, y, d)
    for x0, x1, y0, y1, d in ((.048, .250, .4855, .4935, .007),): f = [bar(x0, y0, d), bar(x1, y0 + .001, d), bar(x1 - .004, y1, d), bar(x0, y1, d)]; both(m, "alu", f, ahead); both(m, "alu", [f[3], f[2], bar(x1, y1, -.006), bar(x0, y1, -.006)], high)
    for top, d in ((.5330, .026), (.5050, .030)):                                                                                                                                    # the chevrons
        c = [(0, top), (.044, top - .046), (.036, top - .052), (0, top - .014)]; f = [(x, y, K.nose_z(0, .50) - d) for x, y in c]; both(m, "alu", f, ahead)
        for a, b in zip(f, f[1:]): both(m, "alu", [a, b, (b[0], b[1], b[2] + .03), (a[0], a[1], a[2] + .03)], (lambda p: (p[0], 0, p[2])) if a[1] > top - .047 and b[0] > a[0] else (lambda p: (p[0], 2, p[2])))

    # --- Bumpers ---
    def finish(B, regions, bends, step, away, uv, sink):
        """The bumper as one panel. bends: heights where its profile bends, so the mesh gets a line there. Returns its lower edge and its ends."""
        S_, W_ = B.S, B.W; n = round(B.ends[0][0] / step); top = [(B.ends[0][0] * k / n, 0) for k in range(n)]; n = round(B.ends[-1][0] / step); low = [(B.ends[-1][0] * (1 - k / n), W_) for k in range(1, n + 1)]
        two = top + B.ends + low + [(0, v) for v in sorted({W_ * k / 24 for k in range(1, 24)} | set(B.w[1:-1]), reverse=True)]; look = {tuple(B.place(*p)): p for p in two}
        def flat(p):
            if tuple(p) in look: return look[tuple(p)]
            return (0, min((abs(B.place(0, v)[1] - p[1]) + abs(B.place(0, v)[2] - p[2]), v) for v in (W_ * k / 400 for k in range(401)))[1])
        panel(m, [tuple(B.place(*p)) for p in two], flat, B.place, regions, [[(S_ * k / 40, B.w[i]) for k in range(41)] for i in bends] + [[(S_ * f, W_ * k / 12) for k in range(1, 12)] for f in (.72, .78, .84)], step, away, uv, sink=sink)
        us = [B.ends[0][0] * (.30 + .70 * k / 11) for k in range(12)]                                                                                                                 # a ledge reaching under the lamps and wings
        def under(u): (x, y, z), (xa, _, za), (xb, _, zb) = B.place(u, 0), B.place(u - .02, 0), B.place(min(u + .02, B.S), 0); l = math.hypot(xb - xa, zb - za); return (x - abs(zb - za) / l * .080, y, z - B.sign * abs(xb - xa) / l * .080)
        for a, b in zip(us, us[1:]): both(m, "paint", [B.place(a, 0), B.place(b, 0), under(b), under(a)], high, on("top"))
        edge = [B.place(*p) for p in [B.ends[-1]] + low]; back = lambda p, y: (p[0] * .94, y, min(p[2] + .07, -.372) if B is K.FRONT else max(p[2] - .07, 2.925))                                                                     # a dark sheet behind it, for looks through the wheel arches
        for a, b in zip(edge, edge[1:]): both(m, "well", [back(a, a[1] + .012), back(b, b[1] + .012), back(b, K.FRONT.high(0) if B is K.FRONT else .58), back(a, K.FRONT.high(0) if B is K.FRONT else .58)], lambda p: (p[0], p[1], p[2] + B.sign))
        return edge, [B.place(*p) for p in B.ends]
    B = K.FRONT; G = lambda pts: [B.flat(*p) for p in pts]
    mouth = G([(-.02, .2765), (.20, .2765), (.40, .2765), (.500, .2765), (.486, .254), (.462, .225), (.432, .202), (.400, .190), (.20, .187), (-.02, .187)]); plug = [B.flat(.600 + .020 * math.cos(math.tau * k / 12), .222 + .018 * math.sin(math.tau * k / 12)) for k in range(12)]
    low_f, end_f = finish(B, [Region("well", mouth, None, .045, "paint"), Region("seam", band(plug + plug[:1], .0025))], range(1, 13), .06, lambda p: (p[0] * .74, .38, p[2] + .40), unrolled(B), lambda p: V((-p[0] * .25, 0, 1)).normalized())
    for k in range(9): a0, a1 = (math.tau * i / 9 for i in (k, k + 1)); c = B.place(*B.flat(.455, .225)); P = lambda a: (c[0] + .016 * math.cos(a), c[1] + .020 * math.sin(a), c[2] - .012); m.tube("gold", P(a0), P(a1), .004, .004, 5)      # tow eye, on the right only
    yf = .135                                                                                                                                                                         # black splitter, then a tray back to the floor
    for a, b in zip(low_f, low_f[1:]):
        o = lambda p: (p[0] + .004 * min(p[0] / .2, 1), p[1] - .002, p[2] - .018 * clamp((.90 - p[0]) / .2)); t, w = (lambda p: (o(p)[0], p[1] - .046 + .012 * clamp((p[0] - .7) / .2), o(p)[2] - .012 * clamp((.90 - p[0]) / .2))), (lambda p: (p[0] * .95, yf, -.37))
        both(m, "black", [a, b, o(b), o(a)], high); both(m, "black", [o(a), o(b), t(b), t(a)], lambda p: (p[0] * .72, .2, p[2] + .35)); both(m, "well", [t(a), t(b), w(b), w(a)], lambda p: (p[0], 1, p[2])); both(m, "well", [a, b, w(b), w(a)], lambda p: (p[0], -1, p[2]))
    B = K.REAR; G = lambda pts: [B.flat(*p) for p in pts]
    hollow = G([(.424, .275), (.420, .322), (.436, .350), (.466, .365), (.505, .366), (.538, .348), (.556, .318), (.558, .275)])
    low_r, end_r = finish(B, [Region("hollow", hollow)], range(1, 9), .06, lambda p: (p[0] * .78, .42, p[2] - .40), unrolled(B), lambda p: V((0, 0, -1)))
    for k, f in enumerate(m.faces):                                                                                                                                                   # the exhaust has its hollow on the left only
        if m.mats[k] == "hollow":
            m.mats[k] = "well" if middle(k).x < 0 else "paint"
            if middle(k).x > 0: m.uvs[k] = {i: unrolled(B)(m.verts[i], 1) for i in f}
    for a, b in zip(low_r, low_r[1:]): t = lambda p: (p[0] * .97, .30, p[2] - .035); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0] * 1.5, .3, p[2] + .5)); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0] * .5, 1, p[2] - .5))
    for ends, z0 in ((end_f, 0), (end_r, BASE)):                                                                                                                                      # from the bumpers' ends into the wheel arches
        for a, b in zip(ends, ends[1:]):
            for far in (-3, 1): both(m, "well", [a, b, (.50, b[1], b[2]), (.50, a[1], a[2])], lambda p, z0=z0, far=far: (.7, p[1], z0 + (z0 - p[2]) * far))

    # --- Tail: boot lid with the number plate, lamps wrapping round the corners, the rear window ---
    rim_ = {tuple(p): (1.0, v) for p, v in zip(corner, (1.000, *K.CORNER_V))} | {tuple(p): (1.0, p[1]) for p in tail_edge}
    rim_ |= {tuple(p): (p[0] / .511, 1.269) for p in K.ROOF_REAR}; seam_y = K.REAR.high; low = [(x, seam_y(x), K.tail(*K.tail_flat(x, seam_y(x)))[2]) for x in (.862, .848, .826, .80, .77, .74, .66, .57, .48, .38, .28, .18, .09)] + [(0.0, .604, K.tail(0, .604)[2])]
    rim_ |= {tuple(p): K.tail_flat(p[0], p[1]) for p in low}; mid_ = [K.tail(0, v) for v in (.64, .68, .72, .76, .80, .84, .88, .92, .94, .955, .965, .975, .985, .995, 1.005, 1.02, 1.05, 1.09, 1.13, 1.17, 1.21, 1.245)]; rim_ |= {tuple(p): (0.0, v) for p, v in zip(mid_, (.64, .68, .72, .76, .80, .84, .88, .92, .94, .955, .965, .975, .985, .995, 1.005, 1.02, 1.05, 1.09, 1.13, 1.17, 1.21, 1.245))}
    flat_tail = lambda p: rim_.get(tuple(p)) or K.tail_flat(p[0], p[1]); T = lambda pts: [K.tail_flat(x, y) if x > 0 else (-.02, K.tail_flat(1e-6, y)[1]) for x, y in pts]; behind = lambda p: (p[0] * .6, p[1] - .10, 2.0)
    window, pane = rounded([(-.02, 1.2635), (.945, 1.2635), (.968, 1.22), (.968, 1.06), (.950, 1.0045), (-.02, 1.0045)], [0, .02, .02, .02, .012, 0]), rounded([(-.02, 1.240), (.868, 1.240), (.900, 1.20), (.900, 1.075), (.880, 1.034), (-.02, 1.030)], [0, .02, .02, .02, .016, 0])
    plate = T(rounded([(-.02, .801), (.402, .801), (.372, .730), (.335, .672), (.300, .659), (-.02, .659)], [0, .010, 0, .02, .014, 0])); stop = T([(-.02, 1.003), (.098, 1.0015), (.104, .9945), (.098, .9875), (-.02, .989)])
    lidline = T([(.446, .598), (.462, .632), (.480, .664)]), T([(.604, .850), (.607, .905), (.604, .955), (.592, .975)])
    made = panel(m, K.ROOF_REAR + tail_edge[1:-1] + corner + low + mid_, flat_tail, K.tail, [Region("seam", band(lidline[0], .008)), Region("seam", band(lidline[1], .008)), Region("black", dense(window, .09, True)), Region("glass", dense(pane, .09, True)), Region("paint", plate, on("rear"), .012, "paint"), Region("red", stop), Region("black", K.TAILRIM), Region("taillens", [K.tail_flat(*p, True) for p in TAILGLASS], glow(TAILLAMP, .482, .778, .665, .852))],
                 [[(k / 14, v) for k in range(15)] for v in (.945, .962, .975, .988, 1.0)] + [[(u, v) for v in (.60, .64, .68, .72, .76, .80, .84, .88, .92, .96, 1.0, 1.06, 1.12, 1.18, 1.24)] for u in (.70, .80, .87, .93, .97)] + [[(.985, v) for v in (.60, .63, .66, .69, .72)], K.TAILBROW], .070, behind, on("rear"), sink=lambda p: V((0, 0, -1)))
    for k in range(made[0], len(m.faces)):                                                                                                                                            # beside the rear window the colours of the sides go on
        if m.mats[k] == "paint" and middle(k).y > 1.005 and abs(middle(k).x) > .44: m.uvs[k] = {i: flank(m.verts[i], 1 if middle(k).x > 0 else -1) for i in m.faces[k]}
    m.shell += [k for k in made if m.mats[k] in ("paint", "black", "seam", "red") and middle(k).y > .60]
    for s in (-1, 1): a, b = K.tail(*K.tail_flat(.385, .660)), K.REAR.place(*K.REAR.flat(.400, .560)); a, b = (s * a[0], a[1], a[2] + .012), (s * b[0], b[1], b[2] + .006); c = lerp(a, b, .35); m.tube("metal", a, c, .010, .008, 7, cap="metal"); m.tube("metal", c, b, .005, .005, 6); m.tube("black", b, (b[0], b[1] - .010, b[2] - .004), .016, .016, 8, cap="black")   # catches of the boot lid

    # --- Rear wing: blade, end plates with the oil maker's sign, two brackets on pins ---
    foil = [(3.150, 1.122), (3.166, 1.138), (3.215, 1.156), (3.308, 1.181), (3.308, 1.174), (3.235, 1.134), (3.180, 1.114), (3.156, 1.112)]; cy = lambda p: (p[0], 1.135 + (p[2] - 3.15) * .30, p[2])
    for (z0, y0), (z1, y1) in zip(foil, foil[1:] + foil[:1]): both(m, "black", [(0, y0, z0), (K.SPAN, y0, z0), (K.SPAN, y1, z1), (0, y1, z1)], lambda p: (p[0], 1.1435, 3.215))
    for dx, o in ((0, -1), (.012, 1)): both(m, "black", [(K.SPAN + dx, y, z) for z, y in K.PLATE], lambda p, o=o: (p[0] - o, p[1], p[2]))
    for (z0, y0), (z1, y1) in zip(K.PLATE, K.PLATE[1:] + K.PLATE[:1]): both(m, "black", [(K.SPAN, y0, z0), (K.SPAN + .012, y0, z0), (K.SPAN + .012, y1, z1), (K.SPAN, y1, z1)], lambda p: (p[0], 1.09, 3.235))
    sign = [(3.186, 1.006), (3.306, 1.042), (3.306, 1.136), (3.172, 1.100)]
    for s in (1, -1): m.face("paint", [(s * (K.SPAN + .0135), y, z) for z, y in sign], (0, 1.07, 3.24), uv=[spread(TOTAL, *(c if s < 0 else (1 - c[0], c[1]))) for c in ((0, 0), (1, 0), (1, 1), (0, 1))])
    foot = K.tail(*K.tail_flat(.165, 1.022)); foot = (.165, .998, 3.196)
    for dx, o in ((-.006, -1), (.006, 1)): both(m, "black", [(.165 + dx, 1.117, 3.165), (.165 + dx, 1.150, 3.265), (.165 + dx, 1.055, 3.212), (.165 + dx, 1.050, 3.196)], lambda p, o=o: (p[0] - o, p[1], p[2]))
    both(m, "black", [(.159, 1.117, 3.165), (.171, 1.117, 3.165), (.171, 1.050, 3.196), (.159, 1.050, 3.196)], lambda p: (p[0], 1.1, 3.3)); both(m, "black", [(.159, 1.150, 3.265), (.171, 1.150, 3.265), (.171, 1.055, 3.212), (.159, 1.055, 3.212)], lambda p: (p[0], 1.1, 3.1))
    m.tube("metal", (foot[0], foot[1] - .01, foot[2]), (.165, 1.050, 3.2035), .0065, .0055, 7, True, cap="metal")

    # --- Aerials, mirrors, wipers ---
    for z, l in ((1.755, .30), (2.285, .34)): y = K.roof_y(0, z); m.tube("black", (0, y - .003, z), (0, y + .020, z + .003), .014, .009, 7, cap="black"); m.tube("black", (0, y + .016, z + .003), (0, y + l, z + .09), .003, .0015, 5)
    yellow = lambda p, s: spread(YELLOW, .5, .5); zg = .674; cx, cy_ = .856, .940
    shell_ = [(.790, .906), (.787, .962), (.798, .974), (.908, .982), (.921, .972), (.923, .922), (.912, .910), (.802, .898)]; front_ = [(cx + (x - cx) * .74, cy_ + (y - cy_) * .70, zg - .100) for x, y in shell_]; mid__ = [(cx + (x - cx) * .97, cy_ + (y - cy_) * .97, zg - .055) for x, y in shell_]; back_ = [(x, y, zg) for x, y in shell_]
    for A, B_ in ((back_, mid__), (mid__, front_)):
        for a, b, c, d in zip(A, A[1:] + A[:1], B_, B_[1:] + B_[:1]): both(m, "paint", [a, b, d, c], lambda p: (cx, cy_, zg - .05), yellow)
    both(m, "paint", front_, lambda p: (cx, cy_, 1), yellow); both(m, "black", back_, lambda p: (cx, cy_, 0)); both(m, "mirror", [(cx + (x - cx) * .88, cy_ + (y - cy_) * .84, zg + .0015) for x, y in shell_], lambda p: (cx, cy_, 0))
    m.tube("black", (.772, .842, .612), (.806, .874, .622), .012, .009, 7, True); m.tube("black", (.806, .874, .622), (.832, .908, .626), .009, .009, 7, True)
    def screen(x, y):
        """The spot on the windscreen at this width and height, a finger's breadth in front of it."""
        t = clamp((y - .858) / .404); r = K.screen(t); k = min(abs(x), r[-1][0]); a, b = next((a, b) for a, b in zip(r, r[1:]) if k <= b[0] + 1e-9); f = (k - a[0]) / (b[0] - a[0]); return (x, y, a[2] + (b[2] - a[2]) * f - .034)
    for x, d, h in ((.06, .50, .03), (-.46, .50, .03)):
        w = [screen(x, .880), screen(x, .866), screen(x + d, .884 + h * .3), screen(x + d, .897 + h * .3)]; m.face("black", [w[0], w[1], w[2]], (0, .5, 1), both=True); m.face("black", [w[0], w[2], w[3]], (0, .5, 1), both=True)

    # --- Wheel wells and floor ---
    wi = .50
    for rows_, z0, lo, hi in ((arch_f, 0, -.40, .372), (arch_r, BASE, 2.226, 2.96)):
        lipin = [(p[0] - .020, p[1], p[2]) for p in rows_]; round_ = lambda p, z0=z0: (p[0], 2 * p[1] - .315, 2 * p[2] - z0)
        for a, b, c, d in zip(rows_, rows_[1:], lipin, lipin[1:]): both(m, "paint", [a, b, d, c], round_, flank); both(m, "well", [c, d, (wi, d[1], d[2]), (wi, c[1], c[2])], round_)
        both(m, "well", [(wi, yf, hi), *((wi, p[1], p[2]) for p in lipin), (wi, yf, lo)] if z0 == 0 else [(wi, .255, hi), *((wi, p[1], p[2]) for p in lipin), (wi, yf, lo)], lambda p: (0, .4, p[2]))
    for z, o, xs in ((K.FRONT_LIP[-1][0], -1, K.FRONT_LIP[-1]), (K.REAR_LIP[0][0], 1, K.REAR_LIP[0])): both(m, "well", [(wi, yf, z), (wi, .30, z), (xs[2] - .020, .30, z), (xs[2] - .020, xs[1], z)], lambda p, o=o: (.6, .2, p[2] - o))
    edge_s = [S.row(8, z) for z in (K.EDGE, .49, .62, .85, 1.15, 1.5, 1.8, 2.1)]; edge_s = [(K.FRONT_LIP[-1][2], K.FRONT_LIP[-1][1], K.FRONT_LIP[-1][0])] + edge_s + [(K.REAR_LIP[0][2], K.REAR_LIP[0][1], K.REAR_LIP[0][0])]
    for a, b in zip(edge_s, edge_s[1:]):
        i = lambda p: (p[0] - .05, p[1] + .004, p[2]); both(m, "paint", [a, b, i(b), i(a)], lambda p: (p[0], 1, p[2]), flank); both(m, "well", [i(a), i(b), (.62, yf, b[2]), (.62, yf, a[2])], lambda p: (p[0], 1, p[2]))
    for x, a, b in ((.80, -.39, -.370), (wi, -.370, .366), (.62, .366, 2.234), (wi, 2.234, 2.96)): yb = .255 if b > 2.9 else yf; both(m, "well", [(0, yf, a), (x, yf, a), (x, yb, b), (0, yb, b)], lambda p: (0, 1, p[2]))
    both(m, "well", [(0, .300, 2.92), (.82, .300, 2.92), (.80, .300, 3.03), (.68, .300, 3.14), (.48, .300, 3.20), (0, .300, 3.235)], lambda p: (p[0], 1, p[2])); both(m, "well", [(0, .255, 2.96), (wi, .255, 2.96), (wi, .300, 2.96), (0, .300, 2.96)], lambda p: (p[0], .25, 2.3))

    # --- Exhaust, mud flaps behind the front wheels ---
    m.tube("metal", (-.490, .318, 2.85), (-.490, .326, 3.318), .042, .042, 14); m.mouth("metal", (-.490, .318, 2.85), (-.490, .326, 3.318), .038, .042, 14)
    m.mudflap((.640, .230, .372), (.890, .230, .372), (.892, .078, .392), (.636, .078, .392), free=.125)
    print("WELDED", weld(m), "corners")
    for p in m.verts: p.y -= K.DROP
    return m


def wheel(R=.745, spokes=17):
    """White 18 inch wheel with seventeen thin spokes and a wide open hub, as on the car. Radius 1 and width 1; the game scales it to the fitted tyre. Outer face at +x."""
    m = Mesh(); N = 34
    ring = lambda x, r, n=N, o=0.0: [(x, r * math.cos(math.tau * (i + o) / n), r * math.sin(math.tau * (i + o) / n)) for i in range(n)]
    rows = [ring(x, r) for x, r in [(-.5, R), (-.5, .95), (-.40, 1.0), (.40, 1.0), (.5, .95), (.5, R)]]
    for a, b in zip(rows, rows[1:]):
        for i in range(N): j = (i + 1) % N; m.face("tyre", [a[i], a[j], b[j], b[i]], (0, 0, 0))
    lip, bed, well = ring(.5, R), ring(.44, R - .055), ring(.05, R - .07)
    for i in range(N): j = (i + 1) % N; p = [lip[i], lip[j], bed[j], bed[i]]; c = [sum(q[k] for q in p) / 4 for k in range(3)]; m.face("rim", p, (c[0] - .2, c[1] * 2, c[2] * 2))
    for i in range(N): j = (i + 1) % N; m.face("well", [bed[i], bed[j], well[j], well[i]], (.3, bed[i][1] * 3, bed[i][2] * 3))
    m.face("well", well, (-1, 0, 0)); m.face("well", ring(-.5, R), (1, 0, 0)); m.disc("metal", (.07, 0, 0), .52, (1, 0, 0), 20); m.disc("well", (.075, 0, 0), .33, (1, 0, 0), 14)                                 # brake disc behind the spokes
    at = lambda x, r, a: (x, r * math.cos(a), r * math.sin(a)); rb = R - .050; hub = .235; h = math.tau / spokes
    for i in range(spokes):
        a = h * i; f = lambda r: .30 + .13 * clamp((r - hub) / (rb - hub)) ** 1.5                                                                                                                                # the spokes lean outwards to the rim
        rs = (hub - .01, .40, .56, rb); ws = (.44, .30, .25, .46)
        for (r0, w0), (r1, w1) in zip(list(zip(rs, ws)), list(zip(rs, ws))[1:]):
            s0, s1 = w0 * h * hub / r0 * 1.0 if r0 < .3 else w0 * h * .40 / r0, w1 * h * .40 / r1; m.face("rim", [at(f(r0), r0, a - s0), at(f(r0), r0, a + s0), at(f(r1), r1, a + s1), at(f(r1), r1, a - s1)], (-3, 0, 0))
            for o in (1, -1): p, q = at(f(r0), r0, a + o * s0), at(f(r1), r1, a + o * s1); m.face("rim", [p, q, (q[0] - .12, q[1], q[2]), (p[0] - .12, p[1], p[2])], at(f(r0) - .05, (r0 + r1) / 2, a))
    n = 20; outer, mid, inner, deep = ring(.305, hub, n), ring(.33, .20, n), ring(.33, .100, n), ring(.20, .095, n)
    for A, B_, c in ((outer, mid, (0, 0, 0)), (mid, inner, (-1, 0, 0))):
        for i in range(n): j = (i + 1) % n; m.face("rim", [A[i], A[j], B_[j], B_[i]], c)
    for i in range(n): j = (i + 1) % n; m.face("metal", [inner[i], inner[j], deep[j], deep[i]], (.27, inner[i][1] * 3, inner[i][2] * 3))
    m.face("well", deep, (-1, 0, 0))
    for k in range(5): a = math.tau * (k + .5) / 5; m.disc("well", at(.3325, .152, a), .030, (1, 0, 0), 7); m.disc("metal", at(.337, .152, a), .019, (1, 0, 0), 6)
    return m


WHEELS = [(0, 1.647, .225, .316), (BASE, 1.621, .225, .316)]
SHOTS = [
    ("side", (-8, .65, 1.22), (0, .65, 1.22), dict(ortho=4.5, size=(1440, 480))), ("top", (0, 8, 1.22), (0, 0, 1.221), dict(ortho=4.5, size=(960, 960))),
    ("f34", (-3.2, 1.6, -3.9), (0, .50, .6), dict(lens=48, size=(1200, 800))), ("r34", (-3.0, 1.5, 6.2), (0, .58, 1.7), dict(lens=48, size=(1200, 800))),
    ("front", (0, .9, -7), (0, .58, 0), dict(lens=90, size=(1200, 800))), ("rear", (0, 1.1, 10.3), (0, .65, 2), dict(lens=90, size=(1200, 800))), ("fender", (-2.4, .9, -1.4), (-.8, .5, .05), dict(lens=50)), ("fenderr", (-2.5, .9, 4.0), (-.8, .5, 2.6), dict(lens=50)),
]

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    car, whl = body().build("Xsara"), wheel().build("XsaraWheel", 25)
    export(car, os.path.join(ROOT, "game", "models", "xsara.glb")); export(whl, os.path.join(ROOT, "game", "models", "xsara_wheel.glb"))
    if "quick" not in args: report(find_holes(car, 1.22)); report_flicker("xsara", find_flicker(car))
    if args and args[0] != "quick": preview(args[0], whl, WHEELS, SHOTS)
