"""The surfaces of the Impreza WRC98's body as functions, without any Blender code. build_impreza.py cuts the panels out of them.
Measured from photos: the cameras of three photos (McRae in Australia 1997, evo's front and rear pictures of R19 WRC) and of the
drawing in reference/impreza were worked out together, so a point seen in two of them has a place in the car's own coordinates
(x right, y up, z backwards, metres, front axle at z = 0). Points from several pictures agree to about 5 mm.
All tables describe the right-hand side; the car is symmetrical.
"""
import bisect, math

def smooth(pts):
    """A curve through points (t, value or tuple of values) that never swings past them (monotone cubic)."""
    t = [p[0] for p in pts]; many = isinstance(pts[0][1], (tuple, list)); V = [tuple(p[1]) if many else (p[1],) for p in pts]; n = len(t); D = []
    for c in range(len(V[0])):
        h = [t[i + 1] - t[i] for i in range(n - 1)]; s = [(V[i + 1][c] - V[i][c]) / h[i] for i in range(n - 1)]; d = [0.0] * n
        for i in range(1, n - 1):
            if s[i - 1] * s[i] > 0: a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; d[i] = (a + b) / (a / s[i - 1] + b / s[i])
        d[0], d[-1] = s[0], s[-1]; D.append(d)
    def at(u):
        u = min(max(u, t[0]), t[-1]); i = min(max(bisect.bisect_right(t, u) - 1, 0), n - 2); h = t[i + 1] - t[i]; k = (u - t[i]) / h
        out = tuple((1 + 2 * k) * (1 - k) ** 2 * V[i][c] + k * (1 - k) ** 2 * h * D[c][i] + k * k * (3 - 2 * k) * V[i + 1][c] + k * k * (k - 1) * h * D[c][i + 1] for c in range(len(D)))
        return out if many else out[0]
    return at
def lerp(a, b, t): return tuple(u + (v - u) * t for u, v in zip(a, b))

FA, RA = (0.0, .325, .367), (2.52, .325, .381)      # wheel arches: z and y of the middle, radius

# --- Sides, from the bonnet or window line down to the sill: sections (x, y) at stations along the car ---
SIDE = {
    -.66: [(.659, .643), (.715, .605), (.735, .545), (.735, .50), (.73, .45)],
    -.548: [(.667, .694), (.715, .672), (.752, .640), (.771, .590), (.774, .530), (.774, .45)],
    -.40: [(.682, .738), (.745, .722), (.800, .685), (.832, .635), (.848, .570), (.855, .520), (.855, .45)],
    -.30: [(.692, .761), (.750, .750), (.810, .722), (.848, .675), (.866, .610), (.873, .540), (.873, .45)],
    -.15: [(.701, .791), (.763, .778), (.812, .758), (.850, .726), (.870, .693), (.882, .646), (.889, .585), (.889, .45)],
    .0: [(.707, .812), (.770, .797), (.826, .766), (.864, .728), (.886, .700), (.899, .683), (.902, .600), (.900, .45)],
    .15: [(.711, .830), (.768, .815), (.820, .783), (.856, .745), (.876, .700), (.888, .650), (.890, .550), (.888, .45)],
    .30: [(.715, .848), (.765, .828), (.810, .793), (.842, .747), (.861, .690), (.868, .620), (.870, .520), (.862, .400), (.850, .250), (.845, .15)],
    .40: [(.703, .860), (.757, .833), (.800, .790), (.832, .735), (.850, .680), (.856, .610), (.858, .520), (.850, .400), (.835, .250), (.83, .15)],
    .47: [(.728, .842), (.760, .812), (.799, .757), (.828, .694), (.844, .617), (.847, .530), (.840, .428), (.825, .352), (.806, .293), (.800, .250), (.79, .15)],
    .55: [(.744, .825), (.768, .800), (.801, .754), (.829, .694), (.843, .617), (.846, .530), (.840, .428), (.823, .350), (.804, .293), (.797, .250), (.785, .15)],
    1.10: [(.752, .844), (.792, .785), (.828, .710), (.842, .620), (.847, .535), (.838, .420), (.815, .340), (.790, .285), (.782, .250), (.77, .15)],
    1.79: [(.738, .886), (.792, .808), (.829, .708), (.838, .632), (.843, .545), (.828, .406), (.800, .320), (.785, .285), (.780, .250), (.77, .15)],
    2.05: [(.737, .885), (.795, .815), (.838, .715), (.852, .630), (.858, .550), (.850, .420), (.835, .300), (.830, .190), (.828, .15)],
    2.15: [(.737, .888), (.798, .820), (.845, .730), (.862, .640), (.868, .550), (.858, .420), (.840, .300), (.835, .187), (.833, .15)],
    2.35: [(.734, .893), (.800, .835), (.850, .765), (.874, .700), (.887, .640), (.890, .550), (.888, .45)],
    2.46: [(.722, .899), (.780, .850), (.835, .803), (.865, .753), (.882, .700), (.892, .640), (.895, .550), (.892, .45)],
    2.52: [(.707, .914), (.782, .855), (.830, .818), (.862, .773), (.882, .730), (.895, .700), (.898, .600), (.896, .45)],
    2.714: [(.626, .955), (.715, .918), (.765, .868), (.825, .822), (.858, .775), (.878, .725), (.890, .670), (.892, .580), (.890, .45)],
    2.85: [(.620, .955), (.690, .922), (.750, .875), (.812, .825), (.848, .775), (.866, .710), (.874, .640), (.872, .570), (.87, .45)],
    3.00: [(.612, .953), (.680, .920), (.735, .875), (.795, .825), (.828, .770), (.843, .700), (.846, .620), (.845, .550), (.84, .45)],
    3.10: [(.606, .952), (.665, .920), (.715, .875), (.772, .823), (.803, .768), (.816, .700), (.818, .620), (.815, .550), (.81, .45)],
}
for q in SIDE.values():                             # inside the wheel arches the sections stop early: carry them on down to the sill
    if q[-1][1] > .3: q += [(q[-1][0] - .006, .32), (q[-1][0] - .035, .22), (q[-1][0] - .050, .15)]
AXIS = (.42, .50)
_z = sorted(SIDE); _r = []
for z in _z:
    q = sorted((math.atan2(y - AXIS[1], x - AXIS[0]), math.hypot(x - AXIS[0], y - AXIS[1])) for x, y in SIDE[z]); _r.append(smooth(q))
_top = smooth([(z, SIDE[z][0]) for z in _z])
def side_r(z, a): return smooth([(u, f(a)) for u, f in zip(_near(z), _nearf(z))])(z)
def _i(z): return min(max(bisect.bisect_right(_z, z) - 2, 0), len(_z) - 4)
def _near(z): i = _i(z); return _z[i:i + 4]
def _nearf(z): i = _i(z); return _r[i:i + 4]
def side(z, a):
    """The point on the side at this z and angle round the axis (0 = straight out, positive = up)."""
    r = side_r(z, a); return (AXIS[0] + r * math.cos(a), AXIS[1] + r * math.sin(a), z)
def side_angle(p): return math.atan2(p[1] - AXIS[1], p[0] - AXIS[0])
def side_at(z, y):
    """The point on the side at this z and height."""
    lo, hi = -1.1, 1.25
    for _ in range(40):
        m = (lo + hi) / 2
        if side(z, m)[1] < y: lo = m
        else: hi = m
    return side(z, (lo + hi) / 2)
def side_x(z, y): return side_at(z, y)[0]
def side_edge(z): x, y = _top(z); return (x, y, z)

# --- Cabin: windscreen, rear screen, window line, drip rail, roof ---
SCREEN_BASE = [(0, .872, .302), (.20, .871, .311), (.36, .869, .332), (.50, .867, .358), (.60, .865, .384), (.700, .862, .412)]
SCREEN_TOP = [(0, 1.272, 1.040), (.15, 1.271, 1.045), (.27, 1.268, 1.058), (.37, 1.264, 1.075), (.445, 1.258, 1.094), (.520, 1.250, 1.115)]
BACK_TOP = [(0, 1.296, 2.320), (.14, 1.295, 2.316), (.25, 1.292, 2.305), (.34, 1.288, 2.290), (.41, 1.283, 2.270), (.475, 1.277, 2.247)]
BACK_BASE = [(0, .978, 2.851), (.18, .977, 2.842), (.33, .973, 2.822), (.45, .968, 2.792), (.545, .962, 2.755), (.626, .955, 2.714)]
def screen(t): return [lerp(a, b, t) for a, b in zip(SCREEN_BASE, SCREEN_TOP)]
def back(t):     # slightly rounded
    return [(x, y + .010 * 4 * t * (1 - t), z + .010 * 4 * t * (1 - t)) for x, y, z in (lerp(a, b, t) for a, b in zip(BACK_BASE, BACK_TOP))]
PILLAR_F = [(z, (x, y)) for x, y, z in (lerp(SCREEN_BASE[-1], SCREEN_TOP[-1], k / 6) for k in range(7))]
PILLAR_F = [(z, (x + .010 * math.sin(math.pi * k / 6), y)) for k, (z, (x, y)) in enumerate(PILLAR_F)]
PILLAR_R = [(z, (x, y)) for x, y, z in (back(1 - k / 6)[-1] for k in range(7))]
DRIP = [(1.30, (.520, 1.297)), (1.50, (.510, 1.322)), (1.70, (.503, 1.328)), (1.90, (.495, 1.325)), (2.10, (.485, 1.306))]
_drip = smooth(PILLAR_F + DRIP + sorted(PILLAR_R))
def drip(z): x, y = _drip(z); return (x, y, z)
def cabin_x(z, y):
    """Distance from the middle of the car's flank above the window line. The flank is rounded, most of all near the roof."""
    (bx, by, _), (dx, dy, _) = side_edge(z), drip(z); h = max(dy - by, 1e-4); t = min(max((y - by) / h, 0), 1); return bx + (dx - bx) * t + (.018 + .040 * t) * 4 * t * (1 - t) * min(1, h / .38) ** 2

ROOF_Y = smooth([(1.04, 1.272), (1.114, 1.292), (1.30, 1.325), (1.509, 1.3485), (1.75, 1.353), (2.03, 1.345), (2.158, 1.331), (2.26, 1.310), (2.32, 1.296)])
def roof_y(x, z):
    d = drip(z); k = min(abs(x) / d[0], 1); return ROOF_Y(z) + (d[1] - ROOF_Y(z)) * k ** 3.2 if 1.115 <= z <= 2.247 else ROOF_Y(z) - .022 * (abs(x) / .5) ** 2

# --- Bonnet: height over (x, z), and its front edge seen from above ---
NOSE_Z = smooth([(0, -.789), (.20, -.782), (.357, -.757), (.50, -.722), (.659, -.665), (.72, -.606), (.766, -.535)])
BONNET_MID = smooth([(-.789, .642), (-.738, .672), (-.668, .703), (-.566, .7365), (-.458, .762), (-.30, .7925), (-.159, .816), (.0, .840), (.12, .856), (.223, .866), (.302, .872), (.42, .876)])
BONNET_EDGE = smooth([(-.665, .643), (-.548, .694), (-.468, .721), (-.30, .761), (-.12, .797), (.074, .823), (.272, .846), (.374, .858), (.412, .862)])
SHUT_X = smooth([(-.665, .659), (-.548, .667), (-.468, .677), (-.30, .692), (-.12, .703), (.074, .709), (.272, .714), (.374, .713), (.412, .700)])
def bonnet_y(x, z):
    e = NOSE_Z(min(abs(x), .659)); k = min(abs(x) / SHUT_X(z), 1); s = z - (e - NOSE_Z(0)) * max(0, 1 - (z - e) / .5)       # the front edge sweeps back: shift the middle's profile with it
    y0 = BONNET_MID(s); y1 = BONNET_EDGE(max(z, -.665)); base = y0 + (y1 - y0) * k ** 2.2
    ridge = .007 * math.exp(-((abs(x) - (.40 + .06 * min(max((z + .74) / .6, 0), 1))) / .035) ** 2) * min(1, max(0, (z + .74) / .15)) * min(1, max(0, (.05 - z) / .15)); return base + ridge

# --- Nose between bonnet and bumper: how far forward it is at (x, y) ---
LAMP_Z = smooth([(0, -.790), (.20, -.784), (.354, -.765), (.44, -.750), (.534, -.728), (.60, -.703), (.659, -.670), (.715, -.613), (.766, -.539), (.80, -.47)])
def nose_z(x, y): return LAMP_Z(abs(x)) + (y - .56) * .16

# --- Tail: distance from an upright axis at x .30, z 2.90 over the angle from straight back (0) to the side ---
TAIL_AXIS = (.30, 2.90)
TAIL = {  # height: outline (x, z)
    .55: [(0, 3.340), (.20, 3.337), (.371, 3.328), (.52, 3.312), (.650, 3.277), (.750, 3.197), (.813, 3.100), (.848, 3.00), (.865, 2.88)],
    .635: [(0, 3.366), (.20, 3.363), (.371, 3.353), (.52, 3.333), (.650, 3.294), (.750, 3.208), (.816, 3.100), (.848, 3.00), (.868, 2.88)],
    .70: [(0, 3.372), (.20, 3.368), (.371, 3.357), (.52, 3.335), (.650, 3.294), (.747, 3.208), (.811, 3.100), (.846, 3.00), (.866, 2.88)],
    .77: [(0, 3.368), (.20, 3.363), (.371, 3.350), (.52, 3.330), (.648, 3.296), (.742, 3.216), (.802, 3.107), (.832, 3.00), (.855, 2.88)],
    .825: [(0, 3.358), (.20, 3.352), (.371, 3.338), (.51, 3.318), (.628, 3.284), (.714, 3.207), (.770, 3.105), (.798, 3.00), (.825, 2.88)],
    .88: [(0, 3.338), (.20, 3.332), (.371, 3.316), (.50, 3.297), (.603, 3.260), (.673, 3.187), (.716, 3.095), (.738, 3.00), (.765, 2.88)],
    .95: [(0, 3.306), (.20, 3.300), (.371, 3.284), (.48, 3.255), (.550, 3.205), (.590, 3.13), (.605, 3.07), (.615, 3.00), (.62, 2.88)],
}
_ty = sorted(TAIL); _tr = [smooth(sorted((math.atan2(x - TAIL_AXIS[0], z - TAIL_AXIS[1]), math.hypot(x - TAIL_AXIS[0], z - TAIL_AXIS[1])) for x, z in TAIL[y])) for y in _ty]
def tail(a, y): r = smooth([(u, f(a)) for u, f in zip(_ty, _tr)])(y); return (TAIL_AXIS[0] + r * math.sin(a), y, TAIL_AXIS[1] + r * math.cos(a))
def tail_angle(p): return math.atan2(p[0] - TAIL_AXIS[0], p[2] - TAIL_AXIS[1])
def tail_at(x, y):
    """The point on the tail at this distance from the middle."""
    lo, hi = -.75, 1.6
    for _ in range(40):
        m = (lo + hi) / 2
        if tail(m, y)[0] < x: lo = m
        else: hi = m
    return tail((lo + hi) / 2, y)
def tail_z(x, y): return tail_at(x, y)[2]

# --- Boot lid and the tops of the rear wings: height over (x, z) ---
DECK_MID = smooth([(2.714, 1.02), (2.851, .978), (2.92, .966), (3.05, .960), (3.20, .957), (3.306, .950), (3.36, .82)])
def deck_y(x, z):
    ex, ey = (_top(z) if z < 3.0 else (.612 - .02 * (z - 3.0) / .3, .953 - .002 * (z - 3.0) / .3)); y0 = DECK_MID(z) if z > 2.851 else .978
    if x <= ex: return y0 + (ey - y0) * (x / ex) ** 2
    return side_top(z, x)
def side_top(z, x):
    """Height of the shoulder over the rear wheel at this width."""
    lo, hi = .3, 1.3
    if z <= 3.0:
        for _ in range(30):
            m = (lo + hi) / 2
            if side(z, m)[0] > x: lo = m
            else: hi = m
        return side(z, hi)[1]
    lo, hi = .80, .955                      # round the corner the tail's outline says it
    for _ in range(30):
        m = (lo + hi) / 2
        if tail_z(x, m) > z: lo = m
        else: hi = m
    return hi

# At the sides a bumper has no shelf: it sits flush under the wing. SIDE_TOP has the same number of points as the top of the profile.
# --- Bumpers: the way round the car seen from above (x, z), and the profile (distance outside it, y) ---
# The front corners lean in towards the ground; FRONT_LEAN says how much at each height.
FRONT_PATH = [(0, -.888), (.16, -.885), (.30, -.875), (.42, -.856), (.52, -.830), (.61, -.794), (.69, -.740), (.750, -.672), (.795, -.590), (.832, -.490), (.858, -.390), (.872, -.300)]
FRONT_LEAN = smooth([(.193, .056), (.202, .046), (.256, .032), (.338, .016), (.403, .007), (.463, .0), (.511, .0)])
FRONT_PROFILE = [(-.085, .511), (-.045, .505), (-.016, .496), (-.003, .482), (.001, .466), (-.003, .449), (-.016, .436), (-.028, .420), (-.032, .360), (-.030, .290), (-.022, .250), (-.006, .234), (.002, .222), (.001, .208), (-.010, .197), (-.050, .193)]
REAR_PATH = [(0, 3.441), (.20, 3.438), (.36, 3.429), (.51, 3.411), (.635, 3.376), (.730, 3.308), (.798, 3.213), (.838, 3.103), (.860, 2.985), (.870, 2.880), (.874, 2.790)]
REAR_PROFILE = [(-.095, .590), (-.045, .582), (-.014, .570), (.0, .552), (.002, .530), (.001, .490), (-.001, .470), (-.010, .462), (-.012, .430), (-.013, .380), (-.018, .330), (-.028, .285), (-.040, .250), (-.052, .228), (-.075, .215)]
FRONT_FLUSH = [(-.016, .521), (-.013, .5205), (-.009, .519), (-.004, .515), (.000, .505), (.001, .480), (-.002, .455)]
REAR_FLUSH = [(-.016, .594), (-.012, .593), (-.006, .590), (-.001, .580), (.002, .555), (.002, .510), (.000, .480)]
