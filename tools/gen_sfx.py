"""Synthesises every sound effect from scratch into audio/sfx/*.wav (44.1 kHz mono 16 bit).

Usage: python tools/gen_sfx.py
Each category has several variations: other seeds, pitches, body weights and textures, so no two hits in a string sound the same.
"""
import os, sys, zlib
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt, fftconvolve

SR = 44100; OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'audio', 'sfx')
R = np.random.default_rng(1)
t_ = lambda d: np.arange(int(d * SR)) / SR
noise = lambda d: R.standard_normal(int(d * SR))
u = lambda a, b: float(R.uniform(a, b))


def filt(x, lo=None, hi=None, order=2):
    if lo and hi: return sosfilt(butter(order, [lo, min(hi, 20000)], 'band', fs=SR, output='sos'), x)
    return sosfilt(butter(order, lo or min(hi, 20000), 'high' if lo else 'low', fs=SR, output='sos'), x)


def env(d, a=.001, k=8, hold=0): t = t_(d); return np.minimum(1, t / a) * np.exp(-k * np.maximum(0, t - hold) / d)
def sweep(d, f0, f1, k=5): t = t_(d); f = f1 + (f0 - f1) * np.exp(-k * t / d); return np.sin(2 * np.pi * np.cumsum(f) / SR)
def mix(*parts):
    """parts: (signal, gain, start seconds)"""
    n = max(int(s * SR) + len(x) for x, g, s in parts); o = np.zeros(n)
    for x, g, s in parts: i = int(s * SR); o[i:i + len(x)] += x * g
    return o
def sat(x, g=2): return np.tanh(x * g) / np.tanh(g)
def room(x, d=.25, g=.18, lo=300, hi=6000): ir = filt(noise(d), lo, hi) * np.exp(-7 * t_(d) / d); ir /= np.sqrt((ir ** 2).sum()) + 1e-9; y = fftconvolve(x, ir) * g; y[:len(x)] += x; return y
def wander(d, rate, lo, hi): n = max(2, int(d * rate)); return np.interp(t_(d), np.linspace(0, d, n), R.uniform(lo, hi, n))
def whoosh(d, f0, f1, width=.6, peak=.4):
    """noise through a moving band: several fixed bands cross-faded along the sweep"""
    t = t_(d) / d; c = np.geomspace(f0, f1, 9); x = noise(d); o = np.zeros(len(x))
    for i, f in enumerate(c): o += filt(x, f * (1 - width * .5), f * (1 + width)) * np.exp(-((t - i / 8) / .12) ** 2)
    return o * np.where(t < peak, (t / peak) ** 2, np.exp(-5 * (t - peak)))
def metal(d, base, n=7, k=6, bright=1.0): t = t_(d); return sum(np.sin(2 * np.pi * base * r * u(.985, 1.015) * t + u(0, 6)) * np.exp(-k * (1 + i * .5) * t / d) * bright ** i for i, r in enumerate([1, 1.51, 2.27, 2.94, 3.83, 5.1, 6.7][:n])) / n
def crackle(d, rate, lo=1500, hi=9000): x = (R.random(int(d * SR)) < rate / SR) * R.standard_normal(int(d * SR)) * 6; return filt(x, lo, hi)


# ---- layers of a body hit: transient, thump, flesh, cloth
def thump(w, f, d): return sweep(d, f * u(2.4, 3.4), f, 9) * env(d, .0015, 6) * w
def smack(d, c, w=1.2): return sat(filt(noise(d), c * .55, c * w * 1.6) * env(d, .0008, 11), 2.5)
def click(): return filt(noise(.012), 2500, 12000) * env(.012, .0003, 5)


def hit_light(i): f = u(115, 190); return mix((thump(1, f, .11), .75, 0), (smack(.09, u(900, 1700)), .6, .001), (click(), .5, 0), (filt(noise(.1), 300, 900) * env(.1, .004, 7), .25, .004))
def hit_medium(i): f = u(85, 130); return room(mix((thump(1, f, .17), .95, 0), (smack(.12, u(650, 1200)), .7, .001), (smack(.07, u(1800, 2800)), .35, u(.004, .012)), (click(), .5, 0)), .16, .14)
def hit_heavy(i): f = u(52, 78); return room(sat(mix((thump(1, f, .34), 1.15, 0), (smack(.2, u(380, 800)), .8, .002), (smack(.12, u(1300, 2200)), .45, u(.006, .016)), (filt(noise(.3), None, 220) * env(.3, .002, 6), .6, .008), (click(), .6, 0)), 1.7), .3, .2)
def hit_blade(i): b = u(1900, 3200); return room(mix((whoosh(.07, 2500, 9000, .5, .3), .35, 0), (smack(.1, u(1100, 1900)), .55, .018), (metal(.3, b, 6, 9), .75, .016), (filt(noise(.14), 4500, 14000) * env(.14, .001, 9), .5, .016), (thump(1, u(120, 170), .1), .5, .018)), .22, .14)
def hit_kick(i): f = u(68, 110); return room(mix((whoosh(.06, 300, 1400, .7, .6), .35, 0), (thump(1, f, .22), 1.1, .03), (smack(.13, u(500, 950)), .75, .031), (filt(noise(.06), 2000, 6000) * env(.06, .0006, 8), .4, .03)), .18, .13)
def hit_finisher(i): return room(sat(mix((thump(1, u(40, 56), .7), 1.3, 0), (smack(.3, u(300, 600)), .9, .002), (smack(.16, u(1200, 2000)), .6, .006), (filt(noise(.8), None, 160) * env(.8, .003, 5), 1.0, .01), (crackle(.5, 130, 500, 5000) * env(.5, .01, 4), .5, .04), (whoosh(.4, 3000, 200, .8, .1), .4, .03), (click(), .8, 0)), 1.9), .7, .3)
def guard_block(i): return room(mix((thump(1, u(150, 230), .1), .7, 0), (filt(noise(.09), u(700, 1200), u(2400, 3600)) * env(.09, .0008, 9), .7, 0), (metal(.22, u(520, 880), 4, 9, .7), .45, .002)), .15, .14)
def perfect_parry(i): b = u(1300, 1750); return room(mix((metal(.9, b, 7, 5), 1.1, 0), (metal(.7, b * 1.5, 6, 6), .6, .012), (filt(noise(.05), 5000, 16000) * env(.05, .0004, 7), .7, 0), (sweep(.45, b * 2.6, b * 2, 3) * env(.45, .004, 7), .25, .01), (thump(1, 95, .2), .5, 0)), .8, .32)
def guard_break(i): return room(mix((thump(1, 60, .4), .9, 0), (filt(noise(.5), 2500, 12000) * env(.5, .001, 7), .5, 0), *[(metal(u(.15, .4), u(1800, 5200), 5, 8), u(.15, .4), u(0, .22)) for _ in range(16)], (crackle(.6, 160, 2500, 13000) * env(.6, .004, 5), .6, .03)), .6, .28)
def counter_trigger(i): return room(mix((whoosh(.3, 6000, 300, .7, .75)[::-1], .35, 0), (metal(1.0, u(700, 860), 7, 4), .8, .12), (thump(1, 46, .7), 1.2, .12), (filt(noise(.4), None, 900) * env(.4, .002, 7), .6, .12)), .9, .34)
def wall_splat(i): return room(sat(mix((thump(1, u(44, 58), .5), 1.2, 0), (filt(noise(.5), None, 700) * env(.5, .002, 6), .9, 0), (crackle(.9, 90, 300, 3500) * env(.9, .02, 4), .8, .05), (smack(.2, 700), .7, 0)), 1.6), .6, .25)
def ko_impact(i): return room(sat(mix((thump(1, 34, 1.5), 1.5, 0), (smack(.35, 420), .9, 0), (filt(noise(1.4), None, 130) * env(1.4, .004, 4), 1.2, 0), (whoosh(1.1, 4000, 120, .8, .05), .5, .02), (metal(1.6, 190 + i * 40, 6, 4), .35, .01)), 1.8), 1.4, .42)
def dash(i): return mix((whoosh(u(.26, .34), u(350, 500), u(2600, 3800), .7, .35), .9, 0), (sweep(.2, 220, 900, 2) * env(.2, .02, 6), .12, 0), (filt(noise(.1), None, 260) * env(.1, .002, 7), .6, 0))
def ninja_move(i): return mix((whoosh(u(.2, .28), u(900, 1300), u(2400, 3600), .5, .45), .7, 0), (whoosh(.14, 2500, 1200, .5, .4), .35, .1), (filt(noise(.05), 400, 1500) * env(.05, .002, 6), .35, 0))
def jump_land(i): return mix((thump(1, u(70, 100), .1), .6, 0), (filt(noise(.16), 250, u(1400, 2200)) * env(.16, .002, 7), .55, 0), (crackle(.15, 120, 800, 4000) * env(.15, .004, 5), .35, .01))
def step(i): return mix((thump(1, u(90, 130), .05), .35, 0), (filt(noise(.07), 500, u(2200, 3200)) * env(.07, .002, 7), .35, 0))
def substitution(i): return room(mix((filt(noise(.4), 200, 2600) * env(.4, .003, 6), .9, 0), (thump(1, 120, .1), .6, 0), (sweep(.08, u(420, 520), 180, 4) * env(.08, .001, 5), .7, .09), (sweep(.07, u(520, 640), 240, 4) * env(.07, .001, 5), .55, .19), (whoosh(.25, 600, 4000, .6, .4), .4, 0)), .3, .2)
def clash(i): return room(sat(mix((metal(1.0, u(480, 640), 7, 4), .8, 0), (filt(noise(.8), 700, 9000) * env(.8, .002, 5) * wander(.8, 60, .3, 1), .7, 0), (thump(1, 50, .6), 1.1, 0), (crackle(.8, 260) * env(.8, .003, 4), .6, 0)), 1.6), .8, .3)
def shuriken(i): d = .24; return mix((whoosh(d, 2500, 6500, .4, .25) * (1 + .7 * np.sin(2 * np.pi * u(38, 50) * t_(d))), .6, 0), (metal(.12, u(3200, 4200), 4, 9), .3, 0))


def chakra_charge(i):  # seamless one second loop
    d = 1.0; t = t_(d); x = sum(np.sin(2 * np.pi * f * t + p) * (.6 + .4 * np.sin(2 * np.pi * m * t + p)) * g for f, g, m, p in [(82, .5, 3, 0), (164, .3, 5, 1), (247, .2, 4, 2), (495, .1, 7, 3), (990, .05, 9, 4)])
    S = np.zeros(int(d * SR) // 2 + 1, complex); k = np.arange(len(S)); w = np.exp(-((np.log2(np.maximum(k, 1) / 900)) / 1.1) ** 2); S = w * np.exp(1j * R.uniform(0, 6.28, len(S))); n = np.fft.irfft(S, int(d * SR)); n /= np.abs(n).max()
    return x * .55 + n * .5 * (.7 + .3 * np.sin(2 * np.pi * 6 * t))


def sand(i): d = u(.8, 1.0); return room(mix((filt(noise(d), 900, 7000) * env(d, .05, 4) * wander(d, 45, .25, 1), .9, 0), (whoosh(d, 400, 2600, .8, .3), .6, 0), (thump(1, 55, .4), .7, .03)), .4, .15)
def fire(i): d = u(.8, 1.1); return room(sat(mix((filt(noise(d), 60, 900) * env(d, .02, 4) * wander(d, 22, .4, 1), 1.2, 0), (crackle(d, 70, 1200, 8000) * env(d, .02, 3), .7, 0), (whoosh(.5, 200, 2200, .9, .3), .8, 0), (thump(1, 48, .45), .9, .02)), 1.5), .4, .15)
def ice_crystal_shatter(i): return room(mix((filt(noise(.06), 3500, 15000) * env(.06, .0005, 6), .8, 0), *[(metal(u(.2, .7), u(2200, 7200), 4, 7, .8), u(.12, .34), abs(R.normal(0, .13))) for _ in range(26)], (crackle(.9, 120, 4000, 15000) * env(.9, .003, 4), .7, .02), (thump(1, 75, .25), .7, 0)), .9, .32)
def shadow_slash(i): return room(mix((whoosh(.32, 6500, 700, .5, .12), 1.0, 0), (metal(.5, u(1500, 2100), 6, 7), .5, .02), (sweep(.5, 160, 45, 4) * env(.5, .004, 5), .8, .02), (whoosh(.4, 300, 1500, .7, .6)[::-1], .4, .06)), .6, .28)
def lightning(i): d = u(.9, 1.2); z = filt(np.sign(np.sin(2 * np.pi * np.cumsum(wander(d, 120, 60, 420)) / SR)) * wander(d, 160, 0, 1), 500, 9000); return room(sat(mix((filt(noise(.05), 2000, 16000) * env(.05, .0003, 5), 1.4, 0), (z * env(d, .001, 5), .7, 0), (filt(noise(d), None, 240) * env(d, .004, 4) * wander(d, 18, .4, 1), 1.5, .03), (thump(1, 42, .6), 1.0, .01)), 1.9), .9, .3)
def wind_cyclone(i): d = u(.9, 1.1); t = t_(d); return room(mix((filt(noise(d), 350, 1500) * (1 + .6 * np.sin(2 * np.pi * 7 * t)) * env(d, .08, 4), 1.1, 0), (whoosh(d, 700, 4200, .5, .35), .9, 0), (whoosh(.25, 3000, 7000, .4, .4), .4, .12), (whoosh(.25, 3000, 7000, .4, .4), .35, .3)), .4, .16)
def eclipse_void(i): d = u(1.0, 1.3); t = t_(d); return room(mix((sweep(d, 130, 28, 3) * env(d, .02, 4), 1.2, 0), (filt(noise(d), 80, 700) * env(d, .1, 4), .7, 0), (sum(np.sin(2 * np.pi * f * t * (1 - .15 * t)) for f in (211, 317, 449)) * env(d, .06, 4) / 3, .4, 0), (whoosh(.6, 5000, 150, .7, .7)[::-1], .4, 0)), 1.1, .38)
def sword_sheathe(i): return room(mix((whoosh(.28, 2200, 7000, .3, .8), .35, 0), (metal(.2, 3900, 5, 9), .5, .25), (click(), 1.0, .27), (metal(.8, 2600, 6, 6), .55, .272), (thump(1, 210, .05), .5, .272)), .7, .25)
def awaken(i): return room(sat(mix((whoosh(.7, 120, 3000, .9, .8), .8, 0), (thump(1, 36, 1.2), 1.4, .6), (metal(1.5, 330, 7, 4), .5, .6), (filt(noise(1.2), 100, 2500) * env(1.2, .004, 4), .7, .6)), 1.6), 1.2, .36)
def ult_charge(i): d = 1.0; t = t_(d); return room(mix((np.sin(2 * np.pi * np.cumsum(90 + 700 * (t / d) ** 2) / SR) * (t / d) ** 1.5 * np.minimum(1, (d - t) * 12), .4, 0), (whoosh(d, 200, 5000, .7, .85), .8, 0), (metal(1.2, 620, 7, 4), .6, 0), (thump(1, 45, .5), .9, 0)), .8, .3)
def whoosh_light(i): return whoosh(u(.11, .16), u(700, 1000), u(2400, 3600), .6, .45) * .8
def whoosh_heavy(i): return mix((whoosh(u(.2, .27), u(250, 400), u(1500, 2300), .8, .5), 1.0, 0), (filt(noise(.15), None, 300) * env(.15, .03, 5), .4, 0))
def whoosh_blade(i): return mix((whoosh(u(.13, .19), u(1800, 2500), u(5500, 8500), .35, .4), .8, 0), (metal(.15, u(4000, 5200), 3, 8), .08, .02))
def flesh(i): return hit_light(i)


tone = lambda f, d, k=7: (np.sin(2 * np.pi * f * t_(d)) + .35 * np.sin(4 * np.pi * f * t_(d)) + .12 * np.sin(6.02 * np.pi * f * t_(d))) * env(d, .002, k)
wood = lambda f: mix((tone(f, .09, 10), .6, 0), (filt(noise(.02), 1500, 7000) * env(.02, .0004, 6), .4, 0))
UI = dict(ui_move=lambda i: wood(880), ui_select=lambda i: room(mix((wood(620), 1, 0), (tone(1240, .22), .5, .03), (metal(.4, 1860, 4, 7), .3, .03)), .3, .16), ui_back=lambda i: mix((wood(520), 1, 0), (wood(390), .8, .05)),
          ui_toggle=lambda i: wood(1180), ui_error=lambda i: mix((tone(196, .16), .7, 0), (tone(185, .2), .7, .1)), ui_start=lambda i: room(mix((thump(1, 62, .6), 1.1, 0), (metal(1.1, 440, 7, 5), .7, 0), (whoosh(.5, 300, 4500, .7, .5), .6, 0)), .9, .3),
          ui_rank=lambda i: room(mix(*[(tone(f, .6, 5), .5, k * .09) for k, f in enumerate((523, 659, 784, 1047))], (metal(1.0, 2093, 5, 6), .3, .27)), .8, .25), ui_gong=lambda i: room(mix((metal(2.4, 128, 7, 3, .9), 1.2, 0), (thump(1, 58, .8), .9, 0), (filt(noise(.06), 600, 4000) * env(.06, .001, 7), .5, 0)), 1.4, .35))

BANK = dict(hit_light=6, hit_medium=6, hit_heavy=6, hit_blade=6, hit_kick=5, hit_finisher=4, guard_block=5, perfect_parry=4, guard_break=3, counter_trigger=3, wall_splat=3, ko_impact=2, dash=4, ninja_move=4, jump_land=4, step=4,
            substitution=3, clash=3, shuriken=3, chakra_charge=1, sand=3, fire=3, ice_crystal_shatter=3, shadow_slash=3, lightning=3, wind_cyclone=3, eclipse_void=3, sword_sheathe=1, awaken=1, ult_charge=1, whoosh_light=5, whoosh_heavy=4, whoosh_blade=4, **{k: 1 for k in UI})
LEVEL = dict(step=.35, whoosh_light=.45, whoosh_heavy=.6, whoosh_blade=.5, jump_land=.5, ninja_move=.6, shuriken=.6, chakra_charge=.5, ui_move=.35, ui_toggle=.4, ui_back=.45, ui_error=.5, ui_select=.6, hit_light=.8, guard_block=.75)

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True); total = 0
    for name, n in BANK.items():
        for i in range(n):
            R = np.random.default_rng(zlib.crc32(f'{name}{i}'.encode())); x = (UI.get(name) or globals()[name])(i); x = np.asarray(x, float); x -= x.mean(); x /= np.abs(x).max() + 1e-9
            if name != 'chakra_charge':  # fade the end, trim silence
                f = min(len(x), int(.02 * SR)); x[-f:] *= np.linspace(1, 0, f); e = np.nonzero(np.abs(x) > .0015)[0]; x = x[:e[-1] + 1]
            p = os.path.join(OUT, f'{name}_{i + 1}.wav'); sf.write(p, (x * .89 * LEVEL.get(name, 1)).astype('f4'), SR, 'PCM_16'); total += os.path.getsize(p)
    print(f'{sum(BANK.values())} files in {len(BANK)} banks, {total // 1024} KB')
