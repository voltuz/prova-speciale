"""Panels cut out of curved surfaces: outlines, windows, lamps and openings become edges of the mesh instead of parts laid on top.
A panel is flattened to two coordinates, divided there into triangles that keep every line, and put back on its surface."""
import math
from mathutils import Vector as V
from mathutils.geometry import delaunay_2d_cdt

def dense(pts, step, closed=False):
    """The same line with no piece longer than step."""
    out = []; ends = pts[1:] + pts[:1] if closed else pts[1:]
    for a, b in zip(pts, ends):
        n = max(1, math.ceil(math.dist(a, b) / step - 1e-6)); out += [tuple(u + (v - u) * k / n for u, v in zip(a, b)) for k in range(n)]
    return out if closed else out + [tuple(pts[-1])]
def rounded(pts, r, n=4):
    """A closed line with its corners rounded. r: one radius, or one for every corner."""
    out = []; N = len(pts)
    for i, p in enumerate(pts):
        R = r[i] if isinstance(r, (list, tuple)) else r; a, b = pts[i - 1], pts[(i + 1) % N]
        if R <= 0: out.append(tuple(p)); continue
        u, v = [((q[0] - p[0]), (q[1] - p[1])) for q in (a, b)]; lu, lv = math.hypot(*u), math.hypot(*v); d = min(R, lu * .48, lv * .48)
        s, e = (p[0] + u[0] / lu * d, p[1] + u[1] / lu * d), (p[0] + v[0] / lv * d, p[1] + v[1] / lv * d)
        out += [tuple((1 - t) ** 2 * s[k] + 2 * t * (1 - t) * p[k] + t * t * e[k] for k in (0, 1)) for t in (j / n for j in range(n + 1))]
    return out
def band(path, w):
    """A line made into a narrow closed strip of this width, in two coordinates."""
    L, R = [], []
    for i, p in enumerate(path):
        a, b = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]; dx, dy = b[0] - a[0], b[1] - a[1]; l = math.hypot(dx, dy) or 1; n = (-dy / l * w / 2, dx / l * w / 2)
        L.append((p[0] + n[0], p[1] + n[1])); R.append((p[0] - n[0], p[1] - n[1]))
    return L + R[::-1]
def inside(p, loop):
    hit = False
    for a, b in zip(loop, loop[1:] + loop[:1]):
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]: hit = not hit
    return hit
def _far(p, segs, d):
    for a, b in segs:
        if min(a[0], b[0]) - d > p[0] or max(a[0], b[0]) + d < p[0] or min(a[1], b[1]) - d > p[1] or max(a[1], b[1]) + d < p[1]: continue
        dx, dy = b[0] - a[0], b[1] - a[1]; L = dx * dx + dy * dy; t = 0 if L == 0 else min(1, max(0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / L))
        if math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dy) < d: return False
    return True

class Region:
    """Part of a panel with its own material. loop: closed line in two coordinates. uv: function(point, side) for textured materials;
    side is 1 on the right of the car, -1 on the left. depth: sunk in by this much, with walls of the material wall.
    back: function(point) -> its place on the back wall, instead of the depth."""
    def __init__(self, mat, loop, uv=None, depth=0.0, wall="well", back=None): self.mat, self.loop, self.uv, self.depth, self.wall, self.back = mat, [tuple(p) for p in loop], uv, depth, wall, back

def panel(m, outline, flat, place, regions=(), lines=(), step=.08, away=None, uv=None, mat="paint", sink=None):
    """outline: closed line of points in space. flat: point -> two coordinates. place: two coordinates -> point. uv(point, side) for "paint".
    Later regions lie over earlier ones. sink: function(point) -> direction inwards for sunken regions. Returns the numbers of the new faces."""
    full = []
    for a, b in zip(outline, outline[1:] + outline[:1]):                     # along the middle of the car the surface needs corners too
        full.append(a)
        if abs(a[0]) < 1e-6 and abs(b[0]) < 1e-6:
            A, B = flat(a), flat(b); n = math.ceil(math.dist(A, B) / step - 1e-6)
            for k in range(1, n): q = place(A[0] + (B[0] - A[0]) * k / n, A[1] + (B[1] - A[1]) * k / n); full.append((0.0, q[1], q[2]))
    outline = full;
    rim = [tuple(flat(p)) for p in outline]; known = {}; verts, edges = [], []; index = {}
    def vert(p, q=None):
        k = (round(p[0], 5), round(p[1], 5))
        if k not in index: index[k] = len(verts); verts.append(V(p))
        if q is not None: known[k] = tuple(q)
        return index[k]
    def loop(pts, spots=None, closed=True):
        ids = [vert(p, spots[i] if spots else None) for i, p in enumerate(pts)]
        for a, b in zip(ids, ids[1:] + (ids[:1] if closed else [])):
            if a != b: edges.append((a, b))
    loop(rim, outline)
    for r in regions: loop(r.loop)
    for l in lines: loop(l, closed=False)
    segs = [(tuple(verts[a]), tuple(verts[b])) for a, b in edges]
    lo, hi = [min(p[k] for p in rim) for k in (0, 1)], [max(p[k] for p in rim) for k in (0, 1)]; nx, ny = [max(1, round((hi[k] - lo[k]) / step)) for k in (0, 1)]
    for i in range(nx + 1):
        for j in range(ny + 1):
            p = (lo[0] + (hi[0] - lo[0]) * (i + (.25 if j % 2 else -.25)) / nx, lo[1] + (hi[1] - lo[1]) * j / ny)
            if inside(p, rim) and _far(p, segs, step * .42): vert(p)
    vs, _, fs, *_ = delaunay_2d_cdt(verts, edges, [], 0, 1e-6)
    segs3 = [(rim[i], rim[(i + 1) % len(rim)], outline[i], outline[(i + 1) % len(rim)]) for i in range(len(rim))]; spot = []
    for v in vs:
        k = (round(v[0], 5), round(v[1], 5))
        if k in known: spot.append(known[k]); continue
        for a, b, A, B in segs3:                                             # a new corner on the rim stays on the straight piece, which the neighbour shares
            dx, dy = b[0] - a[0], b[1] - a[1]; L = dx * dx + dy * dy
            if L == 0: continue
            t = ((v[0] - a[0]) * dx + (v[1] - a[1]) * dy) / L
            if -1e-6 <= t <= 1 + 1e-6 and math.hypot(v[0] - a[0] - t * dx, v[1] - a[1] - t * dy) < 2e-5: spot.append(tuple(A[c] + (B[c] - A[c]) * t for c in range(3))); break
        else: spot.append(tuple(place(v[0], v[1])))
    # The flat triangles all run the same way round, so the panel as a whole decides which side is outside. Asking every triangle
    # would turn overhanging parts inside out.
    tris = []; vote = 0.0
    for f in fs:
        for t in [(f[0], f[i], f[i + 1]) for i in range(1, len(f) - 1)]:
            c = (sum(vs[i][0] for i in t) / 3, sum(vs[i][1] for i in t) / 3)
            if not inside(c, rim): continue
            if (vs[t[1]] - vs[t[0]]).cross(vs[t[2]] - vs[t[0]]) < 0: t = (t[0], t[2], t[1])
            p = [V(spot[i]) for i in t]; n = (p[1] - p[0]).cross(p[2] - p[0]); mid = (p[0] + p[1] + p[2]) / 3; vote += math.copysign(n.length, n.dot(mid - V(away(tuple(mid))))); tris.append((t, c))
    turn = vote < 0; made, walls = [], {}
    for t, c in tris:
        r = next((r for r in reversed(regions) if inside(c, r.loop)), None); pts = [spot[i] for i in t]
        if turn: t, pts = t[::-1], pts[::-1]
        n = (V(pts[1]) - V(pts[0])).cross(V(pts[2]) - V(pts[0]))
        if r and r.depth:
            low = [tuple(r.back(p)) if r.back else tuple(V(p) + V(sink(p)) * r.depth) for p in pts]
            for (i, p, P), (j, q, Q) in zip(zip(t, pts, low), list(zip(t, pts, low))[1:] + [(t[0], pts[0], low[0])]):
                if walls.pop((r.depth, j, i), None) is None: walls[(r.depth, i, j)] = (r, p, q, Q, P, n.cross(V(q) - V(p)))
            pts = low
        mid = (V(pts[0]) + V(pts[1]) + V(pts[2])) / 3; back = tuple(mid - (n.normalized() if n.length > 1e-12 else V((0, 0, 0))) * .1)
        made += both(m, r.mat if r else mat, pts, lambda p, back=back: back, r.uv if r else uv)
    for r, p, q, Q, P, into in walls.values():                               # the walls face into the opening
        if abs(p[0]) < 1e-5 and abs(q[0]) < 1e-5: continue
        c = (V(p) + V(q) + V(P) + V(Q)) / 4; back = tuple(c - into.normalized()); both(m, r.wall, [p, q, Q, P], lambda _, back=back: back, uv)
    return made
def both(m, mat, pts, away, uv=None):
    """A face and its mirror image on the other side of the car."""
    mid = tuple(sum(p[k] for p in pts) / len(pts) for k in range(3)); o = away(mid); out = []
    for s in (1, -1):
        q = [(s * p[0], p[1], p[2]) for p in pts]; n = len(m.faces); m.face(mat, q, (s * o[0], o[1], o[2]), uv=[uv(p, s) for p in q] if uv and mat in TEXTURED else None)
        if len(m.faces) > n: out.append(n)
    return out
TEXTURED = ("paint", "lens", "taillens", "spot")

def weld(m, near=3e-4):
    """Where the corner of one face lies on the edge of another, that edge gets the corner too. Otherwise the game's coarse
    corner grid would open cracks there."""
    count = {}
    for f in m.faces:
        for a, b in zip(f, f[1:] + f[:1]): count[(a, b)] = count.get((a, b), 0) + 1
    cells = {}; size = .05
    for i, p in enumerate(m.verts): cells.setdefault(tuple(math.floor(c / size) for c in p), []).append(i)
    fixed = 0
    for k, f in enumerate(m.faces):
        new = []; marks = m.uvs.get(k)
        for a, b in zip(f, f[1:] + f[:1]):
            new.append(a)
            if (b, a) in count: continue
            A, B = m.verts[a], m.verts[b]; d = B - A; L = d.length
            if L < 1e-6: continue
            box = [range(math.floor((min(A[c], B[c]) - near) / size), math.floor((max(A[c], B[c]) + near) / size) + 1) for c in range(3)]; on = []
            if len(box[0]) * len(box[1]) * len(box[2]) > 4000: continue
            for x in box[0]:
                for y in box[1]:
                    for z in box[2]:
                        for i in cells.get((x, y, z), ()):
                            if i in f: continue
                            t = (m.verts[i] - A).dot(d) / (L * L)
                            if 1e-3 < t < 1 - 1e-3 and (m.verts[i] - A - d * t).length < near: on.append((t, i))
            for t, i in sorted(set(on)):
                new.append(i); fixed += 1
                if marks: marks[i] = tuple(u + (v - u) * t for u, v in zip(marks[a], marks[b]))
        if len(new) != len(f): m.faces[k] = new
    return fixed
