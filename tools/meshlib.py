"""Small mesh builder and glTF 2.0 writer shared by export_glb.py and gen_arenas.py.

Vertices carry position, normal, linear-space colour, up to 2 bone weights, atlas uv and uv2=(kind, occlusion).
kind: 0 atlas texture, 1 plain vertex colour, 2 emissive, 3 hair highlight. Colour alpha 0 = no ink outline.
"""
import json, math, struct
import numpy as np

TAU = math.pi * 2
V = lambda *a: np.array(a, float)


def hexc(h):
    return np.array([(h >> 16 & 255) / 255, (h >> 8 & 255) / 255, (h & 255) / 255])


def srgb2lin(c):
    c = np.asarray(c, float)
    return np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4)


def trs(x=0, y=0, z=0, rx=0, ry=0, rz=0, s=1):
    """T * Ry * Rx * Rz * S"""
    cx, sx, cy, sy, cz, sz = math.cos(rx), math.sin(rx), math.cos(ry), math.sin(ry), math.cos(rz), math.sin(rz)
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]); Rx = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]])
    Rz = np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]]); m = np.eye(4)
    m[:3, :3] = Ry @ Rx @ Rz * (np.array(s) if np.ndim(s) else s); m[:3, 3] = x, y, z
    return m


def unit(v):
    v = np.asarray(v, float); n = np.linalg.norm(v, axis=-1, keepdims=True)
    return v / np.where(n < 1e-9, 1, n)


class Mesh:
    def __init__(self, detail=1.0):
        self.detail = detail; self.X = None; self.bones = (0, 0, 1.0); self.weight = None; self.kind = 1; self.outline = 1.0
        self.P, self.N, self.C, self.B, self.U, self.K, self.F = [], [], [], [], [], [], []; self.n = 0

    def raw(self, P, N, C, B, U, K, F):
        """P,N (n,3), C (n,4) linear, B (n,3) boneA boneB weightA, U (n,2), K (n,2), F (m,3)"""
        for a, b in zip((self.P, self.N, self.C, self.B, self.U, self.K), (P, N, C, B, U, K)): a.append(np.asarray(b, float))
        self.F.append(np.asarray(F, int) + self.n); self.n += len(P)

    def part(self, P, F, col, flat=False, orient=True):
        P = np.asarray(P, float); F = np.asarray(F, int).reshape(-1, 3)
        if self.X is not None: P = P @ self.X[:3, :3].T + self.X[:3, 3]
        a, b, c = P[F[:, 0]], P[F[:, 1]], P[F[:, 2]]; T = np.cross(b - a, c - a)
        if orient and np.einsum('ij,ij->', T, a - P.mean(0)) < 0: F = F[:, [0, 2, 1]]; T = -T
        src = np.arange(len(P))
        if flat: src = F.ravel(); Q = P[src]; N = np.repeat(unit(T), 3, 0); F = np.arange(len(Q)).reshape(-1, 3)
        else:
            Q = P; N = np.zeros_like(P)
            for k in range(3): np.add.at(N, F[:, k], T)
            N = unit(N)
        C = np.array([hexc(x) if isinstance(x, (int, np.integer)) else np.asarray(x, float) for x in (map(col, Q) if callable(col) else [col] * len(Q))])
        B = np.array([self.weight(p) for p in Q], float) if self.weight else np.tile(self.bones, (len(Q), 1))
        self.raw(Q, N, np.c_[srgb2lin(C), np.full(len(Q), self.outline)], B, np.zeros((len(Q), 2)), np.tile([self.kind, 0], (len(Q), 1)), F)
        return self

    def tube(self, pts, rad, seg, col, flat=False, tw=0.0, ref=None):
        if not flat: seg = max(3, round(seg * self.detail))
        pts = np.asarray(pts, float); n = len(pts); P = []; pu = None
        for i in range(n):
            t = unit(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]); r = V(*ref) if ref else (V(0, 1, 0) if abs(t[2]) > .75 else V(0, 0, 1))
            u = unit(np.cross(r, t)); u = -u if pu is not None and u @ pu < 0 else u; pu = u; w = np.cross(t, u)
            a = np.arange(seg) / seg * TAU + tw; rr = rad[i] if np.ndim(rad[i]) else (rad[i], rad[i])
            P.append(pts[i] + np.outer(np.cos(a) * rr[0], u) + np.outer(np.sin(a) * rr[1], w))
        F = []
        for i in range(n - 1):
            for k in range(seg): a, b = i * seg + k, i * seg + (k + 1) % seg; F += [(a, b, a + seg), (b, b + seg, a + seg)]
        s = n * seg; P = np.concatenate(P + [pts[:1], pts[-1:]])
        for k in range(seg): F += [(s, (k + 1) % seg, k), (s + 1, (n - 1) * seg + k, (n - 1) * seg + (k + 1) % seg)]
        return self.part(P, F, col, flat)

    def ell(self, c, r, col, seg=14, rings=9, flat=False, warp=None):
        q = 1 if flat else self.detail; sg, rg = round(seg * q), round(rings * q); wp = warp or (lambda d: 1.0)
        c = np.asarray(c, float); r = np.asarray(r, float); P = [c + V(0, r[1], 0)]; F = []
        for i in range(1, rg):
            for k in range(sg):
                a, b = i / rg * math.pi, k / sg * TAU; d = V(math.sin(a) * math.cos(b), math.cos(a), math.sin(a) * math.sin(b)); P.append(c + d * r * wp(d))
        P.append(c - V(0, r[1] * wp(V(0, -1, 0)), 0)); L = len(P) - 1
        for k in range(sg):
            k2 = (k + 1) % sg; F += [(0, 1 + k2, 1 + k), (L, 1 + (rg - 2) * sg + k, 1 + (rg - 2) * sg + k2)]
            for i in range(rg - 2): a, b = 1 + i * sg + k, 1 + i * sg + k2; F += [(a, b, a + sg), (b, b + sg, a + sg)]
        return self.part(P, F, col, flat)

    def spike(self, a, b, bend, r, col, seg=6, fl=.6):
        a, b = np.asarray(a, float), np.asarray(b, float); m = (a + b) / 2 + np.asarray(bend, float); P, R = [], []
        for i in range(6):
            t = i / 5; P.append(a * (1 - t) ** 2 + m * 2 * t * (1 - t) + b * t * t)
            k = r * (1 - t ** 1.7) * (.82 + t * (1 - t)) + .0015; R.append((k, k * fl))
        return self.tube(P, R, seg, col)

    def box(self, c, s, col, tp=1.0, bevel=.06):
        """bevelled box: never a raw cube"""
        c, s = np.asarray(c, float), np.asarray(s, float) / 2; b = min(bevel, s.min() * .45); P = []; F = []
        for y, inset in ((-s[1], b), (-s[1] + b, 0), (s[1] - b, 0), (s[1], b)):
            t = tp if y > 0 else 1; hx, hz = s[0] * t - inset, s[2] * t - inset; k = min(b, hx * .5, hz * .5)
            P += [c + V(x, y, z) for x, z in ((-hx + k, -hz), (hx - k, -hz), (hx, -hz + k), (hx, hz - k), (hx - k, hz), (-hx + k, hz), (-hx, hz - k), (-hx, -hz + k))]
        for i in range(3):
            for k in range(8): a, d = i * 8 + k, i * 8 + (k + 1) % 8; F += [(a, d, a + 8), (d, d + 8, a + 8)]
        for k in range(1, 7): F += [(0, k + 1, k), (24, 24 + k, 24 + k + 1)]
        return self.part(P, F, col, True)

    def grid(self, f, nu, nv, col, flat=False, up=None):
        """open surface f(u,v)->point; faces are turned so their mean normal agrees with `up`"""
        P = np.array([f(i / nu, j / nv) for j in range(nv + 1) for i in range(nu + 1)], float); W = nu + 1; F = []
        for j in range(nv):
            for i in range(nu): a = j * W + i; F += [(a, a + 1, a + W), (a + 1, a + W + 1, a + W)]
        F = np.array(F)
        if up is not None and np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]).sum(0) @ np.asarray(up, float) < 0: F = F[:, [0, 2, 1]]
        return self.part(P, F, col, flat, orient=False)

    def at(self, x, y, z, ry, s, fn, rx=0, rz=0):
        o = self.X; m = trs(x, y, z, rx, ry, rz, s); self.X = m if o is None else o @ m; fn(self); self.X = o; return self

    def arrays(self):
        return [np.concatenate(a) for a in (self.P, self.N, self.C, self.B, self.U, self.K)] + [np.concatenate(self.F)]


class Glb:
    def __init__(self):
        self.bin = bytearray(); self.j = dict(asset=dict(version='2.0', generator='duskbreaker tools'), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], accessors=[], bufferViews=[], materials=[])

    def view(self, data, target=None):
        while len(self.bin) % 4: self.bin.append(0)
        v = dict(buffer=0, byteOffset=len(self.bin), byteLength=len(data)); self.bin += data
        if target: v['target'] = target
        self.j['bufferViews'].append(v); return len(self.j['bufferViews']) - 1

    def acc(self, a, ctype, kind, target=None, mm=False, norm=False):
        dt = {5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}[ctype]; a = np.ascontiguousarray(a).astype(dt)
        d = dict(bufferView=self.view(a.tobytes(), target), componentType=ctype, count=len(a), type=kind)
        if norm: d['normalized'] = True
        if mm: f = a.reshape(len(a), -1); d['min'], d['max'] = [float(x) for x in f.min(0)], [float(x) for x in f.max(0)]
        self.j['accessors'].append(d); return len(self.j['accessors']) - 1

    def prim(self, P, N, C, B, U, K, F, mat, skinned=False, targets=None):
        at = dict(POSITION=self.acc(P, 5126, 'VEC3', 34962, True), NORMAL=self.acc(N, 5126, 'VEC3', 34962), COLOR_0=self.acc(C, 5126, 'VEC4', 34962),
                  TEXCOORD_0=self.acc(U, 5126, 'VEC2', 34962), TEXCOORD_1=self.acc(K, 5126, 'VEC2', 34962))
        if skinned:
            w = np.clip(B[:, 2], 0, 1); same = B[:, 0] == B[:, 1]; w = np.where(same, 1, w); b1 = np.where(w >= 1, 0, B[:, 1]); z = np.zeros(len(w))
            at['JOINTS_0'] = self.acc(np.c_[B[:, 0], b1, z, z], 5121, 'VEC4', 34962); at['WEIGHTS_0'] = self.acc(np.c_[w, 1 - w, z, z], 5126, 'VEC4', 34962)
        p = dict(attributes=at, indices=self.acc(F.ravel(), 5125, 'SCALAR', 34963), material=mat)
        if targets: p['targets'] = [dict(POSITION=self.acc(t, 5126, 'VEC3', 34962, True)) for t in targets]
        return p

    def image(self, png):
        self.j.setdefault('images', []).append(dict(bufferView=self.view(png), mimeType='image/png')); self.j.setdefault('textures', []).append(dict(source=len(self.j['images']) - 1))
        return len(self.j['textures']) - 1

    def node(self, parent=None, **k):
        self.j['nodes'].append(k); i = len(self.j['nodes']) - 1
        if parent is None: self.j['scenes'][0]['nodes'].append(i)
        else: self.j['nodes'][parent].setdefault('children', []).append(i)
        return i

    def save(self, path):
        while len(self.bin) % 4: self.bin.append(0)
        self.j['buffers'] = [dict(byteLength=len(self.bin))]; s = json.dumps(self.j, separators=(',', ':')).encode(); s += b' ' * (-len(s) % 4)
        with open(path, 'wb') as f: f.write(struct.pack('<III', 0x46546C67, 2, 28 + len(s) + len(self.bin)) + struct.pack('<II', len(s), 0x4E4F534A) + s + struct.pack('<II', len(self.bin), 0x004E4942) + bytes(self.bin))
