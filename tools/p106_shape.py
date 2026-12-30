"""The surfaces of the Peugeot 106 Rallye 1.3 (Group A, 1994) as functions, without any Blender code. build_106.py cuts the panels out of them.
Measured from six photos of four cars (reference/106/photos): a red one from the front and rear left, a white one from the front and rear
right, and two rally cars from the side. The cameras and about 45 points were worked out together with the scale side view in FIA form
A-5505, page 19, by reference/106/tests/solve.py; points seen in several photos agree to 2 to 10 mm. Curves were put in space by curves.py
beside it, or traced on photos flattened by flatten.py. Scale: wheelbase 2.385 m. All tables describe the right-hand side.
Heights are those of the drawing, with the wheels' centres at .277; build_106.py lowers the finished car by DROP.
"""
import math
from shapekit import Bumper, Flank, along, away, clamp, lerp, smooth, within

DROP = .050         # the works car on the decal sheet of the 1994 Tour de Corse sits about this much lower than the road car

# --- Flank without the wing extensions, seven rows: top edge (bonnet shut line, then window line), two on the shoulder, widest line, crease, crease, bottom ---
SIDE_ = {
    -.460: [(.612, .717), (.640, .7165), (.672, .714), (.704, .690), (.721, .607), (.716, .385), (.702, .285)],
    -.450: [(.621, .744), (.647, .738), (.677, .726), (.706, .690), (.722, .607), (.718, .385), (.704, .285)],
    -.400: [(.628, .768), (.656, .758), (.686, .738), (.712, .690), (.726, .607), (.722, .385), (.708, .285)],
    -.300: [(.632, .793), (.670, .781), (.710, .752), (.738, .692), (.747, .607), (.738, .385), (.722, .285)],
    -.150: [(.638, .823), (.678, .810), (.732, .774), (.758, .696), (.760, .606), (.746, .385), (.725, .285)],
    .000: [(.644, .850), (.686, .836), (.746, .792), (.766, .700), (.766, .605), (.750, .385), (.726, .285)],
    .150: [(.650, .876), (.693, .858), (.756, .803), (.771, .701), (.769, .605), (.752, .385), (.725, .285)],
    .300: [(.660, .897), (.702, .872), (.760, .806), (.772, .702), (.770, .605), (.752, .385), (.724, .285)],
    .450: [(.690, .878), (.714, .864), (.759, .806), (.771, .702), (.770, .605), (.752, .385), (.722, .285)],
    1.000: [(.696, .879), (.717, .866), (.756, .806), (.768, .702), (.768, .605), (.750, .385), (.715, .285)],
    1.550: [(.695, .884), (.713, .869), (.747, .806), (.757, .702), (.758, .605), (.740, .385), (.704, .285)],
    2.000: [(.686, .893), (.704, .876), (.740, .806), (.753, .702), (.754, .605), (.730, .385), (.697, .285)],
    2.250: [(.676, .897), (.695, .879), (.734, .806), (.750, .702), (.753, .606), (.730, .385), (.697, .285)],
    2.550: [(.671, .886), (.687, .868), (.714, .800), (.733, .702), (.742, .608), (.722, .385), (.695, .285)],
    2.715: [(.666, .866), (.676, .850), (.692, .790), (.713, .702), (.728, .612), (.715, .385), (.690, .285)],
}

# --- The wing extensions ("elargisseurs d'aile", FIA form A-5505, page 19): plastic mouldings laid on the wings. Their upper edge stands out
# like the rim of a plate, about 12 mm high; below it a broad, nearly flat face runs out to the lip round the wheel. In front the edge melts into the
# wing behind the wheel, before the door; at the back it runs on, crisp, to an upright end beside the tail lamp. (z, y, x)
FRONT_EDGE = [(-.288, .607, .766), (-.270, .637, .768), (-.246, .668, .769), (-.215, .694, .769), (-.180, .712, .770), (-.130, .726, .771), (-.070, .735, .772), (.000, .738, .773), (.060, .733, .775), (.120, .720, .777), (.170, .702, .778), (.215, .675, .778), (.250, .645, .778), (.285, .602, .777), (.310, .545, .774), (.330, .470, .764), (.345, .385, .752), (.355, .320, .738), (.358, .285, .731)]
FRONT_LIP = [(-.210, .604, .796), (-.165, .624, .798), (-.105, .642, .800), (-.040, .652, .802), (.020, .655, .804), (.070, .650, .806), (.115, .633, .808), (.150, .602, .809), (.182, .560, .807), (.225, .490, .793), (.272, .400, .768), (.305, .310, .745), (.315, .232, .737)]
REAR_EDGE = [(2.004, .285, .700), (2.008, .340, .714), (2.018, .420, .737), (2.035, .490, .750), (2.060, .548, .757), (2.095, .598, .761), (2.135, .634, .763), (2.180, .656, .763), (2.250, .674, .762), (2.350, .686, .760), (2.450, .692, .754), (2.550, .696, .745), (2.640, .699, .734), (2.684, .700, .727)]
REAR_LIP = [(2.058, .232, .696), (2.066, .300, .711), (2.085, .380, .733), (2.108, .435, .747), (2.140, .490, .762), (2.180, .533, .774), (2.225, .562, .783), (2.280, .582, .789), (2.350, .592, .7915), (2.420, .592, .791), (2.480, .586, .787), (2.530, .576, .779), (2.545, .604, .776), (2.572, .617, .771), (2.630, .621, .756), (2.680, .622, .742)]   # after the wheel it lies on the bumper
FRONT_FOOT, REAR_FOOT = [(.350, .262), (.334, .240)], [(2.032, .235), (2.010, .256)]                     # their round lower ends, between lip and edge
FRONT_ARCH, REAR_ARCH = [p[:2] for p in FRONT_LIP][::-1], [p[:2] for p in REAR_LIP[:12]][::-1]           # from the foot forwards, and from the bumper to the foot
flat2 = lambda L: [p[:2] for p in L]
_zones = [(flat2(FRONT_LIP) + FRONT_FOOT[::-1] + flat2(FRONT_EDGE)[::-1], FRONT_LIP, FRONT_EDGE, FRONT_FOOT, lambda s: clamp((.74 - s) / .16)),
          (flat2(REAR_LIP)[::-1] + REAR_FOOT + flat2(REAR_EDGE), REAR_LIP, REAR_EDGE, REAR_FOOT, lambda s: clamp((s - .22) / .16))]
RISE, RIM = .013, .0065          # height of the raised edge, and how broad its slope is
class Extended(Flank):
    def bare(self, z, h): return Flank.place(self, z, h)
    def place(self, z, h):
        x, y, _ = p = Flank.place(self, z, h); at = (z, y)
        for zone, lip, edge, foot, crisp in _zones:
            if not (min(q[0] for q in zone) - .01 < z < max(q[0] for q in zone) + .01): continue
            a, s = away(at, flat2(lip)); b, t = away(at, flat2(edge)); inner = within(at, zone)
            if not inner and a > 2e-4: continue
            if inner and b < .0015 and a > 2e-4: return p                                                  # on the edge itself: still the wing
            out = along(lip, s)[2]; step = RISE * crisp(t) * clamp(b / RIM); k = clamp((b - RIM) / max(a + b - RIM, 1e-6)); k = .75 * k + .25 * k * k
            return (x + step + (out - x - step) * k, y, z)
        return p
    def edges(self):
        """Lines the mesh needs: the foot and the top of the raised edge, a bend halfway down the face, and one just above the lip."""
        out = []
        for zone, lip, edge, foot, crisp in _zones:
            L, E_ = flat2(lip), flat2(edge); inset = lambda d: [along_in(q, L, d) for q in dense_(E_, .035)]
            out += [[self.flat(*q) for q in dense_(E_, .035)], [self.flat(*q) for q in inset(RIM) if within(q, zone)], [self.flat(*q) for q in inset(.040) if within(q, zone)]]
        return [l for l in out if len(l) > 1]
def dense_(pts, step):
    out = []
    for a, b in zip(pts, pts[1:]): n = max(1, round(math.dist(a, b) / step)); out += [lerp(a, b, k / n) for k in range(n)]
    return out + [pts[-1]]
def along_in(q, lip, d):
    """The spot this far from a point of the edge towards the lip."""
    n = min(dense_(lip, .01), key=lambda p: math.dist(p, q)); D = math.dist(n, q) or 1; return lerp(q, n, min(d / D, .9))
SIDE = Extended(SIDE_)
bumper_end_f = smooth([(.250, -.334), (.300, -.326), (.380, -.308), (.450, -.290), (.520, -.264), (.570, -.238), (.604, -.216)])
bumper_end_r = smooth([(.262, 2.712), (.300, 2.702), (.360, 2.684), (.410, 2.662), (.460, 2.634), (.510, 2.602), (.570, 2.544), (.590, 2.541), (.606, 2.550), (.621, 2.580)])
DOOR = [(.448, .872), (.412, .840), (.388, .780), (.376, .700), (.376, .620), (.381, .540), (.387, .460), (.391, .390), (.394, .345), (.408, .318), (.436, .308), (1.0, .307), (1.532, .308), (1.556, .322), (1.567, .365), (1.576, .460), (1.584, .580), (1.587, .700), (1.589, .800), (1.586, .872)]

# --- Cabin: windscreen, the line of the door's upper edge along the front pillar and the roof, and the seam of the tailgate ---
SCREEN_BASE = [(0, .938, .245), (.22, .935, .253), (.40, .927, .283), (.52, .910, .332), (.600, .886, .405)]
SCREEN_TOP = [(0, 1.338, .888), (.18, 1.336, .890), (.34, 1.331, .897), (.45, 1.322, .906), (.491, 1.314, .914)]
def screen(t): return [(x, y + .014 * 4 * t * (1 - t), z) for x, y, z in (lerp(a, b, t) for a, b in zip(SCREEN_BASE, SCREEN_TOP))]
PILLAR = [(.450, (.690, .878)), (.547, (.660, .943)), (.656, (.626, 1.030)), (.766, (.589, 1.124)), (.877, (.552, 1.221)), (.970, (.523, 1.294)), (1.040, (.509, 1.331))]
RAIL = [(1.110, (.502, 1.345)), (1.250, (.498, 1.352)), (1.532, (.497, 1.353)), (1.800, (.496, 1.346)), (2.050, (.494, 1.332)), (2.200, (.491, 1.318)), (2.269, (.489, 1.309))]
TAIL_EDGE = [(2.340, 1.256), (2.432, 1.163), (2.510, 1.078), (2.580, .998), (2.640, .926)]   # (z, y), from the roof to the window line
_drip = smooth(PILLAR + RAIL)
def drip(z): x, y = _drip(z); return (x, y, z)
_bow = smooth([(0, 0), (.25, .24), (.5, .49), (.75, .745), (1, 1)])
def cabin_x(z, y):
    """Distance from the middle of the car above the window line: the side leans in and is slightly rounded."""
    bx, by, _ = SIDE.row(0, z); dx, dy, _ = drip(z)
    if z > 2.269: dx, dy = .489, 1.309
    t = clamp((y - by) / max(dy - by, 1e-4)); return bx + (dx - bx) * t + .010 * 4 * t * (1 - t) * min(1, max(dy - by, 0) / .3)
ROOF_MID = smooth([(.888, 1.338), (.945, 1.355), (1.02, 1.367), (1.15, 1.377), (1.32, 1.385), (1.53, 1.387), (1.80, 1.379), (2.05, 1.361), (2.23, 1.338), (2.31, 1.324)])
ROOF_REAR = [(0, 1.324, 2.310), (.18, 1.3225, 2.306), (.33, 1.319, 2.297), (.43, 1.315, 2.284), (.489, 1.309, 2.269)]
def roof_y(x, z): m = ROOF_MID(z); e = drip(max(z, 1.04))[1] if z > 1.04 else m - .022 - (z - .888) * .10; return m + (e - m) * min(abs(x) / .495, 1) ** 3.0

# --- Bonnet and nose. The lamps' upper edge is the end of the bonnet; outside the seam at x .612 it belongs to the wing ---
LIP = [(0, .716, -.585), (.15, .7155, -.582), (.354, .713, -.556), (.50, .715, -.515), (.612, .717, -.458)]
CORNER_TOP = [(.655, .7165, -.432), (.700, .713, -.399)]
BONNET_MID = smooth([(-.585, .716), (-.574, .737), (-.545, .753), (-.460, .781), (-.262, .834), (-.012, .894), (.162, .930), (.245, .938)])
def bonnet_y(x, z):
    k = min(abs(x) / .612, 1); m = BONNET_MID(z - .127 * k ** 2.1 * clamp((.02 - z) / .45)); ex, ey, _ = SIDE.row(0, min(max(z, -.458), .30)); return m + (ey - m) * min(abs(x) / ex, 1) ** 3.0
_nose, _lean = smooth([(p[0], p[2]) for p in LIP + CORNER_TOP] + [(.722, -.396)]), smooth([(0, .376), (.31, .32), (.60, .16), (.70, .035), (.722, .03)])
def nose_z(x, y): return _nose(abs(x)) - (.716 - y) * _lean(abs(x))
NOSE_EDGE = [(.706, .706), (.713, .688), (.718, .655), (.722, .599)]

# --- Tail: u runs from the middle (0) to the edge of the side panel (1) ---
_edge = [(2.269, 1.309)] + TAIL_EDGE + [(2.686, .867), (2.709, .806), (2.703, .775), (2.690, .757), (2.689, .690), (2.689, .616)]
_edge3 = [(y, (cabin_x(z, y) if y > SIDE.row(0, z)[1] else SIDE.bare(*SIDE.flat(z, y))[0], z)) for z, y in _edge]
_ends = smooth(_edge3[::-1]); _back = smooth([(.60, 2.884), (.66, 2.884), (.72, 2.880), (.80, 2.858), (.90, 2.822), (.94, 2.797), (1.287, 2.360), (1.324, 2.310)])
_round = smooth([(0, 0), (.35, .03), (.63, .145), (.80, .33), (.90, .52), (.965, .77), (1, 1)])
def tail(u, y): X, Z = _ends(y); c = _back(y); return (u * X, y, c + (Z - c) * _round(clamp(u)))
def tail_u(x, y): return x / _ends(y)[0]

# --- Bumpers ---
FRONT = Bumper([(0, -.662), (.20, -.658), (.36, -.643), (.50, -.616), (.60, -.582), (.684, -.534), (.740, -.470), (.769, -.400), (.781, -.300), (.785, -.180)],
               [(-.060, .603), (-.014, .602), (-.004, .595), (.000, .584), (.000, .490), (-.005, .482), (-.007, .449), (-.016, .441), (-.022, .400), (-.030, .345), (-.040, .290), (-.048, .264)],
               bumper_end_f, smooth([(.25, -.006), (.30, -.012), (.35, -.014), (.40, -.012), (.44, -.008), (.48, -.003), (.50, .0), (.62, .0)]), smooth([(0, .287), (.42, .287), (.455, .268), (.80, .264)]), (.55, .20))
REAR = Bumper([(0, 2.906), (.25, 2.903), (.42, 2.893), (.55, 2.878), (.648, 2.852), (.712, 2.808), (.749, 2.745), (.765, 2.660), (.775, 2.560), (.777, 2.480)],
              [(-.050, .621), (-.014, .619), (-.004, .612), (.000, .600), (.000, .494), (-.004, .486), (-.006, .440), (-.016, .400), (-.026, .366), (-.012, .338), (-.014, .306), (-.034, .272)],
              bumper_end_r, smooth([(.26, -.010), (.306, -.008), (.34, -.008), (.366, -.020), (.40, -.012), (.44, -.004), (.50, .0), (.62, .0)]), smooth([(0, .300), (.40, .298), (.45, .276), (.80, .268)]), (.55, .20))
