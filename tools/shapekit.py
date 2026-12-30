"""Surfaces shared by the measured car bodies: smooth curves, a car's flank made of rows, and a bumper led round a corner. No Blender code."""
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
clamp = lambda t: min(max(t, 0), 1)

class Flank:
    """The side of a car as sections (x, y) at stations z, all with the same number of points from top to bottom. Points of the same number
    form rows along the car, smooth lengthways; between two rows the surface is straight, so a row can be a crease.
    Its two flat coordinates are z and a height made of the usual distance between the rows."""
    def __init__(self, sections):
        self.z = sorted(sections); self.n = len(sections[self.z[0]]); self.rows = [smooth([(z, sections[z][k]) for z in self.z]) for k in range(self.n)]; self.h = [0.0]
        for k in range(1, self.n): self.h.append(self.h[-1] - sum(math.dist(sections[z][k - 1], sections[z][k]) for z in self.z) / len(self.z))
    def row(self, k, z): x, y = self.rows[k](z); return (x, y, z)
    def place(self, z, h):
        k = next((k for k in range(1, self.n - 1) if h >= self.h[k]), self.n - 1); t = (h - self.h[k - 1]) / (self.h[k] - self.h[k - 1]); return lerp(self.row(k - 1, z), self.row(k, z), t)
    def flat(self, z, y):
        """Flat coordinates of the spot at this place in the side view."""
        q = [r(z)[1] for r in self.rows]; k = next((k for k in range(1, self.n - 1) if y >= q[k]), self.n - 1); return (z, self.h[k - 1] + (self.h[k] - self.h[k - 1]) * (y - q[k - 1]) / (q[k] - q[k - 1]))
    def at(self, z, y): return self.place(*self.flat(z, y))

def away(p, path):
    """Distance of a spot from a line in the side view, and how far along the line its nearest place is (0 to 1)."""
    best = (9, 0); n = len(path) - 1
    for i, (a, b) in enumerate(zip(path, path[1:])):
        dx, dy = b[0] - a[0], b[1] - a[1]; L = dx * dx + dy * dy or 1; t = clamp(((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / L); d = math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dy)
        if d < best[0]: best = (d, (i + t) / n)
    return best
def along(path, t): f = clamp(t) * (len(path) - 1); i = min(int(f), len(path) - 2); return lerp(path[i], path[i + 1], f - i)
def within(p, loop):
    hit = False
    for a, b in zip(loop, loop[1:] + loop[:1]):
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]: hit = not hit
    return hit

class Bumper:
    """path: (x, z) from the middle of the car round the corner; profile: (distance outside it, y) from top to bottom; lean: function(y) -> how
    far the corner is pulled in at this height; low: function(x) -> height of the lower edge; end: function(y) -> z where it stops."""
    def __init__(self, path, profile, end, lean=lambda y: 0, low=None, corner=(.52, .30)):
        s = [0.0]
        for a, b in zip(path, path[1:]): s.append(s[-1] + math.dist(a, b))
        w = [0.0]
        for a, b in zip(profile, profile[1:]): w.append(w[-1] + math.dist(a, b))
        self.S, self.W, self.path, self.w, self.profile = s[-1], w[-1], list(zip(s, path)), w, profile; self.way = smooth(self.path); self.sign = 1 if path[0][1] > 0 else -1; self.lean, self.low, self.corner = lean, low, corner; self.ends = []; self.top = w[max(range(len(w)), key=lambda i: (profile[i][0], -i))]
        for k in range(17):
            v = self.W * k / 16; lo, hi = self.S * .4, self.S
            for _ in range(30):
                c = (lo + hi) / 2; p = self.place(c, v)
                if (p[2] - end(p[1])) * self.sign > 0: lo = c
                else: hi = c
            self.ends.append(((lo + hi) / 2, v))
    def cut(self, v): i = min(max(bisect.bisect_right(self.w, v) - 1, 0), len(self.w) - 2); return lerp(self.profile[i], self.profile[i + 1], (v - self.w[i]) / (self.w[i + 1] - self.w[i]))
    def place(self, u, v):
        u = min(max(u, 0), self.S); o, y = self.cut(v); x, z = self.way(u)
        if v < self.top: o *= 1 - clamp((x - self.corner[0] - .08) / .12)                # at the sides it has no shelf and sits flush under the wing
        if self.low: a, b = self.profile[-1][1], self.profile[0][1]; k = clamp((b - y) / (b - a)); y -= (a - self.low(x)) * k * k
        if u < 1e-6: return (0.0, y, z + self.sign * o)
        a, c = self.way(max(u - .02, 0)), self.way(min(u + .02, self.S)); tx, tz = c[0] - a[0], c[1] - a[1]; l = math.hypot(tx, tz); o -= self.lean(y) * clamp((x - self.corner[0]) / self.corner[1]) ** 1.5
        return (x + abs(tz) / l * o, y, z + self.sign * abs(tx) / l * o)
    def flat(self, x, y):
        """Flat coordinates of the spot at this distance from the middle and this height."""
        u = v = 0.0
        for _ in range(4):
            lo, hi = 0, self.W
            for _ in range(28):
                c = (lo + hi) / 2
                if self.place(u, c)[1] > y: lo = c
                else: hi = c
            v = (lo + hi) / 2; lo, hi = 0, self.S
            for _ in range(28):
                c = (lo + hi) / 2
                if self.place(c, v)[0] < x: lo = c
                else: hi = c
            u = (lo + hi) / 2
        return (u if x > 0 else -.02, v)
