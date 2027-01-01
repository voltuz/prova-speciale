"""Builds the Stratos Group 4 cabin and its moving parts. Run with Blender:
     blender -b --factory-startup -P tools/build_cockpit.py
Left-hand drive. Layout follows the photos in reference/photos/interior; same coordinates as build_stratos.py.
Also writes game/data/cockpit.json, which tells the game where gauges and controls sit.
"""
import bpy, json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export

DX = -.34                      # driver's centre line
DZ = .690                      # dash face
CENTRE = (0, .66, 1.10)        # a point inside the cabin; lining faces it
EYE = (DX, .935, 1.30)
CELL = {"rev": (0, 0, 256), "water": (256, 0, 128), "oil": (384, 0, 128), "oiltemp": (256, 128, 128), "fuel": (384, 128, 128), "speed": (0, 256, 128), "horn": (128, 256, 128), "watch1": (256, 256, 128), "watch2": (384, 256, 128)}
MOMO = (0, 440, 160, 30)        # the name on the steering wheel: corner, width and height in the picture of the dials
GAUGES = [  # name, x, y, radius, scale angles, range
    ("rev", DX - .006, .700, .066, 200, -30, 0, 10000), ("water", DX - .106, .712, .029, 215, -35, 50, 150), ("oil", DX + .094, .712, .029, 215, -35, 0, 100),
    ("speed", DX - .104, .642, .034, 215, -35, 0, 200), ("oiltemp", DX + .203, .742, .031, 215, -35, 50, 150), ("fuel", DX + .273, .742, .034, 215, -35, 0, 1)]

def cell_uv(name, u, v):
    x, y, s = CELL[name]; return ((x + s * u) / 512, 1 - (y + s * (1 - v)) / 512)

def inner(m, mat, pts, sym=True, uv=None):
    mid = [sum(p[k] for p in pts) / len(pts) for k in range(3)]
    away = tuple(2 * mid[k] - CENTRE[k] for k in range(3))
    if sym:
        for s in (1, -1): q = [(p[0] * s, p[1], p[2]) for p in pts]; m.face(mat, q, (away[0] * s, away[1], away[2]))
    else: m.face(mat, pts, away, uv=uv)

def dial(m, name, x, y, r, z, n=16):
    ring = [(math.cos(math.tau * (i + .5) / n), math.sin(math.tau * (i + .5) / n)) for i in range(n)]
    m.tube("switch", (x, y, z - .02), (x, y, z), r * 1.10, r * 1.10, n)
    k = r * 1.0
    m.face("dial", [(x + a * k, y + b * k, z) for a, b in ring], (x, y, z - 1), uv=[cell_uv(name, .5 + a * .5, .5 + b * .5) for a, b in ring])

def normal(mesh, k):
    ps = [mesh.verts[i] for i in mesh.faces[k]]; n = V((0, 0, 0))
    for a, b in zip(ps, ps[1:] + ps[:1]): n += (a - ps[0]).cross(b - ps[0])
    return n.normalized() * .1

def cabin():
    import build_stratos
    m = Mesh()
    # The inside of the body itself: window frames, pillars, roof, doors. The very same corners, turned round, so there is no crack to
    # look through; what the lining covers stays behind it.
    hull = build_stratos.body()
    for k in hull.shell: m.face("lining", [tuple(hull.verts[i]) for i in reversed(hull.faces[k])], tuple(sum((hull.verts[i] for i in hull.faces[k]), V((0, 0, 0))) / len(hull.faces[k]) + normal(hull, k)))
    # --- Dash ---
    top, low, w = .812, .570, .705
    m.face("dash", [(-.575, top, DZ), (.575, top, DZ), (w, .758, DZ), (w, low + .02, DZ), (-w, low, DZ), (-w, .758, DZ)], (0, .7, 0))
    sill = build_stratos.K.SCREEN_BASE; base = [(x, y - .007, z + .010) for x, y, z in sill]
    edge = [(x, top + .006, DZ + .022) for x in (0, .16, .30, .42, .52, .575)]
    for i in range(5):
        m.sym("pad", [base[i], base[i + 1], edge[i + 1], edge[i]], (0, 0, .5)); up = lambda p: (p[0] * .996, p[1] + .004, p[2] + .005); m.sym("pad", [base[i], base[i + 1], up(sill[i + 1]), up(sill[i])], (base[i][0], 0, .1)); m.sym("pad", [up(sill[i]), up(sill[i + 1]), sill[i + 1], sill[i]], (base[i][0], 0, .1)); under = lambda p, d: (p[0] * 1.02, p[1] - d, p[2] - .012); m.sym("switch", [under(sill[i], .018), under(sill[i + 1], .018), under(edge[i + 1], .040), under(edge[i], .040)], (0, 0, .5))   # and a second sheet below, behind any crack
    m.face("pad", [(-.575, top + .006, DZ + .022), (.575, top + .006, DZ + .022), (.585, top - .012, DZ + .018), (-.585, top - .012, DZ + .018)], (0, .8, 0)); m.sym("pad", [(.575, top + .006, DZ + .022), (.575, top + .006, DZ - .01), (.705, .752, DZ - .01), (.705, .752, DZ + .022)], (.5, .6, DZ))
    m.face("pad", [(-.585, top - .012, DZ + .018), (.585, top - .012, DZ + .018), (.585, top - .012, DZ), (-.585, top - .012, DZ)], (0, 2, DZ))
    m.face("lining", [(-w, low, DZ), (w, low + .02, DZ), (w, low, DZ - .30), (-w, low, DZ - .30)], (0, 2, DZ))
    for g in GAUGES: dial(m, g[0], g[1], g[2], g[3], DZ + .006)
    # Switches in two columns, lamps, heater slider
    for i, y in enumerate((.770, .728, .686, .644, .602)):
        for x in (.020, .085): m.tube("switch", (x, y, DZ), (x, y, DZ + .026), .009, .011, 6, cap="switch")
        m.tube("red" if i in (1, 3) else "amber" if i == 2 else "metal", (.135, y, DZ), (.135, y, DZ + .008), .006, .006, 6, cap="red" if i in (1, 3) else "amber" if i == 2 else "metal")
        for k, x in enumerate((-.020, .050)):
            c = (i * 2 + k) % 8; u0, v0 = (c % 4) * 64 / 512, 1 - (384 + (c // 4) * 24) / 512
            m.face("dial", [(x - .014, y + .022, DZ + .002), (x + .042, y + .022, DZ + .002), (x + .042, y + .008, DZ + .002), (x - .014, y + .008, DZ + .002)], (0, .7, 0), uv=[(u0, v0), (u0 + .121, v0), (u0 + .121, v0 - .039), (u0, v0 - .039)])
    m.tube("metal", (DX + .140, .775, DZ), (DX + .140, .775, DZ + .010), .013, .013, 8); m.disc("red", (DX + .140, .775, DZ + .012), .010, (0, 0, 1), 8)
    m.box("alu", (.180, .610, DZ), (.200, .720, DZ + .004)); m.box("switch", (.174, .665, DZ), (.206, .678, DZ + .022))
    # Co-driver: stopwatches, trip meter, fuse box, relay row
    m.box("alu", (.255, .700, DZ), (.395, .790, DZ + .012))
    for n, x in (("watch1", .290), ("watch2", .360)): dial(m, n, x, .746, .031, DZ + .020, 12)
    m.box("switch", (.430, .690, DZ), (.610, .795, DZ + .070)); m.box("white", (.450, .752, DZ + .07), (.510, .772, DZ + .072)); m.box("white", (.530, .752, DZ + .07), (.590, .772, DZ + .072))
    m.box("lining", (.400, .610, DZ), (.660, .660, DZ + .018))
    for i in range(10): m.box(("amber", "red", "white", "alu")[i % 4], (.412 + i * .024, .620, DZ + .018), (.424 + i * .024, .650, DZ + .026))
    for i in range(9): m.box("tape", (.085 + i * .062, .575, DZ - .01), (.135 + i * .062, .604, DZ + .035))
    # --- Lining: pillars, header, roof, doors, rear ---
    B0, B1 = (.628, .806, .80), (.728, .836, 1.44); R = (.742, .846, 1.62)
    head = [(0, 1.074, .820), (.21, 1.072, .850), (.35, 1.064, .932), (.392, 1.058, .975)]; roof = [[(0, y, z_), (.55 * e, y - .006, z_), (.85 * e, y - .022, z_), (e, y - .045, z_)] for y, z_, e in ((1.112, 1.06, .425), (1.112, 1.25, .478), (1.104, 1.44, .518), (1.092, 1.62, .536))]
    for A, B in zip([head] + roof, roof):
        for i in range(3): inner(m, "lining", [A[i], A[i + 1], B[i + 1], B[i]])
    r3 = roof[-1]
    for i in range(3):  # red strip across the top of the screen
        a, b = head[i], head[i + 1]; drop = lambda p: (p[0] * 1.01, p[1] - .014, p[2] - .034); inner(m, "red", [a, b, drop(b), drop(a)])
    # Doors: flat top, deep bin below
    inner(m, "lining", [B0, B1, (.752, .60, 1.40), (.748, .60, .74), (.738, .70, .80)])
    inner(m, "lining", [(.712, .70, .690), (.738, .70, .80), (.748, .60, .74), (.735, .30, .60), (.72, .30, .60)])
    inner(m, "pad", [(.748, .60, .74), (.752, .60, 1.40), (.800, .57, 1.38), (.800, .57, .76)]); inner(m, "well", [(.800, .57, .76), (.800, .57, 1.38), (.772, .36, 1.30), (.772, .36, .70)])
    inner(m, "lining", [(.720, .44, .66), (.720, .44, 1.36), (.720, .24, 1.30), (.720, .24, .62)]); inner(m, "pad", [(.720, .44, .66), (.720, .44, 1.36), (.785, .44, 1.36), (.785, .44, .66)])
    for zt, zo, zb, zl, zi in ((.74, .76, .70, .62, .66), (1.40, 1.38, 1.30, 1.30, 1.36)):  # ends of the bins
        m.sym("well", [(.750, .60, zt), (.800, .57, zo), (.772, .36, zb), (.720, .24, zl), (.720, .44, zi)], both=True)
    inner(m, "well", [(.772, .36, .70), (.772, .36, 1.30), (.720, .24, 1.30), (.720, .24, .62)])
    inner(m, "lining", [B1, R, (.735, .24, 1.62), (.735, .24, 1.32), (.752, .60, 1.40)])
    m.box("alu", (.700, .700, 1.18), (.735, .725, 1.27), True); m.tube("metal", (.742, .660, .98), (.700, .660, .98), .022, .018, 8, True, "metal")
    # Rear wall and its little window
    inner(m, "lining", [(0, .203, 1.62), (.735, .203, 1.62), R, (.46, .87, 1.62), (0, .87, 1.62)]); inner(m, "lining", [(.46, .87, 1.62), R, r3[3], (.44, 1.02, 1.62)])
    inner(m, "glass", [(0, .87, 1.62), (.46, .87, 1.62), (.44, 1.02, 1.62), (0, 1.03, 1.62)]); inner(m, "lining", [(0, 1.03, 1.62), (.44, 1.02, 1.62), r3[3], r3[2], r3[1], r3[0]])
    # Floor, footwells, front bulkhead
    m.sym("lining", [(.684, .204, .10), (.684, .204, 1.62), (.715, .34, 1.62), (.715, .34, .10)], (2, .3, .8))
    m.sym("floor", [(0, .205, .10), (.76, .205, .10), (.76, .205, 1.62), (0, .205, 1.62)], (0, 0, 1))
    m.face("lining", [(-.75, .20, .16), (.75, .20, .16), (.70, .715, .30), (.42, .765, .30), (-.42, .765, .30), (-.70, .715, .30)], (0, .5, -1))
    m.box("lining", (.46, .20, .16), (.75, .56, .60), True)   # wheel arches reach into the footwells
    m.box("floor", (-.075, .20, .30), (.075, .33, 1.60))      # tunnel
    # --- Roll cage, padded where people sit ---
    for a, b, r in (((.570, .800, .765), (.385, 1.030, 1.02), .017), ((.385, 1.030, 1.02), (.500, 1.022, 1.55), .019), ((.500, 1.022, 1.55), (.690, .24, 1.56), .021), ((.570, .800, .765), (.690, .24, .60), .019)):
        m.tube("tube", a, b, r, r, 7, True)
    m.tube("tube", (-.500, 1.022, 1.55), (.500, 1.022, 1.55), .021, .021, 7); m.tube("tube", (-.66, .62, 1.56), (.66, .62, 1.56), .019, .019, 7)
    for i in range(7): z = .66 + i * .115; m.tube("tape" if i % 2 else "tube", (.700, .415 - i * .004, z), (.700, .411 - i * .004, z + .115), .027, .027, 7, True)
    # --- Seats and harnesses ---
    for x in (DX, -DX):
        def seat(mat, pts): m.face(mat, [(x + p[0], p[1], p[2]) for p in pts], (x, pts[0][1] - 1, pts[0][2] + .4))
        for s in (-1, 1):
            m.face("cloth", [(x, .34, .92), (x + s * .19, .36, .92), (x + s * .19, .33, 1.32), (x, .30, 1.32)], (x, 0, 1.1))                # cushion
            m.face("cloth", [(x + s * .19, .36, .92), (x + s * .235, .44, .96), (x + s * .235, .47, 1.34), (x + s * .19, .33, 1.32)], (x + s, .2, 1.1))
            m.face("cloth", [(x + s * .235, .44, .96), (x + s * .245, .21, .96), (x + s * .245, .21, 1.40), (x + s * .235, .47, 1.34)], (x, .3, 1.1))
            m.face("cloth", [(x, .30, 1.32), (x + s * .19, .33, 1.32), (x + s * .21, .72, 1.46), (x, .72, 1.48)], (x, .5, 2))                  # back
            m.face("cloth", [(x + s * .19, .33, 1.32), (x + s * .235, .47, 1.34), (x + s * .25, .74, 1.40), (x + s * .21, .72, 1.46)], (x + s, .5, 1.8))
            m.face("cloth", [(x, .72, 1.48), (x + s * .21, .72, 1.46), (x + s * .13, .97, 1.53), (x, .985, 1.54)], (x, .8, 2))
            m.face("belt", [(x + s * .055, .74, 1.462), (x + s * .100, .74, 1.458), (x + s * .055, .42, 1.300), (x + s * .015, .42, 1.300)], (x, .4, 2))
        m.face("cloth", [(x - .19, .36, .92), (x + .19, .36, .92), (x + .20, .21, .93), (x - .20, .21, .93)], (x, .3, 2))
        m.disc("metal", (x, .405, 1.285), .030, (0, .5, -1), 8)
    # --- Small things ---
    for x, tall, tilt in ((-.500, .080, 0), (-.395, .065, 0), (-.300, .065, 0), (-.215, .105, .03)):  # footrest, clutch, brake, throttle
        m.face("alu", [(x - .028, .30, .345), (x + .028, .30, .345), (x + .028 + tilt, .30 + tall, .315), (x - .028 + tilt, .30 + tall, .315)], (x, .3, 0))
        m.tube("metal", (x, .32 + tall, .310), (x, .56, .36), .008, .008, 5)
    m.face("alu", [(.16, .22, .52), (.46, .22, .52), (.46, .44, .30), (.16, .44, .30)], (.3, .2, 0))                                          # co-driver's footrest
    for i in range(4):
        for j in range(3): t = .15 + j * .28; m.disc("well", (.205 + i * .070, .22 + .22 * t + .004, .52 - .22 * t + .004), .018, (0, 1, 1), 6)
    m.tube("red", (.16, .275, .78), (.42, .275, .74), .052, .052, 8, cap="red"); m.tube("switch", (.13, .275, .785), (.16, .275, .78), .018, .025, 6)
    m.box("white", (-.012, .33, 1.06), (.010, .36, 1.26)); m.tube("white", (0, .35, 1.06), (0, .47, .99), .011, .011, 6); m.tube("switch", (0, .47, .99), (0, .56, .95), .015, .015, 6, cap="switch")  # hydraulic handbrake
    m.tube("tube", (DX, .610, .55), (DX, .669, .875), .024, .024, 7)                                                                           # steering column
    m.tube("switch", (DX, .650, .80), (DX + .15, .680, .79), .006, .006, 5); m.tube("switch", (DX, .650, .80), (DX - .15, .680, .79), .006, .006, 5)
    return m

def steering_wheel():
    """Faces +z, toward the driver. The Momo Prototipo of the works cars, measured on two photos of a Group 4 car: 350 mm, thick suede rim, three flat black
    spokes, the upper two rising by 18 degrees, each with a large and a small hole, suede sleeves where they meet the rim, six bolts round a plain middle."""
    m = Mesh(); R, r, N, K = .160, .0155, 32, 8; HUB = -.022; THICK = .004
    P = lambda i, k: ((R + r * math.cos(math.tau * k / K)) * math.cos(math.tau * i / N), (R + r * math.cos(math.tau * k / K)) * math.sin(math.tau * i / N), r * math.sin(math.tau * k / K))
    for i in range(N):
        c = (R * math.cos(math.tau * (i + .5) / N), R * math.sin(math.tau * (i + .5) / N), 0)
        for k in range(K): m.face("suede", [P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1)], c)
    wide = lambda l: .0155 + .0075 * max(0, (.062 - l) / .022) ** 1.5      # half the width of a spoke, this far from the middle
    for deg in (18, 162, 270):
        u = V((math.cos(math.radians(deg)), math.sin(math.radians(deg)), 0)); w = V((-u.y, u.x, 0)); q = lambda l, o, z: tuple(u * l + w * o + V((0, 0, z)))
        def plate(l0, l1):
            for z, away in ((HUB, -9), (HUB - THICK, 9)): m.face("anodised", [q(l0, -wide(l0), z), q(l0, wide(l0), z), q(l1, wide(l1), z), q(l1, -wide(l1), z)], (0, 0, away))
        def drilled(l0, l1, at, hole, n=16):
            """A piece of the spoke with a hole one can look through."""
            def edge(a):                                                     # from the middle of the hole outward to the edge of the piece
                c, s = math.cos(a), math.sin(a); t = min(((l1 - at) / c if c > 1e-6 else (l0 - at) / c if c < -1e-6 else 9), (wide(at) / abs(s) if abs(s) > 1e-6 else 9)); return at + c * t, s * t
            corner = [math.atan2(y * wide(at), x - at) for x in (l0, l1) for y in (-1, 1)]; turns = sorted([(math.tau * (i + .5) / n - math.pi) for i in range(n)] + corner)
            for a, b in zip(turns, turns[1:] + [turns[0] + math.tau]):
                if b - a < 1e-4: continue
                h = [(at + hole * math.cos(t), hole * math.sin(t)) for t in (a, b)]; e = [edge(a), edge(b)]
                for z, away in ((HUB, -9), (HUB - THICK, 9)): m.face("anodised", [q(*h[0], z), q(*e[0], z), q(*e[1], z), q(*h[1], z)], (0, 0, away))
                m.face("metal", [q(*h[0], HUB), q(*h[1], HUB), q(*h[1], HUB - THICK), q(*h[0], HUB - THICK)], q(at + 2 * hole * math.cos((a + b) / 2), 2 * hole * math.sin((a + b) / 2), HUB - THICK / 2))
        plate(.040, .050); plate(.050, .0585); drilled(.0585, .0815, .070, .0096); plate(.0815, .0875); drilled(.0875, .1090, .0965, .0074)
        cuts = (.040, .050, .0585, .0815, .0875, .1090)
        for l0, l1 in zip(cuts, cuts[1:]):
            for s in (-1, 1): m.face("anodised", [q(l0, s * wide(l0), HUB), q(l1, s * wide(l1), HUB), q(l1, s * wide(l1), HUB - THICK), q(l0, s * wide(l0), HUB - THICK)], q((l0 + l1) / 2, 0, HUB - THICK / 2))
        # The suede sleeve: round the spoke, then up and wider into the rim.
        rows = [(.1062, .0175, HUB + .0025, HUB - THICK - .0025), (.122, .0180, HUB + .006, HUB - THICK), (.137, .0215, -.0085, -.0185), (R - .006, .0310, .0045, -.0095)]
        m.face("suede", [q(rows[0][0], -rows[0][1], rows[0][2]), q(rows[0][0], rows[0][1], rows[0][2]), q(rows[0][0], rows[0][1], rows[0][3]), q(rows[0][0], -rows[0][1], rows[0][3])], q(.12, 0, HUB))
        for (a, wa, fa, ba), (b, wb, fb, bb) in zip(rows, rows[1:]):
            mid = q((a + b) / 2, 0, (fa + ba + fb + bb) / 4); m.face("suede", [q(a, -wa, fa), q(a, wa, fa), q(b, wb, fb), q(b, -wb, fb)], mid); m.face("suede", [q(a, -wa, ba), q(a, wa, ba), q(b, wb, bb), q(b, -wb, bb)], mid)
            for s in (-1, 1): m.face("suede", [q(a, s * wa, fa), q(b, s * wb, fb), q(b, s * wb, bb), q(a, s * wa, ba)], mid)
    # The name, between the holes of the lower spoke
    y0, y1, x = -.0866, -.0814, .0138; uv = lambda u, v: ((MOMO[0] + MOMO[2] * u) / 512, 1 - (MOMO[1] + MOMO[3] * (1 - v)) / 512)
    m.face("weave", [(-x, y0, HUB + .0014), (x, y0, HUB + .0014), (x, y1, HUB + .0014), (-x, y1, HUB + .0014)], (0, y0, -9), uv=[uv(0, 0), uv(1, 0), uv(1, 1), uv(0, 1)])
    # The middle: a ring with six bolts, the horn button sunk into it, and the boss behind
    T = [(math.cos(math.tau * i / 24), math.sin(math.tau * i / 24)) for i in range(25)]; FRONT = HUB + .0012; h, H = .0270, .0455
    for (a, b), (c, d) in zip(T, T[1:]):
        o = ((a + c) / 2, (b + d) / 2); m.face("anodised", [(a * h, b * h, FRONT), (a * H, b * H, FRONT), (c * H, d * H, FRONT), (c * h, d * h, FRONT)], (0, 0, -9))
        m.face("anodised", [(a * H, b * H, FRONT), (c * H, d * H, FRONT), (c * H, d * H, HUB - THICK - .001), (a * H, b * H, HUB - THICK - .001)], (0, 0, HUB))
        m.face("well", [(a * h, b * h, FRONT), (c * h, d * h, FRONT), (c * h, d * h, FRONT - .004), (a * h, b * h, FRONT - .004)], (o[0] * .1, o[1] * .1, FRONT))
    m.disc("switch", (0, 0, FRONT - .0035), h, (0, 0, 1), 24); m.disc("anodised", (0, 0, HUB - THICK - .001), H, (0, 0, -1), 24); m.tube("switch", (0, 0, -.060), (0, 0, HUB - THICK - .0005), .030, .036, 16)
    for i in range(6):
        a = math.tau * (i + .5) / 6; c = (.0364 * math.cos(a), .0364 * math.sin(a)); m.tube("alu", (*c, FRONT - .001), (*c, FRONT + .0016), .0052, .0046, 10, cap="alu"); m.disc("well", (*c, FRONT + .0029), .0019, (0, 0, 1), 6)
    return m

def lever():
    m = Mesh(); m.tube("metal", (0, 0, 0), (0, .20, -.03), .007, .006, 6); m.tube("white", (0, .185, -.028), (0, .225, -.034), .012, .022, 8); m.tube("white", (0, .225, -.034), (0, .245, -.037), .022, .010, 8, cap="white")
    return m

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, mesh, deg in (("Cockpit", cabin(), 30), ("SteeringWheel", steering_wheel(), 60), ("GearLever", lever(), 60)):
        ob = mesh.build(name, deg)
        if name == "SteeringWheel": from carkit import find_flicker, report_flicker; report_flicker(name, find_flicker(ob))
        if name == "Cockpit": import build_stratos; from carkit import find_gaps, report_gaps; report_gaps(find_gaps(ob, build_stratos.body().build("Hull"), EYE))
        export(ob, os.path.join(ROOT, "game", "models", {"Cockpit": "cockpit", "SteeringWheel": "steering_wheel", "GearLever": "gear_lever"}[name] + ".glb"))
    json.dump({"eye": EYE, "wheel": [DX, .674, .895], "wheelTilt": -18, "lever": [-.030, .325, .985],
               "gauges": [dict(name=n, at=[x, y, DZ + .012], length=r * .80, start=a, end=b, min=lo, max=hi) for n, x, y, r, a, b, lo, hi in GAUGES]},
              open(os.path.join(ROOT, "game", "data", "cockpit.json"), "w"), indent=1)
