"""Builds the cabin of the Alfa Romeo GTA 1300 Junior (Group 2) and its moving parts. Run with Blender:
     blender -b --factory-startup -P tools/build_gta_cockpit.py
Left-hand drive, after the photos of chassis AR 775403 (reference/gta/bonhams): the black dashboard shaped like a wing with two large and two small dials,
the wooden plate with the snake, an open glove box with one more dial, the wooden wheel with three drilled spokes, a long bright lever out of a rubber
boot, a drilled plate under the driver's feet, and a bare shell in the colour of the car. The bar under the dashboard belongs to the roll cage. The dials are painted
by paint_gta_dash.py. Seats, rear part and the trip meter are estimates. Also writes game/data/cockpit_gta.json.
"""
import bpy, json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
import build_gta
from carkit import find_flicker, find_gaps, report_flicker, report_gaps

K, D = build_gta.K, -build_gta.K.DROP         # the shape is in the heights of the measuring frame
DX, DZ = -.340, .815                          # driver's centre line, dash face
EYE = (DX, 1.035, 1.370)
WHEEL, TILT = (DX, .640, 1.000), -24
LEVER = (.000, .478, 1.000)
CELL = {"panel": (0, 0, 640, 212), "wood": (0, 220, 260, 80), "gauge": (270, 220, 120, 120), "trip": (400, 220, 240, 100), "plate": (650, 0, 256, 256), "badge": (912, 0, 96, 96), "label": (0, 310, 200, 40)}
PM = 1420                                     # texture pixels per metre on the instrument panel
PW, PH = 640 / PM, 212 / PM; PX, PY = DX - PW / 2 - .004, .7015     # its size and lower left corner
FLOOR = .205

def uv(name, u, v): x, y, w, h = CELL[name]; return (x + w * u) / 1024, 1 - (y + h * (1 - v)) / 1024
def patch(m, name, corners, away, mat="dial"):
    """One cell of the texture on four corners: lower left, lower right, upper right, upper left."""
    m.face(mat, corners, away, uv=[uv(name, 0, 0), uv(name, 1, 0), uv(name, 1, 1), uv(name, 0, 1)])
def normal(mesh, k):
    ps = [mesh.verts[i] for i in mesh.faces[k]]; n = V((0, 0, 0))
    for a, b in zip(ps, ps[1:] + ps[:1]): n += (a - ps[0]).cross(b - ps[0])
    return n.normalized() * .1
def bezel(m, x, y, z, r, wide=.0045, deep=.012, n=22, mat="metal"):
    """The bright rim of a dial, standing out towards the driver."""
    ring = lambda r, z: [(x + r * math.cos(math.tau * i / n), y + r * math.sin(math.tau * i / n), z) for i in range(n)]; a, b, c, e = ring(r + wide, z), ring(r + wide * .7, z + deep), ring(r, z + deep), ring(r - .001, z + .001)
    for i in range(n): j = (i + 1) % n; m.face(mat, [a[i], a[j], b[j], b[i]], (x, y, z)); m.face(mat, [b[i], b[j], c[j], c[i]], (x, y, z - 1)); q = c[i]; m.face(mat, [c[i], c[j], e[j], e[i]], (x + (q[0] - x) * 3, y + (q[1] - y) * 3, z + deep / 2))
face_z = lambda y: DZ - .012 + (.845 - y) * .16                 # the panel leans back
at = lambda px, py: (PX + px / PM, PY + PH * (1 - py / 212))    # a place on it, in texture pixels
BIG, SMALL = ((196, 104), (424, 104)), ((62, 100), (566, 100))

def cabin():
    m = Mesh(); up = lambda L, d=.006: [(x, y + D - d, z) for x, y, z in L]
    # --- Dash top, running to the screen, its edge higher over the instruments and the glove box ---
    glass = up([(x, y, K.screen_z(x, y)) for x, y in K.SCREEN[:6]], 0) + [(.640, .838, .790)]; xs = [p[0] for p in glass]
    crest = lambda x: .872 + .010 * math.exp(-((x + .34) / .17) ** 2) + .006 * math.exp(-((x - .34) / .16) ** 2) - .014 * max(abs(x) - .52, 0) / .12
    edge = lambda x: (x, crest(x), DZ + .012 + .025 * max(abs(x) - .578, 0) / .062)
    cut = [-.640, -.576, -.45, -.34, -.23, -.118, -.02, .06, .125, .22, .34, .46, .505, .57, .640]
    def rim(x):
        """The line along the screen at this distance from the middle."""
        a, b = next((a, b) for a, b in zip(glass, glass[1:]) if abs(x) <= b[0] + 1e-9); t = (abs(x) - a[0]) / (b[0] - a[0]); return (x, a[1] + (b[1] - a[1]) * t + .009, a[2] + (b[2] - a[2]) * t + .004)          # a little up the glass, over the seam
    every = sorted({round(s * x, 4) for x in xs for s in (1, -1)} | set(cut))                                                      # both edges of the dash share all their corners, or light would shine through
    for x0, x1 in zip(every, every[1:]):
        A, B = rim(x0), rim(x1); u = lambda p: (p[0], p[1] - .20, p[2] - .02); m.face("pad", [A, B, edge(x1), edge(x0)], (x0, 0, .6)); m.face("switch", [A, B, u(B), u(A)], (0, .6, -1))
    def roll(x): _, y, z = edge(x); o = z - DZ - .012; return [(x, y, z), (x, y - .010, z + .013), (x, y - .024, z + .006), (x, .845, DZ - .012 + o), (x, .700, face_z(.700) + o), (x, .688, DZ + .050 + o), (x, .672, DZ + .058 + o), (x, .658, DZ + .040 + o), (x, .652, DZ - .22)]
    for x0, x1 in zip(every, every[1:]):
        A, B = roll(x0), roll(x1); box = .125 <= (x0 + x1) / 2 <= .505
        for i in range(8):
            if i == 3 and box: continue                                                                                  # the glove box is open
            m.face("pad" if i < 3 else "dash", [A[i], B[i], B[i + 1], A[i + 1]], (x0, .80 if i < 4 else .95 if i < 7 else 2, DZ - 1 if i < 6 else DZ - .3))
    y0, y1, za, zb = .700, .845, DZ + .020, DZ - .13; bx = [(.125, y0), (.505, y0), (.505, y1), (.125, y1)]
    for (a, b), (c, e) in zip(bx, bx[1:] + bx[:1]): q = lambda x, y, z: (x, y, face_z(y) if z else zb); mid = ((a + c) / 2, (b + e) / 2); m.face("switch", [q(a, b, 1), q(c, e, 1), q(c, e, 0), q(a, b, 0)], (.315 + (mid[0] - .315) * 9, .7725 + (mid[1] - .7725) * 9, DZ - .06))
    m.face("switch", [(x, y, zb) for x, y in bx], (.3, .77, -1))
    # --- Instruments ---
    P = lambda px, py, o=.002: (*at(px, py), face_z(at(px, py)[1]) + o)
    patch(m, "panel", [P(0, 212, .0035), P(640, 212, .0035), P(640, 0, .0035), P(0, 0, .0035)], (DX, .78, 0), "weave")
    for (px, py), r in [(c, 79) for c in BIG] + [(c, 43) for c in SMALL]:                                                            # only the dials themselves are lit at night
        c = [(px + r * math.cos(math.tau * i / 24), py + r * math.sin(math.tau * i / 24)) for i in range(24)]; m.face("dial", [P(*q, .0055) for q in c], (DX, .78, 0), uv=[uv("panel", a / 640, 1 - b / 212) for a, b in c])
    for px, py in BIG: bezel(m, *P(px, py, .007), .0545)
    for px, py in SMALL: bezel(m, *P(px, py, .007), .0290, .0040, .008, 16, "switch")
    x, y = -.548, .7065; m.tube("amber", (x, y, DZ + .008), (x, y, DZ + .030), .0125, .0105, 10, cap="amber"); patch(m, "label", [(-.372, .846, DZ + .013), (-.312, .846, DZ + .013), (-.312, .858, DZ + .015), (-.372, .858, DZ + .015)], (DX, .85, 0), "weave")
    patch(m, "wood", [(-.098, .752, face_z(.752) + .006), (.090, .752, face_z(.752) + .006), (.090, .802, face_z(.802) + .006), (-.098, .802, face_z(.802) + .006)], (0, .78, 0), "weave"); [m.box("metal", lo, hi) for lo, hi in (((-.102, .747, DZ - .02), (.094, .751, face_z(.75) + .009)), ((-.102, .803, DZ - .02), (.094, .807, face_z(.80) + .009)), ((-.102, .751, DZ - .02), (-.098, .803, face_z(.752) + .009)), ((.090, .751, DZ - .02), (.094, .803, face_z(.752) + .009)))]
    for k in range(3): x = -.082 + k * .024; m.tube("metal", (x, .722, face_z(.722)), (x, .722, face_z(.722) + .008), .006, .005, 7, cap="metal"); m.tube("metal", (x, .722, face_z(.722) + .008), (x, .715, face_z(.722) + .024), .0022, .0032, 5, cap="metal")
    m.tube("switch", (.180, .776, zb), (.180, .776, DZ - .03), .036, .036, 14); c = [(math.cos(math.tau * i / 20), math.sin(math.tau * i / 20)) for i in range(20)]; m.face("dial", [(.180 + .032 * a, .776 + .032 * b, DZ - .029) for a, b in c], (.18, .776, 0), uv=[uv("gauge", .5 + .46 * a, .5 + .46 * b) for a, b in c])
    m.box("switch", (.300, .884, DZ - .085), (.436, .952, DZ - .020)); patch(m, "trip", [(.304, .888, DZ - .018), (.432, .888, DZ - .018), (.432, .948, DZ - .018), (.304, .948, DZ - .018)], (.36, .91, 0))                  # trip meter of the rally car
    # --- Shell: the inside of the body itself, bare and painted. The very same corners, turned round, so there is no crack to look through ---
    hull = build_gta.body()
    for k in hull.shell: m.face("lining" if hull.mats[k] not in ("black", "metal") else "pad", [tuple(hull.verts[i]) for i in reversed(hull.faces[k])], tuple(sum((hull.verts[i] for i in hull.faces[k]), V((0, 0, 0))) / len(hull.faces[k]) + normal(hull, k)))
    rows = [[(x, K.roof_y(x, z) + D - .024, z) for x in (0, .22, .38, .455)] for z in (1.02, 1.20, 1.50, 1.80, 2.06, 2.16)]
    for A, B in zip(rows, rows[1:]):                                                                                             # the lining of the roof
        for i in range(3): m.sym("pad", [A[i], A[i + 1], B[i + 1], B[i]], (A[i][0] * .5, 3, A[i][2]))
    X = lambda z, y, d: K.cabin_x(z, y) - d; m.sym("pad", [(X(z, y, .009), y + D, z) for z, y in ((1.646, 1.118), (1.696, 1.118), (1.712, .826), (1.656, .826))], (3, .9, 1.67))                                      # the post behind the door
    for a, b in zip((.88, 1.04, 1.20, 1.36, 1.52), (1.04, 1.20, 1.36, 1.52, 1.655)): m.sym("pad", [(X(z, y, .008), y + D, z) for z, y in ((a, .820), (b, .820), (b, .846), (a, .846))], (3, .9, 1.3))   # the rubber along the lower edge of the door's window
    for a, b in zip((1.72, 1.95, 2.18, 2.38, 2.50), (1.95, 2.18, 2.38, 2.50, 2.61)): l = lambda z: K.SIDE.row(0, z)[:2]; m.sym("lining", [(l(z)[0] - .010 - o, l(z)[1] + D + h, z) for z, h, o in ((a, -.050, -.022), (b, -.050, -.022), (b, .018, .003), (a, .018, .003))], (3, .8, 2.2))   # and the seam behind it
    # --- Doors: a flat black board with a bright strip, winder and handle ---
    for s in (-1, 1):
        k = lambda x, y, z: (s * x, y, z); away = (s * 3, .6, 1.15)
        m.face("pad", [k(.622, .815, .700), k(.608, .815, 1.670), k(.672, .345, 1.690), k(.682, .345, .660)], away); m.face("pad", [k(.622, .815, .700), k(.608, .815, 1.670), k(.618, .846, 1.68), k(.646, .846, .70)], (s * .6, .3, 1.2))
        m.face("alu", [k(.6335, .690, .700), k(.6205, .690, 1.665), k(.6220, .681, 1.665), k(.6350, .681, .700)], away)
        m.tube("metal", k(.640, .560, 1.02), k(.622, .560, 1.02), .012, .010, 8, cap="metal"); m.tube("metal", k(.622, .560, 1.02), k(.616, .515, 1.065), .006, .005, 5); m.tube("switch", k(.618, .515, 1.065), k(.592, .515, 1.065), .009, .009, 7, cap="switch"); m.tube("metal", k(.632, .735, 1.38), k(.618, .735, 1.45), .007, .005, 6, cap="metal")
    # --- Floor, tunnel, bulkhead ---
    m.sym("lining", [(0, FLOOR, .30), (.62, FLOOR, .30), (.62, FLOOR, 1.95), (0, FLOOR, 1.95)], (0, 0, 1)); zs = (.30, .49, .62, .80, 1.10, 1.40, 1.70, 1.95); sill = lambda z: ((K.SIDE.row(7, z)[0] if z > .48 else .72) - .034, .240, z)
    kerb = lambda z: (sill(z)[0] - .002, .392, z)
    for a, b in zip(zs, zs[1:]): m.sym("lining", [(.62, FLOOR, a), sill(a), sill(b), (.62, FLOOR, b)], (.9, 0, (a + b) / 2)); m.sym("lining", [sill(a), kerb(a), kerb(b), sill(b)], (.95, .3, (a + b) / 2))
    hump = lambda z: [(-.150, FLOOR, z), (-.105, .385 - (z - .45) * .05, z), (-.055, .425 - (z - .45) * .05, z), (.055, .425 - (z - .45) * .05, z), (.105, .385 - (z - .45) * .05, z), (.150, FLOOR, z)]
    for a, b in ((.30, .85), (.85, 1.95)):
        A, B = hump(a), hump(b)
        for i in range(5): m.face("lining", [A[i], A[i + 1], B[i + 1], B[i]], (0, .1, (a + b) / 2))
    m.face("lining", [(-.70, .18, .36), (.70, .18, .36), (.70, .86, .43), (-.70, .86, .43)], (0, .5, -1)); m.box("lining", (.500, FLOOR, .32), (.72, .560, .655), True)
    # --- Behind the seats: the step where the rear bench was, wheel houses, wall, shelf under the window ---
    m.sym("lining", [(0, FLOOR, 1.95), (.70, FLOOR, 1.95), (.70, .370, 2.02), (0, .370, 2.02)], (0, .2, 9)); m.sym("lining", [(0, .370, 2.02), (.70, .370, 2.02), (.70, .400, 2.36), (0, .400, 2.36)], (0, 0, 2.1)); m.sym("lining", [(0, .400, 2.36), (.70, .400, 2.36), (.68, .800, 2.52), (0, .800, 2.52)], (0, .5, 9))
    m.sym("pad", [(0, .800, 2.52), (.68, .800, 2.52), (.66, .804, 2.60), (.54, .806, 2.69), (.44, .806, 2.76), (.30, .806, 2.81), (0, .806, 2.84)], (0, 0, 2.6)); m.box("lining", (.385, .200, 1.93), (.720, .642, 2.60), True)
    m.sym("lining", [(.700, .560, 2.00), (.700, .560, 2.78), (.590, .836, 2.78), (.604, .836, 1.75)], (3, .7, 2.2))
    low = [(x, y + D + .010, K.rear_z(x, y) - .012) for x, y in K.REAR[:K.REAR_LOW + 2]]
    for a, b in zip(low, low[1:]): m.sym("pad", [a, b, (b[0] + .004, .790, b[2] - .004), (a[0], .790, a[2] - .004)], (a[0] * 1.6, .8, 4))                       # the edge of the shelf, up to the rear window
    patch(m, "plate", [(-.585, FLOOR + .010, 1.00), (-.165, FLOOR + .010, 1.00), (-.165, FLOOR + .050, .60), (-.585, FLOOR + .050, .60)], (-.4, 0, .8)); m.face("alu", [(-.585, FLOOR + .010, 1.00), (-.165, FLOOR + .010, 1.00), (-.165, FLOOR, 1.004), (-.585, FLOOR, 1.004)], (-.4, .2, 0))
    m.face("alu", [(.170, FLOOR + .010, .90), (.600, FLOOR + .010, .90), (.600, FLOOR + .150, .55), (.170, FLOOR + .150, .55)], (.4, 0, .5))                               # the co-driver's footrest
    m.tube("belt", (.180, FLOOR + .075, 1.80), (.520, FLOOR + .075, 1.80), .058, .058, 10, cap="belt")                              # fire extinguisher behind the seats
    # --- Roll cage: hoop behind the seats, one along the screen pillars, the bar under the dashboard ---
    A, T, H, F_ = (.628, .840, .800), (.470, 1.140, 1.045), (.470, 1.172, 1.640), (.640, FLOOR, 1.640); bars = [(A, T, .019), ((.640, .640, .785), A, .019), ((.655, FLOOR, .770), (.640, .640, .785), .019), (T, H, .019), (H, (.606, .820, 1.640), .021), ((.606, .820, 1.640), F_, .021), (H, (.480, .620, 2.340), .019), ((.645, .560, .790), (.630, .420, 1.640), .019)]
    for a, b, r in bars: m.tube("tube", a, b, r, r, 8, True)
    m.tube("tube", (-.640, .640, .885), (.640, .640, .885), .0215, .0215, 10); m.tube("tube", (.634, .640, .785), (.634, .640, .885), .015, .015, 6, True)
    m.tube("tube", (-H[0], H[1], H[2]), H, .021, .021, 8); m.tube("tube", (-.470, 1.165, 1.640), (.620, .260, 1.640), .019, .019, 7); m.tube("tube", (-T[0], T[1] + .028, T[2]), (T[0], T[1] + .028, T[2]), .017, .017, 8)
    m.tube("belt", (.030, .628, .912), (.075, .622, .922), .009, .009, 6, cap="belt")                                                 # the pull of the extinguisher
    # --- Seats and harnesses: narrow buckets, black with a red cushion ---
    for x in (DX, -DX):
        for s in (-1, 1):
            C = lambda a, y, z: (x + s * a * .94, y - .105, z - .030); seat = m.face
            seat("belt", [C(0, .455, 1.02), C(.16, .465, 1.02), C(.16, .430, 1.42), C(0, .405, 1.42)], (x, 0, 1.1)); seat("cloth", [C(.16, .465, 1.02), C(.235, .550, 1.06), C(.235, .590, 1.42), C(.16, .430, 1.42)], (x + s, .2, 1.1))
            seat("switch", [C(.235, .550, 1.06), C(.245, .310, 1.06), C(.245, .310, 1.52), C(.235, .590, 1.42)], (x, .4, 1.1)); seat("cloth", [C(0, .405, 1.42), C(.16, .430, 1.42), C(.18, .84, 1.555), C(0, .84, 1.575)], (x, .6, 2.2))
            seat("cloth", [C(.16, .430, 1.42), C(.235, .590, 1.42), C(.25, .82, 1.500), C(.18, .84, 1.555)], (x + s, .6, 1.9)); seat("cloth", [C(0, .84, 1.575), C(.18, .84, 1.555), C(.125, 1.040, 1.610), C(0, 1.060, 1.620)], (x, 1.0, 2.2))
            seat("cloth", [C(.18, .84, 1.555), C(.25, .82, 1.500), C(.165, 1.020, 1.570), C(.125, 1.040, 1.610)], (x + s, 1.0, 1.9)); seat("switch", [C(0, .31, 1.60), C(.245, .31, 1.52), C(.25, .82, 1.505), C(.165, 1.020, 1.575), C(0, 1.060, 1.625)], (x, .8, 1.0))
            seat("belt", [C(.050, .86, 1.562), C(.100, .86, 1.557), C(.062, .52, 1.420), C(.012, .52, 1.420)], (x, .5, 2.2)); seat("belt", [C(.02, .492, 1.330), C(.02, .480, 1.385), C(.225, .580, 1.410), C(.225, .590, 1.355)], (x, 0, 1.2))
        m.face("cloth", [(x - .15, .350, .991), (x + .15, .350, .991), (x + .17, FLOOR, 1.000), (x - .17, FLOOR, 1.000)], (x, .4, 2)); m.tube("metal", (x, .395, 1.345), (x, .425, 1.325), .030, .028, 10, cap="metal")
    # --- Column, stalks, pedals out of the floor, the lever's boot, handbrake ---
    m.tube("switch", (DX, .690, .800), (DX, .672, .900), .052, .046, 12); m.tube("switch", (DX, .672, .900), (DX, .655, .965), .046, .040, 12); m.tube("metal", (DX, .655, .965), (DX, .650, .982), .030, .030, 10)
    for dy, l in ((.004, .150), (-.014, .120)): m.tube("metal", (DX - .035, .672 + dy, .925), (DX - .035 - l, .690 + dy, .935), .0035, .0035, 5); m.tube("switch", (DX - .030 - l, .690 + dy, .935), (DX - .062 - l, .693 + dy, .937), .007, .009, 7, cap="switch")
    for x, y, w, h in ((-.520, .330, .055, .070), (-.410, .330, .055, .070), (-.285, .300, .045, .150)):
        q = lambda u, v: (x - w / 2 + w * u, y + h * v, .640 - .040 * v); m.face("alu" if h > .1 else "metal", [q(0, 0), q(1, 0), q(1, 1), q(0, 1)], (x, y, 0)); m.tube("switch", (x, FLOOR, .560), (x, y + h * .4, .615), .009, .008, 5)
        for u in (.28, .72):
            for v in (.2, .5, .8): c = q(u, v); m.disc("well", (c[0], c[1] + .002, c[2] + .002), .006, (0, .3, 1), 6)
    x, y, z = LEVER; m.box("switch", (x - .085, .385, z - .130), (x + .085, .412, z + .075)); [m.tube("switch", (x, .412 + k * .017, z - .030 + k * .008), (x, .425 + k * .017, z - .028 + k * .008), .062 - k * .010, .058 - k * .010, 12, cap="switch") for k in range(5)]
    m.tube("metal", (-.075, .380, 1.300), (-.075, .470, 1.130), .009, .009, 7); m.tube("switch", (-.075, .470, 1.130), (-.075, .510, 1.055), .014, .013, 8, cap="switch"); m.box("switch", (-.095, .360, 1.27), (-.055, .392, 1.34))
    return m

def steering_wheel():
    """Faces +z, toward the driver. A rim of dark wood, three bright spokes with holes, a bare boss with six screws."""
    m = Mesh(); R, r, N, K_ = .186, .0125, 30, 7
    P = lambda i, k: ((R + r * math.cos(math.tau * k / K_)) * math.cos(math.tau * i / N), (R + r * math.cos(math.tau * k / K_)) * math.sin(math.tau * i / N), r * 1.15 * math.sin(math.tau * k / K_))
    for i in range(N):
        c = (R * math.cos(math.tau * (i + .5) / N), R * math.sin(math.tau * (i + .5) / N), 0)
        for k in range(K_): m.face("wood", [P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1)], c)
    for a in (math.radians(12), math.radians(168), -math.pi / 2):
        c, s = math.cos(a), math.sin(a); q = lambda l, w, z: (l * c - w * s, l * s + w * c, z)
        for l0, l1, w0, w1, z0, z1 in ((.020, .080, .030, .021, -.030, -.022), (.080, R - .004, .021, .015, -.022, 0)): m.face("alu", [q(l0, -w0, z0), q(l0, w0, z0), q(l1, w1, z1), q(l1, -w1, z1)], (0, 0, -1), both=True)
        for l, h in ((.083, .0125), (.112, .0105), (.138, .0085)): z = -.022 + .022 * max(l - .080, 0) / .102; p = q(l, 0, z + .0036); m.disc("well", p, h, (0, 0, 1), 10); m.disc("well", (p[0], p[1], z - .0048), h, (0, 0, -1), 10)
    m.tube("alu", (0, 0, -.060), (0, 0, -.026), .036, .036, 16, cap="alu"); m.tube("metal", (0, 0, -.026), (0, 0, -.020), .023, .021, 14, cap="well")
    for i in range(6): a = math.tau * (i + .5) / 6; m.tube("switch", (.029 * math.cos(a), .029 * math.sin(a), -.027), (.029 * math.cos(a), .029 * math.sin(a), -.021), .004, .0035, 6, cap="switch")
    return m

def lever():
    """A long bright rod that leans back, with a black ball."""
    m = Mesh(); m.tube("alu", (0, 0, 0), (0, .118, .052), .0075, .0065, 8); m.tube("metal", (0, .112, .049), (0, .124, .055), .010, .010, 8); c = V((0, .142, .063)); r = .0265
    rows = [[(c.x + r * math.sin(math.pi * i / 6) * math.cos(math.tau * k / 10), c.y + r * math.cos(math.pi * i / 6), c.z + r * math.sin(math.pi * i / 6) * math.sin(math.tau * k / 10)) for k in range(10)] for i in range(7)]
    for a, b in zip(rows, rows[1:]):
        for k in range(10): m.face("switch", [a[k], a[(k + 1) % 10], b[(k + 1) % 10], b[k]], tuple(c))
    return m

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, mesh, deg, file in (("AlfaGTACockpit", cabin(), 32, "gta_cockpit"), ("AlfaGTASteeringWheel", steering_wheel(), 60, "gta_steering_wheel"), ("AlfaGTAGearLever", lever(), 60, "gta_gear_lever")):
        ob = mesh.build(name, deg); export(ob, os.path.join(ROOT, "game", "models", file + ".glb")); report_flicker(name, find_flicker(ob))
        if name == "AlfaGTACockpit": report_gaps(find_gaps(ob, build_gta.body().build("Hull"), EYE))
    def spot(px, py): x, y = at(px, py); return [x, y, face_z(y) + .006]
    json.dump({"eye": EYE, "wheel": WHEEL, "wheelTilt": TILT, "lever": LEVER, "gauges": [
        dict(name="speed", at=spot(*BIG[0]), length=.043, start=225, end=-45, min=0, max=220), dict(name="rev", at=spot(*BIG[1]), length=.043, start=225, end=-45, min=0, max=10000),
        dict(name="oilpress", at=spot(*SMALL[0]), length=.020, start=210, end=-30, min=0, max=8), dict(name="water", at=spot(*SMALL[1]), length=.020, start=210, end=-30, min=0, max=120)]},
        open(os.path.join(ROOT, "game", "data", "cockpit_gta.json"), "w"), indent=1)
