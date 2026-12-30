"""The surfaces of the Stratos HF Group 4 as functions, without any Blender code. build_stratos.py cuts the panels out of them.
Measured from five photos (reference/stratos/photos): the works Alitalia car at Villa d'Este from the side, front, front corner and rear, and
a second Alitalia car from above the rear corner. Cameras and points were worked out together by reference/tests/solve.py; points seen in
several photos agree to about 5 mm. Scale: wheelbase 2.18 m. All tables describe the right-hand side. The wheels' centres are at .304.
"""
import math
from shapekit import Flank, along, away, clamp, lerp, smooth, within

# --- Flank, seven rows: top edge (wing crown, then window line), three on the shoulder, crease (at the nose the edge above the green), two below ---
SIDE = Flank({
    -.743: [(.640, .455), (.668, .449), (.690, .440), (.706, .428), (.717, .411), (.690, .345), (.600, .287)],
    -.65: [(.668, .490), (.700, .480), (.723, .463), (.738, .440), (.747, .411), (.725, .345), (.650, .287)],
    -.53: [(.684, .538), (.718, .527), (.742, .505), (.758, .465), (.767, .411), (.762, .350), (.748, .287)],
    -.38: [(.695, .592), (.735, .578), (.765, .550), (.785, .490), (.794, .411), (.788, .350), (.769, .287)],
    -.30: [(.700, .622), (.745, .606), (.785, .576), (.815, .522), (.824, .420), (.812, .355), (.792, .287)],
    -.20: [(.705, .656), (.755, .641), (.802, .612), (.835, .567), (.848, .500), (.845, .420), (.830, .290)],
    -.08: [(.710, .686), (.765, .676), (.815, .656), (.848, .626), (.860, .580), (.858, .490), (.840, .290)],
    .05: [(.708, .703), (.768, .693), (.818, .674), (.850, .646), (.861, .600), (.858, .490), (.840, .290)],
    .18: [(.700, .722), (.760, .710), (.808, .688), (.836, .654), (.848, .594), (.846, .490), (.830, .290)],
    .30: [(.685, .748), (.745, .731), (.792, .703), (.820, .656), (.840, .540), (.825, .420), (.790, .280)],
    .365: [(.672, .765), (.735, .743), (.780, .708), (.812, .646), (.837, .519), (.806, .400), (.735, .262)],
    .425: [(.655, .781), (.708, .758), (.757, .730), (.801, .655), (.836, .521), (.804, .400), (.726, .260)],
    .55: [(.625, .796), (.690, .772), (.757, .733), (.803, .657), (.836, .527), (.805, .400), (.726, .260)],
    .694: [(.593, .807), (.672, .786), (.757, .746), (.806, .665), (.837, .532), (.806, .402), (.727, .260)],
    .90: [(.655, .816), (.715, .795), (.768, .757), (.808, .676), (.838, .540), (.808, .405), (.728, .259)],
    1.10: [(.695, .823), (.742, .799), (.780, .765), (.811, .686), (.839, .547), (.809, .408), (.729, .258)],
    1.30: [(.722, .835), (.760, .806), (.790, .771), (.815, .696), (.840, .554), (.811, .410), (.731, .257)],
    1.50: [(.745, .849), (.776, .815), (.802, .776), (.822, .704), (.842, .562), (.815, .412), (.737, .257)],
    1.66: [(.760, .860), (.785, .824), (.807, .783), (.827, .712), (.847, .569), (.832, .415), (.772, .254)],
    1.78: [(.764, .868), (.789, .830), (.816, .786), (.845, .718), (.885, .585), (.893, .420), (.860, .250)],
    1.90: [(.764, .871), (.792, .832), (.826, .788), (.872, .724), (.936, .610), (.948, .450), (.940, .250)],
    2.02: [(.763, .872), (.794, .832), (.838, .790), (.908, .728), (.972, .650), (.980, .460), (.962, .250)],
    2.20: [(.762, .866), (.796, .829), (.846, .787), (.920, .730), (.980, .662), (.988, .480), (.968, .300)],
    2.35: [(.760, .853), (.793, .817), (.840, .774), (.905, .718), (.974, .648), (.985, .460), (.968, .300)],
    2.47: [(.757, .838), (.788, .802), (.824, .755), (.878, .692), (.948, .610), (.976, .450), (.966, .300)],
    2.56: [(.754, .824), (.783, .788), (.812, .738), (.836, .675), (.868, .602), (.930, .450), (.955, .330)],
    2.65: [(.752, .809), (.778, .772), (.800, .722), (.818, .668), (.831, .604), (.820, .500), (.810, .360)],
    2.82: [(.750, .772), (.772, .742), (.795, .700), (.812, .655), (.829, .606), (.818, .520), (.800, .420)],
})
FRONT_ARCH = [(.384, .262), (.366, .320), (.350, .380), (.335, .430), (.323, .460), (.306, .489), (.282, .519), (.261, .542), (.236, .564), (.186, .602), (.128, .633), (.062, .648), (.017, .652), (-.036, .650), (-.097, .636), (-.160, .605), (-.216, .555), (-.258, .504), (-.289, .446), (-.304, .387), (-.308, .330), (-.301, .287)]
REAR_ARCH = [(2.552, .334), (2.530, .387), (2.497, .441), (2.455, .500), (2.405, .546), (2.337, .593), (2.273, .615), (2.195, .622), (2.120, .615), (2.040, .584), (1.968, .532), (1.904, .477), (1.885, .421), (1.855, .340), (1.825, .251)]
CORNER = [(2.820, .612), (2.813, .530), (2.796, .489), (2.748, .442), (2.680, .387), (2.612, .347)]     # (z, y) where the flank meets the tail


# --- The wing extensions of Group 4, separate parts on the real car (FIA form 640, extension 1/1V). Their outer edges (z, y) were traced on a
# side view of a works type car, flattened through its solved camera. Behind, the extension is a round shoulder that drops into a sharp
# valley, and the body goes on flat beyond it; in front it is a low plateau with a step. SIDE alone would melt both into one bulge.
REAR_EDGE = [(2.622, .345), (2.610, .375), (2.592, .420), (2.565, .470), (2.530, .528), (2.495, .572), (2.455, .614), (2.400, .656), (2.330, .692), (2.250, .712), (2.150, .718), (2.070, .712), (2.000, .692), (1.940, .650), (1.900, .605), (1.866, .558)]
REAR_LIP = REAR_ARCH[:12]                                                       # down to (1.904, .477), where the extension ends in a point above the splash plate
PLATE = [(1.866, .558), (1.835, .545), (1.775, .470), (1.725, .400), (1.700, .330), (1.695, .254)]     # upper edge of the plate in front of the wheel
FRONT_EDGE = [(.300, .560), (.294, .595), (.278, .635), (.250, .668), (.210, .692), (.150, .703), (.070, .702), (0, .694), (-.070, .679), (-.135, .655), (-.190, .618), (-.232, .572), (-.265, .515), (-.289, .446)]
FRONT_LIP = FRONT_ARCH[5:19]
_rear_zone, _plate_zone, _front_zone = REAR_LIP + REAR_EDGE[::-1], REAR_ARCH[11:] + PLATE[::-1], FRONT_LIP + FRONT_EDGE[::-1]
class Flared(Flank):
    def bare(self, z, y):
        """The body behind the door as it would be without the extension: from where it is flat before it to where it is flat behind it."""
        t = clamp((z - 1.66) / .99); a, b = [[r(q) for r in self.rows] for q in (1.66, 2.65)]; top = self.rows[0](z); up = top[1] - lerp(a[0], b[0], t)[1]
        pts = [top] + [(u, v + up * max(0, 1 - k / 4)) for k, (u, v) in enumerate((lerp(p, q, t) for p, q in zip(a, b))) if k]; k = next((k for k in range(1, len(pts) - 1) if y >= pts[k][1]), len(pts) - 1)
        (x0, y0), (x1, y1) = pts[k - 1], pts[k]; return x0 + (x1 - x0) * clamp((y - y0) / (y1 - y0)) if y0 != y1 else x0
    def place(self, z, h):
        p = Flank.place(self, z, h); x, y, _ = p; at = (z, y)
        if 1.66 < z < 2.65:
            flat = self.bare(z, y)
            def shoulder():
                a, s = away(at, REAR_LIP); b, _ = away(at, REAR_EDGE); lz, ly = along(REAR_LIP, s); lip = Flank.place(self, *self.flat(lz, ly))[0]; return flat + (lip - flat) * (1 - (a / max(a + max(b - .0045, 0), 1e-6)) ** 4)
            if within(at, _rear_zone) or away(at, REAR_LIP)[0] < 1e-4: x = shoulder()
            elif within(at, _plate_zone) or away(at, REAR_ARCH[11:])[0] < 1e-4:
                a, s = away(at, REAR_ARCH[11:]); b, _ = away(at, PLATE); lz, ly = along(REAR_ARCH[11:], s); lip = Flank.place(self, *self.flat(lz, ly))[0]; x = flat + (lip - flat) * b / max(a + b, 1e-6)
                near = away(at, (PLATE[0], REAR_LIP[-1]))[0]; x += (shoulder() - x) * clamp(1 - near / .010)
            else: x = min(x, flat) if away(at, REAR_EDGE)[0] > .30 else flat
            return (x, y, z)
        if -.36 < z < .36:
            b, s = away(at, FRONT_EDGE); k = clamp((.80 - s) / .50); high = k * k * (3 - 2 * k) * clamp(s / .04 + .4) * clamp((self.rows[0](z)[1] - y) / .012)
            if high <= 0: return p
            a, _ = away(at, FRONT_LIP)
            if within(at, _front_zone): o = .009 * (a / max(a + b, 1e-6)) ** 2
            else: o = .009 - .021 * b / .006 if b < .006 else -.012 * (1 - clamp((b - .006) / .060)) ** 1.5
            e = .004; u, v = [[q - r for q, r in zip(Flank.place(self, *f), Flank.place(self, *g))] for f, g in (((z + e, h), (z - e, h)), ((z, h + e), (z, h - e)))]
            n = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]); l = math.hypot(*n) * (1 if n[0] >= 0 else -1) or 1; return tuple(c + k / l * o * high for c, k in zip(p, n))
        return p
    def edges(self):
        """Lines in flat coordinates that the mesh needs so that these edges are edges."""
        across = lambda a, b, t, n=30: [lerp(along(a, k / n), along(b, k / n), t) for k in range(n + 1)]; out = [across(REAR_LIP, REAR_EDGE, t) for t in (.35, .6, .78, .91, 1)]
        out += [PLATE, [PLATE[0], REAR_LIP[-1]], [(z - .010, y - .003) for z, y in (PLATE[0], REAR_LIP[-1])]]
        out += [across(FRONT_LIP, FRONT_EDGE, .5), [along(FRONT_EDGE, .8 * k / 26) for k in range(27)]]; mid = [along(FRONT_EDGE, .8 * k / 26) for k in range(27)]; push = []
        for i, q in enumerate(mid): a, b = mid[max(i - 1, 0)], mid[min(i + 1, len(mid) - 1)]; dx, dy = b[0] - a[0], b[1] - a[1]; l = math.hypot(dx, dy); push.append((q[0] - dy / l * -.0065, q[1] + dx / l * -.0065))
        return [[self.flat(*q) for q in l] for l in out + [push]]
SIDE = Flared({z: [f(z) for f in SIDE.rows] for z in SIDE.z})

# --- Nose and bonnet ---
LEAD = smooth([(0, -.876), (.20, -.872), (.36, -.858), (.48, -.838), (.60, -.812), (.67, -.782), (.717, -.743)])        # front edge seen from above, at y .411
BONNET_MID = smooth([(-.876, .411), (-.853, .426), (-.787, .459), (-.700, .499), (-.620, .533), (-.528, .570), (-.436, .604), (-.345, .636), (-.272, .663), (-.191, .691), (-.115, .717), (-.057, .733), (.031, .747), (.110, .760), (.140, .763)])
def bonnet_y(x, z):
    ex, ey, _ = SIDE.row(0, max(z, -.743)); x = abs(x); shift = (LEAD(min(x, .717)) - LEAD(0)) * clamp((.0 - z) / .55); m = BONNET_MID(z - shift) + .30 * max(0, z - .140); k = min(x / ex, 1)
    if z < -.743: return max(m, .411)
    return m + (ey - BONNET_MID(z - (LEAD(min(ex, .717)) - LEAD(0)) * clamp((.0 - z) / .55)) - .30 * max(0, z - .140)) * k ** 2.6
def nose_z(x, y): return LEAD(min(abs(x), .717)) + (.411 - y) * .62                # the green band leans back towards the ground

# --- Cabin: windscreen wrapped round, roof, window line, buttresses ---
SCREEN_BASE = [(0, .765, .115), (.16, .768, .134), (.30, .775, .200), (.42, .784, .318), (.520, .796, .485), (.578, .805, .650)]
SCREEN_TOP = [(0, 1.086, .808), (.11, 1.086, .815), (.21, 1.084, .838), (.29, 1.081, .875), (.350, 1.076, .920), (.390, 1.070, .965)]
def screen(t): return [(x, y + .008 * 4 * t * (1 - t), z) for x, y, z in (lerp(a, b, t) for a, b in zip(SCREEN_BASE, SCREEN_TOP))]
PILLAR = [(.694, (.593, .807)), (.750, (.563, .861)), (.806, (.529, .914)), (.862, (.492, .966)), (.920, (.450, 1.018)), (.979, (.404, 1.072))]
RAIL = [(1.10, (.452, 1.083)), (1.25, (.496, 1.084)), (1.40, (.527, 1.078)), (1.56, (.546, 1.066)), (1.66, (.552, 1.056))]
BUTTRESS = [(1.79, (.548, 1.026)), (1.92, (.556, .985)), (2.06, (.576, .930)), (2.19, (.604, .884))]
_drip = smooth(PILLAR + RAIL + BUTTRESS)
def drip(z): x, y = _drip(z); return (x, y, z)
def cabin_x(z, y):
    """Distance from the middle of the car above the window line."""
    bx, by, _ = SIDE.row(0, z); dx, dy, _ = drip(z); t = clamp((y - by) / max(dy - by, 1e-4)); return bx + (dx - bx) * t + .012 * 4 * t * (1 - t) * min(1, max(dy - by, 0) / .25)
ROOF_MID = smooth([(.808, 1.086), (.850, 1.100), (.930, 1.116), (1.05, 1.127), (1.20, 1.130), (1.47, 1.122), (1.66, 1.108)])
def roof_y(x, z): m = ROOF_MID(z); e = drip(max(z, .979)); return m + (e[1] - m) * min(abs(x) / e[0], 1) ** 2.8

# --- Deck with the spoiler at its end, tail ---
DECK_MID = smooth([(2.20, .880), (2.40, .869), (2.55, .851), (2.68, .834), (2.76, .831), (2.83, .851), (2.886, .884)])
DECK_EDGE = smooth([(2.20, .866), (2.35, .853), (2.47, .838), (2.56, .824), (2.65, .809), (2.74, .794), (2.80, .802), (2.85, .834), (2.886, .862)])
def deck_y(x, z): return DECK_MID(z) + (DECK_EDGE(z) - DECK_MID(z)) * clamp(abs(x) / .755) ** 2.4
_corner = smooth([(-y, z) for z, y in CORNER])
def tail_z(x, y): return _corner(-y) + max(0, .81 - abs(x)) * (.40 * clamp((.52 - y) / .19) + .012)
def spoiler_z(x, y): return 2.886 - (.87 - y) * .16
