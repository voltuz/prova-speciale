"""Small mesh builder shared by the car scripts. Game coordinates: x right, y up, z backwards, metres."""
import bpy, math, os, sys
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
V = Vector
COLORS = {  # also the material names the game looks up
    "paint": (0.90, 0.90, 0.87), "black": (0.05, 0.05, 0.055), "glass": (0.07, 0.10, 0.13), "lamp": (0.95, 0.93, 0.78),
    "red": (0.75, 0.06, 0.04), "lens": (0.80, 0.84, 0.86), "taillens": (0.75, 0.10, 0.06), "amber": (0.95, 0.45, 0.05), "metal": (0.45, 0.45, 0.47), "mirror": (0.45, 0.45, 0.47), "well": (0.02, 0.02, 0.022),
    "lining": (0.10, 0.10, 0.11), "dash": (0.14, 0.14, 0.15), "pad": (0.07, 0.07, 0.075), "cloth": (0.08, 0.08, 0.09), "belt": (0.80, 0.08, 0.08), "alu": (0.70, 0.71, 0.73),
    "white": (0.92, 0.91, 0.86), "tape": (0.36, 0.40, 0.43), "tube": (0.13, 0.13, 0.14), "floor": (0.06, 0.06, 0.065), "dial": (0.5, 0.5, 0.5), "weave": (0.13, 0.13, 0.14), "switch": (0.03, 0.03, 0.03),
    "spot": (0.80, 0.84, 0.86), "wood": (0.17, 0.08, 0.045), "rim": (0.93, 0.74, 0.10), "tyre": (0.06, 0.058, 0.055), "fan": (0.035, 0.035, 0.04), "gold": (0.72, 0.52, 0.12), "flap": (0.62, 0.62, 0.58), "seam": (0.25, 0.25, 0.25), "suede": (0.055, 0.052, 0.05), "anodised": (0.07, 0.07, 0.08),
}

class Mesh:
    def __init__(self, paint_uv=None):
        self.paint_uv = paint_uv  # function(normal, middle, point) -> uv for faces in the "paint" material
        self.verts, self.faces, self.mats, self.index, self.used, self.uvs = [], [], [], {}, set(), {}

    def vert(self, p):
        key = tuple(round(c, 4) for c in p)
        if key not in self.index:
            self.index[key] = len(self.verts)
            self.verts.append(V(p))
        return self.index[key]

    def face(self, mat, pts, away=None, both=False, uv=None):
        """Adds a polygon facing away from a point (default: the car's centre line)."""
        ids, marks = [], {}
        for q, p in enumerate(pts):
            i = self.vert(p)
            if i not in ids: ids.append(i); marks[i] = uv[q] if uv else None
        if len(ids) < 3: return
        ps = [self.verts[i] for i in ids]
        mid = sum(ps, V((0, 0, 0))) / len(ps)
        n = V((0, 0, 0))
        for a, b in zip(ps, ps[1:] + ps[:1]): n += (a - mid).cross(b - mid)
        out = mid - (V(away) if away is not None else V((0, 0.5, mid.z)))
        if n.dot(out) < 0: ids.reverse()
        self.add(ids, mat)
        if uv: self.uvs[len(self.faces) - 1] = {self.faces[-1][ids.index(i)]: marks[i] for i in ids}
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

    def mudflap(self, top_in, top_out, low_out, low_in, corner=.03, rows=9, bolts=4, plate=.030, free=None):
        """A rubber sheet behind a wheel, on both sides, held by a metal strip with bolts. The game bends it: v runs from 0 at the
        lower edge of the strip to 1 at the lower edge of the sheet, and the rows are close enough together for a curve.
        free: height below which nothing stands behind it, if that is lower than the strip."""
        P = [V(p) for p in (top_in, top_out, low_out, low_in)]; at = lambda s, t: (P[0].lerp(P[3], t)).lerp(P[1].lerp(P[2], t), s); high = (P[0] - P[3]).length; held = plate / high; loose = held if free is None else max(held, (P[0].y - free) / (P[0].y - P[3].y))
        def edge(t):                                                                  # the lower corners are round
            wide = (at(1, t) - at(0, t)).length; left = (1 - t) * high; k = 0 if left >= corner else corner - math.sqrt(max(corner ** 2 - (corner - left) ** 2, 0)); return k / wide
        ts = [0, held, loose] + [loose + (1 - loose) * i / rows for i in range(1, rows)] + [1 - corner * .45 / high, 1 - corner * .12 / high, 1]; ts = sorted(set(round(t, 5) for t in ts))
        for t0, t1 in zip(ts, ts[1:]):
            e0, e1 = edge(t0), edge(t1); q = [tuple(at(e0, t0)), tuple(at(1 - e0, t0)), tuple(at(1 - e1, t1)), tuple(at(e1, t1))]; v0, v1 = (max((t - loose) / (1 - loose), 0) for t in (t0, t1))
            uv = [(e0, 1 - v0), (1 - e0, 1 - v0), (1 - e1, 1 - v1), (e1, 1 - v1)]   # the exporter turns v over
            mid = sum((V(p) for p in q), V((0, 0, 0))) / 4
            for flip in (1, -1):
                r = [(p[0] * flip, p[1], p[2]) for p in q]; c = (mid.x * flip, mid.y, mid.z); self.face("flap", r, (c[0], c[1], c[2] - 1), uv=uv); self.face("flap", r, (c[0], c[1], c[2] + 1), uv=uv)
        strip = [at(.02, 0), at(.98, 0), at(.98, held), at(.02, held)]; n = (P[1] - P[0]).cross(P[3] - P[0]).normalized(); n = n if n.z > 0 else -n
        for o in (1, -1): self.sym("metal", [tuple(p + n * .003 * o) for p in strip], tuple(strip[0] - n * o))
        for i in range(bolts): c = at((i + .5) / bolts, held / 2); self.disc("seam", tuple(c + n * .0045), .0062, tuple(n), 6, True)

    def mouth(self, lip, a, b, r, R, n=12, depth=.08, mirror=False):
        """The open end of a pipe made with tube(lip, a, b, ..., R, n): a rim as thick as R - r, the wall inside, and the dark at the bottom."""
        A, B = V(a), V(b); d = (B - A).normalized(); u = d.orthogonal().normalized(); w = d.cross(u); C = B - d * depth
        ring = lambda c, r: [c + u * r * math.cos(t) + w * r * math.sin(t) for t in (math.tau * i / n for i in range(n))]
        out, edge, deep = ring(B, R), ring(B, r), ring(C, r); f = self.sym if mirror else self.face
        for i in range(n):
            j = (i + 1) % n; f(lip, [tuple(p) for p in (out[i], out[j], edge[j], edge[i])], tuple(B - d))
            mid = (edge[i] + edge[j]) / 2; f("well", [tuple(p) for p in (edge[i], edge[j], deep[j], deep[i])], tuple(mid + (mid - B) * 9))   # seen from inside, so it faces the middle
        f("well", [tuple(p) for p in deep], tuple(C - d))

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
        for q, (f, m) in enumerate(zip(me.polygons, self.mats)):
            if q in self.uvs:
                for li, i in zip(f.loop_indices, f.vertices): uv.data[li].uv = self.uvs[q][i]
            elif m == "paint" and self.paint_uv:
                ps = [self.verts[i] for i in f.vertices]; mid = sum(ps, V((0, 0, 0))) / len(ps)
                n = V((f.normal.x, f.normal.z, -f.normal.y))
                for li, p in zip(f.loop_indices, ps): uv.data[li].uv = self.paint_uv(n, mid, p)
        me.validate(); me.update()
        me.set_sharp_from_angle(angle=math.radians(smooth_deg))
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def export(ob, path):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True, export_apply=True)
    ob.data.calc_loop_triangles(); print("BUILT", ob.name, len(ob.data.loop_triangles), "triangles")
