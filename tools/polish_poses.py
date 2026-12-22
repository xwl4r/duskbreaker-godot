"""Softens stiff poses in assets/data/poses.json: bends elbows and knees, brings flung-out arms in, makes left and right differ.
Idempotent: every value is absolute (degrees). Usage: python tools/polish_poses.py [assets/data/poses.json]
Channels: hip x/y/z (m), body, spine, head (x,y,z), arm L/R (x,y,z), elbow, leg L/R (x,y,z), knee, foot, hand."""
import json, math, sys

N = "hx hy hz bx by bz sx sy sz dx dy dz alx aly alz el arx ary arz er llx lly llz kl fl lrx lry lrz kr fr hl hr".split()
I = {n: i for i, n in enumerate(N)}

def mirror(v):
    m = list(v)
    for a, b in (("alx", "arx"), ("aly", "ary"), ("alz", "arz"), ("el", "er"), ("llx", "lrx"), ("lly", "lry"), ("llz", "lrz"), ("kl", "kr"), ("fl", "fr"), ("hl", "hr")):
        m[I[a]], m[I[b]] = v[I[b]], v[I[a]]
    for n in ("hx", "by", "bz", "sy", "sz", "dy", "dz"): m[I[n]] = -v[I[n]]
    return m

def arms(l, el, r, er):  # (x,y,z) each, elbow
    return dict(alx=l[0], aly=l[1], alz=l[2], el=el, arx=r[0], ary=r[1], arz=r[2], er=er)

# pose -> overrides (degrees). Poses listed in PAIRS get their mirror written to the second name.
EDIT = {
    "hitA": dict(arms((-70, 1, 60), -85, (20, 6, 40), -50), dy=14, sy=-8, kl=72, kr=46, bz=11),
    "hitC": dict(arms((-60, 21, 30), -85, (10, 51, 55), -60), dy=-12, kl=76, kr=44),
    "hitF": dict(arms((-95, 0, 45), -70, (20, 0, 55), -55), kl=32, kr=46, dy=18, bz=8),
    "jug": dict(arms((-125, 0, 40), -45, (25, 0, 30), -75), llx=-50, kl=85, lrx=15, kr=30, dy=10, bz=-8),
    "blown": dict(arms((-30, 0, 45), -70, (-110, 0, 30), -55), kl=60, lrx=10, kr=25, bz=-10),
    "down": dict(arms((-20, 18, 40), -55, (-10, 0, 52), -70)),
    "trip": dict(arms((-85, 0, 38), -65, (-30, 0, 58), -45), bz=14),
    "back": dict(arms((-60, 0, 38), -80, (-20, 0, 30), -65), dy=12),
    "faceA": dict(arms((-45, 0, 40), -75, (20, 0, 32), -60)),
    "fall": dict(arms((-45, 0, 58), -75, (-15, 0, 42), -60), kl=58, kr=30, bz=7, dy=8),
    "jump": dict(arms((-25, 0, 35), -80, (15, 0, 50), -60), bz=-5, dy=-8),
    "land": dict(arms((-34, 0, 30), -62, (16, 0, 22), -60)),
    "skid": dict(arms((-30, 0, 36), -70, (24, 0, 28), -62), bz=-6),
    "spinK": dict(arms((-25, 0, 65), -70, (25, 0, 50), -60)),
    "dive": dict(arms((-30, 0, 45), -80, (10, 0, 55), -70)),
    "dashK": dict(arms((-20, 0, 40), -75, (15, 0, 50), -65)),
    "sweepR": dict(arms((-30, 0, 44), -55, (40, 0, 50), -60)),
    "wAxeR": dict(arms((10, 0, 45), -85, (20, 0, 45), -75), kl=28, kr=22),
    "spinSl": dict(alx=-20, alz=50, el=-60),
    "win": dict(kl=16, kr=10, bz=3),
    "winS": dict(kl=14, kr=10, bz=-3),
    "winUp": dict(kl=14, kr=8),
}
PAIRS = {"hitA": "hitB", "hitC": "hitD", "hitF": "hitG", "faceA": "faceB", "spinK": "spinKL", "sweepR": "sweepL", "wAxeR": "wAxeL"}

# blade stances stood nearly straight-legged: give them a working crouch (knees at least 38, thighs forward to keep the feet put)
CROUCH = "slR0 slR1 slU0 slU1 slD0 slD1 slL0 slL1 thr0 thr1 thru wThr wThru lowSl wLowSl stab stabH stabL stabB wStab".split()

path = sys.argv[1] if len(sys.argv) > 1 else "assets/data/poses.json"
d = json.load(open(path))
for k, o in EDIT.items():
    for n, deg in o.items(): d[k][I[n]] = round(math.radians(deg), 4)
for k in CROUCH:
    if k not in d: continue
    for kn, ln in (("kl", "llx"), ("kr", "lrx")):
        extra = max(0, math.radians(38) - d[k][I[kn]])
        d[k][I[kn]] = round(d[k][I[kn]] + extra, 4); d[k][I[ln]] = round(d[k][I[ln]] - extra * .5, 4)
for a, b in PAIRS.items(): d[b] = [round(x, 4) for x in mirror(d[a])]
open(path, "w").write(json.dumps(d, separators=(",", ":")).replace("],", "],\n"))
print(len(d), "poses")
