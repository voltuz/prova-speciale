"""Builds the Stratos HF Group 4 (works car, 1977), the cover of its lamps and its wheels. Run with Blender:
     blender -b --factory-startup -P tools/build_stratos.py -- [preview_folder]
Coordinates are the game's: x right, y up, z backwards, in metres, with the front axle at z = 0 and the ground at y = 0.
The surfaces are in stratos_shape.py. The outlines cut out of them here were traced on the photos in reference/stratos/photos through the
same cameras; tools/match_photos.py lays the finished car over the photos to check it.
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
from carkit import find_flicker, find_holes, preview, report, report_flicker
from patchkit import Region, band, both, dense, panel, rounded, weld
import stratos_shape as K
from shapekit import clamp, lerp, smooth

PX, SIZE = 300, 2048            # livery texture: pixels per metre, and its side length. tools/paint_livery.py uses the same layout.
X0, TOPY, W = .95, 1.20, 1200   # metres in front of the axle, highest point, length of the car in pixels

def livery_uv(panel, p):
    """Where a point on the car lands on the livery texture. Panels: left, right, top, front, rear."""
    along = (p[2] + X0) * PX; x, y = p[0], p[1]
    u, v = {"left": (along, (TOPY - y) * PX), "right": (W - along, 370 + (TOPY - y) * PX), "top": (along, 740 + (x + .93) * PX),
            "front": ((.93 - x) * PX, 1304 + (.50 - y) * PX), "rear": (580 + (x + .93) * PX, 1304 + (.95 - y) * PX)}[panel]
    if panel == "front": v = min(max(v, 1306), 1450)
    return u / SIZE, 1 - v / SIZE
def flank(p, s): return livery_uv("right" if s > 0 else "left", p)
def on(name): return lambda p, s: livery_uv(name, p)
def paint_uv(n, mid, p):        # for loose parts: the panel that faces the same way
    if abs(n.x) > .6: return livery_uv("right" if n.x > 0 else "left", p)
    return livery_uv("top" if abs(n.y) > .6 else "front" if n.z < 0 else "rear", p)

def cell(x, y, w, h):
    """Corners of a lettering cell on the texture, in pixels: bottom left, bottom right, top right, top left."""
    q = lambda a, b: (a / SIZE, 1 - b / SIZE); return [q(x, y + h), q(x + w, y + h), q(x + w, y), q(x, y)]
COVER, HEAD, SPOT, TAILLAMP, REVERSE = cell(1352, 0, 680, 224), cell(1352, 240, 192, 192), cell(1560, 240, 192, 192), cell(1768, 240, 160, 160), cell(1352, 448, 128, 72)
HOOP = cell(1500, 448, 520, 40)
def spread(c, u, v): return c[0][0] + (c[1][0] - c[0][0]) * u, c[0][1] + (c[3][1] - c[0][1]) * v

LAMPS, LR, LY = (.106, .322), .092, .556                                          # the four lamps on the nose: distance from the middle, radius, height
def pod_top(x):                                                                    # upper edge of the pod: an arch over each lamp
    return max([.598] + [LY + math.sqrt(max(0, .108 ** 2 - (abs(x) - c) ** 2)) for c in LAMPS])
def pod_front(x): return -.800 + .20 * x * x


def body():
    m = Mesh(paint_uv); m.shell = []        # numbers of the panels round the cabin
    S = K.SIDE; flat_side = lambda p: S.flat(p[2], p[1]); from_side = S.place; q = lambda loop: [S.flat(*p) for p in loop]
    core = lambda p: (p[0] * .5, .45, min(max(p[2], -.1), 2.4)); inward = lambda p: V((-1, 0, 0)); high = lambda p: (p[0], 0, p[2]); flat_top = lambda p: (p[0], p[2])
    middle = lambda k: sum((m.verts[i] for i in m.faces[k]), V((0, 0, 0))) / len(m.faces[k])

    # --- Lines that two panels share ---
    pillar = [K.drip(z) for z, _ in K.PILLAR]; rail = [K.drip(z) for z, _ in K.RAIL]; buttress = [K.drip(z) for z, _ in K.BUTTRESS]
    crown = [S.row(0, z) for z in (-.743, -.69, -.62, -.55, -.47, -.38, -.30, -.22, -.14, -.06, .02, .10, .18, .26, .34, .42, .50, .60)] + [pillar[0]]
    belt = [pillar[0]] + [S.row(0, z) for z in (.80, .92, 1.05, 1.20, 1.35, 1.50, 1.62, 1.72, 1.82, 1.92, 2.02, 2.12, 2.20)]
    deckline = [S.row(0, z) for z in (2.20, 2.30, 2.40, 2.50, 2.60, 2.70, 2.78)]
    snout = [S.row(k, -.743) for k in (1, 2, 3, 4, 5)] + [S.at(-.743, .287)]
    fin = [S.at(z, y) for z, y in ((2.760, .752), (2.728, .728), (2.690, .698), (2.655, .672), (2.622, .646), (2.596, .626))]      # where the wrap-round of the spoiler leaves the flank
    under = [S.at(z, .614) for z in (2.65, 2.70, 2.76)]; corner = [S.at(z, y) for z, y in K.CORNER]
    arch = lambda pts: [S.at(z, y) for z, y in pts]; arch_f, arch_r = arch(K.FRONT_ARCH), arch(K.REAR_ARCH)
    sill = [S.at(z, y) for z, y in ((1.79, .253), (1.70, .254), (1.60, .256), (1.45, .256), (1.30, .257), (1.15, .258), (1.0, .2585), (.85, .259), (.70, .260), (.55, .260), (.44, .260))]
    chin = [S.at(z, .287) for z in (-.35, -.42, -.50, -.58, -.66)]

    # --- Flanks: one panel from the nose to the tail, with door, handle, straps and vents cut in ---
    door = [(.694, .800), (.60, .778), (.51, .757), (.438, .733), (.396, .690), (.368, .624), (.355, .538), (.357, .490), (.372, .430), (.406, .354), (.437, .306), (.70, .300), (.95, .296), (1.243, .293), (1.28, .345), (1.337, .417), (1.386, .485), (1.436, .564), (1.478, .674), (1.505, .775), (1.520, .840)]
    cover_ = [(1.697, .858), (1.724, .763), (1.762, .688), (1.797, .631), (1.844, .537), (1.907, .456)]
    grip = rounded([(1.331, .757), (1.461, .760), (1.463, .696), (1.334, .690)], .012); paddle = rounded([(1.392, .750), (1.446, .751), (1.447, .704), (1.394, .702)], .006)
    side_lamp = [(-.382 + .050 * math.cos(math.tau * k / 14) * (1 if math.cos(math.tau * k / 14) > 0 else 1), .486 + .0125 * math.sin(math.tau * k / 14)) for k in range(14)]
    side_rim = [(-.382 + .057 * math.cos(math.tau * k / 14), .485 + .018 * math.sin(math.tau * k / 14)) for k in range(14)]
    crease = [(S.z[0] + .02 + k * .085, S.h[4]) for k in range(42)]
    lines = [[(S.z[0] + .02 + k * .085, h) for k in range(42)] for h in S.h[1:-1]] + [[(z, S.h[4] + s * .010) for z in (.45, .7, 1.0, 1.3, 1.6)] for s in (-1, 1)] + S.edges()
    outline = crown + belt[1:] + deckline[1:] + fin + under + corner + arch_r + sill + arch_f + chin + snout[::-1]
    made = panel(m, outline, flat_side, from_side, [Region("well", band(q(dense(door, .08)), .008)), Region("well", band(q(cover_), .010)), Region("black", q(grip)), Region("metal", q(paddle), None, .010, "black"), Region("black", q(side_rim)), Region("amber", q(side_lamp))],
                 lines, .080, core, flank, sink=inward)
    m.shell += [k for k in made if .30 < middle(k).z < 1.70 and middle(k).y > .27 or 0 < middle(k).z <= .30 and middle(k).y > .62]
    for pts, o in (([(1.838, .676), (1.812, .700), (1.688, .631), (1.702, .612)], .016), ([(.352, .556), (.318, .562), (.314, .480), (.336, .425), (.352, .462)], .014)):     # rubber straps
        c = [S.at(z, y) for z, y in pts]; out = [(p[0] + o, p[1], p[2]) for p in c]; mid_ = tuple(sum(p[k] for p in c) / len(c) for k in range(3)); both(m, "black", out, lambda p: (0, p[1], p[2]))
        for a, b, d, e in zip(c, c[1:] + c[:1], out, out[1:] + out[:1]): both(m, "black", [a, b, e, d], lambda p: mid_)

    # --- Cabin sides: window framed in black rubber, then the buttress running down to the deck ---
    cab = lambda p: (p[2], p[1]); from_cab = lambda z, y: (K.cabin_x(z, y), y, z); cab_core = lambda p: (0, p[1] - .10, min(max(p[2], .9), 2.0))
    frame = [(.715, .800), (.790, .872), (.914, .987), (.978, 1.046), (1.012, 1.076), (1.050, 1.081), (1.30, 1.072), (1.525, 1.058), (1.562, 1.050), (1.578, 1.030), (1.568, 1.004), (1.530, .982), (1.472, .930), (1.394, .884), (1.293, .846), (1.10, .826), (.906, .816)]
    glass = rounded([(.752, .823), (.851, .882), (.991, .990), (1.060, 1.050), (1.120, 1.059), (1.300, 1.050), (1.505, 1.040), (1.525, 1.022), (1.503, .996), (1.454, .950), (1.376, .906), (1.290, .872), (1.004, .834)], [.008, 0, 0, .02, 0, 0, .01, .005, 0, 0, 0, 0, 0])
    vent = rounded([(1.958, .912), (1.812, .982), (1.792, .990), (1.826, .912), (1.905, .904)], [.006, 0, .006, .012, .02])
    seam_ = [(1.697, .855), (1.678, .932), (1.665, 1.0), (1.660, 1.060)]
    edge_line = [(x, y, z) for x, y, z in buttress]
    made = panel(m, belt[::-1] + pillar[1:] + rail + edge_line[:-1] + [(.604, .884, 2.19)], cab, from_cab, [Region("black", frame), Region("glass", glass), Region("well", band(seam_, .010)), Region("well", vent, None, .030, "paint")], (), .075, cab_core, flank, sink=inward)
    m.shell += [k for k in made if middle(k).z < 1.68 and m.mats[k] in ("paint", "black", "well")]
    edge = [K.screen(t)[-1] for t in (0, .2, .4, .6, .8, 1)]
    for a, b, c, d in zip(edge, edge[1:], pillar, pillar[1:]): m.shell += both(m, "paint", [a, b, d, c], lambda p: (0, .8, p[2] + .4), flank)      # narrow strip between screen and door
    both(m, "paint", [edge[0], pillar[0], S.row(0, .60)], lambda p: (0, .5, .8), on("top"))

    # --- Windscreen, wrapped round, and roof ---
    ts = [0, .035, .167, .333, .5, .667, .833, .965, 1]; rows = [K.screen(t) for t in ts]
    for (t0, a), (t1, b) in zip(zip(ts, rows), list(zip(ts, rows))[1:]):
        for i in range(len(a) - 1):
            u, v = lerp(a[i], a[i + 1], .80), lerp(b[i], b[i + 1], .80); last = i == len(a) - 2; dark = "black" if t1 < .05 or t0 > .95 else "glass"
            for mat, f in ((dark, [a[i], u, v, b[i]] if last else [a[i], a[i + 1], b[i + 1], b[i]]), ("black", [u, a[i + 1], b[i + 1], v] if last else None)):
                if f: k = both(m, mat, f, lambda p: (0, .6, 1.3)); m.shell += k if mat == "black" else []
    back_ = [(0, 1.108, 1.66), (.18, 1.105, 1.66), (.36, 1.091, 1.66), (.48, 1.073, 1.66), rail[-1]]
    m.shell += panel(m, K.SCREEN_TOP + [pillar[-1]] + rail + back_[-2::-1], flat_top, lambda x, z: (x, K.roof_y(x, z), z), (), (), .09, high, on("top"))

    # --- Bonnet with its louvres ---
    lead = [(x, .411, K.LEAD(x)) for x in (0, .12, .24, .36, .47, .57, .65)]; hood = lambda x, z: (x, K.bonnet_y(x, z), z)
    cowl = [K.SCREEN_BASE[k] for k in range(len(K.SCREEN_BASE) - 1, -1, -1)]; gap = [(-.02, .100)] + [(x, z - .014) for x, _, z in K.SCREEN_BASE] + [(.62, .66), (.60, .80), (-.02, .80)]
    lid = [(.402, .262), (.410, .10), (.418, -.10), (.426, -.35), (.432, -.60)]
    slot = rounded([(.452, -.655), (.470, -.690), (.640, -.660), (.664, -.625), (.660, -.440), (.462, -.440)], .012)                          # the wells the headlamps rise from
    panel(m, lead + snout[3::-1] + crown + [edge[0]] + cowl[1:], flat_top, hood, [Region("black", gap), Region("seam", band(lid, .007)), Region("black", slot, None, .050, "black")], [[(x, z + .012) for x, _, z in lead], [(x, z + .035) for x, _, z in lead]], .080, high, on("top"), sink=lambda p: V((0, -1, 0)))
    for row in range(12):
        z = -.150 - row * .0385
        for x0, x1 in ((.018, .200), (.216, .398)):
            g = lambda x, z, o=0.0: (x, K.bonnet_y(x, z) + o, z); w = .006; a, b, c, d = g(x0, z - .012, .001), g(x1, z - .012, .001), g(x1 - w, z + .012, .011), g(x0 + w, z + .012, .011); e, f = g(x1, z + .014, .001), g(x0, z + .014, .001)
            both(m, "paint", [a, b, c, d], lambda p: (p[0], 0, p[2]), on("top")); both(m, "well", [d, c, e, f], lambda p: (p[0], p[1] - .1, p[2] - .3)); both(m, "paint", [b, e, c], lambda p: (p[0] - .1, p[1] - .05, p[2]), on("top")); both(m, "paint", [a, f, d], lambda p: (p[0] + .1, p[1] - .05, p[2]), on("top"))

    # --- Nose: the band under the edge with its ducts, grille, chin ---
    N = lambda x, y: (x, y, K.nose_z(x, y)); flat_nose = lambda p: (p[0], p[1]); ahead = lambda p: (p[0] * .8, p[1] + .05, p[2] + 1)
    low = [N(x, .287) for x in (.367, .44, .52, .56)] + [snout[5]]; duct = rounded([(.392, .398), (.690, .398), (.694, .345), (.662, .305), (.560, .294), (.396, .292)], [.004, .012, .02, .03, 0, .01])
    panel(m, lead[3:][:1] and [N(.367, .411)] + lead[4:] + snout[3:5] + [snout[5]] + low[-2::-1] + [N(.367, .33), N(.367, .37)], flat_nose, N, [Region("black", band(duct + duct[:1], .004)), Region("paint", duct, on("front"), .022, "paint"), Region("well", [(.505 + .040 * math.cos(math.tau * i / 14), .350 + .040 * math.sin(math.tau * i / 14)) for i in range(14)], None, .022, "paint")], (), .06, ahead, on("front"), sink=lambda p: V((0, 0, 1)))
    c = N(.654, .350); m.tube("metal", (c[0] - .003, c[1], c[2] + .020), (c[0] - .003, c[1], c[2] + .004), .031, .030, 14, True); both(m, "lens", [(c[0] - .003 + .028 * math.cos(math.tau * i / 14), c[1] + .028 * math.sin(math.tau * i / 14), c[2] + .005) for i in range(14)], lambda p: (p[0], p[1], 1), lambda p, s: spread(SPOT, .5 + (abs(p[0]) - c[0] + .003) / .056, .5 + (p[1] - c[1]) / .056))
    # grille: a dark box behind the edge of the nose
    top_ = [N(x, .411) for x in (0, .12, .24, .367)]; bot = [(0, .235, -.716), (.12, .235, -.712), (.24, .235, -.700), (.330, .237, -.682), (.367, .262, -.690)]
    deep = lambda p, z=-.60: (p[0], p[1], z)
    both(m, "well", [deep(p) for p in (top_[0], top_[-1], (.367, .262, 0), (.330, .237, 0), (0, .235, 0))], lambda p: (p[0], p[1], 2))
    for a, b in zip(top_ , top_[1:]): both(m, "well", [a, b, deep(b), deep(a)], lambda p: (p[0], 2, p[2]))
    side_ = [N(.367, .411), N(.367, .37), N(.367, .33), N(.367, .287), bot[-1]]
    for a, b in zip(side_ + bot[::-1][1:], (side_ + bot[::-1][1:])[1:]): both(m, "paint" if a[1] > .3 and False else "well", [a, b, deep(b), deep(a)], lambda p: (p[0] * 3, .1 if p[1] < .28 else p[1], p[2]))
    # chin: from the lower edge of the green band back to the floor, white
    upper = bot[:4] + [bot[4], low[0], low[1], low[2], low[3], snout[5]] + chin[::-1] + [arch_f[-1]]
    lowz = smooth([(0, -.582), (.294, -.575), (.44, -.555), (.545, -.516), (.620, -.460), (.655, -.390), (.70, -.300), (.745, -.268)]); lx = [0, .11, .22, .30, .345, .39, .44, .49, .53, .565, .590, .612, .632, .655, .690, .742]
    lower = [(x, .192 + .045 * clamp((x - .655) / .087), lowz(x)) for x in lx]
    for a, b, c, d in zip(upper, upper[1:], lower, lower[1:]):
        mid_a, mid_b = (lerp(u, v, .5) for u, v in ((a, c), (b, d))); bulge = lambda p: (p[0], p[1] - .006, p[2] - .012)
        for f in ([a, b, bulge(mid_b), bulge(mid_a)], [bulge(mid_a), bulge(mid_b), d, c]): both(m, "paint", f, lambda p: (p[0] * .5, .45, p[2] + .5), on("front"))
    both(m, "paint", [arch_f[-1], lower[-1], S.at(-.297, .270)] if False else [arch_f[-1], lower[-1], lower[-2]], lambda p: (p[0] * .5, .45, -.6), on("front")) if False else None

    # --- Lamp pod: an arched hood over each lamp, black ---
    xs = sorted({round(c + .108 * math.sin(math.pi * k / 10), 4) for c in LAMPS for k in range(-5, 6)} | {0, .214, .440}); xs = [x for x in xs if x >= 0]; zb = lambda x: -.560 - .02 * (x / .44)
    def shell(x, t): z = pod_front(x) + (zb(x) - pod_front(x)) * t; y0, y1 = pod_top(x), K.bonnet_y(x, zb(x)) - .002; return (x, max(y0 + (y1 - y0) * t ** 1.35, K.bonnet_y(x, z) - .003), z)
    for a, b in zip(xs, xs[1:]):
        for t0, t1 in ((0, .25), (.25, .5), (.5, .75), (.75, 1)): both(m, "black", [shell(a, t0), shell(b, t0), shell(b, t1), shell(a, t1)], lambda p: (p[0], .3, p[2]))
        f = lambda x: (x, max(.400, K.bonnet_y(x, pod_front(x) + .02) - .005), pod_front(x) + .020); both(m, "black", [(a, pod_top(a), pod_front(a)), (b, pod_top(b), pod_front(b)), (b, pod_top(b) - .010, pod_front(b) + .020), (a, pod_top(a) - .010, pod_front(a) + .020)], lambda p: (p[0], 2, p[2])); both(m, "black", [(a, pod_top(a) - .010, pod_front(a) + .020), (b, pod_top(b) - .010, pod_front(b) + .020), f(b), f(a)], lambda p: (p[0], p[1], 1))
    e = .440; prof = [shell(e, t) for t in (0, .25, .5, .75, 1)]; feet = [(e, K.bonnet_y(e, p[2]) - .012, p[2]) for p in prof]
    for a, b, c, d in zip(prof, prof[1:], feet, feet[1:]): both(m, "black", [a, b, d, c], lambda p: (0, p[1], p[2]))
    def round_lamp(cx, cy, z, r, rect, ring="metal", n=20):
        rr = lambda r, o: [(cx + r * math.cos(math.tau * (i + .5) / n), cy + r * math.sin(math.tau * (i + .5) / n), z + o) for i in range(n)]; a, b, c = rr(r + .004, .035), rr(r + .005, .002), rr(r - .003, -.004)
        for A, B, mat in ((a, b, "black"), (b, c, ring)):
            for i in range(n): j = (i + 1) % n; both(m, mat, [A[i], A[j], B[j], B[i]], (lambda p: (cx, cy, z + .02)) if mat == "black" else (lambda p: (p[0], p[1], 1)))
        both(m, "lens", c, lambda p: (p[0], p[1], 1), lambda p, s: spread(rect, .5 - (p[0] - s * cx) / r / 2 * s, .5 + (p[1] - cy) / r / 2))
    for c in LAMPS: round_lamp(c, LY, pod_front(c) - .004, LR - .004, SPOT)

    # --- Headlamps, raised out of the wings: a frame round the lamp and a wedge behind it ---
    ring = rounded([(.646, .690), (.560, .713), (.500, .708), (.470, .684), (.458, .610), (.450, .500), (.486, .468), (.612, .466), (.656, .494), (.664, .600), (.662, .664)], .010); zf = lambda y: -.640 - (.59 - y) * .10; hinge = lambda x: (x, K.bonnet_y(x, -.425) - .004, -.425); hc = (.557, .588)
    from mathutils.geometry import tessellate_polygon
    n = 22; hole = [(hc[0] + .0905 * math.cos(math.tau * i / n), hc[1] + .0905 * math.sin(math.tau * i / n)) for i in range(n)]
    panel(m, [(x, y, zf(y)) for x, y in ring], lambda p: (p[0], p[1]), lambda x, y: (x, y, zf(y)), [Region("well", hole, None, .012, "black")], (), .05, lambda p: (p[0], p[1], 1), sink=lambda p: V((0, 0, 1)), mat="black")
    rim_ = [(x, y, zf(y)) for x, y in ring]
    for a, b in zip(rim_, rim_[1:] + rim_[:1]):
        tail_ = lambda p: (hinge(p[0]) if p[1] > .60 else (p[0], K.bonnet_y(p[0], -.46) - .05, -.46)); f = [a, b, tail_(b), tail_(a)]; both(m, "black", f[:3], lambda p: (.557, .52, -.52)); both(m, "black", [f[0], f[2], f[3]], lambda p: (.557, .52, -.52))
    round_lamp(*hc, zf(hc[1]) - .002, .086, HEAD)

    # --- Roof hoop on its two posts ---
    H = [(.700, .888, 1.700, 1.832), (.672, .945, 1.676, 1.822), (.632, 1.012, 1.660, 1.808), (.580, 1.084, 1.656, 1.796), (.540, 1.128, 1.660, 1.788), (.500, 1.147, 1.664, 1.782), (.400, 1.160, 1.667, 1.776), (.200, 1.170, 1.669, 1.772), (0, 1.173, 1.670, 1.770)]; s_ = [0.0]
    for a, b in zip(H, H[1:]): s_.append(s_[-1] + math.dist(a[:2], b[:2]))
    stripe = lambda k: (lambda p, s: spread(HOOP, clamp(.5 + s * .5 * (1 - s_[k if abs(abs(p[0]) - H[k][0]) < .02 else k + 1] / s_[-1])), .5))
    for k, (a, b) in enumerate(zip(H, H[1:])):
        o = lambda h, d: (h[0] - (.020 if h[0] > .55 else .012 if h[0] > .49 else 0) * d, h[1] - (.008 if h[0] > .55 else .022) * d)
        A = [(*o(a, 0), a[2]), (*o(a, 0), a[3]), (*o(a, 1), a[3] - .004), (*o(a, 1), a[2] + .004)]; B = [(*o(b, 0), b[2]), (*o(b, 0), b[3]), (*o(b, 1), b[3] - .004), (*o(b, 1), b[2] + .004)]; c = lambda p: ((a[0] + b[0]) / 2 - .010, (a[1] + b[1]) / 2 - .010, (a[2] + a[3]) / 2)
        for i in range(4): j = (i + 1) % 4; both(m, "paint", [A[i], B[i], B[j], A[j]], c, stripe(k))
    both(m, "belt", [(.462, 1.070, 1.700), (.484, 1.066, 1.700), (.478, 1.136, 1.700), (.458, 1.140, 1.700)], lambda p: (p[0], p[1], 2)); both(m, "belt", [(.462, 1.050, 1.745), (.484, 1.046, 1.745), (.478, 1.136, 1.745), (.458, 1.140, 1.745)], lambda p: (p[0], p[1], 0))
    for x, o in ((.460, 2), (.481, -2)): both(m, "belt", [(x, 1.055, 1.700), (x, 1.045, 1.745), (x - .003, 1.137, 1.745), (x - .003, 1.137, 1.700)], lambda p, o=o: (p[0] + o, p[1], p[2]))

    # --- Engine cover: a dark hole with five slats, and the inner sides of the buttresses ---
    inn = [rail[-1]] + buttress; floor_ = [(.44, .97, 1.66), (.46, .94, 1.79), (.49, .905, 1.92), (.53, .875, 2.06), (.58, .862, 2.19)]
    for a, b, c, d in zip(inn, inn[1:], floor_, floor_[1:]): both(m, "paint", [a, b, d, c], lambda p: (p[0] + 1, .6, p[2]), on("top"))
    for a, b in zip(floor_, floor_[1:]): both(m, "well", [(0, a[1] - .02, a[2]), a, b, (0, b[1] - .02, b[2])], lambda p: (p[0], 0, p[2]))
    both(m, "well", [back_[0], back_[1], back_[2], back_[3], back_[4], floor_[0], (0, .95, 1.66)], lambda p: (p[0], p[1], 0))
    ends = [(1.66, 1.082, 1.108), (1.850, 1.080, 1.095), (1.972, 1.036, 1.051), (2.098, .988, 1.004), (2.232, .941, .957)]; half = smooth([(1.66, .465), (1.85, .474), (1.972, .490), (2.098, .506), (2.232, .530)])      # (z, height at the ends, height in the middle)
    for k in range(4):
        (za, ea, ca), (zb_, eb, cb) = ends[k], ends[k + 1]; t = .025 if k < 3 else .031; drop = .0 if k == 0 else .044; xs_ = (0, .16, .29, .40, 1)
        P = lambda i, z, e, c, d: (lambda x: (x, e + (c - e) * (1 - (x / half(z)) ** 2) - d, z))(half(z) if xs_[i] == 1 else xs_[i])
        for i in range(4):
            a, b, c, d = P(i, za + (.0 if k == 0 else .012), ea, ca, drop), P(i + 1, za + (.0 if k == 0 else .012), ea, ca, drop), P(i + 1, zb_, eb, cb, 0), P(i, zb_, eb, cb, 0); e, f = P(i, zb_ + .004, eb, cb, t), P(i + 1, zb_ + .004, eb, cb, t)
            both(m, "paint", [a, b, c, d], lambda p: (p[0], 0, p[2]), on("top")); both(m, "paint", [d, c, f, e], lambda p: (p[0], p[1], 0), on("top"))
            g0, h0 = (a[0], a[1] - .012, a[2]), (b[0], b[1] - .012, b[2]); both(m, "black", [g0, h0, f, e], lambda p: (p[0], 3, p[2]))
        a, c = P(4, za + (.0 if k == 0 else .012), ea, ca, drop), P(4, zb_, eb, cb, 0); both(m, "paint", [a, c, (c[0], c[1] - t, c[2] + .004), (a[0], a[1] - .012, a[2])], lambda p: (0, p[1], p[2]), on("top"))
        rest = lambda z: K.drip(min(z, 2.19))[:2] + (z,)                                     # shoulder from the end of the slat down to the buttress
        both(m, "paint", [a, c, rest(zb_), rest(za)], lambda p: (p[0] - .2, p[1] - .5, p[2]), on("top"))
        if k < 3: nxt = (half(zb_ + .012), eb - .044, zb_ + .012); both(m, "paint", [c, nxt, rest(zb_)], lambda p: (p[0], p[1], 0), on("top"))
        else: both(m, "paint", [c, (c[0], .872, zb_ + .01), rest(zb_)], lambda p: (p[0], p[1], 0), on("top"))
    for x in (.285,): both(m, "belt", [(x - .008, 1.05, 1.80), (x + .008, 1.05, 1.80), (x + .008, .88, 2.22), (x - .008, .88, 2.22)], lambda p: (p[0], 0, 1.6))

    # --- Deck, and the spoiler that wraps round the corners ---
    lip = [(0, .884, 2.886), (.22, .882, 2.886), (.44, .876, 2.886), (.62, .869, 2.886), (.755, .863, 2.886), (.812, .858, 2.885), (.838, .842, 2.882)]
    top_fin = [deckline[-1], (.772, .800, 2.815), (.800, .832, 2.850), lip[-1]]
    front_ = [(0, .872, 2.215), (.30, .869, 2.215), (.50, .864, 2.210), (.604, .884, 2.19)]
    dy = lambda x, z: (x, K.deck_y(min(x, .755), z), z)
    panel(m, front_ + [S.row(0, 2.20)] + deckline[1:] + top_fin[1:] + lip[-2::-1], flat_top, dy, (), [[(x, 2.76) for x in (0, .2, .4, .6, .74)], [(x, 2.84) for x in (0, .2, .4, .6, .76)]], .085, high, on("top"))
    both(m, "paint", [front_[-1], S.row(0, 2.20), belt[-1]], high, on("top")) if False else None
    outer = [(.846, .800, 2.874), (.846, .740, 2.862), (.842, .690, 2.846), (.838, .645, 2.815), (.838, .632, 2.780)]; lowfin = [(.852, .627, 2.72), (.860, .625, 2.66), (.846, .626, 2.61)]
    def even(pts, n):
        d = [0.0]
        for a, b in zip(pts, pts[1:]): d.append(d[-1] + math.dist(a, b))
        return [next(lerp(pts[i], pts[i + 1], (t - d[i]) / (d[i + 1] - d[i])) for i in range(len(pts) - 1) if t <= d[i + 1] + 1e-9) for t in (d[-1] * k / n for k in range(n + 1))]
    inner_ = [fin[-1]] + fin[-2::-1] + top_fin; rim_out = [fin[-1]] + lowfin[::-1] + outer[::-1] + [lip[-1]]; n = 12; A, B = even(inner_, n), even(rim_out, n)
    row = lambda t: [(lambda p: (p[0] + .010 * math.sin(math.pi * min(t, 1)) * math.sin(math.pi * k / n), p[1], p[2]))(lerp(A[k], B[k], t)) for k in range(n + 1)]
    rows_ = [A, row(.33), row(.67), B]
    for u, v in zip(rows_, rows_[1:]):
        for k in range(n): both(m, "paint", [u[k], u[k + 1], v[k + 1], v[k]], lambda p: (0, p[1], p[2] - .15), flank)
    outer, lowfin = B[n - 1:4:-1], B[4:0:-1]                                               # the outer edge as it was built
    for a, b in zip(B[:7], B[1:7]): i = lambda p: (.822, .616, min(max(p[2], 2.60), 2.80)); both(m, "paint", [a, b, i(b), i(a)], lambda p: (p[0], 1, p[2]), flank)
    # rear face of the spoiler, cut round the lamps
    bow = [(.833, .643, 0), (.812, .650, 0), (.797, .690, 0), (.768, .737, 0), (.718, .772, 0), (.668, .784, 0), (.616, .772, 0), (.572, .738, 0), (.545, .700, 0), (.532, .684, 0), (.40, .681, 0), (.20, .679, 0), (0, .679, 0)]; bow = [(x, y, K.spoiler_z(x, y)) for x, y, _ in bow]
    rearward = [p for p in outer if p[2] > 2.795]; face = lip + [(p[0], p[1], K.spoiler_z(p[0], p[1])) for p in rearward] + bow[1:]
    panel(m, face, flat_nose, lambda x, y: (x, y, K.spoiler_z(x, y)), (), (), .075, lambda p: (p[0], p[1], 1), on("rear"))
    for a, b in zip(rearward, rearward[1:]): both(m, "paint", [a, b, (b[0], b[1], K.spoiler_z(b[0], b[1])), (a[0], a[1], K.spoiler_z(a[0], a[1]))], lambda p: (0, p[1], p[2]), flank)
    both(m, "paint", [lip[-1], outer[0], (*outer[0][:2], K.spoiler_z(*outer[0][:2]))], lambda p: (0, p[1], p[2]), flank)
    T = lambda x, y: (x, y, K.tail_z(x, y))
    for a, b in zip(bow, bow[1:]): both(m, "paint", [a, b, (b[0], b[1], K.tail_z(b[0], b[1]) - .004), (a[0], a[1], K.tail_z(a[0], a[1]) - .004)], (lambda p: (p[0], p[1] + 1, p[2])) if b[0] < .55 or a[0] < .55 else (lambda p: (p[0] + (p[0] - .668) * 9, p[1] + (p[1] - .642) * 9, p[2])), on("rear"))

    # --- Tail: white panel with round lamps, the wide dark opening below ---
    cut = [T(0, .591), T(.15, .591), T(.300, .588), T(.378, .578), T(.443, .545), T(.491, .500), T(.514, .457), T(.508, .395), T(.499, .336)]
    bottom = [T(.60, .338), T(.70, .341)]; right = [corner[-1]] + corner[-2::-1] + [(p[0], p[1], p[2]) for p in (S.at(2.812, .640),)] + [(.815, .720, 2.820)]
    top_tail = [(.80, .800, 2.822), (.60, .800, 2.826), (.40, .720, 2.828), (.20, .720, 2.830), (0, .720, 2.832)]
    panel(m, cut + bottom + right + top_tail, flat_nose, T, (), [[(x, .52) for x in (.52, .60, .70, .79)], [(x, .47) for x in (.53, .62, .70, .78)]], .065, lambda p: (p[0], p[1] + .1, 1.8), on("rear"))
    dz = 2.52
    for a, b in zip(cut, cut[1:]): both(m, "well", [a, b, (b[0], b[1], dz), (a[0], a[1], dz)], lambda p: (p[0] * 2 + .2, 1.0, p[2]))
    both(m, "well", [(0, .60, dz), (.54, .60, dz), (.54, .19, dz), (0, .19, dz)], lambda p: (p[0], p[1], 0)); both(m, "black", [(0, .50, 2.70), (.40, .50, 2.70), (.43, .36, 2.68), (0, .36, 2.68)], lambda p: (p[0], p[1], 0)); both(m, "black", [(0, .50, 2.70), (.40, .50, 2.70), (.40, .52, 2.53), (0, .52, 2.53)], lambda p: (p[0], 0, p[2]))
    m.tube("metal", (-.155, .566, 2.800), (.155, .566, 2.800), .012, .012, 8, cap="metal")
    lx_, ly_, n = .668, .642, 24; z = K.tail_z(lx_, ly_); rr = lambda r, o: [(lx_ + r * math.cos(math.tau * (i + .5) / n), ly_ + r * math.sin(math.tau * (i + .5) / n), z + o) for i in range(n)]
    for A, B, mat in ((rr(.126, -.03), rr(.126, .012), "black"), (rr(.126, .012), rr(.118, .020), "black"), (rr(.118, .020), rr(.082, .016), "black"), (rr(.082, .016), rr(.074, .034), "metal")):
        for i in range(n): j = (i + 1) % n; both(m, mat, [A[i], A[j], B[j], B[i]], (lambda p: (lx_, ly_, z)) if A is not None and mat == "black" and A[0][2] < z else (lambda p: (p[0], p[1], 0)))
    both(m, "taillens", rr(.074, .034), lambda p: (p[0], p[1], 0), lambda p, s: spread(TAILLAMP, .5 + (abs(p[0]) - lx_) / .148, .5 + (p[1] - ly_) / .148))
    x0, x1, y0, y1 = .357, .493, .604, .679; z = K.tail_z(.42, .64); m.box("black", (x0, y0, z - .01), (x1, y1, z + .020), True); both(m, "lens", [(x0 + .008, y0 + .008, z + .022), (x1 - .008, y0 + .008, z + .022), (x1 - .008, y1 - .008, z + .022), (x0 + .008, y1 - .008, z + .022)], lambda p: (p[0], p[1], 0), lambda p, s: spread(REVERSE, clamp((abs(p[0]) - x0) / .136), clamp((p[1] - y0) / .075)))

    # --- Roof scoop, aerial, wiper, mirrors, bonnet clips ---
    sc = [(.850, .088, 1.098, 1.153), (.92, .088, 1.112, 1.163), (1.00, .086, 1.122, 1.168), (1.08, .084, 1.126, 1.171), (1.14, .080, 1.128, 1.170), (1.186, .070, 1.127, 1.160), (1.214, .055, 1.127, 1.132)]
    def ring_(z, w, y0, y1): h = y1 - y0; return [(0, y1, z), (w * .70, y1 - h * .04, z), (w * .90, y1 - h * .25, z), (w, y0 + h * .25, z), (w, K.roof_y(w, max(z, .85)) - .003, z)]
    rs = [ring_(*s) for s in sc]
    for a, b in zip(rs, rs[1:]):
        for i in range(4): both(m, "paint", [a[i], a[i + 1], b[i + 1], b[i]], lambda p: (0, 1.10, p[2]), on("top"))
    both(m, "well", [(x * .92, y - .006 if y > 1.13 else y, .858) for x, y, _ in rs[0]] + [(0, rs[0][-1][1], .858)], lambda p: (p[0], p[1], 2)); 
    for i in range(4): a, b = rs[0][i], rs[0][i + 1]; both(m, "paint", [a, b, (b[0] * .92, b[1] - .006 if b[1] > 1.13 else b[1], .858), (a[0] * .92, a[1] - .006, .858)], lambda p: (p[0], p[1], 2), on("top"))
    both(m, "paint", rs[-1] + [(0, rs[-1][-1][1], 1.214)], lambda p: (0, 1.1, 1.1), on("top"))
    y = K.roof_y(0, 1.27); m.tube("black", (0, y - .002, 1.27), (0, y + .016, 1.27), .016, .010, 8, cap="black"); m.tube("metal", (0, y + .014, 1.27), (0, y + .034, 1.268), .007, .005, 6); m.tube("metal", (0, y + .03, 1.268), (0, y + .40, 1.262), .003, .0015, 5)
    def screen(x, y):
        """The spot on the windscreen at this width and height, a finger's breadth in front of it."""
        t = clamp((y - .770) / .312); r = K.screen(t); k = min(abs(x), r[-1][0]); a, b = next((a, b) for a, b in zip(r, r[1:]) if k <= b[0] + 1e-9); f = (k - a[0]) / (b[0] - a[0]); return (x, y + .016, a[2] + (b[2] - a[2]) * f - .024)
    piv = (-.052, .772, .108); m.tube("black", (piv[0], .755, piv[2]), (piv[0], .790, piv[2] - .006), .014, .010, 8, cap="black")
    arm = [(piv[0], .788, piv[2] - .006), screen(.10, .860), screen(.20, .895)]
    for a, b in zip(arm, arm[1:]): m.tube("black", a, b, .006, .005, 5)
    blade = [screen(x, y) for x, y in ((.01, .850), (.10, .868), (.20, .892), (.30, .916))]
    for a, b in zip(blade, blade[1:]): m.tube("black", a, b, .007, .007, 5)
    for x, o in ((-1, 0),):                                                          # only the driver has one
        cx, cy, cz = x * .828, .819, .710; rows_ = [[(cx + .064 * math.cos(math.tau * i / 12) * s, cy + .046 * math.sin(math.tau * i / 12) * s, cz + dz_) for i in range(12)] for dz_, s in ((-.085, .25), (-.065, .62), (-.03, .90), (.02, 1.0), (.055, .97))]
        for a, b in zip(rows_, rows_[1:]):
            for i in range(12): j = (i + 1) % 12; m.face("black", [a[i], a[j], b[j], b[i]], (cx, cy, cz))
        m.face("black", rows_[0], (cx, cy, 3)); m.face("mirror", rows_[-1], (cx, cy, 0)); m.tube("black", (x * .735, .757, .572), (x * .812, .806, .672), .013, .011, 7)
    for x, z in ((.604, .528),): p = S.row(0, z); m.tube("metal", (x - .012, p[1] - .004, z), (x - .012, p[1] + .012, z), .011, .009, 7, True, cap="metal"); m.tube("metal", (x - .035, p[1] + .010, z + .004), (x + .012, p[1] + .008, z - .004), .003, .003, 5, True)

    # --- Wheel wells, floor, exhausts, mud flaps ---
    yf = .172
    for rows_, z0 in ((arch_f, 0), (arch_r, 2.18)):
        lipin = [(p[0] - .022, p[1], p[2]) for p in rows_]; ix = .46 if z0 == 0 else .52
        for a, b, c, d in zip(rows_, rows_[1:], lipin, lipin[1:]):
            both(m, "paint", [a, b, d, c], lambda p, z0=z0: (p[0], 2 * p[1] - .304, 2 * p[2] - z0), flank); both(m, "well", [c, d, (ix, d[1], d[2]), (ix, c[1], c[2])], lambda p, z0=z0: (p[0], 2 * p[1] - .304, 2 * p[2] - z0))
        lo, hi = min(p[2] for p in lipin), max(p[2] for p in lipin); both(m, "well", [(ix, yf, lo), *sorted(((ix, p[1], p[2]) for p in lipin), key=lambda p: p[2]), (ix, yf, hi)], lambda p: (0, .4, p[2]))
        for p in (lipin[0], lipin[-1]):
            for o in (-1, 1): both(m, "well", [p, (ix, p[1], p[2]), (ix, yf, p[2]), (p[0] - .06, yf, p[2])], lambda q_, o=o: (q_[0], q_[1], q_[2] + o))
    line = [S.at(z, y) for z, y in ((.384, .262),)] + sill[::-1] + [arch_r[-1]]
    for a, b in zip(line, line[1:]):
        t = lambda p: (.690 if p[2] < 1.72 else .74, yf, p[2]); both(m, "well", [a, b, t(b), t(a)], lambda p: (0, .5, p[2])); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0] + 2, .1, p[2])); both(m, "well", [(0, yf, a[2]), t(a), t(b), (0, yf, b[2])], lambda p: (p[0], 1, p[2]))
    for a, b in zip(lower, lower[1:]): t = lambda p: (min(p[0], .46), yf, -.30); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0], 1, p[2])); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0], -1, p[2]))
    both(m, "well", [(0, yf, -.30), (.46, yf, -.30), (.46, yf, .384), (0, yf, .384)], lambda p: (p[0], 1, p[2])); both(m, "well", [(0, yf, 1.79), (.52, yf, 1.79), (.52, yf, 2.56), (0, yf, 2.56)], lambda p: (p[0], 1, p[2])); both(m, "well", [(0, yf, 2.56), (.52, yf, 2.56), (.52, .22, 2.56), (0, .22, 2.56)], lambda p: (p[0], .2, 1))
    low_tail = [T(.499, .336)] + bottom + [corner[-1], arch_r[0]]
    for a, b in zip(low_tail, low_tail[1:]): t = lambda p: (p[0], p[1] + .04, 2.50); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0], 1, p[2])); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0], -1, p[2]))
    for x in (.405,):
        m.tube("metal", (x, .290, 2.45), (x, .282, 2.64), .050, .050, 12, True); m.tube("black", (x, .282, 2.62), (x, .279, 2.745), .054, .046, 14, True); m.mouth("black", (x, .282, 2.62), (x, .279, 2.745), .041, .046, 14, mirror=True)
    m.mudflap((.545, .345, 2.625), (.955, .345, 2.565), (1.000, .150, 2.690), (.580, .150, 2.755), .012, bolts=9, plate=.018)   # riveted along the edge of the body
    print("WELDED", weld(m), "corners")
    return m


def cover():
    """The white cover over the four lamps, with a dome for each. The game takes it off while the lamps are on."""
    m = Mesh(paint_uv); xs = sorted({round(c + .110 * math.sin(math.pi * k / 12), 4) for c in LAMPS for k in range(-6, 7)} | {0, .214, .4365}); xs = [x for x in xs if 0 <= x <= .4365]; top = lambda x: pod_top(x) + .006
    def dome(x, y):                                                                      # full above, fading into the plate below
        if y > .600: return max([0] + [math.sqrt(max(0, 1 - ((abs(x) - c) / .113) ** 2 - ((y - .600) / .074) ** 2)) for c in LAMPS])
        k = clamp((y - .520) / .080); return k * k * (3 - 2 * k) * max([0] + [math.sqrt(max(0, 1 - ((abs(x) - c) / .113) ** 2)) for c in LAMPS])
    def P(x, t): y = .384 + (top(x) - .384) * t; k = clamp((y - .384) / .26); return (x, y, (K.LEAD(x) - .014) * (1 - k) + (pod_front(x) - .012) * k - .046 * dome(x, y))
    ts = [0, .16, .32, .46, .55, .63, .71, .79, .87, .94, 1]; uv = lambda p, s: spread(COVER, clamp(.5 - p[0] / .90), clamp((p[1] - .380) / .300)); c = lambda p: (p[0], p[1] - .02, 0)
    for a, b in zip(xs, xs[1:]):
        for t0, t1 in zip(ts, ts[1:]): both(m, "paint", [P(a, t0), P(b, t0), P(b, t1), P(a, t1)], c, uv)
        back = lambda x: (x, pod_top(x) + .004, pod_front(x) + .030); both(m, "white", [P(a, 1), P(b, 1), back(b), back(a)], lambda p: (p[0], .4, p[2]))
    e = xs[-1]; r = [P(e, t) for t in ts]; q = [(e + .002, max(p[1], .47), pod_front(e) + .055) for p in r]
    for a, b, c_, d in zip(r, r[1:], q, q[1:]): both(m, "white", [a, b, d, c_], lambda p: (0, p[1], p[2]))
    for x in (.205, .395): m.box("black", (x - .008, .585, pod_front(x) - .030), (x + .008, .612, pod_front(x) - .004), True) if x < .3 else m.box("metal", (x - .010, .366, K.LEAD(x) - .022), (x + .010, .398, K.LEAD(x) - .008), True)
    return m


def wheel(wide=False):
    """Five-spoke Campagnolo star. Radius 1 and width 1; the game scales it to the fitted tyre. Outer face at +x. wide: the works car's
    rear wheel, whose tyre is far broader than the size it is named after; it reaches further out and in."""
    m = Mesh(); N = 28; R = .655; tau = math.tau; O, I = (.87, -.42) if wide else (.5, -.5); k_ = 285 / 225 if wide else 1       # outer and inner face; depth of the dish in the same metres
    ring = lambda x, r, n=N, o=0.0: [(x, r * math.cos(tau * (i + o) / n), r * math.sin(tau * (i + o) / n)) for i in range(n)]
    rows = [ring(x, r) for x, r in [(I, R), (I, .93), (I + .11, 1.0), (O - .11, 1.0), (O, .94), (O, R)]]
    for a, b in zip(rows, rows[1:]):
        for i in range(N): j = (i + 1) % N; m.face("tyre", [a[i], a[j], b[j], b[i]], ((O + I) / 2, 0, 0))
    deep = (O - .62 if wide else -.02); lip, lip2, bed, well = ring(O, R), ring(O - .015, R - .055), ring(O - .06, R - .075), ring(deep, R - .100)
    for a, b in ((lip, lip2), (lip2, bed), (bed, well)):
        for i in range(N): j = (i + 1) % N; p = [a[i], a[j], b[j], b[i]]; c = [sum(q[k] for q in p) / 4 for k in range(3)]; m.face("rim", p, (c[0] - (.2 if a is lip else 0), c[1] * 2, c[2] * 2))
    m.face("well", ring(deep - .02, R - .08), (-9, 0, 0)); m.face("well", ring(I, R), (9, 0, 0)); m.face("metal", ring(deep - .01, R * .62), (-9, 0, 0)); m.face("well", ring(deep - .004, R * .34), (-9, 0, 0))
    f = O - (.36 if wide else .16) / k_; at = lambda x, r, a, w: (x, r * math.cos(a) - w * math.sin(a), r * math.sin(a) + w * math.cos(a))
    # each arm: a raised ridge on both edges, a flat between them, running from the hub down to the rim
    shape = [(.155, .105, f + .02), (.270, .118, f + .015), (.430, .100, f - .02), (R - .105, .070, f - .055)]
    for i in range(5):
        a = tau * i / 5; rows = [[at(x, r, a, -w), at(x - .03, r, a, -w * .62), at(x - .03, r, a, w * .62), at(x, r, a, w)] for r, w, x in shape]
        for p, q in zip(rows, rows[1:]):
            for u in range(3): c = [p[u], p[u + 1], q[u + 1], q[u]]; m.face("rim", c, (sum(v[0] for v in c) / 4 - .3, *(sum(v[k] for v in c) / 4 for k in (1, 2))))
            for u in (0, 3): c = [p[u], q[u], (q[u][0] - .20, *q[u][1:]), (p[u][0] - .20, *p[u][1:])]; m.face("rim", c, at(f, (math.hypot(*p[1][1:]) + math.hypot(*q[1][1:])) / 2, a, 0))
        b = a + tau / 10; c = (.205 * math.cos(b), .205 * math.sin(b)); m.tube("well", (f - .06, *c), (f + .012, *c), .042, .042, 8, cap="well"); m.tube("metal", (f - .02, *c), (f + .024, *c), .022, .020, 6, cap="metal")
    m.face("rim", ring(f - .035, .285, 10, .0), (-9, 0, 0)); m.tube("rim", (f - .035, 0, 0), (f + .030, 0, 0), .115, .108, 14, cap="rim"); m.disc("well", (f + .034, 0, 0), .080, (1, 0, 0), 14)
    return m


WHEELS = [(0, 1.43, .225, .304), (2.18, 1.46, .285, .304)]
SHOTS = [
    ("side", (8, .55, .96), (0, .55, .96), dict(ortho=4.2, size=(1260, 480))), ("sideL", (-8, .55, .96), (0, .55, .96), dict(ortho=4.2, size=(1260, 480))), ("top", (0, 8, .96), (0, 0, .961), dict(ortho=4.2, size=(960, 960))),
    ("frontL", (-3.6, 1.75, -3.0), (-.05, .52, .85), dict(lens=50)), ("rearL", (-3.0, 2.2, 5.2), (-.05, .52, 1.35), dict(lens=50)), ("front", (0, .9, -7), (0, .58, .5), dict(lens=88)), ("rear", (0, 1.0, 8.5), (0, .60, 2.0), dict(lens=100)),
]

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True); models = os.path.join(ROOT, "game", "models")
    car, lid, front, rear = body().build("Stratos"), cover().build("StratosCover"), wheel().build("WheelFront", 25), wheel(True).build("Wheel", 25); front.hide_render = True
    for ob, name in ((car, "stratos"), (lid, "stratos_cover"), (front, "wheel_front"), (rear, "wheel")): export(ob, os.path.join(models, name + ".glb"))
    report(find_holes(car)); report_flicker("Stratos", find_flicker(car)); report_flicker("cover", find_flicker(lid))
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args: preview(args[0], rear, WHEELS, SHOTS)
