"""Builds the Stratos exterior and wheel. Run with Blender:
     blender -b --factory-startup -P tools/build_stratos.py -- [preview_folder]
Coordinates are the game's: x right, y up, z backwards, in metres, with the front axle at z = 0 and the ground at y = 0.
Proportions are traced from the three-view drawing on page 2 of FIA form 640; details from the photos in reference/.
"""
import bpy, math, os, sys
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
V = Vector
COLORS = {  # also the material names the game looks up
    "paint": (0.90, 0.90, 0.87), "black": (0.05, 0.05, 0.055), "glass": (0.07, 0.10, 0.13), "lamp": (0.95, 0.93, 0.78),
    "red": (0.75, 0.06, 0.04), "amber": (0.95, 0.45, 0.05), "metal": (0.45, 0.45, 0.47), "well": (0.02, 0.02, 0.022),
    "rim": (0.93, 0.74, 0.10), "tyre": (0.06, 0.058, 0.055), "flap": (0.62, 0.62, 0.58), "seam": (0.25, 0.25, 0.25),
}

PX, SIZE = 112, 512  # livery texture: pixels per metre, and its side length. tools/paint_livery.py uses the same layout.

def livery_uv(panel, p):
    """Where a point on the car lands on the livery texture. Panels: left, right, top, front, rear."""
    along = (p.z + .95) * PX
    u, v = {"left": (along, (1.20 - p.y) * PX), "right": (448 - along, 118 + (1.20 - p.y) * PX), "top": (along, 236 + (p.x + .92) * PX),
            "front": ((.92 - p.x) * PX, 442 + (.75 - p.y) * PX), "rear": (210 + (p.x + .92) * PX, 442 + (.95 - p.y) * PX)}[panel]
    if panel in ("front", "rear"): v = min(max(v, 443), 509)
    return u / SIZE, 1 - v / SIZE

def panel_for(n, mid):
    if n.z < -.45 and mid.z < -.55 and n.y < .5: return "front"
    if n.z > .45 and mid.z > 2.6 and n.y < .6: return "rear"
    return ("right" if n.x > 0 else "left") if abs(n.x) > .62 else "top"

class Mesh:
    def __init__(self):
        self.verts, self.faces, self.mats, self.index, self.used = [], [], [], {}, set()

    def vert(self, p):
        key = tuple(round(c, 4) for c in p)
        if key not in self.index:
            self.index[key] = len(self.verts)
            self.verts.append(V(p))
        return self.index[key]

    def face(self, mat, pts, away=None, both=False):
        """Adds a polygon facing away from a point (default: the car's centre line)."""
        ids = []
        for p in pts:
            i = self.vert(p)
            if i not in ids: ids.append(i)
        if len(ids) < 3: return
        ps = [self.verts[i] for i in ids]
        mid = sum(ps, V((0, 0, 0))) / len(ps)
        n = V((0, 0, 0))
        for a, b in zip(ps, ps[1:] + ps[:1]): n += (a - mid).cross(b - mid)
        out = mid - (V(away) if away is not None else V((0, 0.5, mid.z)))
        if n.dot(out) < 0: ids.reverse()
        self.add(ids, mat)
        if both: self.add(ids[::-1], mat)

    def add(self, ids, mat):
        # Blender drops a second face on the same corners, so the back of a two-sided part gets corners of its own,
        # one millimetre out so the two never flicker.
        key = frozenset(ids)
        if key in self.used:
            ps = [self.verts[i] for i in ids]; n = V((0, 0, 0)); fresh = []
            for a, b in zip(ps, ps[1:] + ps[:1]): n += (a - ps[0]).cross(b - ps[0])
            for q in ps: fresh.append(len(self.verts)); self.verts.append(q + n.normalized() * .001)
            ids = fresh
        self.used.add(key); self.faces.append(ids); self.mats.append(mat)

    def sym(self, mat, pts, away=None, both=False):
        self.face(mat, pts, away, both)
        m = [(-p[0], p[1], p[2]) for p in pts]
        self.face(mat, m, (-away[0], away[1], away[2]) if away is not None else None, both)

    def box(self, mat, lo, hi, mirror=False, taper=1.0):
        """Axis-aligned box. taper shrinks the front (low z) face in height and width."""
        c = [(a + b) / 2 for a, b in zip(lo, hi)]
        def corner(ix, iy, iz):
            p = [hi[0] if ix else lo[0], hi[1] if iy else lo[1], hi[2] if iz else lo[2]]
            if not iz: p[0], p[1] = c[0] + (p[0] - c[0]) * taper, c[1] + (p[1] - c[1]) * taper
            return tuple(p)
        for axis in range(3):
            for s in (0, 1):
                q = []
                for a, b in ((0, 0), (1, 0), (1, 1), (0, 1)):
                    k = [a, b]; k.insert(axis, s); q.append(corner(*k))
                (self.sym if mirror else self.face)(mat, q, c)

    def disc(self, mat, c, r, normal=(0, 0, -1), n=10, mirror=False, squash=1.0):
        nrm = V(normal).normalized(); u = nrm.orthogonal().normalized()
        if abs(nrm.x) < 0.9: u = V((1, 0, 0)); u = (u - nrm * u.dot(nrm)).normalized()
        w = nrm.cross(u)
        pts = [tuple(V(c) + u * r * math.cos(t) + w * r * squash * math.sin(t)) for t in (math.tau * (i + .5) / n for i in range(n))]
        (self.sym if mirror else self.face)(mat, pts, tuple(V(c) - nrm))
        return pts

    def tube(self, mat, a, b, ra, rb, n=8, mirror=False, cap=None):
        """Cone or cylinder from a to b."""
        A, B = V(a), V(b); d = (B - A).normalized(); u = d.orthogonal().normalized(); w = d.cross(u)
        ring = lambda c, r: [tuple(c + u * r * math.cos(t) + w * r * math.sin(t)) for t in (math.tau * i / n for i in range(n))]
        ra_, rb_ = ring(A, ra), ring(B, rb); f = self.sym if mirror else self.face
        for i in range(n):
            j = (i + 1) % n; f(mat, [ra_[i], ra_[j], rb_[j], rb_[i]], tuple((A + B) / 2))
        if cap: f(cap, rb_, tuple(A)); f(cap, ra_, tuple(B))

    def build(self, name, smooth_deg=26):
        me = bpy.data.meshes.new(name)
        # game (x, y, z) -> Blender (x, -z, y); the glTF exporter turns it back
        me.from_pydata([(p.x, -p.z, p.y) for p in self.verts], [], self.faces)
        names = sorted(set(self.mats))
        for m in names:
            mat = bpy.data.materials.get(m) or bpy.data.materials.new(m)
            mat.use_nodes = True
            mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*COLORS[m], 1)
            mat.diffuse_color = (*COLORS[m], 1)
            me.materials.append(mat)
        for f, m in zip(me.polygons, self.mats): f.material_index = names.index(m); f.use_smooth = True
        uv = me.uv_layers.new(name="UVMap")
        for f, m in zip(me.polygons, self.mats):
            if m != "paint": continue
            ps = [self.verts[i] for i in f.vertices]; mid = sum(ps, V((0, 0, 0))) / len(ps)
            n = V((f.normal.x, f.normal.z, -f.normal.y))
            for li, p in zip(f.loop_indices, ps): uv.data[li].uv = livery_uv(panel_for(n, mid), p)
        me.validate(); me.update()
        me.set_sharp_from_angle(angle=math.radians(smooth_deg))
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def body():
    m = Mesh()
    AY = 0.304                      # axle height
    FR, RR, RZ = 0.375, 0.395, 2.18  # arch radii, rear axle

    def arch(z0, r, deg, x): a = math.radians(deg); return (x, AY + r * math.sin(a), z0 - r * math.cos(a))

    # Rows run from the centre line, over the wing, down the side: centre, bonnet edge, crown, shoulder, crease, lower, floor.
    S = [
        [(0, .475, -.90), (.36, .474, -.875), (.62, .468, -.80), (.70, .462, -.755), (.735, .452, -.72), (.725, .425, -.715), (.62, .405, -.78)],
        [(0, .575, -.66), (.36, .573, -.655), (.64, .562, -.62), (.75, .515, -.585), (.795, .452, -.56), (.775, .290, -.54), (.66, .195, -.56)],
        [(0, .648, -.385), (.36, .647, -.385), (.65, .650, -.385), (.765, .600, -.40), arch(0, FR + .05, 12, .825), arch(0, FR, 0, .845), (.70, .160, -.36)],
        [(0, .684, -.24), (.36, .684, -.24), (.655, .698, -.25), (.775, .665, -.28), arch(0, FR + .05, 48, .835), arch(0, FR, 46, .860), None],
        [(0, .735, .00), (.36, .735, .00), (.665, .752, .00), (.785, .738, .00), arch(0, FR + .042, 90, .840), arch(0, FR, 90, .868), None],
        [(0, .778, .21), (.38, .777, .22), (.685, .772, .26), (.792, .742, .27), arch(0, FR + .05, 134, .838), arch(0, FR, 134, .860), None],
        [(0, .795, .36), (.42, .790, .37), (.70, .782, .40), (.795, .745, .41), arch(0, FR + .05, 168, .828), arch(0, FR, 180, .845), (.74, .160, .36)],
        [(0, .800, .62), (.42, .800, .62), (.72, .797, .62), (.788, .760, .62), (.825, .535, .62), (.795, .240, .62), (.73, .155, .62)],
        [(0, .820, 1.10), (.42, .820, 1.10), (.74, .822, 1.10), (.795, .787, 1.10), (.830, .555, 1.10), (.800, .240, 1.10), (.73, .155, 1.10)],
        [(0, .848, 1.62), (.42, .848, 1.62), (.75, .850, 1.62), (.800, .815, 1.62), (.835, .578, 1.62), (.805, .240, 1.62), (.73, .155, 1.62)],
        [(0, .855, 1.80), (.44, .855, 1.80), (.75, .858, 1.80), (.803, .822, 1.80), arch(RZ, RR + .07, 14, .848), arch(RZ, RR, 0, .872), (.74, .155, 1.80)],
        [(0, .865, 1.92), (.44, .865, 1.92), (.75, .862, 1.92), (.806, .826, 1.90), arch(RZ, RR + .07, 48, .862), arch(RZ, RR, 46, .892), None],
        [(0, .880, 2.18), (.46, .878, 2.18), (.75, .864, 2.18), (.808, .826, 2.18), arch(RZ, RR + .07, 90, .868), arch(RZ, RR, 90, .900), None],
        [(0, .858, 2.44), (.50, .855, 2.44), (.745, .850, 2.44), (.805, .808, 2.46), arch(RZ, RR + .07, 134, .858), arch(RZ, RR, 134, .888), None],
        [(0, .838, 2.58), (.50, .836, 2.58), (.74, .834, 2.58), (.795, .792, 2.60), arch(RZ, RR + .07, 168, .838), arch(RZ, RR, 180, .866), (.74, .215, 2.57)],
        [(0, .792, 2.80), (.50, .792, 2.80), (.725, .790, 2.79), (.765, .745, 2.78), (.782, .620, 2.77), (.735, .400, 2.74), (.62, .330, 2.72)],
    ]
    # Rounder arches: add a station halfway between each pair around the wheels.
    def between(a, b, z0, R, lip):
        ang = lambda p: math.atan2(p[1] - AY, z0 - p[2])
        out = [tuple((u + v) / 2 for u, v in zip(a[k], b[k])) for k in range(4)]
        out[2] = (out[2][0], out[2][1] + .004, out[2][2])
        for k, rad in ((4, R + lip), (5, R)):
            t = math.degrees((ang(a[k]) + ang(b[k])) / 2); out.append(arch(z0, rad, t, (a[k][0] + b[k][0]) / 2))
        return out + [None]
    F2, R2 = S[2:7], S[10:15]
    S0F = {0: (F2[0][6], F2[-1][6]), RZ: (R2[0][6], R2[-1][6])}
    dense = lambda rows, z0, R, lip: sum([[a, between(a, b, z0, R, lip)] for a, b in zip(rows, rows[1:])], []) + [rows[-1]]
    F2, R2 = dense(F2, 0, FR, .046), dense(R2, RZ, RR, .07)
    S = S[:2] + F2 + S[7:10] + R2 + S[15:]

    for a, b in zip(S, S[1:]):
        for r in range(6):
            q = [a[r], a[r + 1], b[r + 1], b[r]]
            if None in q: continue
            m.sym("paint", q)
        # Floor
        fa, fb = a[6] or (.44, .17, a[5][2]), b[6] or (.44, .17, b[5][2])
        if a is S[0]:  # painted chin on both sides of the grille
            m.sym("paint", [(.36, fa[1], fa[2] - .05), fa, fb, (.36, fb[1], fb[2])], (0, .5, .5))
        else:
            m.sym("well", [(0, fa[1], fa[2]), fa, fb, (0, fb[1], fb[2])], (0, .6, fa[2]))

    # Dark wheel wells behind the arches
    for z0, rows in ((0, F2), (RZ, R2)):
        edge = [s[5] for s in rows]
        for a, b in zip(edge, edge[1:]):
            m.sym("well", [a, b, (.42, b[1], b[2]), (.42, a[1], a[2])], (.6, 2 * a[1], 2 * a[2] - z0))
        for end, floor in ((edge[0], S0F[z0][0]), (edge[-1], S0F[z0][1])):  # close the well at both ends
            m.sym("well", [end, (.42, end[1], end[2]), (.42, .150, end[2]), floor], (.6, .3, z0), both=True)
        m.sym("well", [(.42, .17, edge[0][2])] + [(.42, e[1], e[2]) for e in edge] + [(.42, .17, edge[-1][2])], (.2, .5, z0))

    # --- Cabin ---
    base = [(0, .800, .20), (.36, .797, .275), (.60, .795, .46), (.715, .800, .66)]
    top = [(0, 1.088, .83), (.25, 1.085, .845), (.43, 1.070, .895), (.515, 1.045, .985)]
    for i in range(3): m.sym("glass", [base[i], base[i + 1], top[i + 1], top[i]])
    for i in range(3):  # black seal under the screen
        a, b = base[i], base[i + 1]
        m.sym("black", [a, b, (b[0], b[1] - .008, b[2] - .035), (a[0], a[1] - .008, a[2] - .035)], (0, 0, a[2]))
    # Side window, framed by pillar and door top
    B0, U0, U1, U2, B1 = (.742, .822, .80), (.545, 1.040, 1.075), (.560, 1.033, 1.44), (.640, .945, 1.530), (.752, .862, 1.44)
    m.sym("glass", [B0, U0, U1, U2, B1])
    m.sym("paint", [base[3], top[3], U0, B0])                       # A pillar
    m.sym("paint", [base[3], B0, (.788, .770, .80), (.765, .780, .62)])
    m.sym("paint", [B0, B1, (.798, .806, 1.44), (.788, .770, .80)])
    Q0, Q1 = (.555, 1.030, 1.70), (.757, .862, 1.74)
    m.sym("paint", [U1, Q0, Q1, U2]); m.sym("paint", [U2, Q1, B1])  # B pillar
    m.sym("paint", [B1, Q1, (.803, .815, 1.74), (.798, .806, 1.44)])
    # Roof
    r1 = [(0, 1.106, 1.06), (.27, 1.102, 1.06), (.45, 1.084, 1.065), U0]
    r2 = [(0, 1.108, 1.44), (.27, 1.104, 1.44), (.46, 1.084, 1.44), U1]
    r3 = [(0, 1.098, 1.70), (.27, 1.094, 1.70), (.46, 1.074, 1.70), Q0]
    for A, B in ((top, r1), (r1, r2), (r2, r3)):
        for i in range(3): m.sym("paint", [A[i], A[i + 1], B[i + 1], B[i]])
    # Flying buttresses running down to the tail
    D = (.640, .845, 2.50)
    m.sym("paint", [Q0, Q1, (.752, .852, 2.44), D])
    m.sym("paint", [Q0, D, (.500, .852, 2.46), (.470, 1.068, 1.72)], (.55, .2, 2.0))
    m.sym("well", [(.592, .985, 1.795), (.703, .885, 1.80), (.655, .878, 2.10)], (.3, .6, 1.9))   # side vent, sunk look
    # Rear window opening with slats
    m.sym("well", [(0, 1.060, 1.72), (.470, 1.040, 1.72), (.500, .850, 2.40), (0, .866, 2.40)])
    # Five painted steps from the roof down to the deck. Tops and risers both carry the stripes.
    N, z0, z1, y0, y1 = 5, 1.70, 2.42, 1.098, .884
    for k in range(N):
        za, zb = (z0 + (z1 - z0) * i / N for i in (k, k + 1)); ya, yb = (y0 + (y1 - y0) * i / N for i in (k, k + 1))
        wa, wb = .474 + .036 * k / N, .474 + .036 * (k + 1) / N; lift = .026  # the back edge of each step stands proud of the next
        a, b, c, d = (0, ya, za), (wa, ya - .020, za), (wb, yb - .020 + lift, zb), (0, yb + lift, zb)
        c2, d2 = (wb, yb - .020, zb), (0, yb, zb)
        m.sym("paint", [a, b, c, d], (0, .3, za)); m.sym("paint", [d, c, c2, d2], (0, yb, 1.0))
        m.sym("paint", [b, c, c2], (0, yb, za))   # side of the step
    m.sym("paint", [(0, y1, z1), (.510, y1 - .020, z1), (.500, .850, z1 + .03), (0, .862, z1 + .03)], (0, .5, 1.5))

    # --- Spoilers ---
    # Roof hoop
    H = [(.628, .965, 1.73), (.575, 1.120, 1.74), (.520, 1.152, 1.745), (0, 1.168, 1.75)]
    for a, b in zip(H, H[1:]):
        A2, B2 = (a[0], a[1] - .01, a[2] + .13), (b[0], b[1] - .01, b[2] + .13)
        inn = lambda p: (p[0] * .955, p[1] - .02, p[2])
        m.sym("paint", [a, b, B2, A2], (0, .9, 1.8)); m.sym("black", [inn(a), inn(b), inn(B2), inn(A2)], (0, 2.4, 1.8) if a[0] < .57 else (1.5, 1, 1.8))
        m.sym("paint", [a, b, inn(b), inn(a)], (0, 1, 2.5)); m.sym("paint", [A2, B2, inn(B2), inn(A2)], (0, 1, 1.0))
    # Tail spoiler: upswept blade with wrap-around ends
    lip = [(0, .800, 2.71), (.50, .800, 2.71), (.735, .792, 2.68)]
    tip = [(0, .905, 2.905), (.50, .908, 2.90), (.790, .925, 2.875)]
    for i in range(2): m.sym("paint", [lip[i], lip[i + 1], tip[i + 1], tip[i]], both=False, away=(0, .3, 3.0))
    under = [(0, .772, 2.81), (.50, .772, 2.81), (.770, .735, 2.79)]
    for i in range(2): m.sym("paint", [under[i], under[i + 1], tip[i + 1], tip[i]], (0, .9, 2.0))
    fin = [(.812, .660, 2.42), (.800, .605, 2.79), tip[2], lip[2]]
    m.sym("paint", [fin[0], fin[1], fin[2]], both=True); m.sym("paint", [fin[0], fin[2], fin[3]], both=True)
    m.sym("paint", [lip[2], tip[2], under[2]], both=True); m.sym("paint", [(.812, .660, 2.42), lip[2], (.775, .775, 2.60)], both=True)
    m.sym("paint", [(.800, .605, 2.79), tip[2], under[2]], (.7, .8, 2.0))

    # --- Tail ---
    t = S[-1]
    m.sym("paint", [(0, .772, 2.805), (.50, .772, 2.805), (.765, .735, 2.785), (.782, .620, 2.77), (.735, .400, 2.74), (.42, .400, 2.755), (.34, .555, 2.79), (0, .560, 2.795)], (0, .6, 2.0))
    m.sym("well", [(0, .560, 2.795), (.34, .555, 2.79), (.42, .400, 2.755), (.62, .330, 2.72), (0, .330, 2.72)], (0, .5, 2.0))
    m.sym("paint", [(.735, .400, 2.74), (.42, .400, 2.755), (.62, .330, 2.72)], (.6, .6, 2.0))  # lower corner
    m.disc("black", (.625, .640, 2.800), .098, (0, 0, 1), 12, True)
    m.disc("red", (.625, .640, 2.812), .066, (0, 0, 1), 10, True)
    m.disc("amber", (.625, .672, 2.818), .034, (0, 0, 1), 8, True, .6)
    m.box("lamp", (.385, .610, 2.78), (.480, .655, 2.806), True)
    # Two open pipes, one per cylinder bank
    m.tube("metal", (.44, .320, 2.45), (.44, .320, 2.78), .052, .052, 8, True)
    m.tube("black", (.44, .320, 2.78), (.44, .320, 2.88), .052, .036, 8, True, "well")
    m.tube("metal", (-.40, .36, 2.66), (.40, .36, 2.66), .045, .045, 6)

    # --- Nose ---
    n = S[0]; front = (0, .5, 0)
    m.sym("paint", [n[0], n[1], (.36, .405, -.830), (0, .405, -.850)], front)
    m.sym("paint", [n[1], n[2], n[6], (.36, .405, -.830)], front)
    m.sym("paint", [n[2], n[3], n[4], n[5], n[6]], front)
    m.sym("well", [(0, .405, -.850), (.36, .405, -.830), (.36, .215, -.640), (0, .215, -.655)], front)
    m.sym("well", [(0, .215, -.655), (.36, .215, -.640), (.36, .195, -.56), (0, .195, -.56)], (0, .5, -.6))
    m.box("black", (-.37, .195, -.72), (.37, .225, -.56))
    m.disc("lamp", (.53, .350, -.765), .036, (.15, -.25, -1), 8, True)
    m.box("amber", (.765, .445, -.60), (.805, .468, -.52), True)
    for row in range(11):  # bonnet louvres, two banks
        z = -.36 + row * .046; y = .656 + (z + .385) * .238
        m.sym("seam", [(.02, y, z), (.33, y, z), (.33, y + .009, z + .022), (.02, y + .009, z + .022)], (0, 0, z))
    # Pop-up headlights, raised
    hx, hz = .560, -.50
    m.box("black", (hx - .105, .585, hz), (hx + .105, .775, hz + .035), True)
    m.sym("black", [(hx - .105, .775, hz + .035), (hx + .105, .775, hz + .035), (hx + .105, .662, hz + .28), (hx - .105, .662, hz + .28)], (hx, .3, hz))
    for s in (-1, 1): m.sym("black", [(hx + s * .105, .775, hz + .035), (hx + s * .105, .600, hz + .035), (hx + s * .105, .655, hz + .28)], (hx, .65, hz + .1))
    m.disc("lamp", (hx, .682, hz - .006), .082, (0, 0, -1), 12, True)
    # Four-lamp pod
    m.sym("black", [(0, .505, -.80), (.445, .505, -.77), (.445, .700, -.755), (0, .705, -.785)], (0, .6, 0))
    m.sym("black", [(0, .705, -.785), (.445, .700, -.755), (.430, .640, -.46), (0, .642, -.46)], (0, 0, -.6))
    m.sym("black", [(.445, .505, -.77), (.445, .700, -.755), (.430, .640, -.46), (.440, .560, -.62)], (0, .6, -.6))
    for x, z in ((.112, -.797), (.330, -.783)): m.disc("lamp", (x, .605, z), .092, (.03, 0, -1), 12, True)

    # --- Small parts ---
    m.box("black", (.850, .845, .745), (.960, .920, .800), True, .75)       # mirrors
    m.sym("black", [(.765, .80, .78), (.85, .86, .78), (.85, .84, .80), (.765, .78, .80)], both=True)
    m.box("black", (.806, .690, 1.375), (.826, .740, 1.455), True)        # door handles
    m.box("black", (.812, .655, 1.70), (.842, .690, 1.86), True)          # engine cover straps
    m.box("black", (.812, .560, .455), (.842, .650, .490), True)          # bonnet straps
    m.box("paint", (-.105, 1.095, .93), (.105, 1.165, 1.16), False, .75)  # roof air scoop
    m.sym("black", [(.10, .815, .20), (.42, .830, .36), (.42, .842, .37), (.10, .829, .21)], (0, .5, 1), both=True)  # wiper
    # Panel gaps: door and rear cover
    def seam(p, q, w=.007):
        d = (V(q) - V(p)).normalized(); o = V((1, 0, 0)).cross(d) * w / 2; k = V((.003, 0, 0))
        m.sym("seam", [tuple(V(p) + o + k), tuple(V(q) + o + k), tuple(V(q) - o + k), tuple(V(p) - o + k)])
    for path in ([(.791, .752, .47), (.826, .535, .455), (.798, .262, .50)], [(.798, .800, 1.50), (.833, .570, 1.42), (.803, .262, 1.30)],
                 [(.798, .262, .50), (.803, .262, 1.30)], [(.803, .818, 1.70), (.838, .615, 1.80)]):
        for p, q in zip(path, path[1:]): seam(p, q)
    # Mud flaps
    m.sym("flap", [(.60, .33, .42), (.87, .33, .42), (.88, .11, .47), (.61, .11, .47)], both=True)
    m.sym("flap", [(.58, .42, 2.60), (.89, .42, 2.60), (.92, .10, 2.70), (.57, .10, 2.70)], both=True)
    return m


def wheel():
    """Five-spoke Campagnolo star. Radius 1 and width 1; the game scales it to the fitted tyre. Outer face at +x."""
    m = Mesh(); N = 16; R = .61
    ring = lambda x, r, n=N, o=0.0: [(x, r * math.cos(math.tau * (i + o) / n), r * math.sin(math.tau * (i + o) / n)) for i in range(n)]
    prof = [(-.5, R), (-.5, .93), (-.36, 1.0), (.36, 1.0), (.5, .93), (.5, R)]
    rows = [ring(x, r) for x, r in prof]
    for a, b in zip(rows, rows[1:]):
        for i in range(N): j = (i + 1) % N; m.face("tyre", [a[i], a[j], b[j], b[i]], (0, 0, 0) if a[i][0] != b[i][0] else (0, 0, 0))
    lip, bed = ring(.5, R), ring(.44, R - .05); deep = ring(-.10, R - .07); back = ring(-.5, R)
    for a, b in ((lip, bed), (bed, deep)):
        for i in range(N): j = (i + 1) % N; p = [a[i], a[j], b[j], b[i]]; c = [sum(q[k] for q in p) / 4 for k in range(3)]; m.face("rim", p, (c[0] - .2, c[1] * 2, c[2] * 2))
    m.face("well", deep, (-1, 0, 0)); m.face("well", back, (1, 0, 0))
    hub = ring(.26, .20, 10)
    for k in range(5):
        a = math.tau * k / 5
        P = lambda x, r, w: (x, r * math.cos(a) - w * math.sin(a), r * math.sin(a) + w * math.cos(a))
        f = [P(.26, .12, -.12), P(.26, .12, .12), P(.36, .57, .075), P(.36, .57, -.075)]
        g = [(p[0] - .16, p[1], p[2]) for p in f]
        m.face("rim", f, (-1, 0, 0))
        mid = tuple(sum(p[i] for p in f + g) / 8 for i in range(3))
        for i, j in ((1, 2), (3, 0)): m.face("rim", [f[i], f[j], g[j], g[i]], mid)
    m.face("rim", hub, (-1, 0, 0))
    m.face("metal", ring(.30, .085, 8), (-1, 0, 0))
    return m


def find_holes(ob):
    """Looks at the car from all round, above and slightly below, as the game does (faces are invisible from behind).
    Follows each ray past invisible backs to what the player really sees. Returns the spots that show the ground or sky
    through the body, or a panel from deep inside it."""
    from mathutils.bvhtree import BVHTree
    me = ob.data; tree = BVHTree.FromPolygons([v.co for v in me.vertices], [tuple(f.vertices) for f in me.polygons])
    found = {}
    for elevation in (-4, 3, 12, 25, 45, 75):
        for turn in range(0, 360, 10):
            e, t = math.radians(elevation), math.radians(turn)
            back = V((math.cos(e) * math.sin(t), math.cos(e) * math.cos(t), math.sin(e))); centre = V((0, -.96, .6))
            u = V((0, 0, 1)).cross(back).normalized(); w = back.cross(u)
            for i in range(-50, 51):
                for j in range(-22, 23):
                    hit, n, index, _ = tree.ray_cast(centre + back * 8 + u * (i * .042) + w * (j * .042), -back)
                    if hit is None or n.dot(back) > -1e-3 or hit.z < .17: continue  # nothing, a proper face, or under the floor
                    name = lambda k: me.materials[me.polygons[k].material_index].name
                    first, seen = hit, None
                    for _ in range(40):
                        hit, n, k, _ = tree.ray_cast(hit - back * 1e-4, -back)
                        if hit is None: break
                        if n.dot(back) > 0: seen = k; break
                    if seen is not None and ((first - hit).length < .03 or name(seen) == "well"): continue  # two-sided part, or dark inside
                    key = ("THROUGH" if seen is None else "inside " + name(seen), round(abs(first.x), 1), round(first.z, 1), round(-first.y, 1), name(index))
                    found[key] = found.get(key, 0) + 1
    return sorted(found.items(), key=lambda kv: -kv[1])


def export(ob, path):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True, export_apply=True)
    ob.data.calc_loop_triangles(); print("BUILT", ob.name, len(ob.data.loop_triangles), "triangles")


def preview(folder, car, whl):
    sc = bpy.context.scene
    for z, tr, w, r in ((0, 1.43, .225, .304), (2.18, 1.46, .285, .304)):
        for s in (-1, 1):
            o = bpy.data.objects.new("w", whl.data); sc.collection.objects.link(o)
            o.scale = (w, r, r); o.location = (s * tr / 2, -z, r); o.rotation_euler.z = 0 if s > 0 else math.pi
    whl.hide_render = True
    sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading
    sh.light = "STUDIO"; sh.color_type = "MATERIAL"; sh.show_cavity = False; sh.show_shadows = True; sh.show_backface_culling = True
    sc.view_settings.view_transform = "Standard"; sc.display.render_aa = "8"; sc.render.film_transparent = True
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    def shot(name, pos, target, ortho=None, lens=50, size=(960, 640)):
        P, T = V((pos[0], -pos[2], pos[1])), V((target[0], -target[2], target[1]))
        cam.location = P; cam.rotation_euler = (T - P).to_track_quat("-Z", "Y").to_euler()
        cam.data.type = "ORTHO" if ortho else "PERSP"; cam.data.lens = lens
        if ortho: cam.data.ortho_scale = ortho
        sc.render.resolution_x, sc.render.resolution_y = size
        sc.render.filepath = os.path.join(folder, name + ".png"); bpy.ops.render.render(write_still=True)
    shot("ortho_side", (-8, .55, .96), (0, .55, .96), 4.2, size=(1260, 480))
    shot("p16", (-3.6, 1.9, 5.3), (-.05, .52, 1.25), lens=52)
    shot("p18", (-3.6, 1.75, -3.0), (-.05, .52, .85), lens=50)
    shot("p07", (-.5, 1.15, -6.6), (0, .58, .5), lens=88)
    shot("p02", (.55, 1.3, 7.2), (0, .60, 2.0), lens=100)
    shot("p24", (-4.6, 1.75, 3.0), (0, .55, 1.0), lens=45)
    shot("top", (0, 8, .96), (0, 0, .961), 4.2, size=(960, 960))


bpy.ops.wm.read_factory_settings(use_empty=True)
car, whl = body().build("Stratos"), wheel().build("Wheel", 25)
os.makedirs(os.path.join(ROOT, "game", "models"), exist_ok=True)
export(car, os.path.join(ROOT, "game", "models", "stratos.glb"))
export(whl, os.path.join(ROOT, "game", "models", "wheel.glb"))
holes = find_holes(car)
print("HOLES", sum(n for _, n in holes), "rays see the inside of the body")
for (what, x, y, z, m), n in holes[:16]: print(f"  {what}: near x {x} y {y} z {z}, past the back of {m}, {n} rays")
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if args: preview(args[0], car, whl)
