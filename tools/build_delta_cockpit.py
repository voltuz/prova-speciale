"""Builds the Delta's Group A cabin and its moving parts. Run with Blender:
     blender -b --factory-startup -P tools/build_delta_cockpit.py
Left-hand drive. Everything on the dashboard is measured from the straight-on photo of the Martini works cabin in
reference/delta/cabin (62b9b2...jpg: 900 pixels to a metre at the dash, middle of the car at pixel 787); depth, doors and seats
come from the three photos of the 1993 works car beside it. The flat parts are painted by paint_delta_dash.py.
Also writes game/data/cockpit_delta.json, with the digital display the game lights up.
"""
import bpy, json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
import build_cockpit as kit
import build_delta
from carkit import find_flicker, find_gaps, report_flicker, report_gaps
from build_cockpit import inner

DX, DZ = -.36, .800                 # driver's centre line, dash face
EYE = (DX, 1.150, 1.390)
WHEEL, TILT = (DX, .722, .985), -22
LEVER = (-.020, .470, 1.060)
kit.CENTRE = (0, .95, 1.45)
CELL = {"panel": (0, 0, 506, 174), "gauges": (512, 0, 334, 184), "console": (0, 190, 296, 354), "fuses": (300, 190, 214, 260), "relay": (520, 190, 206, 130), "trip": (520, 330, 252, 114),
        "radio": (520, 450, 220, 54), "badge": (860, 0, 128, 128), "cloth": (740, 190, 256, 128), "strip": (300, 460, 200, 40), "maker": (0, 560, 200, 60)}
PM = 1200                           # texture pixels per metre on the dash
PANEL, BOX = (-.574, .803), (-.147, .801)   # lower left corners of the instrument panel and the box beside it

def uv(name, u, v): x, y, w, h = CELL[name]; return (x + w * u) / 1024, 1 - (y + h * (1 - v)) / 1024
def patch(m, name, x, y, z, w=None, h=None, tilt=0.0):
    """One cell of the texture facing the driver, lower left corner at x, y. tilt moves the top away."""
    W, H = CELL[name][2] / PM if w is None else w, CELL[name][3] / PM if h is None else h
    m.face("dial", [(x, y, z), (x + W, y, z), (x + W, y + H, z - tilt), (x, y + H, z - tilt)], (x + W / 2, y + H / 2, z - 1), uv=[uv(name, 0, 0), uv(name, 1, 0), uv(name, 1, 1), uv(name, 0, 1)])
    return W, H
def frame(m, mat, x, y, w, h, z0, z1, t=.012):
    """A raised border around a rectangle."""
    for lo, hi in (((x - t, y - t, z0), (x + w + t, y, z1)), ((x - t, y + h, z0), (x + w + t, y + h + t, z1)), ((x - t, y, z0), (x, y + h, z1)), ((x + w, y, z0), (x + w + t, y + h, z1))): m.box(mat, lo, hi)

def normal(mesh, k):
    ps = [mesh.verts[i] for i in mesh.faces[k]]; n = V((0, 0, 0))
    for a, b in zip(ps, ps[1:] + ps[:1]): n += (a - ps[0]).cross(b - ps[0])
    return n.normalized() * .1

def cabin():
    m = Mesh(); w = .715
    # --- Dash top, running to the screen, and what lies behind the panels ---
    base = [(0, .926, .352), (.42, .923, .382), (.60, .918, .428), (.690, .905, .482)]; edge = [(x, .952, DZ + .004) for x in (0, .42, .60, .690)]
    for i in range(3):
        m.sym("pad", [base[i], base[i + 1], edge[i + 1], edge[i]], (0, 0, .6)); under = lambda p: (p[0], p[1] - .030, p[2] - .130); m.sym("switch", [base[i], base[i + 1], under(base[i + 1]), under(base[i])], (0, 0, .6))   # and the scuttle below the screen
    glass = [(0, .920, .334), (.42, .917, .364), (.60, .915, .408), (.700, .913, .455)]                                # the lower edge of the screen
    for i in range(3): m.sym("pad", [base[i], base[i + 1], glass[i + 1], glass[i]], (base[i][0], 0, .3))
    m.face("dash", [(-w, .970, DZ - .022), (w, .970, DZ - .022), (w, .690, DZ - .022), (-w, .690, DZ - .022)], (0, .85, 0))
    # Left: vent, then the instrument housing with its hood
    m.box("dash", (-w, .800, DZ - .022), (PANEL[0] - .012, .960, DZ + .004)); m.box("switch", (-.664, .826, DZ), (-.592, .926, DZ + .006))
    for k in range(6): m.box("pad", (-.662, .833 + k * .016, DZ + .006), (-.594, .838 + k * .016, DZ + .013))
    pw, ph = CELL["panel"][2] / PM, CELL["panel"][3] / PM; patch(m, "panel", *PANEL, DZ - .016)
    frame(m, "pad", *PANEL, pw, ph, DZ - .022, DZ + .022); m.box("pad", (PANEL[0] - .012, PANEL[1] + ph + .004, DZ), (PANEL[0] + pw + .012, PANEL[1] + ph + .016, DZ + .052))
    for y in (.8385, .8955): m.box("switch", (PANEL[0] + .078, y, DZ - .016), (PANEL[0] + .102, y + .024, DZ - .011))                    # square warning lamps
    # Beside it: boost gauge and switches
    bw, bh = CELL["gauges"][2] / PM, CELL["gauges"][3] / PM; patch(m, "gauges", *BOX, DZ + .006); frame(m, "pad", *BOX, bw, bh, DZ - .022, DZ + .024, .010)
    for x, c in ((.150, "metal"), (.200, "white"), (.250, "metal")): px, py = BOX[0] + (x * 1000 + 0) / PM, BOX[1] + bh - 58 / PM; m.tube(c, (px, py, DZ + .006), (px - (.012 if c == "white" else 0), py - (.010 if c == "white" else 0), DZ + .026), .005, .006, 6, cap=c)
    gx, gy = BOX[0] + 68 / PM, BOX[1] + bh - 86 / PM; m.tube("metal", (gx, gy, DZ + .006), (gx, gy, DZ + .013), .0335, .0325, 18)
    # Lower edge of the dash: the padded roll in front of the driver's knees, and a small switch box
    m.face("pad", [(-w, .790, DZ), (-.135, .790, DZ), (-.135, .772, DZ + .030), (-w, .772, DZ + .030)], (0, .5, DZ - .1)); m.face("dash", [(-w, .772, DZ + .030), (-.135, .772, DZ + .030), (-.135, .715, DZ + .012), (-w, .715, DZ + .012)], (0, .74, 0))
    m.face("pad", [(-w, .715, DZ + .012), (-.135, .715, DZ + .012), (-.135, .700, DZ + .070), (-w, .700, DZ + .070)], (0, .3, DZ)); m.face("pad", [(-w, .700, DZ + .070), (-.135, .700, DZ + .070), (-.135, .655, DZ + .060), (-w, .655, DZ + .060)], (0, .68, 0)); m.face("well", [(-w, .655, DZ + .060), (-.135, .655, DZ + .060), (-.135, .650, DZ - .2), (-w, .650, DZ - .2)], (0, 2, DZ))
    m.box("switch", (-.225, .728, DZ + .012), (-.140, .786, DZ + .034)); m.tube("switch", (-.200, .757, DZ + .034), (-.200, .757, DZ + .050), .010, .010, 8, cap="switch"); m.tube("metal", (-.165, .755, DZ + .034), (-.160, .764, DZ + .052), .003, .004, 5, cap="metal")
    for x in (-.183, -.165): m.box("belt", (x, .776, DZ + .034), (x + .010, .780, DZ + .036))
    # --- Centre console, leaning back slightly ---
    cw, ch = CELL["console"][2] / PM, CELL["console"][3] / PM; cx, cy = -cw / 2, .500; zc = DZ + .058
    m.box("dash", (cx - .009, cy - .10, DZ - .05), (cx + cw + .009, cy + ch - .004, zc - .004)); patch(m, "console", cx, cy, zc)
    for k in range(3): x = cx + (54 + k * 94) / PM; y = cy + ch - 222 / PM; m.tube("switch", (x, y, zc), (x, y, zc + .020), .0215, .0185, 12, cap="pad")
    for k in range(7): x = cx + (38 + k * 36) / PM; y = cy + ch - 138 / PM; m.tube("switch", (x, y, zc), (x, y, zc + .010), .0075, .0065, 7, cap="belt" if k == 5 else "metal")
    frame(m, "pad", cx + 14 / PM, cy + ch - 110 / PM, 268 / PM, 96 / PM, zc, zc + .010, .006); frame(m, "pad", cx, cy, cw, ch, zc - .02, zc + .006, .013)
    m.tube("gold", (cx + .055, cy + .045, zc), (cx + .055, cy + .045, zc + .030), .021, .021, 12, cap="gold"); m.disc("switch", (cx + .055, cy + .045, zc + .032), .012, (0, 0, 1), 10)
    m.box("belt", (cx + .168, cy + .030, zc), (cx + .186, cy + .062, zc + .022)); m.box("belt", (cx + .150, cy + .016, zc + .022), (cx + .218, cy + .036, zc + .034))           # fire extinguisher pull
    m.tube("metal", (cx + .180, cy - .010, zc - .01), (cx + .196, cy - .060, zc + .05), .009, .011, 7, cap="metal")
    # --- Co-driver's side: one flat black board held by studs, standing out from the dash ---
    zb = DZ + .030; bx0, bx1, by0, by1 = .1445, w, .700, .962
    m.box("dash", (bx0, by0, DZ - .022), (bx1, by1, zb)); m.face("pad", [(bx0, by1, zb), (bx1, by1, zb), (bx1, .971, DZ - .01), (bx0, .971, DZ - .01)], (0, .5, zb))
    patch(m, "fuses", .181, .728, zb + .008); m.box("switch", (.178, .725, zb), (.362, .948, zb + .004))
    for x, y in ((.172, .905), (.370, .905), (.172, .790), (.372, .820), (.392, .945), (.60, .948), (.695, .930), (.700, .760), (.655, .735)): m.tube("metal", (x, y, zb), (x, y, zb + .009), .0062, .0062, 7, cap="metal")
    for x in (.262, .306): m.disc("belt", (x, .953, zb + .004), .005, (0, 0, 1), 6)
    m.box("switch", (.406, .821, zb), (.584, .935, zb + .044)); patch(m, "relay", .409, .824, zb + .046)
    m.tube("white", (.584, .880, zb + .03), (.604, .850, zb + .025), .005, .005, 5); m.tube("white", (.604, .850, zb + .025), (.590, .815, zb + .02), .005, .005, 5)
    m.box("gold", (.367, .700, zb), (.583, .801, zb + .040)); patch(m, "trip", .370, .703, zb + .062, tilt=.014);
    for x in (.367, .583): m.face("gold", [(x, .700, zb + .040), (x, .700, zb + .062), (x, .801, zb + .048), (x, .801, zb + .040)], (.475, .75, zb))
    m.face("gold", [(.367, .801, zb + .040), (.583, .801, zb + .040), (.583, .801, zb + .048), (.367, .801, zb + .048)], (.475, .5, zb)); m.face("gold", [(.367, .700, zb + .040), (.583, .700, zb + .040), (.583, .700, zb + .062), (.367, .700, zb + .062)], (.475, .9, zb)); m.box("metal", (.625, .752, zb), (.672, .815, zb + .002))
    # Radio below the board, and the cream handset with its coiled lead
    m.box("switch", (.268, .642, DZ - .06), (.455, .694, zb + .018)); patch(m, "radio", .270, .645, zb + .020)
    m.box("white", (.146, .624, zb - .01), (.212, .690, zb + .048), False, .9); m.box("dash", (.158, .634, zb + .048), (.200, .652, zb + .051))
    lead = [(.155 + .060 * t + .012 * math.sin(t * 60), .620 - .150 * math.sin(math.pi * t) + .040 * t, zb + .020 + .010 * math.cos(t * 60)) for t in (i / 26 for i in range(27))]
    for a, b in zip(lead, lead[1:]): m.tube("switch", a, b, .005, .005, 4)
    # --- Shell: pillars, roof, doors, tail ---
    Ab, At, Bt, Bb = (.700, .945, .480), (.514, 1.292, 1.010), (.532, 1.290, 1.095), (.736, .936, .625)
    inner(m, "pad", [Ab, At, Bt, Bb]); inner(m, "pad", [Ab, Bb, (.730, .70, .62), (.715, .70, .50)])
    rows = [[(0, 1.322, 1.000), (.25, 1.320, 1.003), (.43, 1.310, 1.010), (.525, 1.288, 1.022)]] + [[(0, y, z), (.27, y - .003, z), (.46, y - .015, z), (.540, y - .042, z)] for y, z in ((1.340, 1.18), (1.356, 1.63), (1.350, 2.08), (1.328, 2.43))]
    for A, B in zip(rows, rows[1:]):
        for i in range(3): inner(m, "pad", [A[i], A[i + 1], B[i + 1], B[i]])
    # The inside of the body itself: window frames, pillars, roof, tailgate and the tops of the doors. The very same corners,
    # turned round, so there is no crack to look through; what the lining above covers stays behind it.
    hull = build_delta.body()
    for k in hull.shell: m.face("pad", [tuple(hull.verts[i]) for i in reversed(hull.faces[k])], tuple(sum((hull.verts[i] for i in hull.faces[k]), V((0, 0, 0))) / len(hull.faces[k]) + normal(hull, k)))
    # The sun strip seen through the glass, lettering reversed. Kept narrower than outside, so the road stays in view.
    gb, gt = [(0, .920, .334), (.42, .917, .364), (.60, .915, .408), (.700, .913, .455)], [(0, 1.306, .916), (.18, 1.304, .919), (.34, 1.298, .927), (.526, 1.260, .948)]
    q = lambda i, t: tuple(u + (v - u) * t for u, v in zip(gb[abs(i)], gt[abs(i)])); sx = lambda i, t: ((-1 if i < 0 else 1) * q(i, t)[0], q(i, t)[1] - .006, q(i, t)[2] + .006); span = q(3, .95)[0]
    for i in range(-3, 3): a0, b0, b1, a1 = sx(i, .905), sx(i + 1, .905), sx(i + 1, .985), sx(i, .985); u = lambda p: .5 + p[0] / span / 2; m.face("dial", [a0, b0, b1, a1], (0, 1.6, .2), uv=[uv("strip", min(max(u(p), 0), 1), v) for p, v in ((sx(i, .945), 0), (sx(i + 1, .945), 0), (sx(i + 1, .945), 1), (sx(i, .945), 1))])
    rail = lambda z: (.540, 1.300 - .02 * abs(z - 1.6), z); sill = lambda z: (.742, .940, z)
    for b0, t0, b1, t1 in ((1.440, 1.430, 1.545, 1.520), (2.120, 1.985, 2.150, 2.010), (2.330, 2.135, 2.560, 2.330)): inner(m, "pad", [sill(b0), rail(t0), rail(t1), sill(b1)])
    inner(m, "pad", [sill(2.560), rail(2.330), (.525, 1.255, 2.54), (.680, .890, 3.05), (.720, .900, 2.98)])
    for z0, z1 in ((1.490, 2.330), (2.330, 2.930)): inner(m, "lining", [sill(z0), sill(z1), (.772, .74, z1), (.772, .74, z0)]); inner(m, "lining", [(.772, .74, z0), (.772, .74, z1), (.735, .24, z1), (.735, .24, z0)])
    # Front doors: black rail, striped cloth, black lower half with a long pull handle and the window winder
    for s in (-1, 1):
        k = lambda x, y, z: (s * x, y, z); away = (s * 3, .7, 1.1)
        kx = .694; m.tube("switch", k(kx + .020, .952, .672), k(kx, .948, .678), .016, .013, 10, cap="switch"); m.tube("well", k(kx + .002, .948, .678), k(kx - .004, .947, .680), .007, .006, 8, cap="well")   # the adjuster of the mirror, on the plate in the corner of the window
        m.face("pad", [k(.742, .940, .625), k(.742, .940, 1.490), k(.752, .885, 1.490), k(.752, .885, .625)], away)
        m.face("dial", [k(.752, .885, .625), k(.752, .885, 1.490), k(.772, .640, 1.490), k(.772, .640, .625)], away, uv=[uv("cloth", 0, 1), uv("cloth", 1, 1), uv("cloth", 1, 0), uv("cloth", 0, 0)])
        m.face("switch", [k(.772, .640, .625), k(.772, .640, 1.490), k(.735, .24, 1.490), k(.735, .24, .625)], away)
        for a, b, r in (((.735, .850, .760), (.728, .800, .850), .016), ((.728, .800, .850), (.722, .665, 1.060), .018), ((.722, .665, 1.060), (.722, .640, 1.420), .022)): m.tube("switch", k(*a), k(*b), r, r, 7)   # handle running into the armrest
        m.box("switch", (min(s * .725, s * .775), .590, 1.040), (max(s * .725, s * .775), .640, 1.430)); m.tube("switch", k(.752, .800, 1.180), k(.735, .800, 1.180), .018, .016, 8, cap="switch"); m.tube("switch", k(.736, .800, 1.180), k(.730, .735, 1.195), .008, .007, 5); m.tube("switch", k(.733, .735, 1.195), k(.705, .735, 1.195), .010, .010, 7, cap="switch")
    m.sym("lining", [(0, .890, 3.06), (.680, .890, 3.05), (.70, .30, 2.98), (0, .30, 3.02)], (0, .6, 9)); m.sym("lining", [(0, .30, 2.98), (.75, .30, 2.98), (.75, .30, 2.45), (0, .30, 2.45)], (0, 0, 2.7)); m.sym("lining", [(0, .30, 2.45), (.75, .30, 2.45), (.75, .24, 2.40), (0, .24, 2.40)], (0, 0, 3))
    m.sym("floor", [(0, .240, .42), (.70, .240, .42), (.70, .240, 2.42), (0, .240, 2.42)], (0, 0, 1)); m.sym("lining", [(.70, .240, .42), (.75, .300, .42), (.75, .300, 2.42), (.70, .240, 2.42)], (.8, 0, 1))
    m.face("lining", [(-.75, .22, .46), (.75, .22, .46), (.75, .95, .52), (-.75, .95, .52)], (0, .5, -1)); m.face("metal", [(.17, .47, .64), (.60, .47, .64), (.62, .690, .70), (.15, .690, .70)], (.4, .6, 0), both=True)   # heat shield foil above the co-driver's feet
    m.box("lining", (-.105, .240, .46), (.105, .400, 2.40)); m.box("lining", (.50, .24, .44), (.75, .60, .68), True); m.box("lining", (.41, .24, 2.10), (.765, .71, 2.87), True)                   # tunnel, wheel arches
    m.tube("metal", (.32, .56, 2.62), (-.32, .56, 2.62), .150, .150, 10, cap="metal"); m.tube("tyre", (0, .33, 2.10), (0, .50, 2.10), .30, .30, 14, cap="tyre")   # tank, spare wheel
    # --- Roll cage: thick grey tube along the pillar, held by white cable ties ---
    for a, b, r in (((.690, .925, .570), (.505, 1.282, 1.045), .025), ((.505, 1.282, 1.045), (.515, 1.272, 1.560), .023), ((.515, 1.262, 1.560), (.700, .900, 1.545), .023), ((.700, .900, 1.545), (.715, .260, 1.540), .023), ((.690, .925, .570), (.700, .260, .640), .024),
                    ((.520, 1.260, 1.570), (.640, .420, 2.540), .020), ((.697, .655, .620), (.712, .470, 1.530), .021), ((.699, .500, .630), (.712, .300, 1.530), .021)): m.tube("metal", a, b, r, r, 8, True)
    for t in (.16, .42, .68): p = tuple(u + (v - u) * t for u, v in zip((.690, .925, .570), (.505, 1.282, 1.045))); e = tuple(u + (v - u) * (t + .012) for u, v in zip((.690, .925, .570), (.505, 1.282, 1.045))); m.tube("white", p, e, .0265, .0265, 8, True)
    m.tube("metal", (-.515, 1.262, 1.560), (.515, 1.262, 1.560), .023, .023, 7); m.tube("metal", (-.505, 1.290, 1.050), (.505, 1.290, 1.050), .021, .021, 8); m.tube("metal", (-.700, .820, 1.545), (.700, .820, 1.545), .020, .020, 7)
    m.tube("metal", (-.520, 1.260, 1.560), (.700, .300, 1.550), .020, .020, 7); m.tube("metal", (-.640, .420, 2.540), (.520, 1.260, 1.570), .018, .018, 6)
    # --- Seats and harnesses ---
    for x in (DX, -DX):
        for s in (-1, 1):
            C = lambda a, y, z: (x + s * a, y, z); seat = m.face
            seat("cloth", [C(0, .455, 1.02), C(.18, .475, 1.02), C(.18, .435, 1.42), C(0, .405, 1.42)], (x, 0, 1.2))
            seat("cloth", [C(.18, .475, 1.02), C(.245, .560, 1.06), C(.245, .600, 1.42), C(.18, .435, 1.42)], (x + s, .2, 1.2))
            seat("cloth", [C(.245, .560, 1.06), C(.258, .260, 1.06), C(.258, .260, 1.52), C(.245, .600, 1.42)], (x, .4, 1.2))
            seat("cloth", [C(0, .405, 1.42), C(.18, .435, 1.42), C(.205, .88, 1.585), C(0, .88, 1.610)], (x, .6, 2.2))
            seat("cloth", [C(.18, .435, 1.42), C(.245, .600, 1.42), C(.265, .90, 1.510), C(.205, .88, 1.585)], (x + s, .6, 2.0))
            seat("cloth", [C(0, .88, 1.610), C(.205, .88, 1.585), C(.150, 1.170, 1.660), C(0, 1.185, 1.670)], (x, 1.0, 2.2))
            seat("cloth", [C(.205, .88, 1.585), C(.265, .90, 1.510), C(.185, 1.150, 1.600), C(.150, 1.170, 1.660)], (x + s, 1.0, 2.0))
            seat("switch", [C(0, .26, 1.60), C(.258, .26, 1.52), C(.265, .90, 1.515), C(.185, 1.150, 1.605), C(0, 1.185, 1.675)], (x, .8, 1.0))
            seat("belt", [C(.050, .90, 1.592), C(.112, .90, 1.586), C(.062, .52, 1.416), C(.012, .52, 1.416)], (x, .5, 2.2)); seat("belt", [C(.02, .492, 1.330), C(.02, .480, 1.385), C(.235, .590, 1.410), C(.235, .600, 1.355)], (x, 0, 1.3))
        m.face("cloth", [(x - .18, .475, 1.02), (x + .18, .475, 1.02), (x + .20, .26, 1.03), (x - .20, .26, 1.03)], (x, .4, 2)); m.tube("switch", (x, .500, 1.375), (x, .528, 1.355), .036, .034, 10, cap="switch")
    # --- Pedals, footrest, lever ---
    for x, tall, tilt in ((-.565, .100, 0), (-.450, .075, 0), (-.345, .075, 0), (-.245, .125, .02)):   # footrest, clutch, brake, throttle: drilled alloy plates
        P = lambda u, t: (x - .032 + .064 * u + tilt * t, .36 + tall * t, .640 - .034 * t); m.face("alu", [P(0, 0), P(1, 0), P(1, 1), P(0, 1)], (x, .36, 0)); m.tube("metal", (x, .38 + tall, .600), (x, .68, .62), .008, .008, 5)
        for u in (.25, .75):
            for t in (.2, .5, .8): c = P(u, t); m.disc("well", (c[0], c[1] + .003, c[2] + .002), .006, (0, .3, 1), 6)
    for i in range(4): m.box("switch", (.20 + i * .085, .30, .560), (.262 + i * .085, .46, .600), False)                             # co-driver's footrest pads
    x, y, z = LEVER; m.box("lining", (x - .062, .398, z - .075), (x + .062, .440, z + .075)); m.box("metal", (x - .055, .440, z - .066), (x + .055, .447, z + .066)); [m.tube("gold", (x + a, .447, z + b), (x + a, .452, z + b), .006, .006, 6, cap="gold") for a in (-.044, .044) for b in (-.054, .054)]
    for k in range(5): r = .046 - k * .0065; m.tube("switch", (x, .447 + k * .012, z), (x, .454 + k * .012, z), r, r, 12, cap="switch"); m.tube("pad", (x, .454 + k * .012, z), (x, .459 + k * .012, z), r - .005, r - .006, 12)
    m.tube("metal", (.075, .400, 1.120), (.075, .600, 1.040), .009, .009, 6); m.tube("switch", (.075, .600, 1.040), (.075, .705, 1.000), .015, .015, 7, cap="switch"); m.tube("belt", (.045, .440, .965), (.045, .475, .985), .008, .008, 6); m.box("belt", (.028, .472, .975), (.062, .488, .995))   # hydraulic handbrake, isolator
    m.tube("tube", (DX, .705, .66), (DX, .738, .958), .034, .030, 9); m.tube("switch", (DX, .740, .90), (DX - .150, .775, .885), .007, .010, 6, cap="switch"); m.tube("switch", (DX, .740, .90), (DX + .150, .775, .885), .007, .010, 6, cap="switch"); m.tube("metal", (DX, .738, .950), (DX, .742, .968), .026, .026, 9)
    return m

def steering_wheel():
    """Faces +z, toward the driver. Black suede rim with a yellow band, and one broad plate across with two holes on each side."""
    m = Mesh(); R, r, N, K = .165, .0165, 28, 7
    P = lambda i, k: ((R + r * math.cos(math.tau * k / K)) * math.cos(math.tau * i / N), (R + r * math.cos(math.tau * k / K)) * math.sin(math.tau * i / N), r * math.sin(math.tau * k / K))
    for i in range(N):
        c = (R * math.cos(math.tau * (i + .5) / N), R * math.sin(math.tau * (i + .5) / N), 0)
        for k in range(K): m.face("switch", [P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1)], c)
    m.box("gold", (-.006, R - .018, -.018), (.006, R + .018, .018))
    outline = lambda s, z: [(s * .000, .046, -.012 + z), (s * .046, .034, -.012 + z), (s * .080, .014, -.006 + z), (s * (R - .008), .012, z), (s * (R - .006), -.050, z), (s * .080, -.046, -.006 + z), (s * .046, -.046, -.012 + z), (s * .000, -.052, -.012 + z)]
    for s in (-1, 1):
        o = outline(s, 0); m.face("tube", [o[0], o[1], o[6], o[7]], (0, 0, -1), both=True); m.face("tube", [o[1], o[2], o[5], o[6]], (0, 0, -1), both=True); m.face("tube", [o[2], o[3], o[4], o[5]], (0, 0, -1), both=True)
        for x, y, h in ((.082, -.016, .009), (.108, -.018, .0085)): m.disc("well", (s * x, y, -.002), h, (0, 0, 1), 9)
    for i in range(6): a = math.tau * i / 6; m.disc("metal", (.041 * math.cos(a), .041 * math.sin(a) - .003, -.009), .004, (0, 0, 1), 6)
    m.face("dial", [(.122, -.046, .0015), (.154, -.047, .002), (.154, -.034, .002), (.122, -.034, .0015)], (0, 0, -1), uv=[uv("maker", 0, 0), uv("maker", 1, 0), uv("maker", 1, 1), uv("maker", 0, 1)])
    ring = [(math.cos(math.tau * i / 16), math.sin(math.tau * i / 16)) for i in range(16)]; m.tube("switch", (0, -.003, -.012), (0, -.003, .010), .034, .031, 16)
    m.face("dial", [(a * .031, b * .031 - .003, .010) for a, b in ring], (0, 0, -1), uv=[uv("badge", .5 + a * .5, .5 + b * .5) for a, b in ring])
    return m

def lever():
    """A chrome shaft with a pale collar and a black ball."""
    m = Mesh(); m.tube("metal", (0, 0, 0), (.0026, .171, -.025), .009, .008, 8); m.tube("alu", (.0015, .100, -.014), (.0025, .165, -.024), .013, .013, 9, cap="alu"); m.tube("white", (.0025, .165, -.024), (.0026, .171, -.025), .024, .024, 12, cap="white"); m.tube("switch", (.003, .171, -.025), (.004, .225, -.033), .008, .008, 7)
    c = V((.004, .245, -.036)); r = .027; rows = [[(c.x + r * math.sin(math.pi * i / 6) * math.cos(math.tau * k / 10), c.y + r * math.cos(math.pi * i / 6), c.z + r * math.sin(math.pi * i / 6) * math.sin(math.tau * k / 10)) for k in range(10)] for i in range(7)]
    for a, b in zip(rows, rows[1:]):
        for k in range(10): m.face("switch", [a[k], a[(k + 1) % 10], b[(k + 1) % 10], b[k]], tuple(c))
    return m

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, mesh, deg, file in (("DeltaCockpit", cabin(), 30, "delta_cockpit"), ("DeltaSteeringWheel", steering_wheel(), 60, "delta_steering_wheel"), ("DeltaGearLever", lever(), 60, "delta_gear_lever")):
        ob = mesh.build(name, deg); export(ob, os.path.join(ROOT, "game", "models", file + ".glb")); report_flicker(name, find_flicker(ob))
        if name == "DeltaCockpit": report_gaps(find_gaps(ob, build_delta.body().build("Hull"), EYE))
    at = lambda px, py, z=DZ - .0135: [PANEL[0] + px / PM, PANEL[1] + (174 - py) / PM, z]      # a spot on the instrument panel, in texture pixels
    json.dump({"eye": EYE, "wheel": WHEEL, "wheelTilt": TILT, "lever": LEVER,
               "gauges": [dict(name="boost", at=[BOX[0] + 68 / PM, BOX[1] + (184 - 92) / PM, DZ + .012], length=.0225, start=170, end=10, min=0, max=2)],
               # The display: an arc of segments for the revs (0 to 9000), and the speed, given by its lower right corner
               "display": dict(centre=at(254, 132), rx=86 / PM, ry=88 / PM, inner=.80, start=188, end=62, max=9000, speed=at(328, 138), digit=38 / PM)},
              open(os.path.join(ROOT, "game", "data", "cockpit_delta.json"), "w"), indent=1)
