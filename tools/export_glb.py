"""Exports the seven fighters from the legacy repo (bodies.js + 2_models.js) to res://assets/models/*.glb.

Usage: python -I tools/export_glb.py <legacy repo dir> [output dir]
Also writes assets/data/rigs.json (joint positions per fighter) for the C# combat skeleton.
"""
import base64, io, json, math, os, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from meshlib import Mesh, Glb, trs, hexc, srgb2lin, unit, TAU, V

SRC = sys.argv[1]; ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, 'assets', 'models')
js = open(os.path.join(SRC, '2_models.js'), encoding='utf8').read(); bod = open(os.path.join(SRC, 'bodies.js'), encoding='utf8').read()
BODIES = json.loads(bod.split('window.BODIES=', 1)[1].strip().rstrip(';'))
arr = lambda n: json.loads(re.sub(r'(?<![\d])(-?)\.(\d)', r'\g<1>0.\2', re.search(r'const %s=(\[.*?\]);' % n, js).group(1)))
BIND, PAR = arr('BIND'), arr('PAR')
NAMES = 'Hips Chest Head ArmL ForearmL HandL ArmR ForearmR HandR ThighL ShinL FootL ThighR ShinR FootR Tail1 Tail2 Tail3'.split()
ATH, APH = math.radians(46), math.radians(8); clamp = lambda x, a, b: max(a, min(b, x))


def rig(fid, R):
    B = [list(p) for p in R['J']]
    if fid == 'jamra':
        T = tail_root(R); B[15] = T; B[16] = [T[0], T[1] - .05, T[2] - .09]; B[17] = [T[0], T[1] - .28, T[2] - .13]
    W, rz = [], {3: ATH, 6: -ATH, 9: APH, 12: -APH}
    for i in range(18):
        p = [0, 0, 0] if PAR[i] < 0 else B[PAR[i]]; t = trs(B[i][0] - p[0], B[i][1] - p[1], B[i][2] - p[2], rz=rz.get(i, 0))
        W.append(t if PAR[i] < 0 else W[PAR[i]] @ t)
    return B, W


def tail_root(R):
    h = R['ha']; return [h[0], h[1] + .5 * h[4], h[2] - h[5] * math.sqrt(.75) - .012]


def hmap(b, k):
    r = b[3]; return trs(0, b[1], b[2] + b[5] - r, s=r / .132 * k) @ trs(0, -1.655, 0)


def body(R, m):
    g = lambda k, t, n: np.frombuffer(base64.b64decode(R[k]), t).reshape(-1, n).astype(float)
    P, N, C, B, U, F = g('p', '<i2', 3) / 12000, g('n', 'i1', 3) / 127, g('c', 'u1', 3) / 255, g('b', 'u1', 4), g('u', '<u2', 2) / 65535, g('f', '<u2', 3).astype(int)
    m.raw(P, unit(N), np.c_[srgb2lin(C), 1 - np.minimum(B[:, 3], 1)], np.c_[B[:, :2], B[:, 2] / 255], U, np.zeros((len(P), 2)), F)


def shorts(fid, R, P, C, F):
    """Dark combat shorts painted on the legs of the fighters who kick in a skirt."""
    col = dict(layl=(.035, .02, .06), reem=(.02, .07, .06), jamra=(.25, .12, .12)).get(fid)
    if not col: return
    n = R['nv']; f = F[(F < n).all(1)]; _, w = np.unique(np.round(P[:n], 4), axis=0, return_inverse=True); w = w.ravel(); e = w[np.r_[f[:, :2], f[:, 1:]]]
    k, l = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (w.max() + 1,) * 2), directed=False); l = l[w]; skin = l == np.bincount(l[P[:n, 1] < .6]).argmax()
    y = P[:n, 1]; on = skin & (y > .785) & (y < 1.06) & (abs(P[:n, 0]) < .19); C[:n][on, :3] = C[:n][on, :3] * col


def accessories(fid, R, W, m):
    def on(i, dx=0, dy=0, dz=0, s=1):
        m.X = W[i] @ trs(dx, dy, dz, s=s) @ trs(*[-x for x in BIND[i]]); m.weight = None; m.bones = (i, 0, 1)
    sides = (1, -1)
    HR = hmap(R['hs'], 1) if 'hs' in R else None
    if fid == 'haitham':  # shoulder falcon
        m.X = None; m.bones = (1, 0, 1)
        def falcon(m):
            m.tube([[0, -.02, .02], [0, .05, .03], [0, .14, .01], [0, .2, 0], [0, .235, 0]], [.035, .072, .068, .045, .02], 11, lambda p: 0xf3e6cf if p[2] > -.005 else 0x8a5a34)
            m.ell([0, .245, .015], [.046, .044, .05], 0x6b4227, seg=11, rings=8); m.spike([0, .245, .055], [0, .222, .088], [0, .012, .01], .015, 0xffc23a, 6, 1)
            for s in sides:
                m.ell([s * .034, .255, .045], [.011, .012, .01], 0x160c08, seg=6, rings=4)
                for k in range(4): m.spike([s * (.058 + k * .004), .18 - k * .022, .01 - k * .012], [s * (.045 - k * .004), -.08 - k * .03, -.06 - k * .016], [s * .045, 0, -.02], .03, 0x5c3820 if k % 2 else 0x7a4c2b, 6, .35)
                m.tube([[s * .025, -.02, .02], [s * .025, -.07, .03]], [.011, .009], 6, 0xffc23a)
                for k in (-1, 0, 1): m.spike([s * .025, -.068, .03], [s * .025 + k * .016, -.082, .062], [0, .008, 0], .006, 0x2b1a10, 5, 1)
            for k in range(5): m.spike([0, .02, -.04], [(k - 2) * .02, -.15, -.1], [0, 0, -.02], .022, 0x6b4227 if k % 2 else 0x8a5a34, 5, .35)
        m.at(R['sx'] + .03, 1.468, -.03, .25, .6, falcon)
    if fid == 'raad':  # prayer beads
        m.X = None; m.weight = lambda p: (1, 0, clamp((p[1] - .96) / .18, 0, 1))
        for i in range(17):
            a = (i - 8) * .39; f = math.cos(a); m.ell([math.sin(a) * .122, 1.432 - max(0, f) * .085, .035 + f * .092 if f > 0 else -.01 + f * .075], [.0225] * 3, 0xd8a640 if i % 4 else 0x8c1f4c, seg=9, rings=7)
        m.weight = None; on(8, .018, -.02, 0); bx = -.185
        m.tube([[bx, .82, -.86], [bx, .82, -.3], [bx, .82, .3], [bx, .82, .94]], [.017, .018, .018, .017], 9, 0x5b2434)
        for z in (-.86, -.74, .8, .94): m.tube([[bx, .82, z - .035], [bx, .82, z - .03], [bx, .82, z + .03], [bx, .82, z + .035]], [.02, .03, .03, .02], 10, 0xe0b04a)
        m.kind = 2
        for z in (.99, -.92): m.ell([bx, .82, z], [.032, .032, .05], 0xff8fc0, seg=10, rings=8)
        m.kind = 1
    if fid == 'ghaith':  # ice gauntlets and beard
        for s in sides:
            x = s * .185; on(4 if s > 0 else 7)
            m.tube([[x, 1.1, 0], [x, 1.04, 0], [x, .95, 0], [x, .87, 0]], [.066, .092, .098, .07], 8, 0x7fd6f5, flat=True)
            for i in range(4): m.spike([x + s * .06, 1.08 - i * .055, -.03 + i * .015], [x + s * (.19 - i * .014), 1.17 - i * .065, -.06], [0, 0, 0], .034, 0xc9f3ff, 5, 1)
            on(5 if s > 0 else 8); m.ell([x, .815, .004], [.074, .078, .08], 0x9be4fb, seg=8, rings=6, flat=True)
        m.X = HR; m.bones = (2, 0, 1); m.kind = 3
        for i in range(9): a = (i - 4) * .34; d = abs(i - 4); m.spike([math.sin(a) * .1, 1.535 + d * .016, math.cos(a) * .1], [math.sin(a) * .1, 1.44 + d * .026, math.cos(a) * .135], [0, 0, .02], .034, 0xe2e9ee if i % 2 else 0xc9d6df, 7, .7)
        m.kind = 1
    if fid == 'jamra':  # ponytail on the tail bones
        c, c2 = 0xd32a22, 0xee4a2c; m.kind = 3; T = tail_root(R); m.X = None; A = lambda x, y, z: [T[0] + x, T[1] + y, T[2] + z]
        def wf(p):
            s = max(0, T[2] - p[2]) + max(0, T[1] - p[1]); return (16, 15, clamp((s - .06) / .08, 0, 1)) if s < .18 else (17, 16, clamp((s - .28) / .12, 0, 1))
        m.weight = wf
        for ox, oy, k, cc in ((0, 0, 1, c), (.045, .04, .72, c2), (-.05, .07, .7, c), (.02, -.05, .6, c2), (-.03, -.08, .55, c2)):
            m.tube([A(0, -.02, .09), A(0, 0, 0), A(ox * .5, .015 + oy * .3, -.045), A(ox, -.035 + oy, -.085), A(ox * 1.1, -.15 + oy, -.115), A(ox * .9, -.31 + oy, -.125), A(ox * .5, -.47 + oy, -.115), A(0, -.6 + oy, -.095)], [r * k for r in (.05, .032, .046, .064, .068, .058, .036, .003)], 9, cc)
        m.ell(A(0, 0, -.004), [.042, .042, .026], 0xffb02e, seg=12, rings=8); m.weight = None; m.kind = 1
    if fid == 'layl':  # hood and curved blade
        hd = 0x3b2260; m.bones = (2, 0, 1); m.X = hmap(R['hs'], 1.12)
        m.ell([0, 1.66, -.03], [.178, .178, .185], hd, seg=24, rings=18, warp=lambda q: .62 if q[2] > .45 and q[1] < .62 and abs(q[0]) < .78 else (.8 if q[1] < -.6 else 1))
        m.spike([0, 1.74, -.13], [0, 1.6, -.27], [0, .05, -.02], .1, hd, 9, .9)
        for s in sides: m.tube([[0, 1.828, .07], [s * .08, 1.8, .095], [s * .135, 1.73, .1], [s * .148, 1.63, .095], [s * .125, 1.54, .09], [s * .06, 1.48, .08]], [.02, .024, .024, .024, .024, .02], 8, 0x7a5bb0)
        m.X = HR; m.tube([[0, 1.483, .03], [0, 1.5, .024], [0, 1.54, .016], [0, 1.578, .012]], [(r, r * 1.05) for r in (.05, .076, .108, .124)], 18, 0x241a30)
        on(8, .018, -.02, 0); blade(m, 0xeef0fb, 0xe8c46a, 0x1b1524)
    if fid == 'reem':  # twin ring blades
        for s in sides:
            on(5 if s > 0 else 8, -s * .018, -.02, 0); cx = s * .185; P = [[cx, .82 + math.sin(i / 28 * TAU) * .17, .17 - math.cos(i / 28 * TAU) * .17] for i in range(29)]
            m.tube(P, [(.007, .022)] * 29, 6, 0xdfe9ea, ref=[1, 0, 0])
            for i in range(4): a = i / 4 * TAU + .8; m.spike([cx, .82 + math.sin(a) * .17, .17 - math.cos(a) * .17], [cx, .82 + math.sin(a + .35) * .25, .17 - math.cos(a + .35) * .25], [0, 0, 0], .026, 0x9fe8cf, 5, .35)
            m.kind = 2; m.tube([[p[0], .82 + (p[1] - .82) * .9, .17 + (p[2] - .17) * .9] for p in P], [(.003, .004)] * 29, 5, 0x4dffb0, ref=[1, 0, 0]); m.kind = 1
    if fid == 'eclipse':  # crown of horns, floating corona crest, mantle spikes, claws, dark crescent blade
        dk, dk2, vi = 0x1a1026, 0x2c1a44, 0xa566ff; b = BODIES['ghaith']['hs']  # same base head as haitham, which carries no head box
        m.bones = (2, 0, 1); m.X = hmap(b, 1.05)
        for s in sides:
            m.tube([[s * .1, 1.74, .03], [s * .17, 1.83, .0], [s * .2, 1.95, -.05], [s * .14, 2.08, -.06]], [.03, .026, .018, .002], 9, dk2)
            m.tube([[s * .07, 1.78, .07], [s * .1, 1.87, .07], [s * .1, 1.96, .04]], [.02, .014, .001], 8, dk)
            m.spike([s * .12, 1.7, -.1], [s * .3, 1.84, -.26], [0, .05, 0], .03, dk2, 7, .6)
        m.tube([[math.sin(a) * .142, 1.745 + .012 * math.cos(a * 3), -.012 + math.cos(a) * .145] for a in np.linspace(0, TAU, 33)], [(.012, .018)] * 33, 6, dk)
        m.kind = 2; m.ell([0, 1.755, .14], [.02, .032, .012], vi, seg=10, rings=8)
        halo = [[math.cos(a) * .27, 1.8 + math.sin(a) * .27, -.2] for a in np.linspace(-.55, math.pi + .55, 41)]
        m.tube(halo, [(.004 + .016 * math.sin(i / 40 * math.pi), .006) for i in range(41)], 6, vi, ref=[0, 0, 1])
        for i in range(7): a = math.pi * (i + .5) / 7; m.spike([math.cos(a) * .29, 1.8 + math.sin(a) * .29, -.2], [math.cos(a) * (.37 + .05 * (i % 2)), 1.8 + math.sin(a) * (.37 + .05 * (i % 2)), -.2], [0, 0, 0], .012, vi, 5, .5)
        m.kind = 1; m.X = None; m.bones = (1, 0, 1)
        for s in sides:
            sx = s * R['sx']
            for k in range(3): m.spike([sx * (1.0 + k * .12), 1.45 - k * .03, -.03 - k * .02], [sx * 1.3 + s * (.14 + k * .05), 1.62 - k * .09, -.14 - k * .05], [0, .04, 0], .05, dk if k % 2 else dk2, 8, .5)
            m.ell([sx * 1.08, 1.43, 0], [.082, .055, .085], dk2, seg=12, rings=8); m.kind = 2
            m.tube([[sx * 1.08 + s * .06, 1.45, .05], [sx * 1.08 + s * .078, 1.425, 0], [sx * 1.08 + s * .06, 1.45, -.05]], [.005, .008, .005], 6, vi); m.kind = 1
        for s in sides:
            x = s * .185; on(4 if s > 0 else 7); m.tube([[x, 1.1, 0], [x, 1.03, 0], [x, .9, 0]], [.052, .064, .056], 10, dk); m.kind = 2
            for y in (1.06, .99, .93): m.tube([[x + math.cos(a) * .064, y, math.sin(a) * .064] for a in np.linspace(0, TAU, 17)], [.004] * 17, 5, vi)
            m.kind = 1
        on(8, .018, -.02, 0); blade(m, 0x2a1838, vi, 0x120a1c, 1.12, True)
        m.X = None


def blade(m, steel, gold, grip, k=1.0, glow=False):
    bx = -.185; m.tube([[bx, .82, -.12], [bx, .82, .1]], [.015, .015], 8, grip); m.ell([bx, .82, .11], [.04, .04, .014], gold, seg=12, rings=6); P, F = [], []; n = 16
    for i in range(n + 1):
        t = i / n; z = .12 + t * .82 * k; y = .82 + t * t * .2 * k; w = .042 * (1 - t ** 4) + .001
        P += [[bx, y + w, z], [bx + .008 * (1 - t), y, z], [bx, y - w * .8, z], [bx - .008 * (1 - t), y, z]]
    for i in range(n):
        for q in range(4): a, b = i * 4 + q, i * 4 + (q + 1) % 4; F += [(a, b, a + 4), (b, b + 4, a + 4)]
    m.part(P, F, steel, True)
    if glow: m.kind = 2; m.tube([[bx, .82 + (i / n) ** 2 * .2 * k - .036 * (1 - (i / n) ** 4), .12 + i / n * .82 * k] for i in range(n + 1)], [(.004, .006)] * (n + 1), 5, 0xa566ff, ref=[1, 0, 0]); m.kind = 1


def recolor_eclipse(im):
    """shadow palette: cold violet-black cloth, ashen skin, pale violet hair highlights. Only luminance survives from the base atlas."""
    a = np.asarray(im, float) / 255; rgb = a[..., :3]; l = (rgb @ [.299, .587, .114])[..., None]; mx, mn = rgb.max(-1, keepdims=True), rgb.min(-1, keepdims=True)
    skin = np.clip((rgb[..., :1] - rgb[..., 2:3]) * 3.2 - .12, 0, 1) * np.clip((l - .45) * 4, 0, 1); eyes = np.clip((mx - mn) * 2 - .9, 0, 1) * (1 - skin)
    dark = V(.05, .03, .1) * (1 - l) + V(.42, .3, .66) * l ** 1.5; ash = V(.34, .28, .44) * (1 - l) + V(.86, .8, .95) * l
    out = dark * (1 - skin) + ash * skin; out = out * (1 - eyes) + V(.72, .36, 1.0) * (.5 + .7 * l) * eyes
    return Image.fromarray((np.clip(np.concatenate([out, a[..., 3:]], -1), 0, 1) * 255).astype('u1'), 'RGBA')


def export(fid):
    base = 'haitham' if fid == 'eclipse' else fid; R = BODIES[base]; B, W = rig(base, R); m = Mesh(1.5); body(R, m); accessories(fid, R, W, m)
    P, N, C, Bn, U, K, F = m.arrays(); shorts(fid, R, P, C, F)

    im = Image.open(io.BytesIO(base64.b64decode(R['atl'].split(',', 1)[1]))).convert('RGBA'); im = recolor_eclipse(im) if fid == 'eclipse' else im
    bio = io.BytesIO(); im.save(bio, 'PNG', optimize=True)
    g = Glb(); tex = g.image(bio.getvalue())
    g.j['materials'].append(dict(name='Fighter', pbrMetallicRoughness=dict(baseColorTexture=dict(index=tex), metallicFactor=0, roughnessFactor=1), alphaMode='MASK', alphaCutoff=.5, doubleSided=True))
    g.j['extensionsUsed'] = []; del g.j['extensionsUsed']
    root = g.node(name=fid.capitalize()); base_n = len(g.j['nodes'])
    for i in range(18):
        l = W[i] if PAR[i] < 0 else np.linalg.inv(W[PAR[i]]) @ W[i]; ang = {3: ATH, 6: -ATH, 9: APH, 12: -APH}.get(i, 0)
        g.node(root if PAR[i] < 0 else base_n + PAR[i], name=NAMES[i], translation=[float(x) for x in l[:3, 3]], rotation=[0, 0, math.sin(ang / 2), math.cos(ang / 2)])
    ibm = np.array([np.linalg.inv(w).T for w in W]); skin = g.acc(ibm.reshape(-1, 16), 5126, 'MAT4'); g.j['skins'] = [dict(inverseBindMatrices=skin, joints=list(range(base_n, base_n + 18)), skeleton=base_n)]
    # the face keeps its 3 expression morphs as a separate mesh
    lo, mn = R['ml'], R['mn']; isf = ((F >= lo) & (F < lo + mn)).all(1); MD = np.frombuffer(base64.b64decode(R['md']), '<i2').reshape(3, mn, 3) / 12000
    def sub(mask, targets=None):
        f = F[mask]; u = np.unique(f); rm = np.full(len(P), -1); rm[u] = np.arange(len(u)); t = None
        if targets is not None: t = [np.array(d)[u - lo] for d in targets]
        return g.prim(P[u], N[u], C[u], Bn[u], U[u], K[u], rm[f], 0, True, t)
    g.j['meshes'] = [dict(name='Body', primitives=[sub(~isf)]), dict(name='Face', primitives=[sub(isf, MD)], weights=[0, 0, 0], extras=dict(targetNames=['hurt', 'shout', 'blink']))]
    for i, nm in enumerate(('Body', 'Face')): g.node(root, name=nm, mesh=i, skin=0)
    p = os.path.join(OUT, fid + '.glb'); g.save(p); print(f'{fid}: verts {len(P)} tris {len(F)} height {P[:R["nv"],1].max():.2f} size {os.path.getsize(p)//1024} KB', flush=True)
    return [[round(float(x), 4) for x in b] for b in B]


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True); rigs = {f: export(f) for f in ('haitham', 'jamra', 'ghaith', 'layl', 'raad', 'reem', 'eclipse')}
    json.dump(dict(parents=PAR, names=NAMES, joints=rigs), open(os.path.join(ROOT, 'assets', 'data', 'rigs.json'), 'w'), separators=(',', ':'))
