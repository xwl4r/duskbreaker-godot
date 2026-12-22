"""Levels the sound banks and the music. Run after tools/gen_sfx.py and tools/music.py.

Usage: python tools/master_audio.py
SFX: DC removed, each bank moved as a whole (its takes keep their relative levels) so its average sits between -20 and -16 LUFS (UI clicks -23 to -19),
never more than +9 dB of gain, peaks below -1 dBFS through a look-ahead limiter. Writes the .wav files in place (44.1 kHz mono 16 bit).
Music: loops made seamless with a 30 ms crossfade of the tail into the head, then -21 LUFS integrated. Written as OGG Vorbis (audio/music/<track>.ogg); the old .mp3 is removed.
"""
import os, sys, glob
import numpy as np
import soundfile as sf
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from audio_common import lufs, limit, highpass, measure

ROOT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'audio')


def st_lufs(x, fs): return lufs(x.mean(1), fs)  # measured on the mono mix, like the other files; played in stereo it reads about 3 dB higher


def sfx():
    banks = {}
    for p in sorted(glob.glob(os.path.join(ROOT, 'sfx', '*.wav'))): banks.setdefault(os.path.basename(p).rsplit('_', 1)[0], []).append(p)
    for name, files in banks.items():
        xs = []; fs = 44100
        for p in files: x, fs = sf.read(p); x = x - x.mean(); xs.append(highpass(x, fs, 15))
        cur = np.mean([lufs(x, fs) for x in xs]); lo, hi = (-23, -19) if name.startswith('ui_') and name not in ('ui_gong', 'ui_start', 'ui_rank') else (-20, -16)
        want = min(max(cur, lo), hi); gdb = min(want - cur, 9)
        for _ in range(5):  # the limiter takes some loudness back: ask for the difference again, within the +9 dB cap
            ys = [limit(x * 10 ** (gdb / 20), fs, -2.0) for x in xs]; got = np.mean([lufs(y, fs) for y in ys])
            if abs(want - got) < .2 or gdb >= 9: break
            gdb = min(9, gdb + want - got)
        for p, y in zip(files, ys): sf.write(p, y, fs, subtype='PCM_16')
        print(f'{name}: {cur:.1f} -> {np.mean([lufs(y, fs) for y in ys]):.1f} LUFS ({gdb:+.1f} dB)')


def music():
    for p in sorted(glob.glob(os.path.join(ROOT, 'music', '*.mp3'))):
        x, fs = sf.read(p); c = int(.03 * fs); w = np.linspace(0, 1, c)[:, None]
        y = x[c:].copy(); y[-c:] = x[-c:] * (1 - w) + x[:c] * w  # the tail fades into the head, so the loop point is continuous
        y = y * 10 ** ((-21 - st_lufs(y, fs)) / 20); y = limit(y, fs, -1.0)
        out = p[:-4] + '.ogg'
        with sf.SoundFile(out, 'w', fs, y.shape[1], format='OGG', subtype='VORBIS') as f:  # in blocks: one big write overflows the stack on Windows
            for i in range(0, len(y), 16384): f.write(y[i:i + 16384].astype('f4'))
        os.remove(p); print(os.path.basename(out), f'{st_lufs(y, fs):.1f} LUFS')


if __name__ == '__main__': sfx(); music()
