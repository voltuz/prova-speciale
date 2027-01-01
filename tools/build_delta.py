"""Builds the Delta HF Integrale Evoluzione (Group A, 1992) and its wheels. Run with Blender:
     blender -b --factory-startup -P tools/build_delta.py -- [preview_folder]
Coordinates are the game's: x right, y up, z backwards, in metres, with the front axle at z = 0 and the ground at y = 0.
The surfaces are in delta_shape.py. The outlines cut out of them here (windows, lamps, openings, doors) were traced on the photos in
reference/delta/photos through the same cameras; tools/match_photos.py lays the finished car over the photos to check it.
Heights in this file are those of the measuring frame; the last step of body() lowers the car by DROP.
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
from carkit import find_flicker, find_holes, preview, report, report_flicker
from patchkit import Region, band, both, dense, panel, rounded, weld
import delta_shape as K
from shapekit import clamp, lerp, smooth

PX, SIZE = 300, 2048            # livery texture: pixels per metre, and its side length. tools/paint_delta.py uses the same layout.
X0, TOPY, W = .80, 1.42, 1188   # metres in front of the axle, highest point, length of the car in pixels

def livery_uv(panel, p):
    """Where a point on the car (heights of the measuring frame) lands on the livery texture. Panels: left, right, top, front, rear."""
    along = (p[2] + X0) * PX; x, y = p[0], p[1]
    u, v = {"left": (along, (TOPY - y) * PX), "right": (W - along, 424 + (TOPY - y) * PX), "top": (along, 848 + (x + .93) * PX),
            "front": ((.93 - x) * PX, 1412 + (.82 - y) * PX), "rear": (580 + (x + .93) * PX, 1412 + (1.36 - y) * PX)}[panel]
    if panel == "front": v = min(max(v, 1414), 1640)
    return u / SIZE, 1 - v / SIZE
def flank(p, s): return livery_uv("right" if s > 0 else "left", p)
def on(name): return lambda p, s: livery_uv(name, p)
def paint_uv(n, mid, p):        # for loose parts: the panel that faces the same way
    p = (p[0], p[1] + K.DROP, p[2])
    if abs(n.x) > .6: return livery_uv("right" if n.x > 0 else "left", p)
    return livery_uv("top" if abs(n.y) > .6 else "front" if n.z < 0 else "rear", p)

def cell(x, y, w, h):
    """Corners of a lettering cell on the texture, in pixels: bottom left, bottom right, top right, top left."""
    q = lambda a, b: (a / SIZE, 1 - b / SIZE); return [q(x, y + h), q(x + w, y + h), q(x + w, y), q(x, y)]
BANNER, BOARD_FRONT, BOARD_REAR, LIP = cell(1352, 0, 680, 88), cell(1352, 96, 680, 84), cell(1352, 188, 680, 84), cell(1352, 280, 640, 30)
FLAP = cell(1800, 480, 160, 80)
HEAD_OUT, HEAD_IN, TAILLAMP, GRID, BADGE = cell(1352, 340, 160, 160), cell(1520, 340, 160, 160), cell(1352, 520, 128, 192), cell(1700, 340, 256, 128), cell(1700, 480, 80, 80)
def spread(c, u, v): return c[0][0] + (c[1][0] - c[0][0]) * u, c[0][1] + (c[3][1] - c[0][1]) * v


def body():
    m = Mesh(paint_uv); m.shell = []        # numbers of the panels round the cabin; build_delta_cockpit.py gives them an inner side
    S = K.SIDE; flat_side = lambda p: S.flat(p[2], p[1]); from_side = S.place; q = lambda loop: [S.flat(*p) for p in loop]
    core = lambda p: (p[0] * .5, .50, min(max(p[2], -.2), 2.75)); down = lambda p: V((0, -1, 0)); inward = lambda p: V((-1, 0, 0))

    # --- Lines that two panels share ---
    pillar = [K.drip(z) for z, _ in K.PILLAR]; shut = [K.LIP[-1]] + [S.row(0, z) for z in (-.60, -.52, -.45, -.375, -.30, -.225, -.15, -.075, 0, .075, .15, .215, .28, .33, .38, .43)] + [pillar[0]]
    belt = [pillar[0]] + [S.row(0, z) for z in (.60, .72, .86, 1.0, 1.15, 1.30, 1.45, 1.60, 1.75, 1.90, 2.05, 2.20, 2.33, 2.46, 2.58, 2.70, 2.80, 2.90)] + [S.row(0, 2.988)]
    nose_edge = [(x, y, K.nose_z(x, y)) for x, y in K.NOSE_EDGE]
    corner = [S.row(0, 2.988)] + [S.at(2.988, y) for y in (.876, .84, .80, .76, .72, .68, .64)] + [S.at(2.988, .606)]       # where side and tail meet
    tail_edge = [(K.cabin_x(z, y), y, z) for z, y in K.TAIL_EDGE]
    arch = lambda pts: [S.at(z, y) for z, y in pts]; arch_f, arch_r = arch(K.FRONT_ARCH), arch(K.REAR_ARCH)
    bumper_f = [S.at(z, .605) for z in (-.33, -.39, -.45, -.51, -.57)]; bumper_r = [S.at(z, .606) for z in (2.93, 2.87, 2.81, 2.75)]
    sill = [S.at(z, .322) for z in (2.02, 1.90, 1.75, 1.60, 1.45, 1.30, 1.15, 1.0, .86, .72, .60, .50, .43)]

    # --- Flanks: doors flat with one crease, wings flared round the arches ---
    SEAM = .0065
    door = [(.500, .884), (.465, .868), (.452, .800), (.441, .738), (.433, .660), (.430, .592), (.440, .520), (.450, .455), (.470, .330), (.520, .328), (1.0, .328), (1.489, .328), (2.05, .328), (2.10, .335)]
    split = [(1.502, .920), (1.500, .771), (1.494, .604), (1.490, .463), (1.488, .325)]; back = [(2.488, .930), (2.479, .832), (2.470, .748), (2.458, .690)]
    def grip(z0, z1, y0, y1): c = rounded([(z0, y1 - .004), (z1, y1), (z1, y0 + .004), (z0, y0)], .016); return Region("black", q(c)), Region("well", q(rounded([(z0 + (z1 - z0) * .42, y1 - .014), (z1 - .014, y1 - .012), (z1 - .014, y0 + .018), (z0 + (z1 - z0) * .42, y0 + .014)], .006)), None, .014, "black")
    front_grip, rear_grip = grip(1.268, 1.449, .801, .867), grip(2.217, 2.397, .818, .888)
    lamp = [(.327 + .0165 * math.cos(math.tau * k / 10), .797 + .0145 * math.sin(math.tau * k / 10)) for k in range(10)]
    slot = [(.398, .711), (.417, .713), (.411, .592), (.386, .592)]
    lines = [[(S.z[0] + .02 + k * .09, h) for k in range(42)] for h in S.h[1:-1]] + [[(z, S.h[k] + s * .012) for z in (.45, .7, 1.0, 1.3, 1.6, 1.9, 2.1)] for k in (4,) for s in (-1, 1)] + [[(z, S.h[k] + (S.h[k + 1] - S.h[k]) * t) for k in (2, 3, 4, 5) for t in (0, .5)] + [(z, S.h[6])] for z in (.375, .395)]
    outline = shut + belt[1:] + corner[1:] + bumper_r + arch_r + sill + arch_f + bumper_f + nose_edge[::-1]
    made = panel(m, outline, flat_side, from_side, [Region("seam", band(q(dense(door, .10)), SEAM)), Region("seam", band(q(split), SEAM)), Region("seam", band(q(back), SEAM)), *front_grip, *rear_grip, Region("amber", q(lamp)), Region("well", q(slot), None, .015, "black")],
                 lines, .085, core, flank, sink=inward)
    middle = lambda k: sum((m.verts[i] for i in m.faces[k]), V((0, 0, 0))) / len(m.faces[k])
    m.shell += [k for k in made if .33 < middle(k).z < 2.98 and middle(k).y > .25]

    # --- Cabin sides: black window frames up to the gutter, three windows, the vents behind them ---
    frame = [(.470, .860)] + [(z, K.drip(z)[1] + .02) for z, _ in K.PILLAR] + [(z, y + .02) for z, (_, y) in K.RAIL[:-2]] + [(2.185, 1.36), (2.172, 1.297), (2.250, 1.199), (2.336, 1.092), (2.423, .980), (2.466, .930), (2.462, .860)]
    gutter = [(z, y - .012) for z, (_, y) in K.PILLAR[4:] + K.RAIL] ; gutter = gutter + [(2.39, 1.33)] + [(z, y + .03) for z, y in gutter[::-1]]
    # The corner in front of the glass is a black plate, and the mirror stands on it (reference/delta/cabin/03.webp).
    glass_f = rounded([(.738, .910), (.738, 1.0885), (.785, 1.132), (.877, 1.208), (.950, 1.258), (.985, 1.274), (1.148, 1.286), (1.327, 1.291), (1.468, 1.292), (1.457, .926)], [.005, .004, 0, 0, 0, 0, 0, 0, .012, .008])
    glass_r = rounded([(1.573, 1.291), (2.084, 1.276), (2.112, 1.139), (2.122, .938), (1.561, .934)], [.012, .01, 0, .008, .008])
    quarter = rounded([(2.138, 1.277), (2.166, 1.272), (2.248, 1.166), (2.335, 1.056), (2.404, .952), (2.396, .942), (2.156, .941), (2.147, 1.137)], [.004, .004, 0, 0, .004, .004, .008, 0])
    post = [(1.503, .915), (1.516, 1.10), (1.521, 1.33)]
    slat = lambda z, d: [(2.196 + z, 1.292), (2.196 + z + d, 1.292), (2.500 + z + d, .940), (2.500 + z, .940)]
    cab = lambda p: (p[2], p[1]); from_cab = lambda z, y: (K.cabin_x(z, y), y, z); cab_core = lambda p: (0, p[1] - .10, min(max(p[2], .9), 2.2)); rail = [K.drip(z) for z, _ in K.RAIL]
    made = panel(m, belt[::-1] + pillar[1:] + rail + tail_edge, cab, from_cab, [Region("black", frame), Region("glass", glass_f), Region("glass", glass_r), Region("glass", quarter), Region("well", band(post, .008)), Region("black", gutter),
                 Region("black", slat(.020, .009)), Region("black", slat(.052, .009)), Region("seam", slat(.090, .005))], (), .085, cab_core, flank)
    m.shell += [k for k in made if m.mats[k] in ("paint", "black", "seam")]
    # the white strip of the front pillar between the screen and the door
    edge = [K.screen(t)[-1] for t in (0, 1 / 6, 1 / 3, .5, 2 / 3, 5 / 6, 1)]; post_ = [K.drip(z) for z in (.500, .572, .640, .720, .805, .885, .962)]
    for a, b, c, d in zip(edge, edge[1:], post_, post_[1:]): m.shell += both(m, "paint", [a, b, d, c], lambda p: (0, .9, p[2] + .3), flank)

    # --- Roof ---
    high = lambda p: (p[0], 0, p[2]); flat_top = lambda p: (p[0], p[2])
    front = K.SCREEN_TOP + [pillar[-1]]
    m.shell += panel(m, front + rail + K.ROOF_REAR[-2::-1], flat_top, lambda x, z: (x, K.roof_y(x, z), z), (), (), .10, high, on("top"))

    # --- Windscreen: rows of glass with a black edge, and the lettering across its top ---
    ts = [0, .035, .167, .333, .5, .667, .833, .965, 1]; rows = [K.screen(t) for t in ts]
    for (t0, a), (t1, b) in zip(zip(ts, rows), list(zip(ts, rows))[1:]):
        for i in range(len(a) - 1):
            u, v = lerp(a[i], a[i + 1], .82), lerp(b[i], b[i + 1], .82); last = i == len(a) - 2; dark = "black" if t1 < .05 or t0 > .95 else "glass"
            for mat, f in ((dark, [a[i], u, v, b[i]] if last else [a[i], a[i + 1], b[i + 1], b[i]]), ("black", [u, a[i + 1], b[i + 1], v] if last else None)):
                if f: k = both(m, mat, f, lambda p: (0, .8, 1.5)); m.shell += k if mat == "black" else []
    for t0, t1 in ((.800, .833), (.833, .900), (.900, .964)):
        g = lambda r: r[:-1] + [lerp(r[-2], r[-1], .80)]; A, B = g(K.screen(t0)), g(K.screen(t1)); span = A[-1][0]
        for i in range(len(A) - 1):
            f = [A[i], A[i + 1], B[i + 1], B[i]]
            for s in (1, -1): m.face("paint", [(s * p[0], p[1] + .004, p[2] - .003) for p in f], (0, .8, 1.6), uv=[spread(BANNER, clamp(.5 - s * p[0] / span / 2), v) for p, v in zip(f, ((t0 - .800) / .164,) * 2 + ((t1 - .800) / .164,) * 2)])

    # --- Bonnet: raised in the middle, no vents on the works car ---
    cowl = [K.SCREEN_BASE[k] for k in range(len(K.SCREEN_BASE) - 1, -1, -1)]; hood = lambda x, z: (x, K.bonnet_y(x, z), z)
    gap = [(-.02, .318)] + [(x, z - .016) for x, _, z in K.SCREEN_BASE] + [(.710, .460), (.70, .60), (-.02, .60)]
    lid = [(.600, .388), (.660, .375), (.682, .300), (.676, .150), (.668, .0), (.660, -.20), (.650, -.45), (.640, -.66)]
    panel(m, K.LIP + shut[1:] + cowl, flat_top, hood, [Region("black", gap), Region("seam", band(lid, .007))], [[(x, z + .030) for x, _, z in K.LIP], [(x, z + .010) for x, _, z in K.LIP]], .085, high, on("top"))
    for x in (.26, .52): m.tube("black", (x, .952, .335), (x, .962, .333), .006, .005, 6, True, cap="black")                              # washer jets

    # --- Nose: black panel with four round lamps, the grille in its bright frame ---
    flat_nose = lambda p: (p[0], p[1]); N = lambda x, y: (x, y, K.nose_z(x, y)); ahead = lambda p: (p[0] * .8, p[1] - .02, p[2] + 1)
    casing = [(-.02, .768), (.42, .765), (.655, .7555), (.676, .744), (.683, .720), (.683, .640), (.676, .606), (-.02, .600)]
    base = [N(x, .598) for x in (0, .12, .24, .36, .46, .56, .64)] + [N(.692, .598)]
    panel(m, K.LIP + nose_edge + base[::-1], flat_nose, N, [Region("black", casing, None, .016)], (), .07, ahead, on("front"), sink=lambda p: V((0, 0, 1)))
    for cx, r, rect in ((.6075, .0665, HEAD_OUT), (.470, .0585, HEAD_IN)):
        cy = .686; z = K.nose_z(cx, cy); n = 20; ring = lambda r, o: [(cx + r * math.cos(math.tau * (i + .5) / n), cy + r * math.sin(math.tau * (i + .5) / n), z + o) for i in range(n)]
        a, b, c = ring(r + .006, .016), ring(r + .005, .000), ring(r - .001, .004)
        for A, B, mat in ((a, b, "black"), (b, c, "metal")):
            for i in range(n): j = (i + 1) % n; both(m, mat, [A[i], A[j], B[j], B[i]], lambda p: (cx, cy, z + .012) if mat == "black" else (p[0], p[1], 1))
        both(m, "lens", c, lambda p: (p[0], p[1], 1), lambda p, s: spread(rect, .5 - (p[0] - s * cx) / r / 2 * (1 if s > 0 else -1), .5 + (p[1] - cy) / r / 2))
    F = lambda x, y: (x, y, K.nose_z(x, .69) - .012 + (.69 - y) * .06)                                                                 # the grille stands in front of the panel
    chrome = [(0, .764), (.15, .764), (.28, .7635), (.386, .762), (.391, .754), (.383, .700), (.372, .640), (.365, .607), (.358, .603), (.24, .602), (.12, .602), (0, .602)]
    red = rounded([(.072, .749), (.369, .745), (.351, .620), (.016, .620), (.021, .650), (.030, .690), (.046, .727)], [.008, .006, .006, .004, 0, 0, .01]); mesh = [(x + (.19 - x) * .030 + (.001 if x > .1 else .0015), y + (.684 - y) * .070) for x, y in red]
    grid = lambda p, s: spread(GRID, clamp(abs(p[0]) / .38), clamp((p[1] - .60) / .16))
    panel(m, [F(*p) for p in chrome], flat_nose, F, [Region("belt", red), Region("paint", mesh, grid, .022, "well")], (), .07, ahead, on("front"), sink=lambda p: V((0, 0, 1)))
    rim = [F(*p) for p in chrome]
    for a, b in zip(rim, rim[1:]):
        if a[0] or b[0]: both(m, "metal", [a, b, (b[0], b[1], b[2] + .03), (a[0], a[1], a[2] + .03)], lambda p: (p[0] * .5 + .09, .684, p[2]))
    for k in range(len(m.faces)):                                                                                                       # the frame itself is bright metal, not paint
        if m.mats[k] == "paint" and k in m.uvs and all(abs(m.verts[i].z - F(abs(m.verts[i].x), m.verts[i].y)[2]) < 1e-4 and .60 < m.verts[i].y < .766 and abs(m.verts[i].x) < .392 for i in m.faces[k]): m.mats[k] = "metal"; del m.uvs[k]
    z = F(0, .731)[2] - .004; n = 14; oval = [(.0245 * math.cos(math.tau * (i + .5) / n), .7315 + .0265 * math.sin(math.tau * (i + .5) / n)) for i in range(n)]
    m.face("paint", [(x, y, z) for x, y in oval], (0, .73, 1), uv=[spread(BADGE, .5 - x / .049, .5 + (y - .7315) / .053) for x, y in oval])
    for (x0, y0), (x1, y1) in zip(oval, oval[1:] + oval[:1]): m.face("metal", [(x0, y0, z), (x1, y1, z), (x1, y1, z + .008), (x0, y0, z + .008)], (0, .7315, z))

    # --- Bumpers ---
    def finish(B, regions, bends, step, away, uv, sink):
        """The bumper as one panel. bends: heights where its profile bends, so the mesh gets a line there. Returns its lower edge and its ends."""
        S_, W_ = B.S, B.W; n = round(B.ends[0][0] / step); top = [(B.ends[0][0] * k / n, 0) for k in range(n)]; n = round(B.ends[-1][0] / step); low = [(B.ends[-1][0] * (1 - k / n), W_) for k in range(1, n + 1)]
        two = top + B.ends + low + [(0, v) for v in sorted({W_ * k / 24 for k in range(1, 24)} | set(B.w[1:-1]), reverse=True)]; look = {tuple(B.place(*p)): p for p in two}
        def flat(p):
            if tuple(p) in look: return look[tuple(p)]
            return (0, min((abs(B.place(0, v)[1] - p[1]) + abs(B.place(0, v)[2] - p[2]), v) for v in (W_ * k / 400 for k in range(401)))[1])
        for k in panel(m, [tuple(B.place(*p)) for p in two], flat, B.place, regions, [[(S_ * k / 40, B.w[i]) for k in range(41)] for i in bends], step, away, uv, sink=sink):
            ps = [m.verts[i] for i in m.faces[k]]; n = (ps[1] - ps[0]).cross(ps[2] - ps[0]).normalized()
            if m.mats[k] == "paint" and abs(n.x) > .62: m.uvs[k] = {i: flank(m.verts[i], 1 if n.x > 0 else -1) for i in m.faces[k]}
        return [B.place(*p) for p in [B.ends[-1]] + low], [B.place(*p) for p in B.ends]
    B = K.FRONT; G = lambda pts: [B.flat(*p) for p in pts]
    opening = G(rounded([(-.02, .561), (.340, .558), (.326, .444), (-.02, .446)], [0, .016, .016, 0])); recess = G(rounded([(.369, .562), (.728, .558), (.720, .482), (.366, .487)], .010))
    lower = G([(-.02, .414), (.338, .414), (.344, .430), (.452, .430), (.450, .334), (-.02, .334)]); fogframe = G(rounded([(.530, .439), (.592, .438), (.586, .325), (.468, .325), (.467, .440)], [0, .010, .010, .010, .010])); fog = G(rounded([(.477, .429), (.581, .427), (.575, .336), (.478, .336)], .010))
    into = lambda p: V((-p[0] * .25, 0, 1)).normalized(); nose_c = lambda p: (p[0] * .75, .42, p[2] + .35)
    low_f, end_f = finish(B, [Region("well", opening, None, .045, "paint"), Region("well", recess, None, .022, "paint"), Region("well", lower, None, .030, "paint"), Region("seam", band(fogframe + fogframe[:1], .004)), Region("paint", fog, on("front"), .008, "paint")], range(1, 10), .06, nose_c, on("front"), into)
    P = lambda x, y, o=0.0: (lambda p: (p[0], p[1], p[2] + o))(B.place(*B.flat(x, y)))
    def strip(mat, x0, x1, y0, y1, o, n=1):
        """A piece of the bumper's surface, o metres behind it."""
        for k in range(n): a, b = x0 + (x1 - x0) * k / n, x0 + (x1 - x0) * (k + 1) / n; both(m, mat, [P(a, y0, o), P(b, y0, o), P(b, y1, o), P(a, y1, o)], lambda p: (p[0], p[1], 1), on("front"))
    for x in (0, .196): (m.box if x else (lambda *a: m.box(*a[:3])))("paint", (x - .013, .440, -.768), (x + .013, .566, -.750), True)        # posts of the opening
    strip("amber", .607, .720, .487, .553, .003, 3); strip("fan", .372, .605, .490, .556, .016, 2)                                          # indicator, and the open duct beside it
    n = 14; c = P(.500, .531, .004); both(m, "black", [(c[0] + .024 * math.cos(math.tau * i / n), c[1] + .024 * math.sin(math.tau * i / n), c[2]) for i in range(n)], lambda p: (p[0], p[1], 1)); both(m, "metal", [(c[0] + .010 * math.cos(math.tau * i / 8), c[1] + .010 * math.sin(math.tau * i / 8), c[2] - .002) for i in range(8)], lambda p: (p[0], p[1], 1))
    for y in (.366, .398): strip("paint", 0, .444, y - .005, y + .005, .004, 4)                                                             # bars of the lower grille
    for x in (.0, .170, .340): z0, z1 = P(max(x, .001), .334, .004), P(max(x, .001), .414, .004); w = .005; f = [(x - w, .334, z0[2]), (x + w, .334, z0[2]), (x + w, .432 if x > .3 else .414, z1[2]), (x - w, .432 if x > .3 else .414, z1[2])]; both(m, "paint", f, lambda p: (p[0], p[1], 1), on("front")) if x else m.face("paint", f, (0, .4, 1))
    for k in range(4):                                                                                                                      # the lip with its lettering
        a, b = -.489 + .978 * k / 4, -.489 + .978 * (k + 1) / 4; z = lambda x: -.732 + .08 * x * x; f = [(a, .252, z(a)), (b, .252, z(b)), (b, .291, z(b) + .006), (a, .291, z(a) + .006)]
        m.face("paint", f, (0, .27, 0), uv=[spread(LIP, 1 - (p[0] + .489) / .978, v) for p, v in zip(f, (0, 0, 1, 1))]); m.face("white", [f[3], f[2], (b, .294, z(b) + .046), (a, .294, z(a) + .046)], (0, 0, -.6)); m.face("black", [f[0], f[1], (b, .240, z(b) + .030), (a, .240, z(a) + .030)], (0, .5, -.6))
    both(m, "white", [(.489, .252, -.713), (.489, .291, -.707), (.489, .294, -.667), (.489, .240, -.683)], lambda p: (0, .27, -.69))
    # black tray under the bumper, sloping back to the floor
    yf = .195
    for a, b in zip(low_f, low_f[1:]): t = lambda p: (p[0] * .93, .215, min(p[2] + .035, -.40)); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0] * .5, .30, 0)); both(m, "well", [t(a), t(b), (b[0] * .93, yf, -.38), (a[0] * .93, yf, -.38)], lambda p: (p[0], 1, p[2])); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0], .20, -2)); both(m, "well", [t(a), t(b), (b[0] * .93, yf, -.38), (a[0] * .93, yf, -.38)], lambda p: (p[0], -1, p[2]))

    B = K.REAR; R_ = lambda pts: [B.flat(*p) for p in pts]
    tow = R_(rounded([(-.02, .406), (.058, .404), (.052, .345), (-.02, .345)], .008))
    low_r, end_r = finish(B, [Region("well", tow, None, .03, "paint")], range(1, 9), .06, lambda p: (p[0] * .8, .45, p[2] - .35), on("rear"), lambda p: V((0, 0, -1)))
    for a, b in zip(low_r, low_r[1:]): t = lambda p: (p[0] * .97, .330, p[2] - .030); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0] * 1.5, .3, p[2] + .5)); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0] * .5, 1, p[2] - .5))
    P = lambda x, y: (lambda p: (math.copysign(p[0], x), p[1], p[2] + .012))(B.place(*B.flat(abs(x), y)))
    cut = [(-.724, .341), (-.560, .341), (-.558, .372), (-.580, .397), (-.690, .399), (-.722, .375)]; m.face("well", [P(*p) for p in cut], (-.64, .37, 2.5))   # cut-out for the other exhaust
    # from the bumpers' ends into the wheel arches
    for ends, z0 in ((end_f, 0), (end_r, 2.48)):
        for a, b in zip(ends, ends[1:]):
            for far in (-3, 1): both(m, "well", [a, b, (.42, b[1], b[2]), (.42, a[1], a[2])], lambda p, z0=z0, far=far: (.7, p[1], z0 + (z0 - p[2]) * far))

    # --- Tail: the sloping tailgate with its window, lamps wrapping round the corners ---
    rim_ = {tuple(p): (K.TAIL_S, p[1]) for p in corner}; flat_tail = lambda p: rim_.get(tuple(p)) or ((K.tail_s(abs(p[0])), p[1]) if p[0] > 1e-6 else (0.0, p[1])); T = lambda pts: [(K.tail_s(x) if x > 0 else -.02, y) for x, y in pts]; behind = lambda p: (p[0] * .6, p[1] - .06, 2.2)
    window = rounded([(-.02, 1.318), (.500, 1.303), (.528, 1.278), (.598, 1.028), (.552, .996), (-.02, 1.012)], [0, .02, .02, .05, .03, 0]); pane = rounded([(-.02, 1.300), (.478, 1.286), (.505, 1.262), (.570, 1.042), (.532, 1.014), (-.02, 1.028)], [0, .02, .02, .05, .03, 0])
    trim = [(.468, 1.250), (.480, 1.252), (.566, 1.062), (.554, 1.058)]
    lamp_ = T([(.587, .612), (.637, .874)]) + [(K.TAIL_S + .02, .874), (K.TAIL_S + .02, .612)]; case = T([(.581, .600), (.631, .882)]) + [(K.TAIL_S + .02, .882), (K.TAIL_S + .02, .600)]
    s0, s1 = K.tail_s(.587), K.TAIL_S; glow = lambda p, s: spread(TAILLAMP, clamp((flat_tail((abs(p[0]), p[1], 0))[0] - s0) / (s1 - s0)), clamp((p[1] - .612) / .262))
    gate = [(.575, 1.330), (.580, 1.260), (.640, 1.060), (.682, .940), (.668, .900), (.640, .884)]; plate = rounded([(-.02, .874), (.360, .872), (.364, .700), (-.02, .702)], [0, .008, .008, 0]); field = rounded([(-.02, .868), (.354, .866), (.358, .706), (-.02, .708)], [0, .006, .006, 0])
    knob = rounded([(-.02, .690), (.072, .690), (.072, .622), (-.02, .622)], [0, .006, .006, 0]); inside_ = rounded([(-.02, .680), (.058, .680), (.058, .640), (-.02, .640)], [0, .004, .004, 0])
    low = [K.tail(s, .600) for s in [K.TAIL_S * k / 12 for k in range(11, -1, -1)]]; mid_ = [(0.0, y, K.tail(0, y)[2]) for y in (.66, .72, .78, .84, .88, .905, .915, .925, .935, .945, .955, .965, .985, 1.02, 1.06, 1.12, 1.18, 1.24, 1.30)]
    made = panel(m, K.ROOF_REAR + tail_edge + corner + low + mid_, flat_tail, K.tail, [Region("seam", band(T(gate), .007)), Region("black", T(window)), Region("glass", T(pane)), Region("metal", T(trim)), Region("black", case), Region("taillens", lamp_, glow),
                 Region("seam", T(plate)), Region("paint", T(field), on("rear"), .014, "paint"), Region("black", T(knob)), Region("well", T(inside_), None, .014, "black")], [[(K.TAIL_S * k / 12, .935 + .02 * o) for k in range(13)] for o in (-1, 0, 1)] + [[(K.tail_s(x), y) for y in (.605, .65, .70, .75, .80, .85, .90)] for x in (.690, .728, .752)], .075, behind, on("rear"), sink=lambda p: V((0, 0, -1)))
    m.shell += [k for k in made if m.mats[k] in ("paint", "black", "seam", "metal") and middle(k).y > .88]
    z = K.tail(0, .963)[2]; n = 12; c = V((0, .963, z + .004)); up = V((0, .50, -.86)); oval = [(.026 * math.cos(math.tau * (i + .5) / n), .027 * math.sin(math.tau * (i + .5) / n)) for i in range(n)]
    m.face("paint", [tuple(c + V((x, 0, 0)) + up * y) for x, y in oval], (0, .8, 2), uv=[spread(BADGE, .5 + x / .052, .5 + y / .054) for x, y in oval])

    # --- Rear wing: a board that leans forward, its ends drawn to a point, on two brackets ---
    board = [(2.408, 1.358), (2.532, 1.450), (2.546, 1.447), (2.550, 1.436), (2.514, 1.306), (2.500, 1.304)]; X = lambda z, y: .525 + .029 * max(0, 1 - abs((y - 1.368) / .078))
    face_f = lambda s, t: (s, lerp(board[0], board[1], t)[1], lerp(board[0], board[1], t)[0]); face_r = lambda s, t: (s, lerp(board[4], board[3], t)[1], lerp(board[4], board[3], t)[0])
    for k in range(4):
        a, b = -.525 + 1.05 * k / 4, -.525 + 1.05 * (k + 1) / 4; u = lambda x: (x + .525) / 1.05
        m.face("paint", [face_f(a, 0), face_f(b, 0), face_f(b, 1), face_f(a, 1)], (0, 1.2, 3), uv=[spread(BOARD_FRONT, 1 - u(a), 0), spread(BOARD_FRONT, 1 - u(b), 0), spread(BOARD_FRONT, 1 - u(b), 1), spread(BOARD_FRONT, 1 - u(a), 1)])
        m.face("paint", [face_r(a, 0), face_r(b, 0), face_r(b, 1), face_r(a, 1)], (0, 1.4, 2.0), uv=[spread(BOARD_REAR, u(a), 0), spread(BOARD_REAR, u(b), 0), spread(BOARD_REAR, u(b), 1), spread(BOARD_REAR, u(a), 1)])
        for i, j in ((1, 2), (2, 3), (4, 5), (5, 0)): m.face("white", [(a, *board[i][::-1]), (b, *board[i][::-1]), (b, *board[j][::-1]), (a, *board[j][::-1])], (0, 1.38, 2.49))
    tip = (.556, 1.370, 2.500)
    for i in range(len(board)): j = (i + 1) % len(board); both(m, "white", [(.525, *board[i][::-1]), (.525, *board[j][::-1]), tip], lambda p: (0, 1.37, 2.49))
    for x0, x1 in ((.500, .536),):
        s = [(2.475, 1.300), (2.520, 1.372), (2.545, 1.372), (2.562, 1.318), (2.600, 1.236), (2.584, 1.212), (2.496, 1.264)]
        for x, o in ((x0, 9), (x1, -9)): both(m, "white", [(x + (.022 if y < 1.29 else 0), y, z) for z, y in s], lambda p, o=o: (o, 1.28, 2.55))
        for a, b in zip(s, s[1:] + s[:1]): f = lambda q, x: (x + (.022 if q[1] < 1.29 else 0), q[1], q[0]); both(m, "white", [f(a, x0), f(b, x0), f(b, x1), f(a, x1)], lambda p: (.53, 1.275, 2.55))

    # --- Roof: the flap over the air inlet, aerial ---
    flap = [(.885, 1.386), (.915, 1.399), (.980, 1.402), (1.10, 1.399), (1.235, 1.394)]; w = lambda z: .236 + .012 * (z < .90)
    for (za, ya), (zb, yb) in zip(flap, flap[1:]): both(m, "paint", [(0, ya + .004, za), (w(za), ya, za), (w(zb), yb, zb), (0, yb + .004, zb)], lambda p: (p[0], 1, p[2]), lambda p, s: spread(FLAP, clamp(.5 - p[0] / .496), .5)); both(m, "well", [(0, ya - .004, za), (w(za), ya - .008, za), (w(zb), yb - .008, zb), (0, yb - .004, zb)], lambda p: (p[0], 2, p[2])); both(m, "white", [(w(za), ya, za), (w(zb), yb, zb), (w(zb), yb - .008, zb), (w(za), ya - .008, za)], lambda p: (0, p[1], p[2]))
    both(m, "white", [(0, 1.390, .885), (.248, 1.386, .885), (.248, 1.378, .885), (0, 1.382, .885)], lambda p: (p[0], p[1], 2)); r = lambda x, z: (x, K.roof_y(x, z) - .002, z)
    both(m, "well", [r(0, 1.0), r(.215, 1.0), (.215, 1.393, 1.0), (0, 1.397, 1.0)], lambda p: (p[0], p[1], 2)); both(m, "black", [r(.215, 1.0), r(.222, 1.10), r(.226, 1.235), (.226, 1.393, 1.235), (.222, 1.392, 1.10), (.215, 1.393, 1.0)], lambda p: (0, p[1], p[2])); both(m, "white", [r(0, 1.235), r(.236, 1.235), (.236, 1.394, 1.235), (0, 1.398, 1.235)], lambda p: (p[0], p[1], 0))
    y = K.roof_y(0, 1.72); m.tube("metal", (0, y - .002, 1.72), (0, y + .016, 1.72), .018, .012, 8, cap="metal"); m.tube("metal", (0, y + .014, 1.72), (0, y + .030, 1.726), .008, .006, 6); m.tube("metal", (0, y + .03, 1.726), (0, y + .29, 1.90), .0035, .002, 5)

    # --- Mirrors: white pods in the corner of the front window, each on a black foot that grows out of the plate there ---
    root = [(.735, .910), (.722, .965), (.712, .985)]; off = lambda x, y, z: max(x, K.cabin_x(z, y) + .007); tail_ = [(off(0, .930, .728) - .010, .930), (off(0, 1.046, .728) - .010, 1.046), (.752, 1.044), (.790, .985), (.796, .930)]; nose_ = (off(0, .914, .540) + .004, .914, .540)
    c = [(x + .010, y, .728) for x, y in tail_]; pod = lambda p: (.73, .97, .68)
    for a, b in zip(c, c[1:] + c[:1]): both(m, "white", [a, b, nose_], pod, None)
    foot = lambda d, corners: [(K.cabin_x(z, y) + d if d < .01 else max(d, K.cabin_x(z, y) + .012), y, z) for z, y in corners]; near_, far_ = foot(.0004, ((.590, .914), (.727, .914), (.727, 1.030), (.668, 1.004))), foot(.752, ((.628, .936), (.7265, .936), (.7265, 1.008), (.674, .996)))
    for i in range(4): both(m, "black", [near_[i], near_[(i + 1) % 4], far_[(i + 1) % 4], far_[i]], lambda p: (.73, .97, .67))
    both(m, "black", far_, lambda p: (0, p[1], p[2]))
    both(m, "black", c, lambda p: (p[0], p[1], 0)); mx, my = sum(p[0] for p in c) / 5, sum(p[1] for p in c) / 5; both(m, "mirror", [(mx + (p[0] - mx) * .84, my + (p[1] - my) * .84, .7295) for p in c], lambda p: (p[0], p[1], 0))

    # --- Sill skirts ---
    for za, zb, fa, fb in ((.354, .50, 1, 1), (.50, 1.3, 1, 1), (1.3, 2.128, 1, 1)):
        prof = lambda z: [(S.at(max(z, .43), .322)[0] - .003, .3225, z), (.800, .313, z), (.803, .300, z), (.775, .216, z), (.700, .193, z)]
        A, B_ = prof(za), prof(zb)
        for i in range(4): both(m, "paint", [A[i], A[i + 1], B_[i + 1], B_[i]], lambda p: (.72, .27, p[2]), flank)
    for z, o in ((.354, 1), (2.128, -1)): both(m, "paint", prof(z), lambda p, o=o: (p[0], p[1], p[2] + o), flank)

    # --- Wheel wells and floor ---
    for rows_, z0 in ((arch_f, 0), (arch_r, 2.48)):
        lipin = [(p[0] - .020, p[1], p[2]) for p in rows_]
        for a, b, c, d in zip(rows_, rows_[1:], lipin, lipin[1:]):
            both(m, "paint", [a, b, d, c], lambda p, z0=z0: (p[0], 2 * p[1] - .345, 2 * p[2] - z0), flank); both(m, "well", [c, d, (.42, d[1], d[2]), (.42, c[1], c[2])], lambda p, z0=z0: (p[0], 2 * p[1] - .345, 2 * p[2] - z0))
        z1, z2 = sorted((lipin[0][2], lipin[-1][2])); lo, hi = (-.39, .354) if z0 == 0 else (2.128, 2.84)
        both(m, "well", [(.42, yf, lo), *sorted(((.42, p[1], p[2]) for p in lipin), key=lambda p: p[2]), (.42, yf, hi)] if z0 == 0 else [(.42, yf, lo), *sorted(((.42, p[1], p[2]) for p in lipin), key=lambda p: p[2]), (.42, yf, hi)], lambda p: (0, .4, p[2]))
    for x, a, b in ((.80, -.40, -.385), (.42, -.385, .354), (.765, .354, 2.128), (.42, 2.128, 2.98)): both(m, "well", [(0, yf, a), (x, yf, a), (x, yf, b), (0, yf, b)], lambda p: (0, 1, p[2]))
    for z, o in ((.362, -1), (2.120, 1)): both(m, "well", [(.42, yf, z), (.770, yf, z), (.785, .335, z), (.42, .335, z)], lambda p, o=o: (.6, .2, p[2] - o))
    both(m, "well", [(0, .330, 2.98), (.80, .330, 2.98), (.76, .330, 3.05), (.60, .330, 3.075), (0, .330, 3.10)], lambda p: (p[0], 1, p[2])); both(m, "well", [(0, yf, 2.98), (.42, yf, 2.98), (.42, .330, 2.98), (0, .330, 2.98)], lambda p: (p[0], .25, 2.5))
    both(m, "well", [(.42, .330, 2.80), (.80, .330, 2.80), (.80, .330, 2.98), (.42, .330, 2.98)], lambda p: (p[0], 1, p[2])); both(m, "well", [(.42, yf, 2.80), (.42, yf, 2.98), (.42, .330, 2.98), (.42, .330, 2.80)], lambda p: (0, .3, p[2]))

    # --- Exhaust, mud flaps, wipers ---
    m.tube("metal", (.400, .262, 2.80), (.400, .258, 3.130), .040, .040, 12); m.mouth("metal", (.400, .262, 2.80), (.400, .258, 3.130), .036, .040, 12)
    m.mudflap((.630, .380, .392), (.850, .380, .392), (.872, .110, .430), (.625, .110, .430), free=.225); m.mudflap((.600, .400, 2.875), (.835, .400, 2.875), (.868, .115, 2.950), (.595, .115, 2.950), free=.335)
    def screen(x, y):
        """The spot on the windscreen at this width and height, a finger's breadth in front of it."""
        t = clamp((y - .950) / .386); r = K.screen(t); k = min(abs(x), r[-1][0]); a, b = next((a, b) for a, b in zip(r, r[1:]) if k <= b[0] + 1e-9); f = (k - a[0]) / (b[0] - a[0]); return (x, y, a[2] + (b[2] - a[2]) * f - .036)
    for x, d, h in ((.10, .50, .035), (-.42, .50, .035)):
        w = [screen(x, .972), screen(x, .958), screen(x + d, .985 + h * .4), screen(x + d, .998 + h * .4)]; m.face("black", [w[0], w[1], w[2]], (0, .5, 1), both=True); m.face("black", [w[0], w[2], w[3]], (0, .5, 1), both=True)
    print("WELDED", weld(m), "corners")
    for p in m.verts: p.y -= K.DROP
    return m


def wheel():
    """White multi-spoke Speedline. Radius 1 and width 1; the game scales it to the fitted tyre. Outer face at +x."""
    m = Mesh(); N = 24; R = .75
    ring = lambda x, r, n=N, o=0.0: [(x, r * math.cos(math.tau * (i + o) / n), r * math.sin(math.tau * (i + o) / n)) for i in range(n)]
    rows = [ring(x, r) for x, r in [(-.5, R), (-.5, .94), (-.38, 1.0), (.38, 1.0), (.5, .94), (.5, R)]]
    for a, b in zip(rows, rows[1:]):
        for i in range(N): j = (i + 1) % N; m.face("tyre", [a[i], a[j], b[j], b[i]], (0, 0, 0))
    lip, bed, well = ring(.5, R), ring(.40, R - .035), ring(.05, R - .04)
    toward = lambda p: tuple(sum(q[k] for q in p) / 4 - (.2 if k == 0 else 0) for k in range(3))
    for i in range(N): j = (i + 1) % N; p = [lip[i], lip[j], bed[j], bed[i]]; c = [sum(q[k] for q in p) / 4 for k in range(3)]; m.face("rim", p, (c[0] - .2, c[1] * 2, c[2] * 2))
    for i in range(N): j = (i + 1) % N; m.face("well", [bed[i], bed[j], well[j], well[i]], (.3, bed[i][1] * 3, bed[i][2] * 3))
    m.face("well", well, (-1, 0, 0)); m.face("well", ring(-.5, R), (1, 0, 0))
    # A plain disc in the middle, a ring of long slots, a band, and a ring of short slots inside the rim
    at = lambda x, r, a: (x, r * math.cos(a), r * math.sin(a)); K_ = 20; hub = ring(.40, .115)
    def band_(r0, r1, x0, x1, n): A, B = ring(x0, r0, n), ring(x1, r1, n); [m.face("rim", [A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]], toward([A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]])) for i in range(n)]
    band_(.115, .33 * R / .75, .40, .385, K_); band_(.580 * R / .75, .630 * R / .75, .43, .43, K_); band_(.690 * R / .75, R - .034, .42, .40, K_)
    for i in range(K_):
        a = math.tau * (i + .5) / K_
        for r0, r1, x0, x1, w0, w1 in ((.33, .58, .385, .43, .34, .24), (.63, .69, .43, .42, .26, .26)):
            r0, r1 = r0 * R / .75, r1 * R / .75; w0, w1 = math.tau / K_ * w0, math.tau / K_ * w1; p = [at(x0, r0, a - w0), at(x0, r0, a + w0), at(x1, r1, a + w1), at(x1, r1, a - w1)]; m.face("rim", p, toward(p))
    m.face("rim", hub, (-1, 0, 0)); m.face("metal", ring(.412, .070, 8), (-1, 0, 0))
    for k in range(5): a = math.tau * k / 5; m.disc("well", at(.402, .165, a), .030, (1, 0, 0), 7); m.disc("metal", at(.406, .165, a), .018, (1, 0, 0), 6)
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
