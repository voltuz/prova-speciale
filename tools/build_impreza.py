"""Builds the Impreza WRC98 (two-door, 1998) and its wheels. Run with Blender:
     blender -b --factory-startup -P tools/build_impreza.py -- [preview_folder]
Coordinates are the game's: x right, y up, z backwards, in metres, with the front axle at z = 0 and the ground at y = 0.
The surfaces are in impreza_shape.py. The outlines cut out of them here (lamps, windows, openings, doors) were traced on photos and
projected onto those surfaces; tools/match_photos.py lays the finished car over the same photos to check it.
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
from carkit import find_flicker, find_holes, preview, report, report_flicker
from patchkit import Region, band, both, dense, panel, rounded, weld
import impreza_shape as K
from impreza_shape import lerp, smooth

PX, SIZE = 300, 2048          # livery texture: pixels per metre, and its side length. tools/paint_impreza.py uses the same layout.
X0, TOPY, W = .95, 1.40, 1332   # metres in front of the axle, highest point, length of the car in pixels

def livery_uv(panel, p):
    """Where a point on the car lands on the livery texture. Panels: left, right, top, front, rear."""
    along = (p[2] + X0) * PX; x, y = p[0], p[1]
    u, v = {"left": (along, (TOPY - y) * PX), "right": (W - along, 424 + (TOPY - y) * PX), "top": (along, 848 + (x + .93) * PX),
            "front": ((.93 - x) * PX, 1412 + (.80 - y) * PX), "rear": (580 + (x + .93) * PX, 1412 + (1.25 - y) * PX)}[panel]
    if panel == "front": v = min(max(v, 1414), 1640)
    return u / SIZE, 1 - v / SIZE
def flank(p, s): return livery_uv("right" if s > 0 else "left", p)
def on(name): return lambda p, s: livery_uv(name, p)
def paint_uv(n, mid, p):      # for loose parts: the panel that faces the same way
    if abs(n.x) > .6: return livery_uv("right" if n.x > 0 else "left", p)
    return livery_uv("top" if abs(n.y) > .6 else "front" if n.z < 0 else "rear", p)

def cell(x, y, w, h):
    """Corners of a lettering cell on the texture, in pixels: bottom left, bottom right, top right, top left."""
    q = lambda a, b: (a / SIZE, 1 - b / SIZE); return [q(x, y + h), q(x + w, y + h), q(x + w, y), q(x, y)]
BANNER, REARSTRIP, STICKER, PLATE_R = cell(1352, 0, 680, 88), cell(1352, 96, 680, 80), cell(1352, 184, 260, 28), cell(1352, 248, 380, 80)
CREW, CREW_R, SPONSOR, SPONSOR_R = cell(1352, 336, 520, 300), cell(1352, 1220, 520, 300), cell(1700, 1000, 340, 208), cell(1352, 1000, 340, 208)
HEAD_L, HEAD_R, TAILLAMP, GRID, BADGE = cell(1352, 640, 336, 112), cell(1700, 640, 336, 112), cell(1352, 760, 336, 130), cell(1700, 760, 256, 128), cell(1964, 760, 72, 48)
flip = lambda c: [c[1], c[0], c[3], c[2]]
def spread(c, u, v): return c[0][0] + (c[1][0] - c[0][0]) * u, c[0][1] + (c[3][1] - c[0][1]) * v
clamp = lambda t: min(max(t, 0), 1)

FA, RA = K.FA, K.RA
AY = .325
zs = lambda a, b, n: [a + (b - a) * k / n for k in range(n + 1)]


def body():
    m = Mesh(paint_uv); m.shell = []        # numbers of the panels round the cabin; build_impreza_cockpit.py gives them an inner side
    flat_side = lambda p: (p[2], K.side_angle(p) * .42); from_side = lambda u, v: K.side(u, v / .42)
    at = lambda z, y: flat_side(K.side_at(z, y))             # a point of the side by its place in the side view
    core = lambda p: (p[0] * .55, .50, min(max(p[2], -.2), 2.75))

    # --- Lines that two panels share ---
    pillar = [(x, y, z) for z, (x, y) in K.PILLAR_F]; pillar_r = [(x, y, z) for z, (x, y) in K.PILLAR_R]
    belt = [K.SCREEN_BASE[-1]] + [K.side_edge(z) for z in (.47, .55, .65, .80, .95, 1.10, 1.25, 1.40, 1.55, 1.70, 1.79, 1.90, 2.05, 2.20, 2.35, 2.46, 2.53, 2.60, 2.66)] + [K.BACK_BASE[-1]]
    shut = [K.side_edge(z) for z in (-.60, -.548, -.468, -.38, -.30, -.21, -.12, -.02, .074, .17, .272, .34, .374)]
    lampline = [(.418, .624), (.492, .640), (.576, .648), (.659, .648), (.716, .645), (.751, .637), (.766, .617), (.772, .590), (.772, .560), (.769, .524)]   # top and outer edge of the lamps
    N = lambda x, y: (x, y, K.nose_z(x, y)); lampedge = [N(*p) for p in lampline]
    lip = [N(x, y) for x, y in ((0, .634), (.075, .6335), (.150, .632), (.230, .630), (.307, .626), (.345, .619), (.380, .618))] + lampedge[:4]                  # front edge of the bonnet
    shut = [lip[-1]] + shut
    corner_r = [K.side_at(3.0, y) for y in (.825, .80, .765, .73, .695, .66, .625, .590)]                 # where side and tail meet
    side_back = [K.BACK_BASE[-1]] + [K.side_edge(z) for z in (2.78, 2.85, 2.93, 3.0)] + [K.side(3.0, a) for a in (lambda a, b: [a + (b - a) * k / 5 for k in range(1, 5)])(K.side_angle(K.side_edge(3.0)), K.side_angle(corner_r[0]))] + [corner_r[0]]
    def roll(p):
        """The edge of the wheel openings is rolled outwards a little, and fades into the bumpers and the sill."""
        for (z0, yc, R), low, high_ in ((FA, (.172, .518), 1), (RA, (.590, .172), -1)):
            d = math.hypot(p[2] - z0, p[1] - yc) - R
            if -.003 < d < .024 and p[0] > .7: behind, ahead_ = low if high_ > 0 else low; end = behind if p[2] > z0 else ahead_; return (p[0] + .006 * (1 if d < .012 else (.024 - d) / .012) * clamp((p[1] - end - .02) / .08), p[1], p[2])
        return p
    def arch(c, y0, y1, n):
        z0, yc, R = c; a0, a1 = math.asin((y0 - yc) / R), math.pi - math.asin((y1 - yc) / R); out = []      # from the rear end over the top to the front
        for k in range(n + 1): a = a0 + (a1 - a0) * k / n; out.append(roll(K.side_at(z0 + R * math.cos(a), yc + R * math.sin(a))))
        return out
    SILL = .172
    arch_f, arch_r = arch(FA, SILL, .518, 17), arch(RA, .590, SILL, 18)
    bumper_f = [K.side_at(z, .518 + .006 * k / 4) for k, z in ((1, -.36), (2, -.42), (3, -.48))]            # top of the front bumper, from the arch to the lamp
    bumper_r = [K.side_at(z, .590) for z in (2.94, 2.88, 2.835)]

    # --- Flanks ---
    door_f = [(.522, .800), (.505, .772), (.488, .735), (.468, .690), (.454, .640), (.446, .580), (.443, .520), (.446, .450), (.455, .390), (.474, .335), (.500, .290), (.530, .262), (.580, .252)]
    door_r = [(1.744, .868), (1.755, .850), (1.774, .820), (1.788, .790), (1.796, .745), (1.798, .690), (1.796, .620), (1.792, .540), (1.785, .460), (1.774, .390), (1.752, .322), (1.722, .280), (1.680, .256), (1.620, .250)]
    door = door_f + [(.80, .250), (1.10, .249), (1.40, .249)] + door_r[::-1]
    handle = rounded([(1.522, .752), (1.545, .764), (1.700, .768), (1.707, .735), (1.690, .698), (1.560, .692), (1.528, .705)], .018)
    paddle = rounded([(1.534, .749), (1.550, .757), (1.664, .760), (1.668, .728), (1.655, .704), (1.565, .700), (1.538, .710)], .014)
    lamp = rounded([(.283, .708), (.384, .7165), (.402, .700), (.378, .680), (.294, .677)], .012)
    crease = [at(z, y) for z, y in ((.47, .516), (.80, .523), (1.10, .530), (1.45, .538), (1.79, .546), (2.02, .550))]
    q = lambda loop: [at(*p) for p in loop]
    outline = shut + belt + side_back[1:] + corner_r[1:] + bumper_r + arch_r + [K.side_at(z, SILL) for z in (2.05, 1.9, 1.7, 1.5, 1.3, 1.1, .9, .75, .6, .48)] + arch_f + bumper_f + lampedge[:3:-1]
    rolled = [[at(z0 + (R + d) * math.cos(a), yc + (R + d) * math.sin(a)) for a in (a0 + (a1 - a0) * k / 22 for k in range(23))] for (z0, yc, R), a0, a1 in ((FA, .02, 2.50), (RA, .92, 3.12)) for d in (.012, .024)]
    made = panel(m, outline, flat_side, lambda u, v: roll(from_side(u, v)), [Region("seam", band(q(dense(door, .10)), .0075)), Region("seam", q(handle)), Region("paint", q(paddle), flank, .012, "seam"), Region("amber", q(lamp))],
                 [crease, [(u, v + .012) for u, v in crease], [(u, v - .012) for u, v in crease], *rolled], .085, core, flank, sink=lambda p: V((-1, 0, 0)))
    m.shell += [k for k in made for p in [sum((m.verts[i] for i in m.faces[k]), V((0, 0, 0))) / len(m.faces[k])] if .33 < p.z < 2.80 and p.y > .19]
    # The rib along the doors stands out a little
    for i, p in enumerate(m.verts):
        if .455 < p.z < 2.03:
            for u, v in ((flat_side((abs(p.x), p.y, p.z)), crease),):
                y = next((a[1] + (b[1] - a[1]) * (u[0] - a[0]) / (b[0] - a[0]) for a, b in zip(v, v[1:]) if a[0] <= u[0] <= b[0]), None)
                if y is not None and abs(u[1] - y) < 1e-4: p.x += math.copysign(.005 * min(1, (p.z - .455) / .06, (2.03 - p.z) / .10), p.x)

    # --- Cabin sides ---
    window = [(.558, .824), (.603, .878), (.668, .950), (.745, 1.004), (.832, 1.069), (.923, 1.131), (1.017, 1.187), (1.110, 1.224), (1.224, 1.256), (1.366, 1.272), (1.488, 1.282), (1.600, 1.290), (1.697, 1.294), (1.805, 1.295), (1.896, 1.292), (1.967, 1.283),
              (2.039, 1.269), (2.109, 1.245), (2.193, 1.199), (2.260, 1.157), (2.320, 1.109), (2.372, 1.056), (2.425, .990), (2.459, .941), (2.468, .912), (2.462, .902)]
    window += [(z, K.side_edge(z)[1] - .02) for z in (2.440, 2.0, 1.5, 1.0, .58)]
    glass = rounded([(.762, .872), (.738, .952), (.814, 1.011), (.920, 1.076), (1.015, 1.134), (1.110, 1.181), (1.220, 1.219), (1.380, 1.247), (1.530, 1.259), (1.655, 1.264), (1.690, 1.170), (1.713, 1.070), (1.726, .980), (1.730, .906), (1.480, .896), (1.200, .886), (.913, .874)],
                    [.01, .02, 0, 0, 0, 0, 0, 0, 0, .02, 0, 0, 0, .012, 0, 0, 0])
    quarter = [(1.752, 1.262), (1.766, 1.272), (1.800, 1.277), (1.910, 1.275), (1.991, 1.266), (2.059, 1.246), (2.127, 1.212), (2.204, 1.160), (2.281, 1.087), (2.344, 1.013), (2.382, .955), (2.392, .931), (2.386, .919), (2.368, .915), (2.176, .910), (1.953, .904), (1.785, .899), (1.770, .910), (1.768, .980), (1.764, 1.070), (1.754, 1.170)]
    split = [(1.7425, .860), (1.7475, .960), (1.742, 1.060), (1.729, 1.170), (1.712, 1.255), (1.706, 1.294)]
    crew_uv = lambda p, s: (lambda u: spread(CREW if s < 0 else CREW_R, u if s < 0 else 1 - u, clamp((p[1] - .895) / .385)))(clamp((p[2] - 1.745) / .665))
    cab = lambda p: (p[2], p[1]); from_cab = lambda z, y: (K.cabin_x(z, y), y, z); cab_core = lambda p: (0, p[1] - .10, min(max(p[2], .9), 2.2))
    rail = [K.drip(z) for z in (1.115, 1.20, 1.30, 1.40, 1.50, 1.60, 1.70, 1.80, 1.90, 2.0, 2.10, 2.18, 2.247)]
    made = panel(m, belt[::-1] + pillar[1:-1] + rail + pillar_r[1:-1], cab, from_cab, [Region("black", window), Region("glass", glass), Region("glass", quarter), Region("seam", band(split, .009))], (), .085, cab_core, flank)
    m.shell += [k for k in made if m.mats[k] in ("paint", "black", "seam")]
    # What is stuck on the rear side window: its black border, the crew's names and flags
    lift = lambda z, y: (K.cabin_x(z, y) + .006, y, z); pane_ = dense([(z, y) for z, y in quarter], .05, True)
    panel(m, [lift(*p) for p in pane_], cab, lift, [], (), .085, cab_core, crew_uv)

    # --- Roof ---
    front, rear_ = K.SCREEN_TOP, K.BACK_TOP; high = lambda p: (p[0], 0, p[2])
    flat_top = lambda p: (p[0], p[2])
    edge = [(x, z) for x, _, z in rail]; drip = edge + [(x - .013, z) for x, z in edge[::-1]]
    made = panel(m, front + rail[1:-1] + rear_[::-1], flat_top, lambda x, z: (x, K.roof_y(x, z), z), [Region("black", [(x + (.02 if i < len(edge) else 0), z) for i, (x, z) in enumerate(drip)])], (), .10, high, on("top"))
    m.shell += made

    # --- Screens: rows of glass between the lower and the upper line, black along the edges ---
    def pane(rows, ts, dark, away):
        for (t0, a), (t1, b) in zip(zip(ts, rows), list(zip(ts, rows))[1:]):
            for i in range(len(a) - 1):
                u, v = lerp(a[i], a[i + 1], .84), lerp(b[i], b[i + 1], .84)
                for mat, f in ((("black" if dark(t0, t1) else "glass"), ([a[i], a[i + 1], b[i + 1], b[i]] if i < len(a) - 2 else [a[i], u, v, b[i]])), ("black", None if i < len(a) - 2 else [u, a[i + 1], b[i + 1], v])):
                    if f: k = both(m, mat, f, away); m.shell += k if mat == "black" else []
    ts = [0, .035, .167, .333, .5, .667, .833, .965, 1]
    def screen_row(t):
        r = K.screen(t); return r[:-1] + [lerp(r[-1], r[-1], 0) if t in (0, 1) else (lambda q: (q[0] + .010 * math.sin(math.pi * t), q[1], q[2]))(r[-1])]
    pane([screen_row(t) for t in ts], ts, lambda a, b: b < .05 or a > .95, lambda p: (0, .8, 1.5))
    pane([K.back(t) for t in ts], ts, lambda a, b: b < .05 or a > .95, lambda p: (0, .8, 1.8))
    def across(row, t0, t1, rect, out, back=False):
        """A strip of lettering across a screen."""
        for a, b in ((t0, (t0 + t1) / 2), ((t0 + t1) / 2, t1)):
            A, B = row(a), row(b); span = lerp(A[-2], A[-1], .84)[0]; g = lambda r: r[:-1] + [lerp(r[-2], r[-1], .84)]; A, B = g(A), g(B)
            for i in range(len(A) - 1):
                f = [A[i], A[i + 1], B[i + 1], B[i]]
                for s in (1, -1): m.face("paint", [(s * p[0], p[1] + out[0], p[2] + out[1]) for p in f], (0, .8, 1.6), uv=[spread(rect, clamp(.5 + (1 if back else -1) * s * p[0] / span / 2), v) for p, v in zip(f, ((a - t0) / (t1 - t0),) * 2 + ((b - t0) / (t1 - t0),) * 2)])
    across(screen_row, .845, .962, BANNER, (.004, -.003)); across(K.back, .800, .962, REARSTRIP, (.003, .004), True)

    # --- Bonnet ---
    cowl = [K.SCREEN_BASE[-1]] + K.SCREEN_BASE[-2::-1]
    slot = lambda p: (p[0], .3, p[2] - .1)
    ventloop = rounded([(.300, -.400), (.345, -.432), (.560, -.425), (.606, -.330), (.618, -.215), (.590, -.205), (.330, -.235), (.302, -.270)], .02)
    hood = lambda x, z: (x, K.bonnet_y(x, z), z)
    back_strip = [(-.02, .27)] + [(x, z - .045) for x, _, z in K.SCREEN_BASE] + [(.75, .37), (.75, .5), (-.02, .5)]
    panel(m, lip[::-1][::-1] + shut[1:] + cowl, flat_top, hood, [Region("black", back_strip), Region("paint", ventloop, on("top"), .020, "well"), Region("well", rounded([(.320, -.275), (.606, -.250), (.600, -.222), (.335, -.250)], .01), None, .020)],
          [[(x, z + .035) for x, _, z in lip], [(x, z + .012) for x, _, z in lip]], .085, high, on("top"), sink=lambda p: V((0, -1, 0)))
    # the scoop: a wide oval mouth with a hood that runs out towards the screen
    def mouth(u, k):      # u: 0 in the middle to 1 at the end, k: 0 lower lip to 1 upper lip
        x = .284 * u; h = math.sqrt(max(0, 1 - (max(0, u - .82) / .18) ** 2)); y0, y1 = .826, .868; c = (y0 + y1) / 2 - .012 * u * u; return (x, c + (k - .5) * (y1 - y0) * h, -.118 + .030 * u * u + .012 * k)
    us = [0, .2, .4, .6, .75, .85, .93, .98, 1]
    for a, b in zip(us, us[1:]):
        both(m, "well", [mouth(a, 0), mouth(b, 0), mouth(b, 1), mouth(a, 1)], lambda p: (p[0], p[1], 1))
        up = lambda u: (mouth(u, 1)[0] * 1.045, mouth(u, 1)[1] + .007, mouth(u, 1)[2] + .010); lo = lambda u: (mouth(u, 0)[0] * 1.045, mouth(u, 0)[1] - .006, mouth(u, 0)[2] - .012)
        both(m, "paint", [mouth(a, 1), mouth(b, 1), up(b), up(a)], lambda p: (p[0], p[1] - .02, 1), on("top")); both(m, "paint", [mouth(a, 0), mouth(b, 0), lo(b), lo(a)], lambda p: (p[0], p[1] - .1, 1), on("top"))
        foot = lambda u: (lambda x, z: (x, K.bonnet_y(x, z) - .001, z))(.315 * u, -.215 + .10 * u ** 3); both(m, "paint", [lo(a), lo(b), foot(b), foot(a)], lambda p: (p[0], .5, 0), on("top"))
        def ridge(u, t):
            x, y, z = up(u); zt = z + (.235 - .06 * u - z) * t; xt = x * (1 - .10 * t); g = K.bonnet_y(xt, zt); return (xt, g - .001 + (y - K.bonnet_y(x, z)) * (1 - t * t * (3 - 2 * t)) * (1 - .15 * t), zt)
        for t, w in zip((0, .25, .5, .75), (.25, .5, .75, 1)): both(m, "paint", [ridge(a, t), ridge(b, t), ridge(b, w), ridge(a, w)], lambda p: (p[0] * .8, .5, p[2]), on("top"))
        if b == 1:
            skirt = lambda t: (lambda q: (.330 + .0 * t, K.bonnet_y(.330, q[2]) - .001, q[2]))(ridge(1, t)); T = (0, .25, .5, .75, 1)
            both(m, "paint", [up(1), lo(1), foot(1), skirt(0)], lambda p: (0, .7, .2), on("top"))
            for t, w in zip(T, T[1:]): both(m, "paint", [ridge(1, t), ridge(1, w), skirt(w), skirt(t)], lambda p: (0, .6, p[2]), on("top"))
    for x in (.095, .19): m.box("paint", (x - .003, .822, -.112), (x + .003, .872, -.095), True)
    for x0, x1, r_ in ((.585, .618, .012), (.618, .655, .008)):                                          # bonnet catches
        y = K.bonnet_y(.62, -.535) + .008; m.tube("metal", (x0, y, -.540), (x1, y - .002, -.530), r_, r_ * .8, 7, True, cap="metal")

    # --- Nose: lamps and grille ---
    flat_nose = lambda p: (p[0], p[1]); under = .503
    grille = [(-.02, .630), (.150, .628), (.305, .6225), (.334, .616), (.337, .602), (.320, .570), (.302, .538), (.284, .520), (.255, .511), (.150, .511), (-.02, .511)]
    casing = [(.347, .513), (.355, .545), (.376, .584), (.392, .608), (.412, .621)] + [(x, y + .006) for x, y in lampline[1:4]] + [(x + .006, y + .003) for x, y in lampline[4:]] + [(.775, .518), (.655, .514), (.500, .511)]
    lens = [(.364, .533), (.381, .580), (.396, .601), (.418, .612), (.450, .620), (.524, .632), (.576, .639), (.646, .640), (.6505, .535), (.520, .532)]
    corner = [(.661, .641), (.700, .641), (.738, .635), (.756, .623), (.763, .603), (.764, .575), (.762, .533), (.663, .533)]
    glow = lambda p, s: spread(HEAD_R if s > 0 else HEAD_L, clamp((.770 - p[0] * s) / .420) if s > 0 else clamp((p[0] * s - .350) / .420), clamp((p[1] - .520) / .130))
    mesh = lambda p, s: spread(GRID, clamp(.5 - p[0] / .72), clamp((p[1] - .24) / .20 if p[1] < .46 else (p[1] - .50) / .20))
    ahead = lambda p: (p[0] * .8, p[1] - .02, p[2] + 1)
    panel(m, lip[::-1] + [N(0, y) for y in (.60, .56, .525, under)] + [N(x, under) for x in (.10, .20, .30, .40, .50, .60, .68, .73)] + [N(.767, under), lampedge[-1]] + lampedge[4:-1][::-1], flat_nose, N,
          [Region("paint", grille, mesh, .055, "paint", lambda p: (p[0] * .98, p[1], -.722 + .10 * p[0] ** 2)), Region("black", casing), Region("lens", lens, glow), Region("lens", corner, glow)], (), .06, ahead, on("front"), sink=lambda p: V((-p[0] * .12, 0, 1)))
    zb = K.nose_z(0, .56) - .006; oval = [(.0385 * math.cos(math.tau * (i + .5) / 12), .560 + .024 * math.sin(math.tau * (i + .5) / 12)) for i in range(12)]
    m.face("paint", [(x, y, zb) for x, y in oval], (0, .56, 0), uv=[spread(BADGE, .5 - x / .0385 / 2, .5 + (y - .560) / .024 / 2) for x, y in oval])
    for (x0, y0), (x1, y1) in zip(oval, oval[1:] + oval[:1]): m.face("metal", [(x0, y0, zb), (x1, y1, zb), (x1, y1, zb + .012), (x0, y0, zb + .012)], (0, .56, zb))
    m.box("black", (-.006, .55, zb + .010), (.006, .57, zb + .065))
    # the end of the bumper line under the lamp's corner
    # --- Tail: lamps in the corners ---
    flat_tail = lambda p: (K.tail_angle(p) * .45, p[1]); from_tail = lambda u, v: K.tail(u / .45, v); T = lambda x, y: flat_tail(K.tail_at(x, y))
    trail = [K.tail_at(x, y) for x, y in ((0, .950), (.10, .950), (.20, .950), (.30, .950), (.40, .949), (.48, .946), (.545, .936), (.600, .915), (.650, .890), (.700, .865), (.750, .842))] + [corner_r[0]]
    low = [K.tail_at(x, .590) for x in (.80, .74, .66, .56, .46, .36, .24, .12, 0)]
    tl = [(.3735, .632), (.452, .632), (.568, .633), (.677, .633), (.750, .635), (.789, .641), (.811, .653), (.819, .676), (.819, .697), (.813, .717), (.795, .746), (.768, .769), (.729, .783), (.669, .790), (.531, .789), (.448, .785), (.400, .772), (.379, .752), (.374, .730)]
    mid_ = (.58, .70); grow = lambda k: [T(x + (x - mid_[0]) * k * .5, y + (y - mid_[1]) * k) for x, y in tl]; tl_ = [T(*p) for p in tl]
    u0, u1 = min(p[0] for p in tl_), max(p[0] for p in tl_)
    tail_uv = lambda p, s: spread(TAILLAMP, clamp(1 - (flat_tail((abs(p[0]), p[1], p[2]))[0] - u0) / (u1 - u0)), clamp((p[1] - .625) / .162))
    bootseam = [T(x, y) for x, y in ((.572, .958), (.573, .912), (.572, .875), (.564, .832), (.563, .785))]; inner_ = [T(x, y) for x, y in ((.366, .640), (.352, .612), (.345, .585))]; strip = [T(x, y) for x, y in ((.806, .645), (.806, .612), (.806, .585))]
    behind = lambda p: (p[0] * .6, p[1] - .03, 2.6)
    panel(m, trail + corner_r[1:] + low + [K.tail(K.tail_angle(K.tail_at(0, y)), y) for y in (.66, .73, .80, .86, .91)], flat_tail, from_tail,
          [Region("seam", band(bootseam, .007)), Region("seam", band(inner_, .006)), Region("seam", band(strip, .005)), Region("black", grow(.10)), Region("taillens", tl_, tail_uv)], (), .065, behind, on("rear"))
    for x, tilt in ((.305, .018),):                                                                      # boot catches with their springs
        a, b = K.tail_at(x, .700), K.tail_at(x - tilt, .575); m.tube("metal", (a[0], a[1], a[2] + .012), (b[0], b[1], b[2] + .035), .0045, .0045, 6, True); m.tube("metal", (a[0] - .014, a[1] + .004, a[2] + .010), (a[0] + .014, a[1] + .008, a[2] + .010), .007, .007, 6, True, cap="metal")

    # --- Boot lid and the tops of the rear wings ---
    screenline = K.BACK_BASE; lid = [(.575, 3.30), (.588, 3.20), (.598, 3.05), (.606, 2.90), (.612, 2.76)]
    panel(m, screenline + side_back[1:] + trail[::-1][1:], flat_top, lambda x, z: (x, K.deck_y(x, z), z), [Region("seam", band(lid, .007)), Region("black", [(-.02, 2.82)] + [(x, z + .018) for x, _, z in screenline] + [(.64, 2.70), (-.02, 2.70)])], (), .085, high, on("top"))

    # --- Bumpers: a profile led round the corner ---
    def bumper(path, prof, flush, x0, lean, end, edges):
        """edges: heights at which the profile bends, where the mesh gets a line all the way round."""
        s = [0.0]
        for a, b in zip(path, path[1:]): s.append(s[-1] + math.dist(a, b))
        way = smooth([(u, p) for u, p in zip(s, path)]); w = [0.0]
        for a, b in zip(prof, prof[1:]): w.append(w[-1] + math.dist(a, b))
        cut = smooth([(u, p) for u, p in zip(w, prof)]); side_cut = smooth([(u, p) for u, p in zip(w, flush[:-1] + [prof[len(flush) - 1]])]); wy = smooth([(-y, u) for (o, y), u in zip(prof, w)]); sign = 1 if path[0][1] > 0 else -1
        def place(u, v):
            u = min(max(u, 0), s[-1]); o, y = cut(v)
            if u < 1e-6: return (0.0, y, path[0][1] + sign * o)
            x, z = way(u); a, c = way(max(u - .02, 0)), way(min(u + .02, s[-1])); tx, tz = c[0] - a[0], c[1] - a[1]; l = math.hypot(tx, tz); k = clamp((x - x0) / .13); k = k * k * (3 - 2 * k)
            if k and v < w[len(flush) - 1]: o_, y_ = side_cut(v); o, y = o + (o_ - o) * k, y + (y_ - y) * k
            o -= lean(y) * clamp((x - .52) / .30) ** 1.5
            return (x + abs(tz) / l * o, y, z + sign * abs(tx) / l * o)
        def flat(x, y):
            v = wy(-y); lo, hi = 0, s[-1]
            for _ in range(30):
                c = (lo + hi) / 2
                if place(c, v)[0] < x: lo = c
                else: hi = c
            return ((lo + hi) / 2, v)
        ends = []
        for k in range(15):                                                                              # the end follows the wheel arch
            v = w[-1] * k / 14; z_ = end(cut(v)[1]); lo, hi = s[-1] * .5, s[-1]
            for _ in range(30):
                c = (lo + hi) / 2
                if (place(c, v)[2] - z_) * sign > 0: lo = c
                else: hi = c
            ends.append(((lo + hi) / 2, v))
        return place, flat, s[-1], w[-1], ends, [wy(-y) for y in edges]
    def finish(tools, regions, step, away, uv, sink, bottom=None):
        place, flat, S, W_, ends, bends = tools; lines = [[(S * k / 40, v) for k in range(41)] for v in bends]; n = round(ends[0][0] / step); top = [(ends[0][0] * k / n, 0) for k in range(n)]; n = round(ends[-1][0] / step)
        base = bottom if bottom else [(ends[-1][0] * (1 - k / n), W_) for k in range(1, n + 1)]
        two = top + ends + base + [(0, base[-1][1] * (1 - k / 24)) for k in range(1, 24)]; look = {}
        for p in two: look[tuple(place(*p))] = p
        panel(m, [tuple(place(*p)) for p in two], lambda p: look.get(tuple(p)) or (0, min(((abs(place(0, v)[1] - p[1]) + abs(place(0, v)[2] - p[2])), v) for v in (W_ * k / 400 for k in range(401)))[1]), place, regions, lines, step, away, uv, sink=sink); return [place(*p) for p in base], [place(*p) for p in ends]
    # Front
    Z0, YC, R = FA; fr = bumper(K.FRONT_PATH, K.FRONT_PROFILE, K.FRONT_FLUSH, .70, K.FRONT_LEAN, lambda y: -math.sqrt(max(R * R - (y - YC) ** 2, 0)) + .002, (.496, .484, .466, .449, .436, .250, .234, .221, .208)); F = lambda pts: [fr[1](*p) for p in pts]
    intake = F(rounded([(-.015, .435), (.405, .435), (.428, .418), (.421, .372), (.392, .312), (.352, .258), (.325, .246), (-.015, .247)], [0, 0, .008, .02, .03, .02, .02, 0])); intake = [(u if p[0] > 0 else -.02, v) for (u, v), p in zip(intake, rounded([(-.015, .435), (.405, .435), (.428, .418), (.421, .372), (.392, .312), (.352, .258), (.325, .246), (-.015, .247)], [0, 0, .008, .02, .03, .02, .02, 0]))]
    amber = F(rounded([(.600, .426), (.778, .426), (.786, .414), (.784, .374), (.777, .366), (.630, .369)], [.005, .006, .006, .006, .006, .008])); surround = F(rounded([(.585, .433), (.786, .433), (.795, .415), (.792, .366), (.780, .358), (.620, .361)], .008))
    side_in = F(rounded([(.612, .356), (.774, .357), (.764, .332), (.742, .303), (.712, .281), (.676, .266), (.636, .264), (.622, .284)], [.006, .012, .01, .015, .015, .015, .012, .015]))
    nose_c = lambda p: (p[0] * .75, .34, p[2] + .35)
    sinkf = lambda p: V((-p[0] * .55, 0, 1)).normalized()
    low_f, end_f = finish(fr, [Region("paint", intake, mesh, .065, "paint", lambda p: (p[0] * .985, p[1], -.775 + .12 * p[0] ** 2)), Region("well", surround), Region("amber", amber), Region("well", side_in, None, .055, "paint")], .06, nose_c, on("front"), sinkf)
    st = [((-.133 + .252 * k / 3), y) for k in range(4) for y in (.4955, .4765)]                                     # white sticker on the shelf
    for k in range(3): f = [fr[0](fr[1](abs(x), y)[0], fr[1](abs(x), y)[1]) for x, y in (st[2 * k], st[2 * k + 2], st[2 * k + 3], st[2 * k + 1])]; f = [(math.copysign(p[0], x), p[1] + .002, p[2] - .002) for p, (x, _) in zip(f, (st[2 * k], st[2 * k + 2], st[2 * k + 3], st[2 * k + 1]))]; m.face("paint", f, (0, .3, 0), uv=[spread(STICKER, 1 - (k + a) / 3, b) for a, b in ((0, 1), (1, 1), (1, 0), (0, 0))])
    seamline = [fr[0](fr[1](.300, y)[0], fr[1](.300, y)[1]) for y in (.236, .222, .208, .198)]
    for a, b in zip(seamline, seamline[1:]): f = [(a[0] - .003, a[1], a[2] - .003), (a[0] + .003, a[1], a[2] - .003), (b[0] + .003, b[1] - .001, b[2] - .003), (b[0] - .003, b[1] - .001, b[2] - .003)]; both(m, "seam", f, lambda p: (p[0], .35, 0))
    cx, cy, cr = .512, .326, .109; axis = V((.27, .03, -.963)).normalized(); side_ = V((axis.z, 0, -axis.x)).normalized() * -1; upv = side_.cross(axis) * -1; upv = upv if upv.y > 0 else -upv; n = 24   # covers over the lamp holes
    spot = V(fr[0](*fr[1](cx, .30))); c0 = V((cx, cy, spot.z - .010)); ring = lambda r, o: [tuple(c0 + axis * o + side_ * (r * math.cos(math.tau * (i + .5) / n)) + upv * (r * math.sin(math.tau * (i + .5) / n))) for i in range(n)]
    rows = [ring(cr + .0025, -.06), ring(cr + .0025, .004), ring(cr - .001, .005), ring(cr - .005, .012)]
    for a, b in zip(rows, rows[1:]):
        for i in range(n): j = (i + 1) % n; both(m, "seam" if a in rows[:2] else "paint", [a[i], a[j], b[j], b[i]], lambda p: tuple(c0 - axis * .05), on("front"))
    both(m, "paint", rows[-1], lambda p: tuple(c0 - axis), on("front"))
    # Tray under the bumper, and the way back to the floor
    tray = lambda p, dy, o: (p[0] * .955, p[1] - dy, p[2] + o)
    for a, b in zip(low_f, low_f[1:]): both(m, "black", [tray(a, 0, .012), tray(b, 0, .012), tray(b, .036, .022), tray(a, .036, .022)], lambda p: (p[0] * .5, .2, 0)); both(m, "well", [tray(a, .036, .022), tray(b, .036, .022), (b[0] * .955, .157, -.40), (a[0] * .955, .157, -.40)], lambda p: (p[0], 1, p[2])); both(m, "well", [a, b, tray(b, 0, .012), tray(a, 0, .012)], lambda p: (p[0], 1, p[2]))
    e = low_f[0]; both(m, "well", [e, tray(e, 0, .012), tray(e, .036, .022), (e[0], .157, FA[0] - .33)], lambda p: (0, .2, -.5))
    # Rear
    low_y = smooth([(0, .340), (.220, .339), (.295, .335), (.400, .331), (.436, .322), (.487, .296), (.534, .272), (.632, .264), (.731, .258), (.828, .246), (.875, .240)])
    rend = smooth([(.215, 2.962), (.224, 2.959), (.30, 2.935), (.40, 2.902), (.47, 2.868), (.53, 2.835), (.590, 2.802)])
    rr = bumper(K.REAR_PATH, K.REAR_PROFILE, K.REAR_FLUSH, .74, smooth([(.215, .030), (.24, .024), (.33, .008), (.47, .0), (.59, .0)]), rend, (.582, .570, .552, .530, .490, .380, .330))
    xs = (.79, .75, .70, .65, .60, .56, .52, .49, .465, .44, .41, .37, .30, .22, .14, .07, 0); bottom = [rr[1](x, low_y(x)) for x in xs]; k_ = next(i for i, p in enumerate(rr[4]) if K.REAR_PROFILE and rr[0](*p)[1] < low_y(.82) + .008)
    rr = (*rr[:4], rr[4][:k_], rr[5]); G = lambda pts: [rr[1](*p) for p in pts]
    groove = band(G([(.855, .486), (.821, .483), (.780, .477), (.734, .471), (.680, .464), (.627, .459), (.560, .456)]), .008)
    recess = [(u if u > .001 else -.02, v) for u, v in G([(0, .478), (.292, .478), (.272, .340), (0, .340)])]
    low_r, end_r = finish(rr, [Region("seam", groove), Region("paint", recess, on("rear"), .018, "paint")], .06, lambda p: (p[0] * .8, .42, p[2] - .35), on("rear"), lambda p: V((0, 0, -1)), bottom)
    for a, b in zip(low_r, low_r[1:]): f = lambda p: (p[0] * .985, max(p[1], .345), p[2] - .015); both(m, "well", [a, b, f(b), f(a)], lambda p: (p[0] * 1.5, .3, p[2] + .5))      # its inner side
    pz = 3.441 - .010; m.face("paint", [(-.268, .366, pz), (.236, .366, pz), (.236, .474, pz + .003), (-.268, .474, pz + .003)], (0, .4, 3), uv=PLATE_R)
    for a, b in (((-.268, .366), (.236, .366)), ((-.268, .474), (.236, .474)), ((-.268, .366), (-.268, .474)), ((.236, .366), (.236, .474))): m.face("black", [(*a, pz), (*b, pz), (*b, pz - .015), (*a, pz - .015)], (-.016, .42, pz))
    # From the bumpers' ends into the wheel arches
    for ends, z_ in ((end_f, FA[0]), (end_r, RA[0])):
        for a, b in zip(ends, ends[1:]):
            for far in (-3, 1): both(m, "well", [a, b, (.42, b[1], b[2]), (.42, a[1], a[2])], lambda p, z_=z_, far=far: (.7, p[1], z_ + (z_ - p[2]) * far))      # seen from the wheel and from underneath

    # --- Wheel wells and floor ---
    for rows, z0 in ((arch_f, 0), (arch_r, RA[0])):
        lipin = [(p[0] - .022, p[1], p[2]) for p in rows]
        for a, b, c, d in zip(rows, rows[1:], lipin, lipin[1:]):
            both(m, "paint", [a, b, d, c], lambda p, z0=z0: (p[0], 2 * p[1] - AY, 2 * p[2] - z0), flank); both(m, "well", [c, d, (.42, d[1], d[2]), (.42, c[1], c[2])], lambda p, z0=z0: (p[0], 2 * p[1] - AY, 2 * p[2] - z0))
        both(m, "well", [(.42, .16, lipin[0][2])] + [(.42, p[1], p[2]) for p in lipin] + [(.42, .16, lipin[-1][2])], lambda p: (0, .4, p[2]))
    yf = .158
    for x, a, b in ((.80, -.42, -.345), (.42, -.345, .345), (.775, .345, 2.165), (.42, 2.165, 2.96)): both(m, "well", [(0, yf, a), (x, yf, a), (x, yf, b), (0, yf, b)], lambda p: (0, 1, p[2]))
    for z, s in ((.345, -1), (2.165, 1)): both(m, "well", [(.42, yf, z), (.80, yf, z), (.80, SILL + .02, z), (.42, SILL + .02, z)], lambda p, s=s: (.6, .2, p[2] - s))

    # Under the tail: a dark ceiling behind the rear axle, closed towards the wheels
    both(m, "well", [(0, .345, 2.96), (.83, .345, 2.96), (.80, .345, 3.18), (.70, .345, 3.28), (.60, .345, 3.35), (.36, .345, 3.40), (0, .345, 3.41)], lambda p: (p[0], 1, p[2])); both(m, "well", [(0, yf, 2.96), (.42, yf, 2.96), (.42, .345, 2.96), (0, .345, 2.96)], lambda p: (p[0], .25, 2.5))
    both(m, "well", [(.42, .157, -.372), (.80, .157, -.372), (.826, .20, -.362), (.42, .20, -.362)], lambda p: (p[0], .18, -1)); both(m, "well", [(.42, .157, -.372), (.80, .157, -.372), (.826, .20, -.362), (.42, .20, -.362)], lambda p: (p[0], .18, 1))
    for z0, z1, top_ in ((-.372, -.310, .52), (2.785, 2.962, .592)): both(m, "well", [(.42, yf, z0), (.42, yf, z1), (.42, top_, z1), (.42, top_, z0)], lambda p: (0, .3, p[2]))       # inner walls as far as the bumpers
    for z0, z1 in ((.345, .50), (2.06, 2.165)): a, b = K.side_at(z0, SILL), K.side_at(z1, SILL); both(m, "well", [a, b, (.775, yf, z1), (.775, yf, z0)], lambda p: (p[0], 1, p[2]))      # between floor and flank, before and behind the skirts

    # --- Sill skirts ---
    stations = [(.50, 0), (.56, .55), (.68, .92), (.90, 1), (1.20, 1), (1.50, 1), (1.72, 1), (1.86, .85), (1.98, .5), (2.06, 0)]
    def skirt_at(z, k):
        inner = [K.side_at(z, y) for y in (.276, .262, .238, .205, .180)]; out = [(.796, .274), (.838, .260), (.852, .238), (.850, .204), (.834, .180)]
        return [(p[0] - .006 + (max(x, p[0] + .004) - p[0] + .006) * k, p[1] + (y - p[1]) * k, z) for p, (x, y) in zip(inner, out)] + [(.755, yf - .012, z)]
    rows = [skirt_at(*s) for s in stations]
    for a, b in zip(rows, rows[1:]):
        for i in range(5): both(m, "paint", [a[i], a[i + 1], b[i + 1], b[i]], lambda p: (.62, .23, p[2]), flank)

    # --- Rear wing in one piece: end plates, blade, and a lip along the edge of the boot ---
    lean = lambda y: .672 - .484 * (min(max(y, .945), 1.186) - .96); th = .034
    plate = [(2.918, .962), (2.914, .984), (2.950, 1.030), (3.022, 1.103), (3.082, 1.150), (3.128, 1.178), (3.170, 1.189), (3.260, 1.191), (3.345, 1.190), (3.352, 1.178), (3.338, 1.150), (3.312, 1.105), (3.262, 1.050), (3.220, 1.005), (3.212, .975), (3.222, .950), (3.08, .945), (2.95, .950)]
    out_ = [(lean(y), y, z) for z, y in plate]; bevel = [(lean(y) - .006, y + (.005 if y > 1.1 else 0), z) for z, y in plate]; in_ = [(lean(y) - th, y, z) for z, y in plate]; c_ = (.61, 1.07, 3.12)
    sponsor = lambda p, s: spread(SPONSOR if s < 0 else SPONSOR_R, clamp((p[2] - 2.910) / .445) if s < 0 else clamp(1 - (p[2] - 2.910) / .445), clamp((p[1] - .940) / .255))
    from mathutils.geometry import tessellate_polygon
    for t in tessellate_polygon([[V((z, y, 0)) for z, y in plate]]): both(m, "paint", [out_[i] for i in t], lambda p: (0, .9, p[2]), sponsor); both(m, "paint", [in_[i] for i in t], lambda p: (2, 1.4, p[2]), flank)
    for i in range(len(plate)): j = (i + 1) % len(plate); both(m, "paint", [out_[i], out_[j], in_[j], in_[i]], lambda p: c_, flank)
    blade = [(3.160, 1.148), (3.166, 1.157), (3.200, 1.170), (3.270, 1.181), (3.344, 1.189), (3.346, 1.180), (3.270, 1.163), (3.200, 1.147)]
    for i in range(len(blade)): j = (i + 1) % len(blade); f = lambda q: (lean(q[1]) - th * .6, q[1], q[0]); both(m, "paint", [(0, blade[i][1], blade[i][0]), f(blade[i]), f(blade[j]), (0, blade[j][1], blade[j][0])], lambda p: (p[0], 1.166, 3.26), on("top"))
    lipz = smooth([(0, 0), (.20, -.005), (.371, -.018), (.48, -.040), (.56, -.066), (.65, -.084)])
    prof = [(3.165, .953), (3.180, .966), (3.250, .978), (3.290, .988), (3.302, .984), (3.306, .964), (3.302, .944)]; xs = (0, .12, .24, .36, .46, .54, .600, .650)
    row = lambda x: [(x, y, z + lipz(x)) for z, y in prof]
    for a, b in zip(xs, xs[1:]):
        for p, q_, r_, s_ in zip(row(a), row(b), row(b)[1:], row(a)[1:]): both(m, "paint", [p, q_, r_, s_], lambda p: (p[0], .966, 3.235 + lipz(p[0])), on("top"))
        both(m, "paint", [row(a)[0], row(b)[0], row(b)[-1], row(a)[-1]], lambda p: (p[0], 1.2, p[2]), on("top"))
    both(m, "paint", row(.650), lambda p: (0, .96, 3.1), on("top"))

    # --- Roof: two scoops with raised lids side by side, aerials ---
    lid_ = [(.118, 1.173, 1.358), (.365, 1.194, 1.346), (.342, 1.378, 1.327), (.119, 1.378, 1.337)]
    def T3(u, v, d=0):
        """A point of the lid: u across, v from front to back, d below its top. It never dips into the roof."""
        a, c = ([lid_[i][k] + (lid_[j][k] - lid_[i][k]) * u for k in range(3)] for i, j in ((0, 1), (3, 2))); x, z, y = (a[k] + (c[k] - a[k]) * v for k in range(3))
        return (x, max(y + .010 * math.sin(math.pi * v) + d, K.roof_y(x, z) + (.006 if d == 0 else .003)), z)
    vs = (0, .33, .67, 1)
    for v0, v1 in zip(vs, vs[1:]):
        both(m, "paint", [T3(0, v0), T3(1, v0), T3(1, v1), T3(0, v1)], lambda p: (p[0], 1, p[2]), on("top")); both(m, "well", [T3(0, v0, -.008), T3(1, v0, -.008), T3(1, v1, -.008), T3(0, v1, -.008)], lambda p: (p[0], 2, p[2]))
        for u in (0, 1): both(m, "paint", [T3(u, v0), T3(u, v1), T3(u, v1, -.008), T3(u, v0, -.008)], lambda p: (.24, p[1], p[2]), on("top"))
    for v in (0, 1): both(m, "paint", [T3(0, v), T3(1, v), T3(1, v, -.008), T3(0, v, -.008)], lambda p, v=v: (p[0], p[1], 1.27), on("top"))
    g = lambda x, z: (x, K.roof_y(x, z) + .002, z)
    for x0, z0, x1, z1 in ((.140, 1.225, .140, 1.372), (.340, 1.235, .322, 1.372)):
        u0_, u1_ = (.09, .90) if x0 < .2 else (.90, .91); both(m, "paint", [g(x0, z0), g(x1, z1), T3(.09 if x0 < .2 else .90, .98, -.008), T3(.09 if x0 < .2 else .90, .10, -.008)], lambda p: (.24, p[1], p[2]), on("top"))
    both(m, "well", [g(.140, 1.215), g(.338, 1.224), T3(.90, .16, -.008), T3(.09, .16, -.008)], lambda p: (p[0], 1.3, 2))
    for z, r_ in ((1.19, .011), (1.755, .012)): y = K.roof_y(0, z); m.tube("black", (0, y + .007, z), (0, y + .016, z), r_ * 2, r_ * 1.5, 8, cap="black"); m.tube("metal" if z > 1.5 else "black", (0, y + .01, z), (0, y + .075, z + .004), r_, r_ * .5, 7); m.tube("black", (0, y + .07, z + .004), (0, y + .52, z + .05), .003, .0015, 4)
    y = K.roof_y(.02, 2.155); m.tube("metal", (.02, y + .005, 2.155), (.02, y + .016, 2.157), .040, .038, 12, cap="white")   # lamp for the helicopter

    # --- Mirrors: carbon shells with their point at the corner of the window ---
    N_ = 12; dz_ = -.028; shells = [(.782, .768, .940, .053, .079), (.768, .768, .940, .057, .084), (.725, .766, .936, .056, .082), (.675, .757, .922, .046, .069), (.630, .745, .900, .031, .048), (.595, .735, .878, .016, .026), (.575, .728, .866, .005, .008)]
    clear = lambda x, y, z: (max(x, K.cabin_x(z, y) + .008) if z > .45 else x, y, z)                     # nothing of them reaches into the cabin
    rows = [[clear(cx_ + rx * math.cos(math.tau * i / N_), cy_ + ry * math.sin(math.tau * i / N_) + rx * .25 * math.cos(math.tau * i / N_), z) for i in range(N_)] for z, cx_, cy_, rx, ry in ((q_[0] + dz_, *q_[1:]) for q_ in shells)]
    for a, b in zip(rows, rows[1:]):
        for i in range(N_): j = (i + 1) % N_; both(m, "black", [a[i], a[j], b[j], b[i]], lambda p: (.752, .92, p[2] + .02))
    both(m, "black", rows[0], lambda p: (p[0], p[1], 0)); both(m, "mirror", [(.768 + (x - .768) * .84, .940 + (y - .940) * .84, z + .002) for x, y, z in rows[0]], lambda p: (p[0], p[1], 0)); m.box("black", (.742, .855, .60), (.775, .885, .74), True, .6)

    # --- Exhaust, mud flaps, wipers ---
    for a, b, ra, rb in (((.300, .262, 3.02), (.318, .258, 3.30), .044, .044), ((.318, .258, 3.30), (.345, .252, 3.475), .044, .041)): m.tube("alu", a, b, ra, rb, 14)
    m.mouth("alu", (.318, .258, 3.30), (.345, .252, 3.475), .037, .041, 14); m.tube("metal", (.3165, .2583, 3.284), (.3205, .2574, 3.317), .0468, .0468, 14, cap="metal")   # a clamp over the bend
    m.mudflap((.600, .330, .395), (.880, .330, .395), (.888, .044, .425), (.590, .056, .425), free=.225); m.mudflap((.600, .330, 2.925), (.885, .330, 2.925), (.893, .064, 2.945), (.590, .076, 2.945), free=.262)
    def screen(x, y):
        """The spot on the windscreen at this width and height, a finger's breadth in front of it."""
        t = clamp((y - .872) / .40); r = K.screen(t); k = min(abs(x), r[-1][0]); a, b = next((a, b) for a, b in zip(r, r[1:]) if k <= b[0] + 1e-9); f = (k - a[0]) / (b[0] - a[0]); return (x, y, a[2] + (b[2] - a[2]) * f - .022)
    for x, d in ((.03, .54), (-.55, .54)):                                                               # wipers
        w = [screen(x, .889), screen(x, .876), screen(x + d, .912), screen(x + d, .922)]; m.face("black", [w[0], w[1], w[2]], (0, .5, 1), both=True); m.face("black", [w[0], w[2], w[3]], (0, .5, 1), both=True)
    print("WELDED", weld(m), "corners")
    return m


def wheel(R=.755):
    """Gold six-spoke Speedline. Radius 1 and width 1; the game scales it to the fitted tyre. Outer face at +x. R: rim against tyre."""
    m = Mesh(); N = 32; tau = math.tau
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
    m.box("fan", (.112, -.18, R * .48), (.23, .18, R * .90))                                             # caliper
    at = lambda x, r, a, w: (x, r * math.cos(a) - w * math.sin(a), r * math.sin(a) + w * math.cos(a)); f = R / .755
    # Six spokes that taper outwards from a broad domed hub and widen again where they meet the rim. (radius, half width, x)
    shape = [(.262 * f, .151 * f, .372), (.36 * f, .116 * f, .392), (.48 * f, .094 * f, .412), (.60 * f, .086 * f, .428), (R - .075, .092 * f, .440), (R - .044, .125 * f, .446)]
    for i in range(6):
        a = tau * (i + .5) / 6; rows = [[at(x, r, a, s * w) for s in (-1, 1)] for r, w, x in shape]
        for p, q in zip(rows, rows[1:]):
            m.face("rim", [p[0], p[1], q[1], q[0]], toward([p[0], p[1], q[1], q[0]]))
            for s in (0, 1): u, v = p[s], q[s]; m.face("rim", [u, v, (v[0] - .16, *v[1:]), (u[0] - .16, *u[1:])], at(.3, math.hypot(*u[1:]), a, 0))
    dome = [(.372, .302 * f), (.400, .262 * f), (.425, .200 * f), (.432, .120 * f)]
    for (x0, r0), (x1, r1) in zip(dome, dome[1:]):
        A, B = ring(x0, r0, 24, .5), ring(x1, r1, 24, .5)
        for i in range(24): j = (i + 1) % 24; m.face("rim", [A[i], A[j], B[j], B[i]], (-.5, 0, 0))
    m.face("rim", ring(.432, .120 * f, 24, .5), (-1, 0, 0)); m.disc("well", (.4335, 0, 0), .056 * f, (1, 0, 0), 12)
    for k in range(5): a = tau * k / 5; c = (.150 * f * math.cos(a), .150 * f * math.sin(a)); m.disc("well", (.4335, *c), .034 * f, (1, 0, 0), 8); m.tube("metal", (.40, *c), (.452, *c), .019 * f, .017 * f, 6, cap="metal")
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
    car, whl, gravel = body().build("Impreza"), wheel().build("ImprezaWheel", 25), wheel(.645).build("ImprezaWheelGravel", 25)
    gravel.hide_render = True
    for ob, name in ((gravel, "impreza_wheel_gravel"), (car, "impreza"), (whl, "impreza_wheel")): export(ob, os.path.join(models, name + ".glb"))
    report(find_holes(car, 1.27)); report_flicker("Impreza", find_flicker(car)); report_flicker("wheel", find_flicker(whl))
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args: preview(args[0], whl, WHEELS, SHOTS)
