"""The surfaces of the Citroen Xsara Kit Car (F2, 1999) as functions, without any Blender code. build_xsara.py cuts the panels out of them.
Measured from seven photos, most of them of the very car that won Catalunya in 1999, 22 BJM 92 (reference/xsara/photos): from the front, the
right side, the rear left twice, a sister from the front left, and the car at speed from the left, 23 m away. reference/xsara/tests/solve.py
worked out the cameras and about 50 points together, which agree to about a pixel (2 to 8 mm); spots.py gives silhouettes, flatten.py lays
photos flat for tracing. Scale: wheelbase 2.555 m, widths 1.848 and 1.855 m over the wheels (FIA form A-5583, extension 03/01 VK).
All tables describe the right-hand side. Heights are those of the standing car, which carries its nose lower than its tail.
"""
import math
from shapekit import Bumper, Flank, along, away, clamp, lerp, smooth, within

DROP = .0

# --- Flank, nine rows: top edge (bonnet seam, then the line under the windows), two on the shoulder, widest line, upper and lower edge of
# the rubbing strip, lower edge of the door, ledge of the sill, bottom. The front wing ends in a sharp edge (EDGE) and steps in to the door. ---
EDGE, STEP = .388, .432
SIDE_ = {
    -.630: [(.636, .583), (.650, .580), (.664, .574), (.680, .560), (.700, .520), (.710, .440), (.715, .300), (.715, .220), (.715, .130)],
    -.560: [(.648, .610), (.680, .601), (.708, .586), (.736, .558), (.757, .510), (.765, .440), (.770, .300), (.770, .220), (.770, .130)],
    -.500: [(.658, .633), (.705, .618), (.746, .594), (.788, .552), (.818, .500), (.828, .440), (.835, .300), (.835, .220), (.835, .130)],
    -.400: [(.674, .669), (.745, .652), (.812, .624), (.870, .574), (.903, .500), (.908, .440), (.915, .300), (.915, .220), (.915, .130)],
    -.300: [(.688, .701), (.762, .686), (.835, .660), (.896, .612), (.920, .530), (.924, .440), (.927, .300), (.928, .220), (.928, .130)],
    -.150: [(.701, .740), (.778, .727), (.858, .706), (.911, .668), (.925, .580), (.925, .440), (.927, .300), (.928, .220), (.928, .125)],
    .000: [(.708, .772), (.787, .761), (.866, .740), (.914, .703), (.925, .610), (.925, .440), (.925, .300), (.926, .220), (.925, .120)],
    .150: [(.711, .803), (.790, .790), (.868, .764), (.913, .715), (.923, .600), (.924, .440), (.923, .300), (.924, .220), (.921, .114)],
    .290: [(.711, .832), (.785, .815), (.856, .778), (.900, .712), (.915, .590), (.918, .440), (.918, .290), (.918, .215), (.915, .112)],
    EDGE: [(.704, .853), (.765, .830), (.824, .780), (.868, .694), (.893, .590), (.903, .440), (.906, .280), (.906, .205), (.903, .111)],
    STEP: [(.729, .865), (.765, .832), (.795, .778), (.814, .682), (.822, .505), (.820, .411), (.812, .262), (.868, .222), (.886, .110)],
    .550: [(.775, .803), (.794, .775), (.813, .735), (.826, .660), (.829, .500), (.823, .410), (.786, .248), (.845, .226), (.850, .137)],
    .700: [(.778, .806), (.798, .776), (.817, .734), (.830, .660), (.829, .498), (.823, .409), (.786, .247), (.833, .226), (.832, .153)],
    1.000: [(.775, .824), (.797, .788), (.818, .740), (.832, .660), (.828, .496), (.822, .407), (.785, .247), (.833, .228), (.830, .160)],
    1.300: [(.766, .850), (.791, .805), (.815, .750), (.832, .660), (.827, .496), (.821, .406), (.785, .248), (.834, .230), (.830, .162)],
    1.690: [(.746, .882), (.776, .830), (.806, .765), (.831, .660), (.825, .500), (.819, .407), (.784, .254), (.846, .230), (.842, .148)],
    1.900: [(.734, .902), (.770, .848), (.804, .778), (.831, .670), (.828, .502), (.823, .408), (.800, .258), (.872, .228), (.866, .123)],
    2.100: [(.722, .924), (.765, .868), (.803, .793), (.832, .680), (.834, .504), (.833, .409), (.832, .262), (.897, .221), (.889, .105)],
    2.300: [(.710, .946), (.757, .892), (.800, .812), (.832, .695), (.842, .530), (.845, .420), (.850, .290), (.890, .215), (.884, .098)],
    2.600: [(.685, .998), (.744, .936), (.792, .850), (.832, .725), (.852, .565), (.858, .430), (.862, .300), (.870, .220), (.870, .110)],
    2.800: [(.655, 1.013), (.722, .955), (.781, .868), (.831, .738), (.866, .585), (.872, .440), (.864, .300), (.870, .220), (.870, .110)],
    2.961: [(.624, 1.000), (.703, .954), (.767, .876), (.824, .752), (.876, .590), (.880, .440), (.858, .300), (.862, .220), (.862, .110)],
}

# --- Nose: the lamps lean back and wrap far round into the wings. LIP is the front edge of the bonnet, which reaches down between grille and lamps ---
_nose, _lean = smooth([(0, -.745), (.20, -.742), (.335, -.731), (.42, -.714), (.50, -.695), (.58, -.666), (.638, -.628), (.690, -.560), (.740, -.455), (.775, -.390)]), smooth([(0, .42), (.33, .42), (.50, .50), (.64, .72), (.74, 1.16), (.775, 1.25)])
def nose_z(x, y): return _nose(abs(x)) - (.580 - y) * _lean(abs(x))
_lip = lambda x, y: (x, y, nose_z(x, y))
LIP = [_lip(*p) for p in ((0, .553), (.17, .552), (.335, .550), (.375, .5555), (.42, .5655), (.47, .574), (.53, .5785), (.59, .5815), (.638, .583))]
# The glass of the lamps, seen from the front and from behind (x, y)
LENS = [(.326, .4580), (.348, .482), (.376, .510), (.405, .534), (.435, .552), (.465, .5630), (.50, .5680), (.56, .5715), (.62, .5725), (.67, .5705), (.708, .5635), (.732, .551), (.741, .534), (.737, .513), (.722, .493), (.700, .4785), (.67, .4690), (.62, .4625), (.55, .4590), (.45, .4575)]
TAILGLASS = [(.484, .667), (.55, .669), (.62, .674), (.68, .685), (.72, .703), (.748, .728), (.768, .762), (.776, .797), (.772, .822), (.756, .839), (.72, .847), (.66, .850), (.606, .850), (.582, .838), (.560, .812), (.538, .773), (.508, .714)]
def soften(loop):
    """A closed line with one more point in every piece at whose ends it turns, so that it bends evenly; true corners stay."""
    n = len(loop); ang = lambda a, b: math.atan2(b[1] - a[1], b[0] - a[0]); turn = [abs((ang(loop[i], loop[(i + 1) % n]) - ang(loop[i - 1], loop[i]) + math.pi) % math.tau - math.pi) for i in range(n)]; out = []
    for i in range(n):
        a, b, c, d = loop[i - 1], loop[i], loop[(i + 1) % n], loop[(i + 2) % n]; out.append(b)
        if .15 < max(turn[i], turn[(i + 1) % n]) < .95: out.append(tuple((9 * (q + r) - p - s) / 16 for p, q, r, s in zip(a, b, c, d)))
    return out
LENS, TAILGLASS = soften(LENS), soften(TAILGLASS)
def grow(loop, d):
    """A closed line moved outwards by d."""
    out = []; area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(loop, loop[1:] + loop[:1])); s = 1 if area > 0 else -1
    for i, p in enumerate(loop):
        a, b = loop[i - 1], loop[(i + 1) % len(loop)]; u, v = ((p[0] - a[0], p[1] - a[1]), (b[0] - p[0], b[1] - p[1])); lu, lv = math.hypot(*u), math.hypot(*v)
        n = (u[1] / lu + v[1] / lv, -u[0] / lu - v[0] / lv); l = max(n[0] ** 2 + n[1] ** 2, .7) / 2; out.append((p[0] + s * n[0] * d / l / 2 * 1, p[1] + s * n[1] * d / l / 2 * 1))
    return out

# The tips of all four lamps lie in pockets: the wing ends in a sharp edge above and around them (brow), and from there a floor runs back to the
# rubber of the glass. Measured by reference/xsara/tests/pockets.py. In front the brow is 5 cm further out than the glass and no further back.
BROW_ = [(-.606, .5805), (-.581, .5790), (-.543, .5770), (-.518, .5725), (-.503, .5655), (-.496, .5565), (-.498, .5470), (-.507, .5370), (-.520, .5240), (-.537, .5090), (-.552, .4955), (-.566, .4840)]      # (z, y) on the flank
class Pocket:
    """The floor between the rubber round a lamp (rim) and the brow, both given as pairs (flat coordinates, point in space)."""
    def __init__(self, rim, brow, sink): self.rim, self.brow, self.sink = [[q[k] for q in rim] for k in (0, 1)], [[q[k] for q in brow] for k in (0, 1)], sink; self.zone = self.brow[0] + self.rim[0][::-1]
    def place(self, p):
        """The place of this spot, or None if it isn't in the pocket."""
        a, s = away(p, self.rim[0]); b, t = away(p, self.brow[0])
        if a > 1e-5 and b > 1e-5 and not within(p, self.zone): return None
        k = a / max(a + b, 1e-9); k = k * (1.25 - .25 * k); x, y, z = along(self.rim[1], s); z += self.sink * clamp(s / .3) * clamp((1 - s) / .3); return lerp((x, y, z), along(self.brow[1], t), k)

# --- Wheel openings (z, y) and how far out their lips are. Behind, the quarter panel swells from QUARTER to the lip. ---
FRONT_LIP = [(-.358, .138, .928), (-.368, .250, .928), (-.372, .330, .927), (-.367, .420, .926), (-.357, .476, .925), (-.330, .525, .925), (-.290, .575, .925), (-.240, .615, .925), (-.170, .652, .925), (-.090, .678, .925), (-.020, .687, .925), (.060, .684, .925), (.130, .668, .924), (.200, .635, .922), (.260, .585, .920), (.310, .520, .917), (.340, .450, .913), (.357, .370, .911), (.364, .290, .910), (.364, .200, .909), (.366, .111, .906)]
REAR_LIP = [(2.234, .098, .886), (2.218, .200, .905), (2.208, .300, .914), (2.209, .400, .919), (2.226, .475, .922), (2.260, .548, .925), (2.311, .612, .927), (2.380, .662, .928), (2.460, .692, .928), (2.550, .704, .928), (2.645, .695, .927), (2.725, .668, .924), (2.788, .630, .919), (2.838, .581, .912), (2.872, .520, .906), (2.896, .450, .900), (2.908, .370, .895), (2.910, .290, .890), (2.920, .215, .885)]
QUARTER = [(2.040, .268), (2.085, .380), (2.120, .480), (2.170, .580), (2.240, .672), (2.330, .742), (2.430, .788), (2.540, .808), (2.660, .802), (2.770, .776), (2.860, .738), (2.925, .690), (2.958, .645), (2.964, .590)]
flat2 = lambda L: [p[:2] for p in L]
def dense_(pts, step):
    out = []
    for a, b in zip(pts, pts[1:]): n = max(1, round(math.dist(a, b) / step)); out += [lerp(a, b, k / n) for k in range(n)]
    return out + [pts[-1]]
RIDGE, RIDGE_Y = 2.60, .808             # towards the tip of the tail lamp the wing swells once more, to a ridge at this height
_ridge = smooth([(.560, .0125), (.620, .0155), (.690, .0195), (.740, .0225), (RIDGE_Y, .024), (.842, .018), (.880, .003), (.900, 0)])
def ridge(y): return _ridge(y)
LEAN = .89                              # how much of the swelling at the corner goes to the side; the rest goes back
def _rise(z): k = clamp((z - RIDGE) / (2.985 - RIDGE)); return k * k * (3 - 2 * k)
class Swollen(Flank):
    """The flank with the rear wing laid on it: from the line QUARTER the panel turns outwards, steeply at first, then flatter to the lip."""
    def bare(self, z, h): x, y, z = Flank.place(self, z, h); return (x + ridge(y) * LEAN * _rise(z), y, z)
    _lip, _zone = REAR_LIP[1:14], flat2(REAR_LIP[1:14]) + QUARTER[::-1]
    def place(self, z, h):
        x, y, _ = p = self.bare(z, h); at = (z, y)
        if not 2.03 < z < 2.97: return p
        a, s = away(at, flat2(self._lip)); b, t = away(at, QUARTER)
        if not within(at, self._zone) and a > 2e-4: return p
        k = b / max(a + b, 1e-6); c = .45 * (1 - clamp((t - .55) / .30)); k = k * k * (3 - 2 * k) * (1 - c) + k * c; out = along(self._lip, s)[2]; return (x + max(out - x, 0) * k, y, z)
    def edges(self):
        """Lines the mesh needs: where the swelling begins, a third and two thirds down it, one just above the lips, and the ridge towards the tail lamp."""
        E_, L = dense_(QUARTER, .05), dense_(flat2(self._lip), .01); out = [[self.flat(*q) for q in E_]]
        fine = E_ + [lerp(q, min(L, key=lambda p: math.dist(p, q)), d) for d in (.35, .7) for q in E_]                                   # a finer mesh from the arch to the tail lamp, or the paint shows dents
        for k in range(10):
            z = 2.60 + k * .037; run = []
            for y in [.655 + .029 * j for j in range(10)] + [None]:
                if y and min(math.dist((z, y), q) for q in fine) > .016 and away((z, y), fine[:len(E_)])[0] > .012: run.append(self.flat(z, y)); continue
                if len(run) > 1: out.append(run)
                run = []
        for d in (.35, .7): out.append([self.flat(*lerp(q, min(L, key=lambda p: math.dist(p, q)), d)) for q in E_])
        return out
SIDE = Swollen(SIDE_)
_brow = smooth([(k, q) for k, q in enumerate(BROW_)]); BROW = [SIDE.at(*_brow(k / 2)) for k in range(2 * len(BROW_) - 1)]
_rim = [(x, y) for x, y in grow(LENS, .0055) if x > .615 and (y > .52 or x > .695)]
_pocket = Pocket([(p, (*p, nose_z(*p))) for p in _rim], [(LIP[-1][:2], LIP[-1])] + [(p[:2], p) for p in BROW], .004)
def nose(x, y):
    """The nose with the pockets in it."""
    return _pocket.place((x, y)) or (x, y, nose_z(x, y))

DOOR = [(.505, .795), (.452, .760), (.438, .690), (.437, .600), (.440, .500), (.448, .400), (.462, .300), (.478, .258), (.510, .2475), (1.0, .2465), (1.50, .2510), (1.580, .256), (1.628, .285), (1.655, .345), (1.667, .440), (1.674, .530), (1.680, .640), (1.686, .760), (1.690, .882)]
STRIP = [(.485, .488), (.500, .4885), (1.0, .4870), (1.60, .4895), (2.035, .4945), (2.060, .482), (2.062, .436), (2.045, .4180), (1.60, .4170), (1.0, .4165), (.505, .4185), (.487, .420)]     # the rubbing strip on door and quarter panel

# --- Cabin ---
SCREEN_BASE = [(0, .858, .338), (.22, .858, .346), (.42, .859, .366), (.58, .861, .394), (.699, .863, .425)]
SCREEN_TOP = [(0, 1.262, .962), (.19, 1.260, .969), (.36, 1.255, .990), (.47, 1.250, 1.014), (.527, 1.244, 1.038)]
def screen(t): return [(x, y + .016 * 4 * t * (1 - t) * (1 - .6 * (x / .7) ** 2), z - .010 * 4 * t * (1 - t)) for x, y, z in (lerp(a, b, t) for a, b in zip(SCREEN_BASE, SCREEN_TOP))]
PILLAR = [(.440, (.734, .868)), (.530, (.714, .906)), (.620, (.690, .950)), (.700, (.666, .992)), (.800, (.636, 1.053)), (.900, (.607, 1.116)), (1.000, (.581, 1.172)), (1.080, (.565, 1.210))]
RAIL = [(1.160, (.557, 1.232)), (1.374, (.552, 1.250)), (1.560, (.551, 1.262)), (1.751, (.550, 1.271)), (1.950, (.546, 1.277)), (2.120, (.539, 1.279)), (2.300, (.526, 1.276)), (2.456, (.511, 1.269))]
TAIL_EDGE = [(2.545, 1.228), (2.650, 1.174), (2.760, 1.115), (2.870, 1.053), (2.961, 1.000)]        # (z, y): edge of the rear window, down to the line under the windows
_drip = smooth(PILLAR + RAIL)
def drip(z): x, y = _drip(z); return (x, y, z)
def cabin_x(z, y):
    """Distance from the middle of the car above the line under the windows: the side leans in and is slightly rounded."""
    bx, by, _ = SIDE.row(0, z); dx, dy, _ = drip(z)
    if z > 2.456: dx, dy = .511, 1.269
    t = clamp((y - by) / max(dy - by, 1e-4)); return bx + (dx - bx) * t + .012 * 4 * t * (1 - t) * min(1, max(dy - by, 0) / .3)
ROOF_MID = smooth([(.962, 1.262), (1.03, 1.279), (1.14, 1.297), (1.29, 1.312), (1.50, 1.326), (1.71, 1.337), (1.93, 1.342), (2.16, 1.340), (2.34, 1.328), (2.503, 1.309)])
def roof_y(x, z): m = ROOF_MID(z); e = drip(z)[1] if z > 1.08 else m - .018 - (z - .962) * .48; return m + (e - m) * min(abs(x) / (_drip(max(z, 1.08))[0]), 1) ** 2.6

# --- Bonnet ---
BONNET_MID = smooth([(-.757, .553), (-.744, .573), (-.715, .597), (-.66, .630), (-.563, .667), (-.459, .700), (-.355, .729), (-.25, .753), (-.156, .773), (-.05, .792), (.057, .811), (.174, .833), (.27, .848), (.345, .858)])
def bonnet_y(x, z):
    k = min(abs(x) / .638, 1); m = BONNET_MID(z - .129 * k ** 3.2 * clamp((.10 - z) / .55) - .09 * k ** 2.5 * clamp((z - .10) / .30)); ex, ey, _ = SIDE.row(0, min(max(z, -.630), .413)); return m + (ey - m) * min(abs(x) / ex, 1) ** 2.8

# --- Tail: u runs from the middle (0) to the edge of the side panel (1), v is the height at that edge; the boot and the window rise towards the middle ---
EDGE_Z = 2.961
CORNER_V = (.975, .954, .915, .876, .842, RIDGE_Y, .752, .70, .64, .588)
_edge = [(2.456, 1.269)] + TAIL_EDGE + [(EDGE_Z, y) for y in CORNER_V]
_edge3 = [(y, (cabin_x(z, y) if y > SIDE.row(0, z)[1] + 1e-6 else Flank.place(SIDE, *SIDE.flat(z, y))[0], z)) for z, y in _edge]
_ends = smooth(_edge3[::-1]); _back = smooth([(.580, 3.262), (.640, 3.262), (.70, 3.262), (.80, 3.250), (.88, 3.236), (.94, 3.220), (.962, 3.205), (.975, 3.170), (.988, 3.100), (1.000, 3.035), (1.053, 2.935), (1.115, 2.820), (1.174, 2.705), (1.228, 2.595), (1.269, 2.503)])
_round = smooth([(0, 0), (.35, .035), (.54, .100), (.75, .255), (.87, .47), (.95, .725), (.985, .895), (1, 1)]); _crown = smooth([(.58, 0), (.70, 0), (.85, .016), (.95, .036), (1.00, .042), (1.269, .040)])
def tail0(u, v): X, Z = _ends(v); c = _back(v); k = clamp(u); return (u * X, v + _crown(v) * (1 - k ** 2.2), c + (Z - c) * _round(k))
def _swell(u): k = clamp((u - .78) / .16); return k * k * (3 - 2 * k)
def tail1(u, v):
    """With the swelling that ends in the brow round the lamp: straight out of the surface."""
    x, y, z = tail0(u, v); h = ridge(v) * _swell(u)
    if h == 0: return (x, y, z)
    a, b = tail0(u - .03, v), tail0(min(u + .03, 1), v); dx, dz = b[0] - a[0], b[2] - a[2]; l = math.hypot(dx, dz); return (x - h * dz / l, y, z + h * dx / l)
ROOF_REAR = [tail0(u, 1.269) for u in (0, .12, .25, .38, .50, .62, .74, .86, .94, 1)]
def tail_flat(x, y, lamp=False):
    """Flat coordinates of the spot at this distance from the middle and this height; lamp: on the glass, which knows nothing of the ridge."""
    v = y; u = 0; r = lambda: 0 if lamp else tail1(u, v)[0] - tail0(u, v)[0]
    for _ in range(80): u = clamp(u * .4 + .6 * (x - r()) / _ends(v)[0]); v = y - _crown(v) * (1 - u ** 2.2)
    return (u, v)
TAILBROW = [tail_flat(.655, .8567), (.880, .8563), (.912, .8555), (.945, .8530), (.965, .8495), (.983, .8444), (.9925, .8380), (1.0, .830), (1.0, .818), (1.0, .802), (.9955, .786), (.989, .767), (.978, .749), (.9645, .733), (.949, .7155), (.931, .7045), (.909, .6945), (.880, .6855), (.845, .6790), (.800, .6730)]
_grown = grow(TAILGLASS, .006); TAILRIM = [tail_flat(*p, True) for p in _grown]; _wide = lambda p: (p[0] * .8, p[1]); _pane = [_wide(p) for p in TAILRIM]
_hole = Pocket([(_wide(p), tail0(*p)) for p, q in list(zip(TAILRIM, _grown))[::-1] if q[0] > .619], [(_wide(p), tail1(*p)) for p in TAILBROW], -.010)
def tail(u, v):
    """The tail with the lamps and the pockets round their tips."""
    p = _wide((u, v)); return _hole.place(p) or (tail0 if within(p, _pane) else tail1)(u, v)

# --- Bumpers ---
class Apron(Bumper):
    """A bumper whose upper edge follows the wings, and whose steps fade into a smooth plate beside the wheel."""
    def __init__(self, path, profile, end, low, high, plain): self.high, self.plain, self.y = high, plain, (profile[-1][1], profile[0][1]); Bumper.__init__(self, path, profile, end, low=low)
    def place(self, u, v):
        u = min(max(u, 0), self.S); o, y = self.cut(v); x, z = self.way(u); k = clamp((x - self.plain[0]) / (self.plain[1] - self.plain[0])); o *= 1 - k * k * (3 - 2 * k); b, t = self.y
        up = clamp((y - b) / (t - b)); y = y + (self.low(x) - b) * (1 - up) ** 2 + (self.high(x) - t) * up ** 3
        if u < 1e-6: return (0.0, y, z + self.sign * o)
        p, q = self.way(max(u - .02, 0)), self.way(min(u + .02, self.S)); tx, tz = q[0] - p[0], q[1] - p[1]; l = math.hypot(tx, tz); return (x + abs(tz) / l * o, y, z + self.sign * abs(tx) / l * o)
bumper_end_f = smooth([(.120, -.357), (.138, -.358), (.250, -.368), (.330, -.372), (.420, -.367), (.476, -.357), (.500, -.345)])
bumper_end_r = smooth([(.200, 2.922), (.215, 2.920), (.290, 2.910), (.370, 2.908), (.450, 2.896), (.520, 2.872), (.581, 2.838), (.606, 2.820)])
FRONT = Apron([(0, -.880), (.20, -.875), (.36, -.860), (.50, -.832), (.60, -.800), (.70, -.744), (.78, -.672), (.84, -.590), (.885, -.494), (.913, -.408), (.925, -.358), (.928, -.290)],
              [(-.080, .452), (-.074, .442), (-.034, .430), (-.010, .419), (.000, .400), (.002, .345), (-.003, .296), (-.018, .279), (-.046, .262), (-.070, .232), (-.080, .196), (-.076, .168), (-.054, .136), (-.046, .124)],
              bumper_end_f, smooth([(0, .124), (.5, .124), (.80, .130), (.93, .146)]), smooth([(0, .449), (.30, .449), (.60, .452), (.66, .456), (.70, .466), (.727, .478), (.754, .484), (.785, .472), (.85, .466), (.925, .476)]), (.845, .905))
REAR = Apron([(0, 3.325), (.25, 3.320), (.42, 3.310), (.55, 3.293), (.65, 3.268), (.74, 3.225), (.81, 3.165), (.86, 3.090), (.886, 3.000), (.903, 2.910), (.912, 2.838), (.916, 2.780)],
             [(-.066, .604), (-.052, .586), (-.028, .562), (-.010, .547), (.000, .522), (.002, .470), (-.002, .432), (-.020, .413), (-.026, .370), (-.044, .325), (-.074, .292)],
             bumper_end_r, smooth([(0, .292), (.50, .290), (.60, .278), (.70, .245), (.78, .216), (.85, .206), (.92, .215)]), smooth([(0, .604), (.48, .604), (.70, .596), (.85, .585), (.912, .581)]), (.820, .890))

# --- Rear wing: 1095 mm wide (form), held by two pins; outline of its end plates (z, y) ---
SPAN = .5475
PLATE = [(3.147, 1.143), (3.307, 1.181), (3.316, 1.160), (3.321, 1.050), (3.308, 1.026), (3.205, .990), (3.186, 1.000), (3.160, 1.100)]
