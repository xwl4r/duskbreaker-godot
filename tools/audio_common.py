"""Shared audio measurements and helpers for the generators: BS.1770 loudness, true peak, a look-ahead limiter, spectrum shares."""
import numpy as np
from scipy.signal import lfilter, resample_poly
from scipy.ndimage import minimum_filter1d, uniform_filter1d


def _biquad(kind, fs, f0, q, gain_db=0.0):
    a = 10 ** (gain_db / 40); w = 2 * np.pi * f0 / fs; al = np.sin(w) / (2 * q); c = np.cos(w)
    if kind == 'hs': b = [a * ((a + 1) + (a - 1) * c + 2 * np.sqrt(a) * al), -2 * a * ((a - 1) + (a + 1) * c), a * ((a + 1) + (a - 1) * c - 2 * np.sqrt(a) * al)]; d = [(a + 1) - (a - 1) * c + 2 * np.sqrt(a) * al, 2 * ((a - 1) - (a + 1) * c), (a + 1) - (a - 1) * c - 2 * np.sqrt(a) * al]
    elif kind == 'hp': b = [(1 + c) / 2, -(1 + c), (1 + c) / 2]; d = [1 + al, -2 * c, 1 - al]
    else: b = [1 + al * a, -2 * c, 1 - al * a]; d = [1 + al / a, -2 * c, 1 - al / a]  # peaking
    return np.array(b) / d[0], np.array(d) / d[0]


def peaking(x, fs, f0, q, gain_db): b, a = _biquad('pk', fs, f0, q, gain_db); return lfilter(b, a, x)
def highshelf(x, fs, f0, gain_db): b, a = _biquad('hs', fs, f0, .7071, gain_db); return lfilter(b, a, x)
def highpass(x, fs, f0, q=.7071): b, a = _biquad('hp', fs, f0, q); return lfilter(b, a, x)


def lufs(x, fs):
    """Integrated loudness (BS.1770-4, gated). Clips shorter than one 400 ms block are measured whole, ungated."""
    x = np.asarray(x, float); b, a = _biquad('hs', fs, 1681.974450955533, .7071752369554196, 3.999843853973347); y = lfilter(b, a, x); b, a = _biquad('hp', fs, 38.13547087613982, .5003270373253953); y = lfilter(b, a, y)
    n = int(.4 * fs); hop = int(.1 * fs)
    if len(y) < n: return -.691 + 10 * np.log10(max(np.mean(y * y), 1e-12))
    z = np.array([np.mean(y[i:i + n] ** 2) for i in range(0, len(y) - n + 1, hop)]); l = -.691 + 10 * np.log10(np.maximum(z, 1e-12)); z = z[l > -70]
    if len(z) == 0: return -70.0
    rel = -.691 + 10 * np.log10(z.mean()) - 10; z = z[-.691 + 10 * np.log10(np.maximum(z, 1e-12)) > rel]; return -.691 + 10 * np.log10(max(z.mean(), 1e-12))


def true_peak(x): return 20 * np.log10(max(np.abs(resample_poly(x, 4, 1)).max(), 1e-9))


def limit(x, fs, ceil_db=-1.5, look=.002):
    """Look-ahead limiter: the gain never exceeds ceil/|x| at any sample."""
    c = 10 ** (ceil_db / 20); need = np.minimum(1, c / np.maximum(np.abs(x), 1e-9)); w = 2 * int(look * fs) + 1; return x * uniform_filter1d(minimum_filter1d(need, w, mode='nearest'), w, mode='nearest')


def to_lufs(x, fs, target, ceil_db=-1.5):
    """Gain to the target, limiting any peaks above the ceiling; a few passes make up for what the limiter took."""
    g = 10 ** ((target - lufs(x, fs)) / 20); y = limit(x * g, fs, ceil_db)
    for _ in range(4): g *= 10 ** ((target - lufs(y, fs)) / 20); y = limit(x * g, fs, ceil_db)
    return y


def spectrum(x, fs):
    """(centroid Hz, share of power between 1 and 4 kHz)"""
    s = np.abs(np.fft.rfft(x * np.hanning(len(x)))) ** 2; f = np.fft.rfftfreq(len(x), 1 / fs); return float((f * s).sum() / max(s.sum(), 1e-12)), float(s[(f >= 1000) & (f < 4000)].sum() / max(s.sum(), 1e-12))


def measure(x, fs): c, sh = spectrum(x, fs); return dict(lufs=lufs(x, fs), peak=20 * np.log10(max(np.abs(x).max(), 1e-9)), tp=true_peak(x), centroid=c, share14=sh, dur=len(x) / fs, dc=float(np.mean(x)))
