"""The surfaces of the Alfa Romeo Giulia GTA 1300 Junior (Group 2, 1969) as functions, without any Blender code. build_gta.py cuts the panels out
of them. Measured from nine photos of two cars with the same body (reference/gta/photos): chassis AR 775403 of Autodelta itself, and a second Group 2
car of which there is an almost level side view. Cameras and 27 points were worked out together by reference/gta/tests/solve.py; points seen in
several photos agree to 3 to 8 mm. Curves were traced on photos laid flat by curves.py beside it. Scale: wheelbase 2.350 m. Width over the wheels as
in the FIA form, extension 5/3E: 1668 mm in front, 1640 mm behind. All tables describe the right-hand side.
Heights are those of the measuring frame, a car on low racing tyres; build_gta.py lifts the finished car by -DROP, for a rally car on 14 inch wheels.
"""
import math
from shapekit import Flank, clamp, lerp, smooth

DROP = -.035
BASE = 2.350

# --- The ridge: along the top of the front wing, under the windows, and along the top of the rear wing. z: (x, y) ---
RIDGE = [(-.5836, (.603, .609)), (-.578, (.6065, .626)), (-.565, (.611, .645)), (-.546, (.615, .662)), (-.500, (.622, .693)), (-.450, (.629, .712)), (-.400, (.636, .726)), (-.300, (.647, .745)), (-.200, (.655, .757)),
         (-.100, (.661, .767)), (0, (.666, .777)), (.150, (.672, .7885)), (.300, (.675, .798)), (.500, (.672, .805)), (.668, (.663, .808)), (.800, (.657, .812)), (1.000, (.653, .817)), (1.300, (.645, .817)), (1.690, (.625, .812)),
         (2.000, (.605, .806)), (2.200, (.592, .801)), (2.349, (.581, .796)), (2.480, (.576, .786)), (2.600, (.575, .772)), (2.700, (.576, .757)), (2.800, (.577, .738)), (2.900, (.575, .719)), (3.000, (.570, .700)), (3.060, (.565, .685)), (3.110, (.559, .667)), (3.150, (.553, .650)), (3.187, (.546, .630))]
_ridge = smooth(RIDGE); _over = smooth([(-.59, 0), (-.50, 1), (.55, 1), (.75, 0), (2.62, 0), (2.85, 1), (3.08, 1), (3.187, 0)])
def ridge(z): (x, y), k = _ridge(z), _over(z); return (x + .010 * k, y - .005 * k)       # the wings are rounded: their highest line lies a little further in

# --- The front: seen from above the nose and both wings are one squarish curve, x^N + z^N = 1, from the middle of the nose to the widest place at the wheel ---
WIDE = smooth([(.170, .778), (.200, .802), (.250, .822), (.330, .834), (.420, .834), (.500, .828), (.580, .808), (.640, .782), (.691, .755), (.742, .718), (.777, .666)])   # height: half width at the front axle
NOSE = smooth([(.172, -.425), (.185, -.450), (.200, -.470), (.250, -.510), (.300, -.535), (.360, -.560), (.400, -.569), (.500, -.590), (.580, -.609), (.615, -.622)])          # height: middle of the nose
ROUND = smooth([(.170, 5.0), (.350, 5.0), (.500, 5.2), (.615, 4.9)])
def front_x(z, y):
    """Half width of the nose at a place ahead of the front axle."""
    n = ROUND(y); return WIDE(y) * max(1 - min(abs(min(z, 0) / NOSE(y)), 1) ** n, 0) ** (1 / n)
def nose_z(x, y): n = ROUND(y); return NOSE(y) * max(1 - min(abs(x) / WIDE(y), 1) ** n, 0) ** (1 / n)

# --- Flanks: ridge, shoulder, the line of rivets that holds the wide wings, then down over the widest place to the lower edge ---
RIVETS = smooth([(-.592, .6005), (-.560, .634), (-.510, .650), (-.420, .664), (-.300, .676), (-.140, .685), (0, .691), (.300, .700), (.600, .704), (1.000, .702), (1.700, .697), (2.000, .688), (2.350, .677), (2.600, .663), (2.900, .641), (3.100, .617), (3.187, .600)])
# Where the wing takes over from the nose, just outside the front indicators (x, y), and the lower edge of the nose.
NOSE_EDGE = [(.603, .609), (.632, .598), (.652, .575), (.663, .530), (.666, .470), (.661, .400), (.652, .330), (.638, .270), (.618, .225), (.596, .197), (.575, .186)]
CHIN = [(.575, .186), (.45, .184), (.33, .183), (.20, .182), (.10, .182), (0, .182)]
# Where the riveted rear wings end, beside the tail. From the ridge down (x, y, z).
CORNER = [(.546, .630, 3.187), (.590, .617, 3.187), (.626, .600, 3.187), (.622, .560, 3.192), (.612, .510, 3.196), (.598, .455, 3.194), (.574, .390, 3.184), (.547, .325, 3.164), (.518, .262, 3.134), (.500, .226, 3.108)]

SHARE = (.776, .551, .265, 0)           # where the lower rows lie between the line of rivets and the lower edge
_edge_y = smooth(sorted((nose_z(x, y), y) for x, y in NOSE_EDGE[1:]))
def _round(X, Y, x, y):
    """Ridge, a narrow row that rounds it off, and the shoulder on the way to the line of rivets."""
    return [(X, Y), (X + (x - X) * .24, Y - (Y - y) * .115), (X + (x - X) * .60, Y - (Y - y) * .47)]
def _front(z):
    """A section ahead of the front axle: it follows the curve of the nose and ends below at the edge of the nose panel or at the chin."""
    X, Y = ridge(z); r = RIVETS(z); low = max(_edge_y(z), .186) if z < -.36 else .186 + .014 * clamp((z + .36) / .10); low = min(low, r - .004)
    top = max(front_x(z, r) - .012 * clamp((-z - .30) / .28), X + .004); return _round(X, Y, top, r) + [(top, r)] + [(front_x(z, low + (r - low) * f), low + (r - low) * f) for f in SHARE]
def _rear(z, x, y, *rows):
    """A section beside the tail: the lower rows end on the edge of the tail panel. rows: half width in each of them."""
    X, Y = ridge(z); low = _corner_y(z); return _round(X, Y, x, y) + [(x, y)] + [(w, low + (y - low) * f) for w, f in zip(rows, SHARE)]
_corner_y = smooth([(3.108, .226), (3.134, .262), (3.164, .325), (3.187, .405)])
def _mid(z, *rows): X, Y = ridge(z); (x, y), *rest = rows; return _round(X, Y, x, y) + [(x, y)] + rest
_Z = (-.5836, -.578, -.570, -.560, -.545, -.520, -.490, -.450, -.400, -.340, -.260, -.160, -.060)
SIDE_ = {z: _front(z) for z in _Z} | {
    .040: _mid(.040, (.757, .692), (.806, .580), (.831, .470), (.834, .330), (.802, .200)),
    .150: _mid(.150, (.756, .695), (.802, .580), (.826, .470), (.829, .330), (.797, .197)),
    .300: _mid(.300, (.752, .700), (.790, .580), (.807, .470), (.806, .330), (.772, .190)),
    .450: _mid(.450, (.745, .703), (.773, .580), (.782, .470), (.773, .330), (.735, .185)),
    .620: _mid(.620, (.734, .704), (.758, .580), (.765, .470), (.747, .330), (.706, .185)),
    1.000: _mid(1.000, (.722, .702), (.750, .580), (.759, .470), (.739, .330), (.697, .185)),
    1.400: _mid(1.400, (.718, .700), (.748, .580), (.758, .470), (.739, .330), (.697, .185)),
    1.720: _mid(1.720, (.712, .697), (.746, .580), (.757, .470), (.741, .330), (.699, .185)),
    1.950: _mid(1.950, (.709, .690), (.753, .580), (.772, .470), (.766, .330), (.728, .188)),
    2.150: _mid(2.150, (.712, .683), (.767, .580), (.794, .470), (.799, .330), (.768, .190)),
    2.350: _mid(2.350, (.714, .677), (.774, .580), (.806, .470), (.820, .345), (.795, .190)),
    2.550: _mid(2.550, (.706, .667), (.766, .572), (.802, .465), (.813, .340), (.780, .190)),
    2.750: _mid(2.750, (.690, .653), (.748, .565), (.785, .460), (.791, .335), (.746, .190)),
    2.930: _mid(2.930, (.669, .637), (.722, .555), (.753, .455), (.754, .330), (.700, .192)),
    3.030: _mid(3.030, (.655, .626), (.702, .545), (.724, .450), (.717, .325), (.650, .203)),
    3.108: _rear(3.108, .643, .616, .678, .684, .652, .520), 3.134: _rear(3.134, .639, .612, .666, .667, .636, .536), 3.164: _rear(3.164, .633, .606, .646, .643, .612, .556), 3.187: _rear(3.187, .626, .600, .624, .614, .597, .580),
}
SIDE = Flank(SIDE_)

# --- Wheel openings, sills and lower edges, as seen from the side (z, y) ---
FRONT_ARCH = [(.462, .184), (.432, .196), (.400, .243), (.360, .322), (.300, .412), (.230, .481), (.160, .526), (.080, .553), (0, .561), (-.080, .553), (-.160, .526), (-.230, .476), (-.285, .411), (-.330, .332), (-.362, .252), (-.380, .200)]
REAR_ARCH = [(2.752, .193), (2.725, .211), (2.700, .262), (2.660, .350), (2.610, .430), (2.550, .494), (2.480, .536), (2.400, .557), (2.320, .559), (2.240, .540), (2.170, .500), (2.110, .446), (2.060, .381), (2.020, .311), (1.985, .240), (1.962, .188)]
DOOR = [(.664, .806), (.637, .787), (.612, .757), (.596, .720), (.589, .672), (.588, .600), (.589, .530), (.594, .450), (.602, .380), (.611, .315), (.620, .287), (.640, .279), (1.690, .281), (1.708, .290), (1.714, .340), (1.720, .460), (1.722, .580), (1.720, .660), (1.712, .715), (1.700, .765), (1.692, .811)]

# --- Cabin: the gutter over the side windows, then the edge of the roof to the rear window ---
GUTTER = [(.785, (.657, .8115)), (.820, (.634, .860)), (.870, (.602, .930)), (.920, (.572, 1.000)), (.970, (.544, 1.066)), (1.010, (.527, 1.106)), (1.050, (.519, 1.125)), (1.100, (.517, 1.135)), (1.250, (.522, 1.141)), (1.450, (.523, 1.140)), (1.650, (.518, 1.133)), (1.800, (.511, 1.123)), (1.950, (.501, 1.112)), (2.080, (.494, 1.102)), (2.190, (.483, 1.091))]
gutter_ = smooth(GUTTER)
def gutter(z): x, y = gutter_(z); return (x, y, z)

# Windscreen and rear window are functions of (x, y), with their outlines: from the middle of the lower edge round the side to the middle of the top.
_base, _top = smooth([(0, (.851, .451)), (.20, (.847, .472)), (.38, (.838, .538)), (.50, (.831, .636)), (.58, (.826, .765)), (.65, (.822, .900))]), smooth([(0, (1.169, .929)), (.18, (1.166, .938)), (.34, (1.154, .962)), (.44, (1.137, .986)), (.50, (1.122, 1.003)), (.65, (1.075, 1.045))])
def screen_z(x, y): x = abs(x); (a, p), (b, q) = _base(x), _top(x); t = (y - a) / (b - a); return p + (q - p) * t - .016 * 4 * clamp(t) * (1 - clamp(t)) * (1 - min(x / .56, 1) ** 2)
SCREEN = [(0, .851), (.20, .847), (.38, .838), (.500, .832), (.548, .834), (.572, .846), (.576, .872), (.560, .930), (.534, 1.000), (.507, 1.062), (.484, 1.103), (.452, 1.130), (.400, 1.145), (.300, 1.158), (.160, 1.167), (0, 1.169)]
# The rear window is nearly straight across and turns forward only near its sides: _bend. Measured on four photos at once, one of them from above, to 2 mm (reference/gta/tests/rear_window.py).
_glass, _wrap = smooth([(.70, 2.935), (.760, 2.842), (.782, 2.808), (.86, 2.687), (.96, 2.535), (1.06, 2.388), (1.132, 2.280), (1.145, 2.261)]), smooth([(.77, .194), (.85, .236), (.95, .256), (1.05, .225), (1.10, .178), (1.14, .117)])
_bend_ = smooth([(0, 0), (.10, .019), (.20, .077), (.30, .173), (.38, .307), (.45, .497), (.50, .687), (.55, 1.0), (.58, 1.33)])
def rear_z(x, y): return _glass(y) - _wrap(y) * _bend_(abs(x))
REAR = [(0, .772), (.100, .7715), (.200, .770), (.290, .768), (.370, .767), (.440, .768), (.500, .772), (.540, .780), (.560, .796), (.566, .820), (.564, .850), (.557, .885), (.546, .925), (.534, .970), (.521, 1.016), (.505, 1.054), (.479, 1.085), (.442, 1.103), (.362, 1.120), (.220, 1.134), (.110, 1.139), (0, 1.141)]
REAR_LOW, REAR_HIGH = 8, 16              # its two corners: where deck and pillar, and pillar and roof meet
def cabin_x(z, y):
    """Distance from the middle of the car above the ridge: nearly flat and leaning in at the windows; the rear pillar flows out into the wing."""
    bx, by, _ = SIDE.row(0, z); dx, dy = gutter_(min(z, 2.19)); t = (y - by) / max(dy - by, 1e-4); a = bx + (dx - bx) * t + .009 * 4 * clamp(t) * (1 - clamp(t)) * clamp((dy - by) / .3)
    if z <= 2.19: return a
    t = clamp((y - by) / .30); return bx + (.483 - bx) * t + .009 * 4 * t * (1 - t)
ROOF_MID = smooth([(.929, 1.169), (.960, 1.1755), (1.02, 1.183), (1.12, 1.1895), (1.28, 1.194), (1.45, 1.195), (1.65, 1.1895), (1.85, 1.178), (2.05, 1.161), (2.20, 1.146), (2.258, 1.140)])
def roof_y(x, z): m = ROOF_MID(z); e = gutter_(min(max(z, 1.03), 2.19))[1] if z > 1.03 else m - .048 - (z - .929) * .12; return m + (e - m) * min(abs(x) / .520, 1) ** 2.7

# --- Bonnet: the lip over the grille with its small step to the lid, a shallow valley along the edge of the lid, then up to the ridge of the wing ---
LIP = [(0, .615, -.622), (.15, .615, -.6212), (.30, .6148, -.6185), (.42, .614, -.614), (.52, .612, -.604), (.565, .6105, -.5965), (.603, .609, -.5836)]
_hood = smooth([(-.622, .615), (-.619, .627), (-.608, .641), (-.585, .6515), (-.540, .661), (-.500, .6675), (-.440, .688), (-.300, .7185), (-.100, .7545), (.100, .788), (.300, .8215), (.451, .848), (.60, .860)])
# (the last tenth before the ridge falls away again, so that wing and bonnet meet in a round shoulder)
def hood_y(x, z):
    x = abs(x); X, Y = ridge(max(z, -.5836)); k = min(x / X, 1); back = .027 * k ** 4; m = _hood(z - back * clamp((-.45 - z) / .1)); v = lerp((.013,), (.027,), clamp((z + .5) / .4))[0] * clamp((z + .60) / .10) * clamp((.72 - z) / .2)
    return m + (Y + .012 * clamp((.70 - z) / .2) * clamp((z + .58) / .1) * (1 - ((k - .90) / .10) ** 2 if k > .90 else 1) - m) * k ** 2.6 - v * math.exp(-((k - .77) / .15) ** 2)
LID = [(.4700, -.500), (.474, -.300), (.478, -.100), (.481, .100), (.484, .300), (.485, .400), (.474, .424), (.440, .4375)]     # its edge; the front edge runs straight across at z -.500

# --- Rear deck: the boot lid between the two wings, falling to a sharp lip over the scooped tail ---
_deck = smooth([(2.70, .794), (2.830, .774), (2.860, .768), (2.950, .741), (3.050, .708), (3.150, .670), (3.250, .627), (3.300, .603)])
_fall = smooth([(0, 0), (.15, .002), (.30, .009), (.433, .027), (.452, .012), (.475, .004), (.700, .003)])      # how much further forward than in the middle the lid ends; the wings beside it stand a little higher
def deck_y(x, z): x = abs(x); w = clamp((z - 2.95) / .25); X, Y = ridge(min(z, 3.187)); k = min(x / X, 1); m = _deck(min(z + _fall(x) * w, 3.30)); return m + (Y - m) * k ** (2.6 + 4 * w) - .017 * clamp((z - 2.76) / .12) * math.exp(-((k - .86) / .10) ** 2)

BOOT = [(.433, 3.262), (.452, 3.150), (.471, 3.000), (.492, 2.858), (.470, 2.838), (.300, 2.850)]

_ends = smooth([(p[1], (p[0], p[2])) for p in CORNER[::-1]]); _back = smooth([(.205, 3.196), (.250, 3.215), (.300, 3.238), (.360, 3.255), (.405, 3.263), (.422, 3.274), (.440, 3.273), (.475, 3.263), (.520, 3.261), (.560, 3.267), (.590, 3.284), (.603, 3.299), (.618, 3.294), (.640, 3.272)])
_bend = smooth([(0, 0), (.35, .035), (.60, .150), (.76, .340), (.88, .600), (.95, .800), (1, 1)])
def tail(u, y): X, Z = _ends(y); c = _back(y); return (u * X, y, c + (Z - c) * _bend(clamp(u)))
def tail_u(x, y): return x / _ends(y)[0]
def _edge(x, y):
    """Where deck and tail meet at this distance from the middle."""
    for _ in range(30): y += .5 * (deck_y(x, tail(tail_u(x, y), y)[2]) - y)
    return (x, y, tail(tail_u(x, y), y)[2])
BOOT_EDGE = [(0, .603, 3.299)] + [_edge(x, .61) for x in (.15, .30, .40, .433, .449, .470, .496, .522)] + [CORNER[0]]
