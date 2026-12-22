"""Generates the Japanese battle voices: audio/vo/<fighter>/<clip>.ogg and audio/vo/VOICE_SCRIPT_JP.md.

Usage: python tools/gen_vo_vv.py [fighter ...] [--report report.json]
Needs a VOICEVOX ENGINE running at http://127.0.0.1:50021 (VOICEVOX_URL overrides it), numpy, scipy and soundfile.
Every line is spoken in 3 takes (different speed, pitch and intonation); the take with the clearest consonants (most 1-4 kHz energy), no clipping and
a punchy length wins. Processing is light: DC removal, a gentle presence lift, a look-ahead limiter and -16 LUFS / true peak <= -1 dBFS per clip.
Eclipse gets a quiet lower copy of her own voice underneath. All lines are original to this game.
Credits: VOICEVOX:<character> for each voice (ASSETS.md, in-game credits). Files you recorded yourself stay yours: pass fighter ids to regenerate only some folders.
"""
import os, sys, json, urllib.request, urllib.parse
import numpy as np
import soundfile as sf
from scipy.signal import resample_poly, butter, sosfilt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from audio_common import highshelf, peaking, highpass, limit, lufs, true_peak, to_lufs, measure

ROOT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'audio', 'vo')
URL = os.environ.get('VOICEVOX_URL', 'http://127.0.0.1:50021'); SR = 48000; TARGET = -16.0
KEYS = ['atk_light_1', 'atk_light_2', 'atk_light_3', 'atk_light_4', 'atk_heavy_1', 'atk_heavy_2', 'atk_heavy_3', 'tilt', 'hurt_1', 'hurt_2', 'hurt_3', 'parry_counter', 'jutsu', 'ult_start', 'ult_finish', 'awakening', 'win', 'ko',
        'intro', 'dodge', 'assist', 'win_2', 'low_hp']
WHEN = ['light attack'] * 4 + ['heavy attack / finisher'] * 3 + ['tilt attack', 'hurt', 'hurt', 'hurt, heavy', 'perfect guard / counter', 'jutsu', 'ultimate begins', 'ultimate final blow', 'awakening', 'victory', 'knocked out',
        'round intro', 'substitution (dodge)', 'partner called in', 'victory, second line', 'health low']
# class of each clip: (speed multiplier, intonation multiplier, longest wanted length in s, calm voice style?)
CLASS = {'light': (1.18, 1.55, .5, False), 'heavy': (1.0, 1.7, .9, False), 'tilt': (1.12, 1.6, .9, False), 'hurt': (1.1, 1.5, .7, False), 'parry': (1.1, 1.55, 1.1, False), 'jutsu': (1.1, 1.6, 1.8, False),
         'ult_start': (1.0, 1.3, 3.5, True), 'ult_finish': (1.08, 1.65, 3.0, False), 'awakening': (1.05, 1.5, 2.6, False), 'win': (1.0, 1.25, 3.0, True), 'ko': (.95, 1.3, 2.2, False),
         'intro': (1.05, 1.4, 2.4, True), 'dodge': (1.12, 1.45, 1.2, False), 'assist': (1.1, 1.45, 1.6, False), 'low_hp': (1.05, 1.4, 2.4, False)}
def klass(key): return 'light' if key.startswith('atk_light') else 'heavy' if key.startswith('atk_heavy') else 'hurt' if key.startswith('hurt') else 'win' if key.startswith('win') else 'parry' if key == 'parry_counter' else 'ult_start' if key == 'ult_start' else key
# id: name, battle style, calm style, pitch, speed, intonation, layer, credit, actor direction
V = {
    'haitham': dict(presence=3, mud=-1.5, air=1, name='Kael', battle=40, calm=11, pitch=.0, speed=1.0, inton=1.0, layer=None, credit='玄野武宏', actor='Young man, about 20. Confident, warm, bright chest voice. Shouts like a falconer calling across dunes.'),
    'jamra': dict(presence=3, mud=-1.5, air=1, name='Kaya', battle=8, calm=8, pitch=.03, speed=1.04, inton=1.05, layer=None, credit='春日部つむぎ', actor='Woman, about 19. Hot-blooded, fast, playful. High energy, a grin in every line.'),
    'ghaith': dict(presence=11, mud=-3, air=4, name='Torin', battle=53, calm=53, pitch=-.02, speed=.93, inton=.95, layer=None, credit='麒ヶ島宗麟', actor='Man, about 45. Huge, calm, gravelly bass. Slow words, short breath, never hurried.'),
    'layl': dict(presence=11, mud=-4, air=6, name='Vane', battle=52, calm=52, pitch=-.01, speed=1.0, inton=.9, layer=None, credit='雀松朱司', actor='Man, about 27. Cold near-whisper, precise consonants, no wasted emotion.'),
    'raad': dict(presence=3, mud=-1.5, air=1, name='Zane', battle=34, calm=32, pitch=.02, speed=1.04, inton=1.1, layer=None, credit='白上虎太郎', actor='Man, about 24. Loud festival drummer, rhythmic, laughs at danger.'),
    'reem': dict(presence=5, mud=-2.5, air=4, name='Mira', battle=16, calm=16, pitch=.04, speed=1.12, inton=1.0, layer=None, credit='九州そら', actor='Woman, about 22. Light, musical, graceful; smiles while she fights.'),
    'eclipse': dict(presence=7, mud=-3, air=4, name='Eclipse', battle=65, calm=65, pitch=-.03, speed=.95, inton=1.0, layer=-.2, credit='波音リツ', actor='Ageless shadow. Two voices at once: a low one and one that is lower. Slow, hungry, amused.'),
}
# (line, meaning) in KEYS order
S = {
    'haitham': [('はっ！', 'Ha!'), ('せいっ！', 'Sei!'), ('そこだっ！', 'There!'), ('でやあっ！', 'Deyaa!'), ('うおおおっ！', 'Uooh!'), ('吹き飛べえっ！', 'Fly away!'), ('砕け散れえっ！', 'Shatter!'), ('こっちだ！', 'Over here!'),
                ('うっ！', 'Ugh!'), ('くっ！', 'Kuh!'), ('ぐああっ！', 'Guaah!'), ('読めてるぜ！', 'I read you!'), ('行け、砂鷹っ！', 'Go, sand hawk!'), ('風を裂け、砂の翼よ！', 'Cut the wind, wings of sand!'),
                ('砂鷹、流星おとしっ！', 'Sand Hawk Meteor Drop!'), ('砂漠が、俺を呼んでいる！', 'The desert is calling me!'), ('砂は、決して負けない。', 'The sand never loses.'), ('すまない、相棒…', 'Sorry, partner...'),
                ('砂漠の風、見せてやる！', "I'll show you the desert wind!"), ('甘いぜっ！', 'Too slow!'), ('頼む、相棒っ！', 'Your turn, partner!'), ('いい風だった。また吹かせてくれ。', 'Good wind. Let it blow again some day.'), ('まだだ、まだ終わらない！', 'Not yet, it is not over!')],
    'jamra': [('えいっ！', 'Ei!'), ('たあっ！', 'Taa!'), ('ほらほらっ！', 'Come on, come on!'), ('それそれっ！', 'Take that, and that!'), ('燃えちゃえーっ！', 'Burn up!'), ('どりゃあーっ！', 'Doryaa!'), ('吹っ飛べーっ！', 'Blast away!'), ('上がれっ！', 'Up you go!'),
              ('きゃっ！', 'Kya!'), ('いたっ！', 'Ow!'), ('あああーっ！', 'Aaah!'), ('甘い、甘いっ！', 'Too easy!'), ('火の粉よ、舞えーっ！', 'Dance, embers!'), ('咲き誇れ、紅蓮の華ーっ！', 'Bloom in glory, crimson flower!'),
              ('紅蓮の華、乱れ咲きっ！', 'Crimson Flower, Wild Bloom!'), ('もう、止まらないよーっ！', "I can't be stopped now!"), ('楽しかった！またやろうね！', "That was fun! Let's do it again!"), ('燃え尽きちゃう…', "I'm burning out...")
              , ('全力で、燃えちゃうよ！', "I'm burning at full power!"), ('へへっ、ざんねん！', 'Hehe, too bad!'), ('お願い、手伝ってーっ！', 'Please, lend me a hand!'), ('やったあ！あたしの勝ちっ！', 'Yay! I win!'), ('まだまだ、これからだよっ！', 'We are only getting started!')],
    'ghaith': [('ふんっ！', 'Hmph!'), ('ぬんっ！', 'Nun!'), ('むんっ！', 'Mun!'), ('ぬうんっ！', 'Nuun!'), ('砕けろおっ！', 'Shatter!'), ('ぬおおおっ！', 'Nuooh!'), ('沈めえいっ！', 'Sink!'), ('どけいっ！', 'Out of my way!'),
               ('むっ！', 'Mu!'), ('ぬうっ！', 'Nuu!'), ('ぐおおっ！', 'Guooh!'), ('効かぬわっ！', 'Useless!'), ('氷牙、走れっ！', 'Ice fangs, run!'), ('凍てつく牢に、眠るがよい。', 'Sleep in the frozen cell.'),
               ('氷の牢、粉砕っ！', 'Ice prison, shatter!'), ('山が、目を覚ますぞ。', 'The mountain wakes.'), ('悪くない、戦いだった。', 'Not a bad fight.'), ('見事だ…', 'Well done...'),
               ('来い、受けて立つ。', 'Come. I will meet you.'), ('ふっ、見えておるわ。', 'Heh, I see it.'), ('頼むぞ、若いの。', 'I count on you, youngster.'), ('まだまだ、若いな。', 'Still young.'), ('この程度で、山は動かぬ！', 'A mountain does not move for this!')],
    'layl': [('しっ！', 'Shh!'), ('ふっ！', 'Fu!'), ('遅い。', 'Slow.'), ('断つ！', 'Sever!'), ('闇に沈め。', 'Sink into darkness.'), ('斬り捨てる！', 'Cut down!'), ('終わりだ！', "It's over!"), ('後ろだ。', 'Behind you.'),
             ('くっ！', 'Kuh!'), ('ちっ！', 'Tch!'), ('ぐうっ！', 'Guu!'), ('見えている。', 'I can see it.'), ('三日月、走れ！', 'Crescent, run!'), ('月のない夜を、見せてやろう。', 'I will show you a night without a moon.'),
             ('黒月、断絶。', 'Black Moon Severance.'), ('夜が、来る。', 'Night is coming.'), ('もう、夜明けは来ない。', 'Dawn will not come again.'), ('月が、落ちる…', 'The moon falls...'),
             ('静かに、終わらせる。', 'I will end this quietly.'), ('無駄だ。', 'Pointless.'), ('来い、片付ける。', 'Come. I will clear this up.'), ('つまらん。もう終わりか。', 'Dull. Is that all?'), ('…まだだ。ここからが本番だ。', '...Not yet. Now it begins.')],
    'raad': [('おらっ！', 'Ora!'), ('よっ！', 'Yo!'), ('どんっ！', 'Don!'), ('ほいっ！', 'Hoi!'), ('轟けえっ！', 'Roar!'), ('おりゃああっ！', 'Oryaaa!'), ('響けえーっ！', 'Resound!'), ('痺れろっ！', 'Go numb!'),
             ('うわっ！', 'Uwa!'), ('いてっ！', 'Ouch!'), ('ぐわああっ！', 'Guwaa!'), ('見切ったぜ！', 'Saw that coming!'), ('稲妻、連なれーっ！', 'Lightning, chain together!'), ('空よ、太鼓を鳴らせえーっ！', 'Sky, beat the drum!'),
             ('天鼓、大雷撃ーっ！', 'Sky Drum, Great Lightning Strike!'), ('血が、騒ぐぜえーっ！', 'My blood is racing!'), ('祭りは、まだまだこれからだあ！', 'The festival has only begun!'), ('音が…止んだ…', 'The sound... stopped...'),
             ('祭りの始まりだあーっ！', 'The festival begins!'), ('おっと、ざんねんっ！', 'Oops, too bad!'), ('来い、一緒に叩くぜ！', "Come on, let's strike together!"), ('はははっ！最高の祭りだったぜ！', 'Hahaha! What a festival!'), ('ははっ！燃えてきたぜ！', 'Haha! Now I am fired up!')],
    'reem': [('はいっ！', 'Hai!'), ('せやっ！', 'Seya!'), ('くるりっ！', 'Twirl!'), ('ふふっ！', 'Fufu!'), ('舞い散れっ！', 'Scatter!'), ('切り裂いてっ！', 'Slice it open!'), ('やああっ！', 'Yaaa!'), ('おいでっ！', 'Come here!'),
             ('あっ！', 'Ah!'), ('んっ！', 'Nn!'), ('きゃああっ！', 'Kyaaa!'), ('風は、つかめないわ。', "You can't catch the wind."), ('刃の風よ、巻き起これっ！', 'Wind of blades, arise!'),
             ('さあ、嵐の中で踊りましょう！', "Now, let's dance in the storm!"), ('翠嵐、旋風おとしっ！', 'Emerald Storm, Cyclone Drop!'), ('風が、歌っているわ！', 'The wind is singing!'), ('素敵な踊りだったわ。', 'It was a lovely dance.'), ('風が…止まる…', 'The wind... stops...'),
             ('ご覧あれ、風の舞を。', 'Behold the dance of the wind.'), ('ふふっ、ひらり。', 'Fufu, a light step aside.'), ('一緒に踊りましょう！', "Let's dance together!"), ('ふふっ、また踊りましょうね。', "Fufu, let's dance again."), ('まだ、舞えるわ！', 'I can still dance!')],
    'eclipse': [('滅べっ！', 'Perish!'), ('散れっ！', 'Scatter!'), ('無駄だっ！', 'Futile!'), ('ふんっ！', 'Hmph!'), ('闇に還れっ！', 'Return to darkness!'), ('喰らい尽くす！', 'I will devour all!'), ('跪けえっ！', 'Kneel!'), ('消えろっ！', 'Vanish!'),
                ('ぬっ！', 'Nu!'), ('ぐっ！', 'Gu!'), ('ぐおおおっ！', 'Guooo!'), ('愚かな。', 'Fool.'), ('影の鷹よ、喰らえっ！', 'Shadow hawk, feed!'), ('太陽は死んだ。えいえんの夜に、沈め。', 'The sun is dead. Sink into eternal night.'),
                ('皆既、日蝕っ！', 'Total eclipse!'), ('真の闇を、見よ！', 'Behold true darkness!'), ('光など、最初からなかった。', 'There never was any light.'), ('われは、影…何度でも…', 'I am shadow... again and again...'),
                ('夜を、始めよう。', 'Let the night begin.'), ('無駄だと、言ったはずだ。', 'I told you it was futile.'), ('来い、影よ。', 'Come, shadow.'), ('夜は、終わらぬ。', 'The night does not end.'), ('面白い…もっと、抗え！', 'Interesting... resist more!')],
}


def call(path, params, body=None):
    r = urllib.request.Request(URL + path + '?' + urllib.parse.urlencode(params), data=b'' if body is None else json.dumps(body).encode(), method='POST', headers={'Content-Type': 'application/json'}); return urllib.request.urlopen(r, timeout=60).read()


def speak(text, style, speed, pitch, inton):
    q = json.loads(call('/audio_query', {'speaker': style, 'text': text})); q.update(speedScale=speed, pitchScale=pitch, intonationScale=inton, prePhonemeLength=.02, postPhonemeLength=.05, volumeScale=1.0, outputSamplingRate=24000)
    wav = call('/synthesis', {'speaker': style}, q); open(os.path.join(os.environ.get('TEMP', '.'), 'vv_tmp.wav'), 'wb').write(wav)
    x, sr = sf.read(os.path.join(os.environ.get('TEMP', '.'), 'vv_tmp.wav')); return x, sr, q['kana']


def trim(x, sr):
    i = np.nonzero(np.abs(x) > .015 * np.abs(x).max())[0]; a = max(0, i[0] - int(.008 * sr)); b = min(len(x), i[-1] + int(.04 * sr)); y = x[a:b].copy(); f = min(len(y), int(.03 * sr)); y[-f:] *= np.linspace(1, 0, f) ** 2; y[:int(.002 * sr)] *= np.linspace(0, 1, int(.002 * sr)); return y


def lowpass(y, sr): return sosfilt(butter(2, 1800, 'low', fs=sr, output='sos'), y)  # the lower copy gives weight, not words


def take(text, v, key, cand):
    sp, it, _, calm = CLASS[klass(key)]; style = v['calm'] if calm else v['battle']; ds, dp, di = cand
    sp, p, it = sp * v['speed'] * ds, v['pitch'] + dp, it * v['inton'] * di
    x, sr, kana = speak(text, style, sp, p, it); raw_clip = np.abs(x).max() >= .99; x = trim(x, sr)
    if v['layer'] is not None:  # a quiet, lower copy of the same words, a little behind
        y, _, _ = speak(text, style, sp, p + v['layer'], it); y = lowpass(trim(y, sr), sr); n = max(len(x), len(y) + int(.012 * sr)); z = np.zeros(n); z[:len(x)] += x; z[int(.012 * sr):int(.012 * sr) + len(y)] += .22 * y; x = z
    x = resample_poly(x, SR, sr); x = highpass(x - x.mean(), SR, 80); x = peaking(x, SR, 3000, .8, v['presence']); x = peaking(x, SR, 5500, .9, v['presence'] / 2); x = peaking(x, SR, 300, .8, v['mud']); x = highshelf(x, SR, 6500, v['air'])  # less mud, presence for the consonants, a little air
    return to_lufs(x, SR, TARGET), raw_clip, kana


CANDS = [(1.0, 0.0, 1.0), (1.1, .025, 1.15), (.93, -.025, .9)]


def pick(text, v, key):
    best = None; sp, it, limit_s, calm = CLASS[klass(key)]; shout = klass(key) in ('light', 'hurt', 'tilt', 'dodge', 'parry')
    for c in CANDS:
        x, clipped, kana = take(text, v, key, c); m = measure(x, SR); over = max(0, m['dur'] - limit_s)
        score = 2 * m['share14'] - 1.5 * over - (.25 * m['dur'] if shout else 0) - (1 if clipped or m['tp'] > -.9 else 0)
        if best is None or score > best[0]: best = (score, x, m, kana, c)
    return best


def write_checked(path, x):
    """Writes the OGG, reads it back and, while its true peak is above -1 dBFS or its loudness is off, writes it again with less peak and corrected gain (Vorbis overshoots a little)."""
    ceil, tgt = -1.5, TARGET
    for _ in range(5):
        sf.write(path, x.astype('f4'), SR, format='OGG', subtype='VORBIS'); y, _ = sf.read(path); m = measure(y, SR)
        if m['tp'] <= -1.0 and abs(m['lufs'] - TARGET) <= .3: break
        if m['tp'] > -1.0: ceil -= m['tp'] + 1.0 + .2
        tgt += float(np.clip(TARGET - m['lufs'], -2, 2)); x = to_lufs(x, SR, tgt, ceil)
    return m


def main():
    args = [a for a in sys.argv[1:]]; rep = None
    if '--report' in args: i = args.index('--report'); rep = args[i + 1]; del args[i:i + 2]
    report = {}; count = 0
    for fid, v in V.items():
        if args and fid not in args: continue
        d = os.path.join(ROOT, fid); os.makedirs(d, exist_ok=True); assert len(S[fid]) == len(KEYS), fid
        for key, (line, _) in zip(KEYS, S[fid]):
            score, x, m, kana, c = pick(line, v, key); m = write_checked(os.path.join(d, key + '.ogg'), x); count += 1
            report[f'{fid}/{key}'] = dict(text=line, kana=kana, take=c, **{k: float(val) for k, val in m.items()}); print(fid, key, line, kana, c, f"{m['dur']:.2f}s {m['lufs']:.1f} LUFS tp {m['tp']:.1f} share {m['share14']:.2f}", flush=True)
    if rep: json.dump(report, open(rep, 'w'), ensure_ascii=False, indent=1)
    if not args: write_script()
    print(count, 'clips')


def write_script():
    credits = ', '.join(f"VOICEVOX:{v['credit']}" for v in V.values())
    with open(os.path.join(ROOT, 'VOICE_SCRIPT_JP.md'), 'w', encoding='utf8', newline='\n') as f:
        f.write('# Japanese voice script\n\nGenerated by `tools/gen_vo_vv.py`. The shipped clips are spoken by VOICEVOX voices (see ASSETS.md); every line is original to this game.\n'
                f'Credits shown in the game: {credits}, VOICEVOX (https://voicevox.hiroshiba.jp/term/).\n\n## Replacing a clip (studio or another voice)\n\n'
                '1. Record or generate the line below and export it as Ogg Vorbis, mono, 44.1 or 48 kHz, about -16 LUFS, true peak below -1 dB, with no silence before the first sound.\n'
                '2. Save it over `audio/vo/<folder>/<clip>.ogg` with the same file name. Godot re-imports it; no code or scene changes.\n'
                '3. Running the generator again overwrites the folders you name, so name only the fighters you still want synthetic: `python tools/gen_vo_vv.py jamra reem`.\n\n'
                'Lengths: light attacks under 0.5 s, heavy under 0.9 s, hurt under 0.7 s, ultimate lines under 3.5 s. Mouths: one per side; hurt, attack and dodge lines are rate limited in `Scripts/Audio/VoiceManager.cs`.\n')
        for fid, v in V.items():
            f.write(f"\n## {v['name']} (`{fid}`), voice VOICEVOX:{v['credit']}\n\n{v['actor']}\n\n| Clip | When | Line | Meaning |\n| --- | --- | --- | --- |\n"); f.writelines(f'| `{k}` | {w} | {l} | {m} |\n' for k, w, (l, m) in zip(KEYS, WHEN, S[fid]))


if __name__ == '__main__': main()
