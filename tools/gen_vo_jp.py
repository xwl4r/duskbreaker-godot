"""Generates the Japanese battle voices: audio/vo/<fighter>/<clip>.ogg and audio/vo/VOICE_SCRIPT_JP.md.

Usage: python tools/gen_vo_jp.py <folder with MMDAgent Voice/> [fighter ...]
Speech is made offline with Open JTalk (pyopenjtalk) and the HTS voices "Mei" and "Takumi" (Nagoya Institute of Technology, CC BY 3.0),
then pitched, formant-shifted, pushed and placed in a room per character. To use VOICEVOX or studio takes instead, replace the .ogg files
one by one (same names, mono or stereo, any rate) - the game needs no other change. Files that differ from generated ones are yours to keep:
pass fighter ids to regenerate only some folders.
"""
import os, sys, zlib
import numpy as np
import soundfile as sf
import pyopenjtalk
from scipy.signal import butter, sosfilt, fftconvolve, resample_poly

ROOT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'audio', 'vo')
KEYS = ['atk_light_1', 'atk_light_2', 'atk_light_3', 'atk_light_4', 'atk_heavy_1', 'atk_heavy_2', 'atk_heavy_3', 'tilt', 'hurt_1', 'hurt_2', 'hurt_3', 'parry_counter', 'jutsu', 'ult_start', 'ult_finish', 'awakening', 'win', 'ko']
WHEN = ['light attack'] * 4 + ['heavy attack / finisher'] * 3 + ['tilt attack', 'hurt', 'hurt', 'hurt, heavy', 'perfect guard / counter', 'jutsu', 'ultimate begins', 'ultimate final blow', 'awakening', 'victory', 'knocked out']
# voice: hts model, half tones, speed, formant ratio (>1 smaller body), drive, room, extra layer half tones, direction for a voice actor
V = {
    'haitham': dict(name='Kael', model='takumi/takumi_angry', tone=1.5, speed=1.12, formant=1.02, drive=1.8, room=.10, layer=None, actor='Young man, about 20. Confident, warm, bright chest voice. Shouts like a falconer calling across dunes.'),
    'jamra': dict(name='Kaya', model='mei/mei_angry', tone=1.0, speed=1.2, formant=1.04, drive=1.7, room=.08, layer=None, actor='Woman, about 19. Hot-blooded, fast, playful. High energy, a grin in every line.'),
    'ghaith': dict(name='Torin', model='takumi/takumi_normal', tone=-5, speed=.92, formant=.86, drive=2.2, room=.14, layer=None, actor='Man, about 45. Huge, calm, gravelly bass. Slow words, short breath, never hurried.'),
    'layl': dict(name='Vane', model='takumi/takumi_sad', tone=-1.5, speed=1.0, formant=.97, drive=1.2, room=.22, layer=None, actor='Man, about 27. Cold near-whisper, precise consonants, no wasted emotion.'),
    'raad': dict(name='Zane', model='takumi/takumi_happy', tone=2.5, speed=1.18, formant=1.0, drive=2.2, room=.10, layer=None, actor='Man, about 24. Loud festival drummer, rhythmic, laughs at danger.'),
    'reem': dict(name='Mira', model='mei/mei_happy', tone=-1.0, speed=1.12, formant=1.0, drive=1.4, room=.12, layer=None, actor='Woman, about 22. Light, musical, graceful; smiles while she fights.'),
    'eclipse': dict(name='Eclipse', model='takumi/takumi_angry', tone=-4, speed=.88, formant=.92, drive=2.0, room=.42, layer=-7, actor='Ageless shadow. Two voices at once: a low one and one that is lower. Slow, hungry, amused.'),
}
# (kana/kanji line, meaning)
S = {
    'haitham': [('はっ！', 'Ha!'), ('せいっ！', 'Sei!'), ('そこだ！', 'There!'), ('やあっ！', 'Yah!'), ('うおおおっ！', 'Uooh!'), ('食らえっ！', 'Take this!'), ('吹き飛べっ！', 'Fly away!'), ('こっちだ！', 'Over here!'), ('うっ！', 'Ugh!'), ('くっ！', 'Kuh!'), ('ぐああっ！', 'Guaah!'), ('読めたぞ！', 'I read you!'), ('行け、砂の鷹！', 'Go, sand falcon!'), ('天を翔けろ、砂塵の翼よ！', 'Soar the heavens, wings of dust!'), ('砂鷹、流星落とし！', 'Sand Falcon Meteor!'), ('風が、俺を呼んでいる！', 'The wind is calling me!'), ('砂は、決して負けない。', 'The sand never loses.'), ('すまない、相棒…', 'Sorry, partner...')],
    'jamra': [('えいっ！', 'Ei!'), ('たあっ！', 'Taa!'), ('ほらっ！', 'Hey!'), ('それっ！', 'There!'), ('燃えろっ！', 'Burn!'), ('どりゃあっ！', 'Doryaa!'), ('熱いよっ！', "It's hot!"), ('上がれっ！', 'Up you go!'), ('きゃっ！', 'Kya!'), ('いたっ！', 'Ow!'), ('ああああっ！', 'Aaah!'), ('甘い、甘い！', 'Too easy!'), ('火の粉よ、舞え！', 'Dance, embers!'), ('咲き誇れ、紅の蓮！', 'Bloom in glory, crimson lotus!'), ('紅蓮、大華炎！', 'Crimson Great Flower Flame!'), ('もう、止まらないよ！', "I can't be stopped now!"), ('楽しかった！またやろうね！', "That was fun! Let's do it again!"), ('消えちゃう…', "I'm going out...")],
    'ghaith': [('ふんっ！', 'Hmph!'), ('ぬんっ！', 'Nun!'), ('どうだっ！', "How's that!"), ('むうっ！', 'Muu!'), ('砕けろっ！', 'Shatter!'), ('ぬおおおっ！', 'Nuooh!'), ('沈めっ！', 'Sink!'), ('どけえっ！', 'Out of my way!'), ('むっ！', 'Mu!'), ('ぬうっ！', 'Nuu!'), ('ぐおおっ！', 'Guooh!'), ('効かぬわ！', 'Useless!'), ('氷の牙よ、走れ！', 'Run, fangs of ice!'), ('凍てつく墓に、眠るがいい。', 'Sleep in a frozen grave.'), ('氷牢、粉砕！', 'Ice prison, shatter!'), ('山が、目を覚ますぞ。', 'The mountain wakes.'), ('悪くない、戦いだった。', 'Not a bad fight.'), ('見事だ…', 'Well done...')],
    'layl': [('しっ！', 'Shh!'), ('ふっ！', 'Fu!'), ('遅い。', 'Slow.'), ('斬る！', 'Cut!'), ('断つ！', 'Sever!'), ('闇に沈め！', 'Sink into darkness!'), ('終わりだ！', "It's over!"), ('後ろだ。', 'Behind you.'), ('くっ！', 'Kuh!'), ('ちっ！', 'Tch!'), ('ぐうっ！', 'Guu!'), ('見えている。', 'I can see it.'), ('三日月、一閃！', 'Crescent, one flash!'), ('月のない夜を、見せてやろう。', 'I will show you a night without a moon.'), ('黒月、断絶。', 'Black Moon Severance.'), ('夜が、来る。', 'Night is coming.'), ('もう、夜明けは来ない。', 'Dawn will not come again.'), ('月が、落ちる…', 'The moon falls...')],
    'raad': [('おらっ！', 'Ora!'), ('よっ！', 'Yo!'), ('どんっ！', 'Don!'), ('ほいっ！', 'Hoi!'), ('轟けっ！', 'Roar!'), ('おりゃああっ！', 'Oryaaa!'), ('響けえっ！', 'Resound!'), ('痺れろっ！', 'Go numb!'), ('うわっ！', 'Uwa!'), ('いてっ！', 'Ouch!'), ('ぐわああっ！', 'Guwaa!'), ('見切ったぜ！', 'Saw that coming!'), ('稲妻、連なれ！', 'Lightning, chain!'), ('空よ、太鼓を鳴らせえっ！', 'Sky, beat the drum!'), ('天罰、大雷柱！', "Heaven's verdict, great thunder pillar!"), ('血が、騒ぐぜえっ！', 'My blood is racing!'), ('祭りは、まだまだこれからだ！', 'The festival has only begun!'), ('音が、止んだ…', 'The sound... stopped...')],
    'reem': [('はいっ！', 'Hai!'), ('せやっ！', 'Seya!'), ('くるりっ！', 'Twirl!'), ('ふふっ！', 'Fufu!'), ('舞い散れっ！', 'Scatter!'), ('切り裂けっ！', 'Slice!'), ('やああっ！', 'Yaaa!'), ('おいで！', 'Come here!'), ('あっ！', 'Ah!'), ('んっ！', 'Nn!'), ('きゃあああっ！', 'Kyaaa!'), ('風は、つかめないよ。', "You can't catch the wind."), ('刃の風、巻き起これ！', 'Wind of blades, arise!'), ('さあ、嵐の中で踊りましょう！', "Now, let's dance in the storm!"), ('翠嵐、旋風落とし！', 'Emerald storm, cyclone drop!'), ('風が、歌っている！', 'The wind is singing!'), ('素敵な踊りだったわ。', 'It was a lovely dance.'), ('風が、止まる…', 'The wind... stops...')],
    'eclipse': [('滅べ！', 'Perish!'), ('散れ！', 'Scatter!'), ('無駄だ！', 'Futile!'), ('フンッ！', 'Hmph!'), ('闇に還れ！', 'Return to darkness!'), ('喰らい尽くす！', 'I will devour all!'), ('跪け！', 'Kneel!'), ('消えろ！', 'Vanish!'), ('ヌッ！', 'Nu!'), ('グッ！', 'Gu!'), ('グオオオッ！', 'Guooo!'), ('愚かな。', 'Fool.'), ('影の鷹よ、喰らえ！', 'Shadow falcon, feed!'), ('太陽は死んだ。永遠の夜に、沈め。', 'The sun is dead. Sink into eternal night.'), ('皆既、日蝕！', 'Total eclipse!'), ('真の闇を、見よ！', 'Behold true darkness!'), ('光など、最初からなかった。', 'There never was any light.'), ('我は、影…何度でも…', 'I am shadow... again and again...')],
}


def filt(x, sr, lo=None, hi=None): return sosfilt(butter(2, [lo, hi] if lo and hi else (lo or hi), 'band' if lo and hi else 'high' if lo else 'low', fs=sr, output='sos'), x)


def say(eng, text, tone, speed, formant):
    # formant shift: synthesise lower/higher and slower/faster by the same ratio, then resample back
    eng.set_speed(speed / formant); eng.add_half_tone(tone - 12 * np.log2(formant)); x = np.asarray(eng.synthesize(pyopenjtalk.extract_fullcontext(text)), float) / 32768; eng.add_half_tone(0)
    return resample_poly(x, 1000, int(round(1000 * formant)))


def trim(x, th=.012):
    i = np.nonzero(np.abs(x) > th * np.abs(x).max())[0]; return x[max(0, i[0] - 200):i[-1] + 1500]


def produce(x, sr, key, v, rng):
    x = trim(x); x = filt(x, sr, 70); n = len(x); t = np.arange(n) / n; shout = key[:3] in ('atk', 'hur', 'til') or key in ('ult_finish', 'awakening', 'jutsu')
    if shout:  # a pitch arch gives the flat synthetic voice some effort: rise into the stress, fall off at the end
        arch = 1 + (.10 if key.startswith('atk') else .06) * np.sin(np.pi * np.clip(t * 1.25, 0, 1)) - .07 * t ** 3 * (2 if key.startswith('hurt') or key == 'ko' else 1); pos = np.cumsum(arch); x = np.interp(np.linspace(0, n - 1, int(n / arch.mean())), np.clip(pos / pos[-1] * (n - 1), 0, n - 1), x)
        x += filt(rng.standard_normal(len(x)), sr, 1800, 6500) * np.abs(filt(np.abs(x), sr, None, 25)) * .35  # breath
    if v['layer'] is not None:  # a second, deeper body under the first
        r = 2 ** (v['layer'] / 12); y = np.interp(np.arange(len(x)) * r, np.arange(len(x)), x); x = x * .8 + np.roll(y, int(.012 * sr)) * .8
    x = x / (np.abs(x).max() + 1e-9); e = np.sqrt(filt(x * x, sr, None, 18).clip(1e-5)); x = x / (e ** .45 + .12)  # compression
    x = np.tanh(x / np.abs(x).max() * v['drive']); x = x + .35 * filt(x, sr, 2200)  # drive and presence
    d = .9 if v['layer'] is not None else .35; k = int(d * sr); ir = rng.standard_normal(k) * np.exp(-6 * np.arange(k) / k); ir = filt(ir, sr, 250, 5000); ir /= np.sqrt((ir ** 2).sum()); wet = fftconvolve(x, ir); wet[:len(x)] += x / max(v['room'], .01); x = wet * max(v['room'], .01)
    i = np.nonzero(np.abs(x) > .01 * np.abs(x).max())[0][-1]; x = x[:i]; f = min(len(x), int(.04 * sr)); x[-f:] *= np.linspace(1, 0, f); return x / np.abs(x).max() * .86


def main():
    voices, only = sys.argv[1], sys.argv[2:]; count = 0; total = 0.0
    for fid, v in V.items():
        if only and fid not in only: continue
        eng = pyopenjtalk.HTSEngine(os.path.join(voices, v['model'] + '.htsvoice').encode()); sr = eng.get_sampling_frequency(); d = os.path.join(ROOT, fid); os.makedirs(d, exist_ok=True); assert len(S[fid]) == len(KEYS)
        for key, (line, _) in zip(KEYS, S[fid]):
            rng = np.random.default_rng(zlib.crc32((fid + key).encode())); x = produce(say(eng, line, v['tone'] + (1.5 if key == 'ult_finish' else 0), v['speed'], v['formant']), sr, key, v, rng); sf.write(os.path.join(d, key + '.ogg'), x.astype('f4'), sr, format='OGG', subtype='VORBIS'); count += 1; total += len(x) / sr
    with open(os.path.join(ROOT, 'VOICE_SCRIPT_JP.md'), 'w', encoding='utf8', newline='\n') as f:
        f.write('# Japanese voice script\n\nGenerated by `tools/gen_vo_jp.py`. The shipped clips are synthetic (Open JTalk with the HTS voices Mei and Takumi, CC BY 3.0, see ASSETS.md).\n\n## Replacing a clip (VOICEVOX or studio)\n\n1. Record or generate the line below and export it as Ogg Vorbis, mono, 44.1 or 48 kHz, peak about -1 dB, with no silence before the first sound.\n2. Save it over `audio/vo/<folder>/<clip>.ogg` with the same file name. Godot re-imports it; no code or scene changes.\n3. VOICEVOX: each character voice has its own terms and most require the credit `VOICEVOX:<character>`. Add that line to ASSETS.md and to the credits before shipping.\n4. Running the generator again overwrites the folders you name, so name only the fighters you still want synthetic: `python tools/gen_vo_jp.py <voices> jamra reem`.\n\nLengths: light attacks under 0.5 s, heavy under 0.9 s, hurt under 0.7 s, ultimate lines under 3.5 s.\n')
        for fid, v in V.items():
            f.write(f"\n## {v['name']} (`{fid}`)\n\n{v['actor']}\n\n| Clip | When | Line | Meaning |\n| --- | --- | --- | --- |\n"); f.writelines(f'| `{k}` | {w} | {l} | {m} |\n' for k, w, (l, m) in zip(KEYS, WHEN, S[fid]))
    print(f'{count} clips, {total:.0f} s')


if __name__ == '__main__': main()
