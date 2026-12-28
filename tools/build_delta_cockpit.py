"""Builds the Delta's Group A cabin and its moving parts. Run with Blender:
     blender -b --factory-startup -P tools/build_delta_cockpit.py
Left-hand drive. The dashboard follows the photo on page 13 of FIA form A-5448 and a rally-trimmed car in reference/delta
(photo 28, a replica: photos of a works cabin were not found). Also writes game/data/cockpit_delta.json.
"""
import bpy, json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshkit import Mesh, V, ROOT, export
import build_cockpit as kit
from build_cockpit import cell_uv, dial, inner

DX, DZ = -.36, .800                 # driver's centre line, dash face
EYE = (DX, 1.150, 1.390)
WHEEL, TILT = (DX, .745, .985), -22
LEVER = (-.035, .455, 1.035)
kit.CENTRE = (0, .95, 1.45)
kit.CELL = {"rev": (0, 0, 256), "speed": (0, 256, 128), "water": (256, 0, 128), "oil": (384, 0, 128), "oiltemp": (256, 128, 128), "boost": (384, 128, 128), "horn": (128, 256, 128)}
GAUGES = [  # name, x, y, radius, scale angles, range
    ("speed", DX - .118, .884, .046, 225, -45, 0, 220), ("rev", DX + .004, .888, .057, 215, -35, 0, 10000), ("water", DX + .112, .890, .031, 215, -35, 50, 150),
    ("boost", DX + .222, .892, .043, 215, -35, 0, 3), ("oil", DX + .318, .912, .029, 215, -35, 0, 100), ("oiltemp", DX + .318, .846, .029, 215, -35, 50, 150)]

def patch(m, x0, x1, y0, y1, z, px):
    """A flat piece of the dial texture facing the driver. px: x, y, width, height in pixels."""
    a, b, w, h = px; u = lambda i, j: ((a + w * i) / 512, 1 - (b + h * j) / 512)
    m.face("dial", [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], (0, (y0 + y1) / 2, z - 1), uv=[u(0, 1), u(1, 1), u(1, 0), u(0, 0)])

def cabin():
    m = Mesh(); w = .715
    # --- Dash: a flat top running to the screen, a boxy instrument housing, a shelf below ---
    base = [(0, .968, .372), (.36, .964, .396), (.60, .950, .444), (.712, .930, .505)]; edge = [(x, .962, DZ + .006) for x in (0, .36, .60, .712)]
    for i in range(3): m.sym("pad", [base[i], base[i + 1], edge[i + 1], edge[i]], (0, 0, .6))
    m.face("dash", [(-w, .962, DZ), (w, .962, DZ), (w, .760, DZ), (-w, .760, DZ)], (0, .85, 0))
    m.face("pad", [(-w, .760, DZ), (w, .760, DZ), (w, .742, DZ + .060), (-w, .742, DZ + .060)], (0, 0, DZ)); m.face("dash", [(-w, .742, DZ + .060), (w, .742, DZ + .060), (w, .700, DZ + .055), (-w, .700, DZ + .055)], (0, .7, 0)); m.face("well", [(-w, .700, DZ + .055), (w, .700, DZ + .055), (w, .690, DZ - .2), (-w, .690, DZ - .2)], (0, 2, DZ))
    hx0, hx1 = DX - .185, DX + .375                          # housing with a hood
    for lo, hi in (((hx0, .952, DZ), (hx1, .970, DZ + .050)), ((hx0, .815, DZ), (hx1, .826, DZ + .026)), ((hx0, .826, DZ), (hx0 + .012, .952, DZ + .040)), ((hx1 - .012, .826, DZ), (hx1, .952, DZ + .040))): m.box("pad", lo, hi)
    m.box("alu", (hx0 + .012, .826, DZ), (DX + .165, .952, DZ + .006)); m.box("switch", (DX + .165, .826, DZ), (hx1 - .012, .952, DZ + .007))
    for g in GAUGES: dial(m, g[0], g[1], g[2], g[3], DZ + .013)
    for x, y, c in ((DX - .058, .938, "amber"), (DX + .074, .938, "amber"), (DX + .070, .842, "red"), (DX - .060, .842, "red"), (DX + .150, .842, "white"), (DX + .150, .938, "red")): m.box(c, (x - .008, y - .007, DZ + .006), (x + .008, y + .007, DZ + .010))
    # Centre: extinguisher and switch panels, one above the other
    m.box("switch", (-.115, .585, DZ + .010), (.125, .742, DZ + .066)); patch(m, -.100, .110, .695, .730, DZ + .068, (0, 384, 256, 48))
    for i in range(6): x = -.088 + i * .037; m.tube("metal", (x, .660, DZ + .066), (x, .666, DZ + .092), .005, .007, 6, cap="metal"); m.box("amber" if i % 2 else "red", (x - .007, .628, DZ + .066), (x + .007, .638, DZ + .069))
    m.box("red", (-.140, .775, DZ), (-.085, .800, DZ + .030))
    # Co-driver: clear fuse panel, trip meter, map light, vents at both ends
    m.box("alu", (.140, .800, DZ), (.345, .950, DZ + .004)); patch(m, .150, .335, .808, .942, DZ + .006, (384, 256, 128, 128))
    m.box("switch", (.470, .765, DZ + .010), (.640, .850, DZ + .070)); patch(m, .476, .634, .770, .845, DZ + .072, (256, 256, 128, 64))
    m.box("switch", (.400, .865, DZ), (.455, .950, DZ + .040)); m.disc("lamp", (.590, .910, DZ + .004), .026, (0, 0, 1), 10); m.tube("switch", (.42, .865, DZ + .02), (.40, .79, DZ + .05), .006, .006, 5)
    for x in (-.680, .672): m.box("switch", (x - .030, .840, DZ), (x + .030, .945, DZ + .008)); [m.box("pad", (x - .026, .850 + k * .018, DZ + .008), (x + .026, .856 + k * .018, DZ + .014)) for k in range(5)]
    # --- Shell: pillars, roof, doors, tail ---
    Ab, At, Bt, Bb = (.700, .945, .480), (.514, 1.292, 1.010), (.532, 1.290, 1.095), (.736, .936, .625)
    inner(m, "lining", [Ab, At, Bt, Bb]); inner(m, "pad", [Ab, Bb, (.730, .70, .62), (.715, .70, .50)])
    rows = [[(0, 1.322, 1.000), (.25, 1.320, 1.003), (.43, 1.310, 1.010), (.525, 1.288, 1.022)]] + [[(0, y, z), (.27, y - .003, z), (.46, y - .015, z), (.540, y - .042, z)] for y, z in ((1.340, 1.18), (1.356, 1.63), (1.350, 2.08), (1.328, 2.43))]
    for A, B in zip(rows, rows[1:]):
        for i in range(3): inner(m, "lining", [A[i], A[i + 1], B[i + 1], B[i]])
    h = rows[0]; drop = lambda p: (p[0] * 1.01, p[1] - .012, p[2] - .022)
    for i in range(3): inner(m, "pad", [h[i], h[i + 1], drop(h[i + 1]), drop(h[i])])
    rail = lambda z: (.540, 1.300 - .02 * abs(z - 1.6), z); sill = lambda z: (.742, .940, z)
    for b0, t0, b1, t1 in ((1.440, 1.430, 1.545, 1.520), (2.120, 1.985, 2.150, 2.010), (2.330, 2.135, 2.560, 2.330)): inner(m, "pad" if b1 < 2.2 else "lining", [sill(b0), rail(t0), rail(t1), sill(b1)])
    inner(m, "lining", [sill(2.560), rail(2.330), (.525, 1.255, 2.54), (.680, .890, 3.05), (.720, .900, 2.98)])
    for z0, z1, c in ((.625, 1.490, "dash"), (1.490, 2.330, "lining"), (2.330, 2.980, "lining")):   # below the windows
        inner(m, c, [sill(z0), sill(z1), (.772, .74, z1), (.772, .74, z0)]); inner(m, c, [(.772, .74, z0), (.772, .74, z1), (.750, .24, z1), (.750, .24, z0)])
    m.box("pad", (.705, .700, .86), (.775, .735, 1.36), True); m.box("switch", (.700, .610, .92), (.752, .700, 1.10), True)     # door bar and pocket
    m.sym("lining", [(0, .890, 3.06), (.680, .890, 3.05), (.70, .30, 2.98), (0, .30, 3.02)], (0, .6, 9)); m.sym("lining", [(0, .30, 2.98), (.75, .30, 2.98), (.75, .30, 2.45), (0, .30, 2.45)], (0, 0, 2.7)); m.sym("lining", [(0, .30, 2.45), (.75, .30, 2.45), (.75, .24, 2.40), (0, .24, 2.40)], (0, 0, 3))
    m.sym("floor", [(0, .240, .42), (.75, .240, .42), (.75, .240, 2.42), (0, .240, 2.42)], (0, 0, 1)); m.face("lining", [(-.75, .22, .40), (.75, .22, .40), (.75, .95, .46), (-.75, .95, .46)], (0, .5, -1))
    m.box("lining", (-.100, .240, .42), (.100, .385, 2.40)); m.box("lining", (.50, .24, .40), (.75, .60, .66), True)          # tunnel, wheel arches
    m.tube("metal", (.32, .56, 2.62), (-.32, .56, 2.62), .150, .150, 10, cap="metal"); m.tube("tyre", (0, .33, 2.10), (0, .50, 2.10), .30, .30, 14, cap="tyre")  # tank, spare wheel
    # --- Roll cage: bare grey tube ---
    for a, b, r in (((.695, .930, .560), (.505, 1.262, 1.060), .021), ((.505, 1.262, 1.060), (.520, 1.268, 1.560), .021), ((.520, 1.268, 1.560), (.700, .900, 1.545), .021), ((.700, .900, 1.545), (.715, .260, 1.540), .021), ((.695, .930, .560), (.715, .260, .620), .021),
                    ((.520, 1.260, 1.570), (.640, .420, 2.540), .019), ((.712, .420, .650), (.712, .640, 1.530), .019), ((.712, .660, .650), (.712, .440, 1.530), .019)): m.tube("metal", a, b, r, r, 7, True)
    m.tube("metal", (-.520, 1.268, 1.560), (.520, 1.268, 1.560), .021, .021, 7); m.tube("metal", (-.505, 1.262, 1.060), (.505, 1.262, 1.060), .019, .019, 7); m.tube("metal", (-.700, .820, 1.545), (.700, .820, 1.545), .019, .019, 7)
    m.tube("metal", (-.520, 1.260, 1.560), (.700, .300, 1.550), .019, .019, 7); m.tube("metal", (-.640, .420, 2.540), (.520, 1.260, 1.570), .017, .017, 6)
    # --- Seats and harnesses ---
    for x in (DX, -DX):
        def seat(mat, pts, away): m.face(mat, pts, away)
        for s in (-1, 1):
            C = lambda a, y, z: (x + s * a, y, z)
            seat("cloth", [C(0, .455, 1.02), C(.18, .475, 1.02), C(.18, .435, 1.42), C(0, .405, 1.42)], (x, 0, 1.2))
            seat("cloth", [C(.18, .475, 1.02), C(.245, .560, 1.06), C(.245, .600, 1.42), C(.18, .435, 1.42)], (x + s, .2, 1.2))
            seat("cloth", [C(.245, .560, 1.06), C(.258, .260, 1.06), C(.258, .260, 1.52), C(.245, .600, 1.42)], (x, .4, 1.2))
            seat("cloth", [C(0, .405, 1.42), C(.18, .435, 1.42), C(.205, .88, 1.585), C(0, .88, 1.610)], (x, .6, 2.2))
            seat("cloth", [C(.18, .435, 1.42), C(.245, .600, 1.42), C(.265, .90, 1.510), C(.205, .88, 1.585)], (x + s, .6, 2.0))
            seat("cloth", [C(0, .88, 1.610), C(.205, .88, 1.585), C(.150, 1.170, 1.660), C(0, 1.185, 1.670)], (x, 1.0, 2.2))
            seat("cloth", [C(.205, .88, 1.585), C(.265, .90, 1.510), C(.185, 1.150, 1.600), C(.150, 1.170, 1.660)], (x + s, 1.0, 2.0))
            seat("pad", [C(0, .26, 1.60), C(.258, .26, 1.52), C(.265, .90, 1.515), C(.185, 1.150, 1.605), C(0, 1.185, 1.675)], (x, .8, 1.0))
            seat("belt", [C(.055, .90, 1.592), C(.105, .90, 1.588), C(.055, .52, 1.418), C(.015, .52, 1.418)], (x, .5, 2.2))
        m.face("cloth", [(x - .18, .475, 1.02), (x + .18, .475, 1.02), (x + .20, .26, 1.03), (x - .20, .26, 1.03)], (x, .4, 2)); m.disc("metal", (x, .505, 1.405), .032, (0, .4, -1), 8)
        for r in range(2): m.face("belt", [(x - .18, .470 + r * .001, 1.36 - r * .002), (x + .18, .470 + r * .001, 1.36 - r * .002), (x + .18, .468, 1.40), (x - .18, .468, 1.40)], (x, 0, 1.3)) if r == 0 else None
    # --- Small things ---
    for x, tall, tilt in ((-.565, .090, 0), (-.450, .070, 0), (-.345, .070, 0), (-.250, .115, .03)):   # footrest, clutch, brake, throttle
        m.face("alu", [(x - .030, .36, .620), (x + .030, .36, .620), (x + .030 + tilt, .36 + tall, .590), (x - .030 + tilt, .36 + tall, .590)], (x, .36, 0)); m.tube("metal", (x, .38 + tall, .585), (x, .66, .62), .008, .008, 5)
    m.face("alu", [(.16, .245, .78), (.50, .245, .78), (.50, .47, .56), (.16, .47, .56)], (.33, .2, 0))
    m.box("switch", (.18, .620, DZ + .02), (.60, .700, DZ + .055)); m.box("pad", (.200, .500, .72), (.640, .690, .800))          # knee roll and map bag
    m.box("metal", (LEVER[0] - .045, .385, .965), (LEVER[0] + .045, .455, 1.105))                                                # gear lever box
    m.tube("metal", (.045, .385, 1.20), (.045, .640, 1.10), .011, .011, 6); m.tube("switch", (.045, .640, 1.10), (.045, .745, 1.06), .016, .016, 7, cap="switch")   # hydraulic handbrake
    m.tube("red", (DX + .18, .295, .82), (DX - .18, .295, .80), .055, .055, 9, cap="red")                                       # extinguisher ahead of the seat
    m.tube("pad", (DX, .700, .66), (DX, .738, .962), .028, .028, 8); m.tube("switch", (DX, .735, .90), (DX - .165, .765, .895), .006, .009, 5); m.tube("switch", (DX, .735, .90), (DX + .165, .765, .895), .006, .009, 5)
    return m

def steering_wheel():
    """Faces +z, toward the driver. A flat bar with slots on each side, black suede rim, brass boss."""
    m = Mesh(); R, r, N, K = .165, .0155, 24, 7
    P = lambda i, k: ((R + r * math.cos(math.tau * k / K)) * math.cos(math.tau * i / N), (R + r * math.cos(math.tau * k / K)) * math.sin(math.tau * i / N), r * math.sin(math.tau * k / K))
    for i in range(N):
        c = (R * math.cos(math.tau * (i + .5) / N), R * math.sin(math.tau * (i + .5) / N), 0)
        for k in range(K): m.face("switch", [P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1)], c)
    m.box("amber", (-.007, R - .017, -.017), (.007, R + .017, .017))
    for s in (-1, 1):
        q = lambda x, y, z: (s * x, y, z)
        for y0, y1, y2, y3 in ((.018, .036, .010, .026), (-.036, -.018, -.040, -.022)): m.face("tube", [q(.040, y0, -.014), q(.040, y1, -.014), q(.112, y3, -.004), q(.112, y2, -.004)], (0, 0, -1), both=True)
        m.face("tube", [q(.108, -.042, -.004), q(.108, .028, -.004), q(R - .008, .020, .002), q(R - .008, -.050, .002)], (0, 0, -1), both=True)
    m.disc("tube", (0, 0, -.010), .054, (0, 0, 1), 14); m.disc("tube", (0, 0, -.014), .054, (0, 0, -1), 14)
    for i in range(6): a = math.tau * (i + .5) / 6; m.disc("metal", (.044 * math.cos(a), .044 * math.sin(a), -.008), .005, (0, 0, 1), 5)
    ring = [(math.cos(math.tau * i / 14), math.sin(math.tau * i / 14)) for i in range(14)]
    m.tube("switch", (0, 0, -.010), (0, 0, .006), .036, .034, 14); m.face("dial", [(a * .034, b * .034, .006) for a, b in ring], (0, 0, -1), uv=[cell_uv("horn", .5 + a * .5, .5 + b * .5) for a, b in ring])
    return m

def lever():
    m = Mesh(); m.tube("metal", (0, 0, 0), (.004, .285, -.035), .008, .007, 6); m.tube("switch", (.004, .280, -.034), (.004, .302, -.037), .012, .025, 10); m.tube("switch", (.004, .302, -.037), (.004, .328, -.040), .025, .010, 10, cap="switch")
    return m

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, mesh, deg, file in (("DeltaCockpit", cabin(), 30, "delta_cockpit"), ("DeltaSteeringWheel", steering_wheel(), 60, "delta_steering_wheel"), ("DeltaGearLever", lever(), 60, "delta_gear_lever")):
        export(mesh.build(name, deg), os.path.join(ROOT, "game", "models", file + ".glb"))
    json.dump({"eye": EYE, "wheel": WHEEL, "wheelTilt": TILT, "lever": LEVER,
               "gauges": [dict(name=n, at=[x, y, DZ + .019], length=r * .80, start=a, end=b, min=lo, max=hi) for n, x, y, r, a, b, lo, hi in GAUGES]},
              open(os.path.join(ROOT, "game", "data", "cockpit_delta.json"), "w"), indent=1)
