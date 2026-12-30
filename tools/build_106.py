"""Builds the Peugeot 106 Rallye 1.3 (Group A, 1994) and its wheels. Run with Blender:
     blender -b --factory-startup -P tools/build_106.py -- [preview_folder]
Coordinates are the game's: x right, y up, z backwards, in metres, with the front axle at z = 0 and the ground at y = 0.
The surfaces are in p106_shape.py. The outlines cut out of them here (windows, lamps, openings, doors) were traced on the photos in
reference/106/photos through the same cameras; tools/match_photos.py lays the finished car over the photos to check it.
Heights in this file are those of the measuring frame; the last step of body() lowers the car by DROP.
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
from carkit import find_flicker, find_holes, preview, report, report_flicker
from patchkit import Region, band, both, dense, panel, rounded, weld
import p106_shape as K
from shapekit import clamp, lerp, smooth

PX, SIZE = 400, 2048            # livery texture: pixels per metre, and its side length. tools/paint_106.py uses the same layout.
X0, TOPY, W, HALF = .68, 1.40, 1440, .82   # metres in front of the axle, highest point, length of the car in pixels, half its width in metres
BASE = 2.385

def livery_uv(panel, p):
    """Where a point on the car (heights of the measuring frame) lands on the livery texture. Panels: left, right, top, front, rear."""
    along = (p[2] + X0) * PX; x, y = p[0], p[1]
    u, v = {"left": (along, (TOPY - y) * PX), "right": (W - along, 472 + (TOPY - y) * PX), "top": (along, 944 + (x + HALF) * PX),
            "front": ((HALF - x) * PX, 1602 + (.75 - y) * PX), "rear": (660 + (x + HALF) * PX, 1602 + (1.36 - y) * PX)}[panel]
    if panel == "front": v = min(max(v, 1603), 1806)
    if panel in ("left", "right"): lo = 0 if panel == "left" else 472; v = min(max(v, lo + 1), lo + 470)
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
BANNER, HEADLAMP, INDICATOR = cell(1444, 0, 600, 80), cell(1444, 90, 300, 110), cell(1750, 90, 120, 110)
TAILLAMP, BADGE, FOG, CREW = cell(1444, 210, 280, 144), cell(1750, 210, 80, 96), cell(1880, 90, 160, 100), cell(1840, 210, 200, 110)
def spread(c, u, v): return c[0][0] + (c[1][0] - c[0][0]) * u, c[0][1] + (c[3][1] - c[0][1]) * v


def body():
    m = Mesh(paint_uv); m.shell = []        # numbers of the panels round the cabin; build_106_cockpit.py gives them an inner side
    S = K.SIDE; flat_side = lambda p: S.flat(p[2], p[1]); from_side = S.place; q = lambda loop: [S.flat(*p) for p in loop]
    core = lambda p: (p[0] * .5, .50, min(max(p[2], -.15), 2.5)); inward = lambda p: V((-1, 0, 0))

    # --- Lines that two panels share ---
    PZ = (.450, .470, .547, .656, .766, .877, .970, 1.022, 1.040); pillar = [K.drip(z) for z in PZ]
    shut = [K.LIP[-1]] + [S.row(0, z) for z in (-.450, -.425, -.40, -.35, -.30, -.225, -.15, -.075, 0, .075, .15, .225, .30, .345, .385)] + [pillar[0]]
    belt = [pillar[0]] + [S.row(0, z) for z in (.52, .60, .72, .86, 1.0, 1.15, 1.30, 1.45, 1.60, 1.75, 1.90, 2.05, 2.20, 2.33, 2.44, 2.55, 2.63, 2.686)]
    nose_edge = [(x, y, K.nose_z(x, y)) for x, y in K.NOSE_EDGE]; wing_top = K.CORNER_TOP
    corner = [belt[-1]] + [K.tail(1, y) for y in (.838, .806, .775, .757, .73, .70, .67, .645, .622)]                    # where side and tail meet
    tail_edge = [K.drip(2.269)] + [(K.cabin_x(z, y), y, z) for z, y in K.TAIL_EDGE]
    lip3 = lambda L: [(x, y, z) for z, y, x in L]
    arch_f, arch_r = lip3(K.FRONT_LIP)[::-1], lip3(K.REAR_LIP[:12])[::-1]                                              # front: from the foot forwards; rear: from the bumper to the foot
    at_ = lambda z, y: S.at(z, y)
    bumper_f = [at_(z, .6055) for z in (-.25, -.288, -.32, -.36)]; bumper_r = lip3(K.REAR_LIP[12:])[::-1]
    foot_r, foot_f = [at_(z, y) for z, y in K.REAR_FOOT] + [at_(2.004, .285)], [at_(.358, .285)] + [at_(z, y) for z, y in K.FRONT_FOOT]
    sill = [at_(z, .285) for z in (1.90, 1.75, 1.60, 1.45, 1.30, 1.15, 1.0, .86, .72, .60, .50, .42)]
    middle = lambda k: sum((m.verts[i] for i in m.faces[k]), V((0, 0, 0))) / len(m.faces[k])

    # --- Flanks: doors with two creases, and the wing extensions of the Rallye, plastic mouldings with a raised edge ---
    SEAM = .006
    handle = rounded([(1.600, .846), (1.634, .846), (1.643, .800), (1.632, .728), (1.604, .720)], [.004, .012, .012, .014, .004])
    ring = lambda z, y, r, n: [(z + r * math.cos(math.tau * (k + .5) / n), y + r * math.sin(math.tau * (k + .5) / n)) for k in range(n)]
    lamp = rounded([(.283, .702), (.340, .705), (.340, .674), (.283, .672)], .004)
    lines = [[(-.44 + k * .085, h) for k in range(37)] for h in S.h[1:-1]] + [[(z, S.h[k] + s * .010) for z in (.45, .7, 1.0, 1.3, 1.6, 1.9)] for k in (4, 5) for s in (-1, 1)] + S.edges()
    outline = shut + belt[1:] + corner[1:] + bumper_r[1:] + arch_r + foot_r + sill + foot_f + arch_f + bumper_f + nose_edge[::-1] + wing_top[::-1]
    made = panel(m, outline, flat_side, from_side, [Region("seam", band(q(dense(K.DOOR, .10)), SEAM)), Region("paint", q(handle), flank, .016, "paint"), Region("metal", q(ring(1.551, .703, .012, 10))), Region("amber", q(lamp))],
                 lines, .080, core, flank, sink=inward)
    m.shell += [k for k in made if .33 < middle(k).z < 2.66 and middle(k).y > .23]
    m.sym("black", [at_(z, y)[:1] + (y, z) for z, y in ((1.606, .800), (1.622, .800), (1.620, .752), (1.606, .748))], (0, .77, 1.6)) # the catch inside the handle's recess

    # --- Cabin sides ---
    gf = [(.640, .899), (.640, .990), (.700, 1.044), (.800, 1.130), (.900, 1.212), (.960, 1.254), (1.020, 1.284), (1.090, 1.298), (1.300, 1.307), (1.522, 1.307), (1.524, .898)]
    gr = [(1.606, 1.309), (1.85, 1.305), (2.02, 1.294), (2.080, 1.277), (2.122, 1.240), (2.190, 1.122), (2.234, 1.030), (2.250, .970), (2.246, .930), (2.226, .911), (1.90, .904), (1.606, .899)]
    glass_f, glass_r = rounded(gf, [.006, .004, 0, 0, 0, 0, 0, 0, 0, .012, .008]), rounded(gr, [.012, 0, .01, .01, .01, 0, 0, .01, .01, .01, 0, .008])
    frame_f = [(.470, .876), (.485, .889), (.632, 1.006), (.694, 1.058), (.794, 1.144), (.894, 1.226), (.955, 1.269), (1.016, 1.299), (1.088, 1.313), (1.30, 1.321), (1.598, 1.322), (1.600, .876)]
    frame_r = rounded([(1.590, 1.322), (1.85, 1.319), (2.022, 1.308), (2.088, 1.290), (2.135, 1.248), (2.204, 1.128), (2.249, 1.034), (2.265, .972), (2.261, .924), (2.234, .8985), (1.90, .8925), (1.590, .888)], [0, 0, .01, .01, .01, 0, 0, .01, .012, .012, 0, 0])
    post = [(1.5915, .880), (1.5905, 1.10), (1.588, 1.340)]
    door_top = [(z, y - .008) for z, (_, y) in (K.PILLAR + K.RAIL[:3])] ; door_top = door_top + [(1.592, 1.342)]
    cab = lambda p: (p[2], p[1]); from_cab = lambda z, y: (K.cabin_x(z, y), y, z); cab_core = lambda p: (0, p[1] - .10, min(max(p[2], .9), 2.0)); rail = [K.drip(z) for z, _ in K.RAIL]
    made = panel(m, belt[::-1] + pillar[1:] + rail + tail_edge[1:], cab, from_cab, [Region("black", frame_f), Region("black", frame_r), Region("glass", glass_f), Region("glass", glass_r), Region("seam", band(door_top, .007)), Region("seam", band(post, .007))], (), .085, cab_core, flank)
    m.shell += [k for k in made if m.mats[k] != "glass"]
    lift = lambda z, y: (K.cabin_x(z, y) + .005, y, z); crew = [(1.76, .925), (2.02, .925), (2.02, 1.068), (1.76, 1.068)]          # what is stuck on the rear side window
    panel(m, [lift(*p) for p in dense(crew, .07, True)], cab, lift, [], (), .085, cab_core, lambda p, s: spread(CREW, clamp((p[2] - 1.76) / .26) if s < 0 else 1 - clamp((p[2] - 1.76) / .26), clamp((p[1] - .925) / .143)))
    edge = [K.screen(t)[-1] for t in (0, .035, .167, .333, .5, .667, .833, .965, 1)]; post_ = pillar    # front pillar between screen and door
    for a, b, c, d in zip(edge, edge[1:], post_, post_[1:]): m.shell += both(m, "paint", [a, b, d, c], lambda p: (0, .85, p[2] + .3), flank)

    # --- Roof, with the two channels that run along it ---
    high = lambda p: (p[0], 0, p[2]); flat_top = lambda p: (p[0], p[2])
    channel = band([(.455, .93), (.458, 1.10), (.458, 1.60), (.456, 2.28)], .007)
    m.shell += panel(m, K.SCREEN_TOP + [pillar[-1]] + rail + K.ROOF_REAR[-2::-1], flat_top, lambda x, z: (x, K.roof_y(x, z), z), [Region("seam", channel)], (), .10, high, on("top"))

    # --- Windscreen: rows of glass with a black edge, and the lettering across its top ---
    ts = [0, .035, .167, .333, .5, .667, .833, .965, 1]; rows = [K.screen(t) for t in ts]
    for (t0, a), (t1, b) in zip(zip(ts, rows), list(zip(ts, rows))[1:]):
        for i in range(len(a) - 1):
            part = lambda t: .80 - .18 * t; u, v = lerp(a[i], a[i + 1], part(t0)), lerp(b[i], b[i + 1], part(t1)); last = i == len(a) - 2; dark = "black" if t1 < .05 or t0 > .95 else "glass"
            for mat, f in ((dark, [a[i], u, v, b[i]] if last else [a[i], a[i + 1], b[i + 1], b[i]]), ("black", [u, a[i + 1], b[i + 1], v] if last else None)):
                if f: k = both(m, mat, f, lambda p: (0, .75, 1.5)); m.shell += k if mat == "black" else []
    for t0, t1 in ((.815, .833), (.833, .900), (.900, .962)):
        g = lambda r: r[:-1] + [lerp(r[-2], r[-1], .62)]; A, B = g(K.screen(t0)), g(K.screen(t1)); span = A[-1][0]
        for i in range(len(A) - 1):
            f = [A[i], A[i + 1], B[i + 1], B[i]]
            for s in (1, -1): m.face("paint", [(s * p[0], p[1] + .004, p[2] - .003) for p in f], (0, .75, 1.6), uv=[spread(BANNER, clamp(.5 - s * p[0] / span / 2), v) for p, v in zip(f, ((t0 - .815) / .147,) * 2 + ((t1 - .815) / .147,) * 2)])

    # --- Bonnet; behind it the dark hollow with the wipers ---
    cowl = [K.SCREEN_BASE[k] for k in range(len(K.SCREEN_BASE) - 1, -1, -1)]; hood = lambda x, z: (x, K.bonnet_y(x, z), z)
    gap = [(-.02, .165), (.22, .175), (.40, .212), (.53, .270), (.602, .322), (.640, .345), (.640, .470), (-.02, .50)]
    side_ = lambda z: S.row(0, z)[0]
    lid = [(.609, -.457)] + [(side_(z) - .004, z) for z in (-.44, -.40, -.30, -.15, 0, .15, .25)] + [(.652, .300), (.640, .318), (.602, .318)]
    valley = [(.343, -.462), (.387, -.342), (.431, -.210), (.476, -.069), (.508, .045), (.540, .175)]
    panel(m, K.LIP + shut[1:] + cowl, flat_top, hood, [Region("black", gap), Region("seam", band(lid, .007)), Region("seam", band(valley, .0035))], [[(x, z + .010) for x, _, z in K.LIP], [(x, z + .026) for x, _, z in K.LIP], [(x, z + .055) for x, _, z in K.LIP]], .080, high, on("top"))
    for x in (.225,): m.tube("black", (x, .922, .136), (x, .931, .134), .006, .005, 6, True, cap="black")                             # washer jets
    y = K.bonnet_y(.53, -.40); m.tube("metal", (.505, y + .004, -.415), (.565, y - .001, -.405), .010, .008, 7, True, cap="metal"); m.tube("metal", (.545, y - .010, -.410), (.545, y + .012, -.412), .016, .014, 8, True, cap="metal")   # catches

    # --- Nose: lamps, indicators and the slats with the badge ---
    flat_nose = lambda p: (p[0], p[1]); N = lambda x, y: (x, y, K.nose_z(x, y)); ahead = lambda p: (p[0] * .75, p[1] - .02, p[2] + 1)
    base = [N(x, y) for x, y in ((0, .605), (.10, .605), (.20, .605), (.31, .604), (.42, .601), (.52, .599), (.60, .599), (.66, .599))] + [N(.722, .599)]
    head = rounded([(.360, .7075), (.603, .7105), (.596, .6045), (.45, .6055), (.324, .6085), (.314, .621), (.336, .668)], [.008, .004, .004, 0, .006, .006, 0])
    blink = rounded([(.611, .7105), (.686, .7075), (.706, .693), (.7145, .645), (.717, .6045), (.604, .6045)], [.004, .008, .006, 0, .004, .004])
    casing = [(.352, .7125), (.50, .7142), (.612, .716), (.690, .7125), (.708, .7015), (.720, .640), (.7215, .5995), (.52, .5995), (.31, .6045), (.306, .622), (.330, .670)]
    glow = lambda c, x0, x1: lambda p, s: spread(c, clamp((x1 - abs(p[0])) / (x1 - x0)) if s > 0 else clamp((abs(p[0]) - x0) / (x1 - x0)), clamp((p[1] - .602) / .110))
    slats = [Region("seam", [(-.02, y - .002), (x, y - .002), (x + .002, y + .002), (-.02, y + .002)]) for y, x in ((.690, .338), (.668, .327), (.646, .315))]
    m_ = panel(m, K.LIP + K.CORNER_TOP + nose_edge + base[::-1], flat_nose, N, [*slats, Region("well", [(-.02, .600), (.312, .600), (.308, .616), (-.02, .616)]), Region("black", casing), Region("lens", head, glow(HEADLAMP, .312, .602)), Region("paint", blink, glow(INDICATOR, .603, .718), .0, "black")], (), .065, ahead, on("front"))
    z = lambda y: K.nose_z(0, y) - .005; bad = [(-.030, .628), (.030, .628), (.036, .704), (-.036, .704)]
    m.face("paint", [(x, y, z(y)) for x, y in bad], (0, .66, 1), uv=[spread(BADGE, .5 - x / .072, (y - .628) / .076) for x, y in bad])
    for (x0, y0), (x1, y1) in zip(bad, bad[1:] + bad[:1]): m.face("black", [(x0, y0, z(y0)), (x1, y1, z(y1)), (x1, y1, z(y1) + .012), (x0, y0, z(y0) + .012)], (0, .666, -.6))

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
        us = [B.ends[0][0] * (.42 + .58 * k / 9) for k in range(10)]                                                                            # the ledge round the corners, reaching under the lamps and wings
        def under(u): (x, y, z), (xa, _, za), (xb, _, zb) = B.place(u, 0), B.place(u - .02, 0), B.place(min(u + .02, B.S), 0); l = math.hypot(xb - xa, zb - za); return (x - abs(zb - za) / l * .080, y, z - B.sign * abs(xb - xa) / l * .080)
        for a, b in zip(us, us[1:]): both(m, "paint", [B.place(a, 0), B.place(b, 0), under(b), under(a)], lambda p: (p[0], 0, p[2]), on("top"))
        edge = [B.place(*p) for p in [B.ends[-1]] + low]; back = lambda p, y: (p[0] * .95, y, p[2] - B.sign * .05)                              # a dark sheet behind it, for looks through the wheel arches
        for a, b in zip(edge, edge[1:]): both(m, "well", [back(a, a[1] + .012), back(b, b[1] + .012), back(b, .598), back(a, .598)], lambda p: (p[0], p[1], p[2] + B.sign))
        return edge, [B.place(*p) for p in B.ends]
    def strip_(B, y0, y1, u1):
        """The coloured rubbing strip: a band between two heights, from the middle to a slanted end."""
        v0, v1 = B.flat(.2, y0)[1], B.flat(.2, y1)[1]; return [(-.02, v0)] + [(u1 * k / 14, v0) for k in range(1, 14)] + [(u1 - .010, v0), (u1, v1)] + [(u1 * k / 14, v1) for k in range(13, 0, -1)] + [(-.02, v1)]
    B = K.FRONT; G = lambda pts: [B.flat(*p) for p in pts]; u_end = lambda B, z: min((abs(B.way(B.S * k / 400)[1] - z), B.S * k / 400) for k in range(200, 401))[1]
    slot = G(rounded([(-.02, .418), (.395, .418), (.420, .398), (.400, .374), (-.02, .374)], [0, .01, .01, .01, 0])); fogs = G(rounded([(.490, .407), (.630, .405), (.636, .339), (.494, .339)], .012)); fogin = G(rounded([(.500, .399), (.621, .397), (.626, .347), (.504, .347)], .010))
    board = G(rounded([(-.02, .541), (.268, .541), (.262, .425), (-.02, .425)], [0, .008, .008, 0]))
    into = lambda p: V((-p[0] * .25, 0, 1)).normalized(); nose_c = lambda p: (p[0] * .72, .42, p[2] + .35)
    fog_uv = lambda p, s: spread(FOG, clamp((abs(p[0]) - .497) / .129), clamp((p[1] - .347) / .051))
    low_f, end_f = finish(B, [Region("belt", strip_(B, .578, .560, u_end(B, -.300))), Region("well", slot, None, .035, "paint"), Region("seam", band(board + board[:1], .004)), Region("black", fogs), Region("lens", fogin, fog_uv)], range(1, 11), .06, nose_c, on("front"), into)
    P = lambda x, y, o=0.0: (lambda p: (p[0], p[1], p[2] + o))(B.place(*B.flat(x, y)))
    x0, y0, z0 = P(.395, .398, .004); m.tube("belt", (x0 - .022, y0 - .010, z0 - .020), (x0 + .022, y0 - .010, z0 - .020), .007, .007, 6); m.tube("belt", (x0 - .022, y0 - .010, z0 - .020), (x0 - .016, y0, z0 + .03), .006, .006, 6); m.tube("belt", (x0 + .022, y0 - .010, z0 - .020), (x0 + .016, y0, z0 + .03), .006, .006, 6)   # tow eye
    yf = .185                                                                                                                                 # black lip, then a tray back to the floor
    for a, b in zip(low_f, low_f[1:]):
        t, w = (lambda p: (p[0] * .985, p[1] - .024, p[2] + .006 + .02 * (p[0] > .70))), (lambda p: (p[0] * .93, yf, -.36))
        both(m, "black", [a, b, t(b), t(a)], lambda p: (p[0] * .72, .35, p[2] + .35)); both(m, "well", [t(a), t(b), w(b), w(a)], lambda p: (p[0], 1, p[2])); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0] * 1.3, .2, p[2] - .5))
        both(m, "well", [t(a), t(b), w(b), w(a)], lambda p: (p[0], -1, p[2]))
    B = K.REAR; R_ = lambda pts: [B.flat(*p) for p in pts]
    plate = R_(rounded([(-.02, .556), (.300, .556), (.282, .418), (-.02, .418)], [0, .014, .012, 0])); field = R_(rounded([(-.02, .544), (.262, .544), (.262, .432), (-.02, .432)], [0, .006, .006, 0]))
    low_r, end_r = finish(B, [Region("belt", strip_(B, .592, .574, u_end(B, 2.625))), Region("seam", band(plate + plate[:1], .005)), Region("paint", field, on("rear"), .012, "paint")], range(1, 11), .06, lambda p: (p[0] * .78, .45, p[2] - .35), on("rear"), lambda p: V((0, 0, -1)))
    for a, b in zip(low_r, low_r[1:]): t = lambda p: (p[0] * .97, .315, p[2] - .030); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0] * 1.5, .3, p[2] + .5)); both(m, "well", [a, b, t(b), t(a)], lambda p: (p[0] * .5, 1, p[2] - .5))
    for ends, z0 in ((end_f, 0), (end_r, BASE)):                                                                                              # from the bumpers' ends into the wheel arches
        for a, b in zip(ends, ends[1:]):
            for far in (-3, 1): both(m, "well", [a, b, (.42, b[1], b[2]), (.42, a[1], a[2])], lambda p, z0=z0, far=far: (.7, p[1], z0 + (z0 - p[2]) * far))

    # --- Tail: one sloping door with its window, lamps wrapping round the corners ---
    rim_ = {tuple(p): (1.0, p[1]) for p in corner + tail_edge}
    top_u = [(K.tail_u(x, 1.309), y) for x, y, _ in K.ROOF_REAR]; rim_ |= {tuple(p): (min(k[0], 1), k[1]) for p, k in zip(K.ROOF_REAR, top_u)}
    flat_tail = lambda p: rim_.get(tuple(p)) or (K.tail_u(p[0], p[1]) if p[0] > 1e-6 else 0.0, p[1]); T = lambda pts: [(K.tail_u(x, y) if x > 0 else -.02, y) for x, y in pts]; behind = lambda p: (p[0] * .6, p[1] - .06, 2.0)
    window = rounded([(-.02, 1.290), (.448, 1.281), (.476, 1.266), (.612, .908), (.590, .886), (-.02, .887)], [0, .01, .012, .02, .02, 0]); pane = rounded([(-.02, 1.272), (.430, 1.264), (.454, 1.248), (.570, .946), (.548, .922), (-.02, .923)], [0, .01, .012, .02, .02, 0])
    lamp_ = T([(.449, .628), (.477, .702), (.530, .731), (.640, .748)]) + [(1.02, .7535), (1.02, .626)]; case = T([(.441, .616), (.471, .708), (.528, .739), (.640, .757)]) + [(1.02, .763), (1.02, .616)]
    s0, s1 = .60, 1.0; shine = lambda p, s: spread(TAILLAMP, clamp((flat_tail((abs(p[0]), p[1], p[2]))[0] - s0) / (s1 - s0)), clamp((p[1] - .624) / .130))
    gate = [(.992, 1.300), (.992, 1.10), (.992, .90), (.992, .775)]; knob = [(K.tail_u(.030, .73) * math.cos(math.tau * (k + .5) / 12), .737 + .032 * math.sin(math.tau * (k + .5) / 12)) for k in range(12)]
    low = [K.tail(k / 12, .616) for k in range(11, -1, -1)]; corner_low = [K.tail(1, .616)]; mid_ = [(0.0, y, K.tail(0, y)[2]) for y in (.66, .70, .74, .78, .82, .86, .90, .93, .96, 1.02, 1.08, 1.14, 1.20, 1.26, 1.30)]
    made = panel(m, K.ROOF_REAR + tail_edge[1:] + corner + corner_low + low + mid_, flat_tail, K.tail, [Region("seam", band(gate, .008)), Region("black", T(window)), Region("glass", T(pane)), Region("black", case), Region("taillens", lamp_, shine), Region("black", [(max(u, -.02), y) for u, y in knob])],
                 [[(k / 12, .905 + .02 * o) for k in range(13)] for o in (-1, 0, 1)] + [[(u, y) for y in (.62, .66, .70, .74, .80, .86, .92, 1.0, 1.1, 1.2, 1.28)] for u in (.90, .955)], .070, behind, on("rear"), sink=lambda p: V((0, 0, -1)))
    m.shell += [k for k in made if m.mats[k] in ("paint", "black", "seam") and middle(k).y > .84]

    # --- Aerial, mirrors ---
    y = K.roof_y(0, .935); m.tube("black", (0, y - .003, .935), (0, y + .016, .940), .018, .012, 8, cap="black"); m.tube("black", (0, y + .012, .940), (0, y + .34, 1.20), .0035, .002, 5)
    tri = [(.505, .884), (.640, 1.003), (.640, .884)]; lift = lambda z, y: (K.cabin_x(z, y) + .008, y, z); a, b, c = tri; h = lambda p, q: ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
    for t in ((a, h(a, b), h(a, c)), (h(a, b), b, h(b, c)), (h(a, c), h(b, c), c), (h(a, b), h(b, c), h(a, c))): m.sym("black", [lift(*p) for p in t], (0, .95, .6), True)      # the plate it stands on
    shell_ = [(.770, .872), (.770, .962), (.790, .982), (.900, .976), (.922, .952), (.926, .890), (.906, .868), (.790, .862)]; zg = .628; cx, cy = .848, .922
    front_ = [(cx + (x - cx) * .62, cy + (y - cy) * .62, zg - .085) for x, y in shell_]; back_ = [(x, y, zg) for x, y in shell_]
    for a, b, c, d in zip(back_, back_[1:] + back_[:1], front_, front_[1:] + front_[:1]): both(m, "black", [a, b, d, c], lambda p: (cx, cy, zg - .03))
    both(m, "black", front_, lambda p: (cx, cy, 1)); both(m, "black", back_, lambda p: (cx, cy, 0)); both(m, "mirror", [(cx + (x - cx) * .78, cy + (y - cy) * .86, zg + .0015) for x, y in shell_], lambda p: (cx, cy, 0))
    for y0, y1 in ((.880, .925),): arm = [(.688, y0, .520), (.688, y0, .600), (.778, y0 + .002, .620), (.778, y0 + .002, .560)]; up = [(x, y1, z) for x, _, z in arm]; both(m, "black", arm, lambda p: (p[0], 2, p[2])); both(m, "black", up, lambda p: (p[0], 0, p[2])); both(m, "black", [arm[1], arm[2], up[2], up[1]], lambda p: (.71, .92, 0)); both(m, "black", [arm[0], arm[3], up[3], up[0]], lambda p: (.71, .92, 2))

    # --- Sills ---
    for za, zb in ((.358, .50), (.50, .90), (.90, 1.40), (1.40, 2.004)):
        prof = lambda z: [at_(z, .285), (at_(z, .285)[0] - .006, .272, z), (at_(z, .285)[0] - .040, .260, z), (.60, .252, z)]; A, B_ = prof(za), prof(zb)
        for i in range(3): both(m, "paint", [A[i], A[i + 1], B_[i + 1], B_[i]], lambda p: (.60, .34, p[2]), flank)

    # --- Wheel wells and floor ---
    for rows_, z0 in ((foot_f[1:] + arch_f, 0), (arch_r + foot_r[:-1], BASE)):
        lipin = [(p[0] - .018, p[1], p[2]) for p in rows_]
        for a, b, c, d in zip(rows_, rows_[1:], lipin, lipin[1:]):
            both(m, "paint", [a, b, d, c], lambda p, z0=z0: (p[0], 2 * p[1] - .277, 2 * p[2] - z0), flank); both(m, "well", [c, d, (.42, d[1], d[2]), (.42, c[1], c[2])], lambda p, z0=z0: (p[0], 2 * p[1] - .277, 2 * p[2] - z0))
        lo, hi = (-.37, .358) if z0 == 0 else (2.004, 2.74); both(m, "well", [(.42, yf, lo), *sorted(((.42, p[1], p[2]) for p in lipin), key=lambda p: p[2]), (.42, yf, hi)], lambda p: (0, .4, p[2]))
    for z, foot, o in ((.358, foot_f, 1), (2.004, foot_r, -1)):                                                                              # the ends of the extensions below the sill, seen from the door side
        for a, b in zip(foot, foot[1:]): both(m, "paint", [a, b, (b[0] - .05, b[1] + .004, b[2]), (a[0] - .05, a[1] + .004, a[2])], lambda p, z=z, o=o: (p[0], .45, z - o * .02), flank)
    for x, a, b in ((.70, -.36, -.355), (.42, -.355, .354), (.60, .354, 2.008), (.42, 2.008, 2.80)): both(m, "well", [(0, yf, a), (x, yf, a), (x, yf, b), (0, yf, b)], lambda p: (0, 1, p[2]))
    both(m, "well", [(.60, yf, .354), (.60, .252, .354), (.60, .252, 2.008), (.60, yf, 2.008)], lambda p: (0, .2, p[2]))
    for z, o in ((.356, -1), (2.006, 1)): both(m, "well", [(.42, yf, z), (.60, yf, z), (.60, .252, z), (.695, .262, z), (.695, .30, z), (.42, .30, z)], lambda p, o=o: (.6, .2, p[2] - o))
    both(m, "well", [(0, .315, 2.70), (.70, .315, 2.70), (.70, .315, 2.76), (.60, .315, 2.83), (.30, .315, 2.87), (0, .315, 2.88)], lambda p: (p[0], 1, p[2])); both(m, "well", [(0, yf, 2.80), (.42, yf, 2.80), (.42, .315, 2.80), (0, .315, 2.80)], lambda p: (p[0], .25, 2.3))
    both(m, "well", [(.42, yf, 2.70), (.42, yf, 2.80), (.42, .315, 2.80), (.42, .315, 2.70)], lambda p: (0, .3, p[2]))

    # --- Exhaust, mud flaps, wipers ---
    m.tube("metal", (-.220, .242, 2.50), (-.220, .238, 2.925), .031, .031, 12); m.mouth("metal", (-.220, .242, 2.50), (-.220, .238, 2.925), .027, .031, 12)
    m.mudflap((.560, .330, .325), (.742, .330, .325), (.752, .105, .372), (.552, .105, .372), free=.225); m.mudflap((.545, .390, 2.690), (.715, .390, 2.690), (.722, .110, 2.745), (.538, .110, 2.745), free=.300)
    def screen(x, y):
        """The spot on the windscreen at this width and height, a finger's breadth in front of it."""
        t = clamp((y - .938) / .400); r = K.screen(t); k = min(abs(x), r[-1][0]); a, b = next((a, b) for a, b in zip(r, r[1:]) if k <= b[0] + 1e-9); f = (k - a[0]) / (b[0] - a[0]); return (x, y, a[2] + (b[2] - a[2]) * f - .034)
    for x, d, h in ((.04, .46, .035), (-.44, .46, .035)):
        w = [screen(x, .960), screen(x, .946), screen(x + d, .962 + h * .3), screen(x + d, .975 + h * .3)]; m.face("black", [w[0], w[1], w[2]], (0, .5, 1), both=True); m.face("black", [w[0], w[2], w[3]], (0, .5, 1), both=True)
    print("WELDED", weld(m), "corners")
    for p in m.verts: p.y -= K.DROP
    return m


def wheel(R=.72):
    """White five-spoke wheel, 15 inch, as drawn on the decal sheet of the works car. Radius 1 and width 1; the game scales it to the fitted tyre. Outer face at +x."""
    m = Mesh(); N = 25
    ring = lambda x, r, n=N, o=0.0: [(x, r * math.cos(math.tau * (i + o) / n), r * math.sin(math.tau * (i + o) / n)) for i in range(n)]
    rows = [ring(x, r) for x, r in [(-.5, R), (-.5, .94), (-.38, 1.0), (.38, 1.0), (.5, .94), (.5, R)]]
    for a, b in zip(rows, rows[1:]):
        for i in range(N): j = (i + 1) % N; m.face("tyre", [a[i], a[j], b[j], b[i]], (0, 0, 0))
    lip, bed, well = ring(.5, R), ring(.42, R - .045), ring(.0, R - .06)
    for i in range(N): j = (i + 1) % N; p = [lip[i], lip[j], bed[j], bed[i]]; c = [sum(q[k] for q in p) / 4 for k in range(3)]; m.face("rim", p, (c[0] - .2, c[1] * 2, c[2] * 2))
    for i in range(N): j = (i + 1) % N; m.face("rim" if i % 5 < 0 else "well", [bed[i], bed[j], well[j], well[i]], (.3, bed[i][1] * 3, bed[i][2] * 3))
    m.face("well", well, (-1, 0, 0)); m.face("well", ring(-.5, R), (1, 0, 0))
    at = lambda x, r, a: (x, r * math.cos(a), r * math.sin(a)); rb = R - .045; hub = .20; X = lambda r: .40 - .10 * (1 - (r - hub) / (rb - hub)) ** 2 * 0 + .02 * (r > .5)
    for i in range(5):                                                                    # five broad spokes with rounded, nearly triangular openings between them
        a = math.tau * i / 5; h = math.tau / 5
        spoke = [at(.40, hub, a - h * .30), at(.40, hub, a + h * .30), at(.40, .36, a + h * .150), at(.41, .52, a + h * .135), at(.42, rb - .045, a + h * .20), at(.42, rb, a + h * .30), at(.42, rb, a), at(.42, rb, a - h * .30), at(.42, rb - .045, a - h * .20), at(.41, .52, a - h * .135), at(.40, .36, a - h * .150)]
        for j in range(1, len(spoke) - 1): m.face("rim", [spoke[0], spoke[j], spoke[j + 1]], (-1, 0, 0))
        rimmed = [at(.42, rb, a + h * .30), at(.42, rb - .045, a + h * .20), at(.415, rb - .030, a + h * .34), at(.415, rb - .026, a + h * .50), at(.42, rb, a + h * .50)]; m.face("rim", rimmed, (-1, 0, 0))
        m.face("rim", [at(.42, rb, a - h * .30), at(.42, rb - .045, a - h * .20), at(.415, rb - .030, a - h * .34), at(.415, rb - .026, a - h * .50), at(.42, rb, a - h * .50)], (-1, 0, 0))
        m.face("rim", [at(.40, hub, a + h * .30), at(.40, .36, a + h * .150), at(.40, .29, a + h * .50), at(.40, hub, a + h * .50)], (-1, 0, 0)); m.face("rim", [at(.40, hub, a - h * .30), at(.40, .36, a - h * .150), at(.40, .29, a - h * .50), at(.40, hub, a - h * .50)], (-1, 0, 0))
        side = [at(.40, .29, a + h * .50), at(.40, .36, a + h * .150), at(.41, .52, a + h * .135), at(.42, rb - .045, a + h * .20), at(.415, rb - .030, a + h * .34), at(.415, rb - .026, a + h * .50)]
        for o in (1, -1):                                                                  # the walls of the openings
            s = [(p[0], *(lambda t, r: (r * math.cos(a + o * t), r * math.sin(a + o * t)))(math.atan2(p[2] * math.cos(a) - p[1] * math.sin(a), p[1] * math.cos(a) + p[2] * math.sin(a)), math.hypot(p[1], p[2]))) for p in side]
            for p, q in zip(s, s[1:]): c = at(.2, .52, a + o * h * .5); mid = [(p[k] + q[k]) / 2 for k in range(3)]; m.face("rim", [p, q, (.20, *q[1:]), (.20, *p[1:])], [mid[k] * 2 - c[k] for k in range(3)])
    m.face("rim", ring(.40, hub, 10), (-1, 0, 0)); m.face("metal", ring(.415, .085, 10), (-1, 0, 0))
    for k in range(4): a = math.tau * (k + .5) / 4; m.disc("well", at(.402, .150, a), .032, (1, 0, 0), 7); m.disc("metal", at(.408, .150, a), .021, (1, 0, 0), 6)
    return m


WHEELS = [(0, 1.415, .170, .285), (BASE, 1.345, .170, .285)]
SHOTS = [
    ("side", (-8, .65, 1.12), (0, .65, 1.12), dict(ortho=3.9, size=(1290, 480))), ("top", (0, 8, 1.12), (0, 0, 1.121), dict(ortho=3.9, size=(960, 960))),
    ("f34", (-3.0, 1.6, -3.6), (0, .55, .7), dict(lens=50)), ("r34", (-3.0, 1.6, 5.6), (0, .58, 1.5), dict(lens=50)),
    ("front", (0, .9, -7), (0, .62, 0), dict(lens=90)), ("rear", (0, 1.1, 9.3), (0, .65, 2), dict(lens=90)), ("fender", (-2.0, .9, -1.2), (-.7, .5, .05), dict(lens=60)), ("fenderr", (-2.1, .9, 3.6), (-.7, .5, 2.4), dict(lens=60)),
]

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    car, whl = body().build("Peugeot106"), wheel().build("Peugeot106Wheel", 25)
    export(car, os.path.join(ROOT, "game", "models", "106.glb")); export(whl, os.path.join(ROOT, "game", "models", "106_wheel.glb"))
    report(find_holes(car, 1.12)); report_flicker("106", find_flicker(car))
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args: preview(args[0], whl, WHEELS, SHOTS)
