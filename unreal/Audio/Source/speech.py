"""Records ../lines.json with two open speech models, on this machine and for free. Nobody's real voice is copied.

  python speech.py voices <kokoro folder>        makes the four voices in Source/voices (needs kokoro-onnx, pyworld, soundfile)
  python speech.py lines <chatterbox folder> [name ...]   records every line that is missing or has changed, or the ones named
  python speech.py web                           makes the small MP3s for the web and phone game, in public/speech (needs ffmpeg)

Kokoro (Apache 2.0) invents each voice: a blend of its own, speaking evenly. We raise its pitch and brightness for a voice that is
speaking up. Chatterbox (MIT) then says the lines in that voice, with as much excitement as the words in brackets ask for. A speech
recogniser checks every take; the best of up to six is kept (twelve for a single word). Chatterbox hides a watermark in what it makes that marks it as computer
speech; we leave it in.

  <kokoro folder>      model.onnx and voices/*.bin from huggingface.co/onnx-community/Kokoro-82M-v1.0-ONNX
  <chatterbox folder>  ve, t3_cfg and s3gen .safetensors and tokenizer.json from huggingface.co/ResembleAI/chatterbox
"""
import difflib, json, os, re, subprocess, sys, time, wave
# Otherwise every new sentence length leaves half a gigabyte behind.
for k, v in dict(TQDM_DISABLE='1', ONEDNN_PRIMITIVE_CACHE_CAPACITY='64', MALLOC_ARENA_MAX='2', MALLOC_TRIM_THRESHOLD_='100000').items(): os.environ.setdefault(k, v)
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
VOICES, OUT, TAKES = os.path.join(HERE, 'voices'), os.path.join(HERE, '..', 'Speech'), os.path.join(HERE, '..', 'speech.json')
SR = 24000
# voice: what it is mixed from, how much higher than that it speaks (1 = the same), and how easily it gets excited
CAST = {'commentator': ({'bm_george': .7, 'bm_fable': .3}, 1.0, 1.0), 'player_a': ({'bm_daniel': .65, 'am_puck': .35}, 1.12, 1.0),
        'player_b': ({'bm_lewis': .6, 'am_michael': .4}, .97, .8), 'keeper': ({'am_fenrir': .7, 'bm_lewis': .3}, .95, .7)}
# how they speak: pitch, liveliness of the melody, brightness in dB per octave
MANNER = {'calm': (1.0, 1.0, 0), 'lively': (1.12, 1.2, 1), 'loud': (1.45, 1.25, 3)}
# the words in brackets: manner, excitement, how closely it keeps the voice's pace
STYLE = {'plain': ('lively', .7, .45), 'excited': ('loud', 1.1, .35), 'surprised': ('loud', 1.2, .35), 'shouting': ('loud', 1.6, .3),
         'angry': ('loud', 1.5, .3), 'sad': ('calm', .4, .5), 'frustrated': ('lively', .9, .4)}
# how much higher than when it talks a voice has to be, or the take is too tame
HIGHER = {'excited': 1.2, 'surprised': 1.15, 'shouting': 1.4, 'angry': 1.3}
SCRIPT = {'calm': 'Good evening, and welcome. The floodlights are on, the pitch looks perfect, and both teams are ready for a lovely game.',
          'loud': 'Oh, what a strike! What a goal! He has done it again! The whole stadium is on its feet! Unbelievable!'}


def save(path, x):
    with wave.open(path, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())


def pitch(x):
    import pyworld as pw
    f, _ = pw.harvest(x.astype(float), SR, f0_floor=60, f0_ceil=700); f = f[f > 0]
    return round(float(np.median(f))) if len(f) else 0


def speak_up(y, up, wide, bright):
    """The same throat, speaking up: higher, with more melody, and brighter."""
    import pyworld as pw
    y = y.astype(float); f, t = pw.harvest(y, SR, f0_floor=60, f0_ceil=500); f = pw.stonemask(y, f, t, SR); sp, ap = pw.cheaptrick(y, f, t, SR), pw.d4c(y, f, t, SR)
    mid = np.exp(np.log(f[f > 0]).mean()); f = np.where(f > 0, mid * up * (np.maximum(f, 1) / mid) ** wide, 0)
    octave = np.clip(np.log2(np.maximum(np.linspace(0, SR / 2, sp.shape[1]), 1) / 500), 0, 2.5)
    y = pw.synthesize(f, sp * 10 ** (bright * octave / 10), ap, SR); return y * .7 / np.abs(y).max()


def voices(folder):
    from kokoro_onnx import Kokoro
    names = sorted({n for mix, *_ in CAST.values() for n in mix}); raw = {n: np.fromfile(os.path.join(folder, 'voices', n + '.bin'), np.float32).reshape(-1, 1, 256) for n in names}
    np.savez(os.path.join(folder, 'voices.npz'), **raw); k = Kokoro(os.path.join(folder, 'model.onnx'), os.path.join(folder, 'voices.npz')); os.makedirs(VOICES, exist_ok=True)
    for who, (mix, up, _) in CAST.items():
        own = sum(raw[n] * w for n, w in mix.items())
        for manner, (p, wide, bright) in MANNER.items():
            y, _ = k.create(SCRIPT['loud' if manner == 'loud' else 'calm'], voice=own, speed=1.1 if manner == 'loud' else 1.0, lang='en-gb')
            y = speak_up(np.asarray(y), up * p, wide, bright); save(os.path.join(VOICES, f'{who}_{manner}.wav'), y); print(who, manner, round(len(y) / SR, 1), 's, pitch', pitch(y))


# ---------------------------------------------------------------- the lines
def words(t):
    t = re.sub(r'\[.*?\]', '', t).lower().replace('-', ' ')
    for a, b in (("it's", 'it is'), ("that's", 'that is'), ("there's", 'there is'), ("they're", 'they are'), ("i'm", 'i am'), ("i've", 'i have'), ("don't", 'do not'), ("what's", 'what is'), ("they've", 'they have'), ("they'll", 'they will'), ("couldn't", 'could not'), ('ten', '10'), ('three', '3'), ('one', '1'), ('won', '1'), ('harbor', 'harbour')): t = re.sub(rf'\b{a}\b', b, t)
    return re.sub(r'[^a-z0-9 ]', '', t).split()


def alike(want, heard):
    """1 if the recogniser heard exactly the words of the line. Compared by letters, so that "gathered" and "gather" are nearly the same."""
    a, b = ''.join(words(want)), ''.join(words(heard)); return round(difflib.SequenceMatcher(None, a, b, autojunk=False).ratio(), 2)


def tidy(x, last=None):
    """Cut to the speech (and to the end of its last word, if known), set to one loudness, peaks held back, soft ends."""
    from scipy import ndimage, signal
    if last: x = x[:round((last + .22) * SR)]
    x = signal.sosfiltfilt(signal.butter(2, 80, 'high', fs=SR, output='sos'), x); e = np.sqrt(ndimage.uniform_filter1d(x ** 2, 480)); on = np.flatnonzero(e > e.max() * .04)
    x = x[max(0, on[0] - round(.03 * SR)):on[-1] + round(.09 * SR)].copy()
    for _ in range(3):
        p = np.array([np.mean(x[i:i + 1200] ** 2) for i in range(0, max(1, len(x) - 1200), 600)]); x *= 10 ** ((-18 - 10 * np.log10(np.mean(p[p >= np.median(p)]))) / 20)
        peak = ndimage.maximum_filter1d(np.abs(x), 241); x *= ndimage.uniform_filter1d(np.minimum(1, .8 / np.maximum(peak, 1e-9)), 241)
    n = round(.008 * SR); x[:n] *= np.linspace(0, 1, n); m = round(.05 * SR); x[-m:] *= np.linspace(1, 0, m); return x


class Booth:
    """The two models: one speaks, the other listens."""
    def __init__(self, folder):
        import logging, warnings, torch
        warnings.filterwarnings('ignore'); logging.disable(logging.WARNING); self.torch = torch
        from chatterbox.tts import ChatterboxTTS
        from faster_whisper import WhisperModel
        self.m = m = ChatterboxTTS.from_local(folder, 'cpu'); m.DEC_COND_LEN = 6 * m.sr; assert m.sr == SR
        say, flow = m.t3.inference, m.s3gen.flow_inference                       # half the digits: a third faster, and no difference to hear
        def short(f):
            def run(*a, **k):
                with torch.autocast('cpu', dtype=torch.bfloat16): r = f(*a, **k)
                return r.float() if r.is_floating_point() else r
            return run
        m.t3.inference, m.s3gen.flow_inference = short(lambda **k: say(**{**k, 'max_new_tokens': self.most})), short(flow)
        self.ear = WhisperModel('small.en', device='cpu', compute_type='int8', cpu_threads=2); self.conds = {}
    def talks(self, voice):
        """The pitch it talks at, a little below the lively voice it is given."""
        with wave.open(os.path.join(VOICES, voice + '_lively.wav')) as w: return .97 * pitch(np.frombuffer(w.readframes(w.getnframes()), '<i2') / 32768)
    def say(self, voice, text, seed):
        s = re.match(r'\[(\w+)', text); manner, much, pace = STYLE[s[1] if s else 'plain']; key = voice, manner
        if key not in self.conds: self.m.prepare_conditionals(os.path.join(VOICES, f'{voice}_{manner}.wav')); self.conds[key] = self.m.conds
        self.most = round(25 * (1.8 + len(text) * .12))                          # it can ramble on for 40 seconds: 25 of these are one
        self.m.conds = self.conds[key]; self.torch.manual_seed(seed); np.random.seed(seed)
        return self.m.generate(re.sub(r'\[.*?\]\s*', '', text), exaggeration=much * CAST[voice][2], cfg_weight=pace, temperature=.8)[0].float().numpy().astype(float)
    def hear(self, x):
        from scipy.signal import resample_poly
        y = np.concatenate([np.zeros(4000), resample_poly(x, 2, 3), np.zeros(4000)]).astype(np.float32); s = list(self.ear.transcribe(y, language='en', beam_size=3, initial_prompt='Shouting on a football pitch.' if len(x) < 1.6 * SR else None, condition_on_previous_text=False, word_timestamps=True)[0])
        w = [w for a in s for w in a.words or ()]; return ' '.join(a.text.strip() for a in s), (w[-1].end - .25 if w else None)


booth = None
def open_booth(folder, threads):
    global booth
    import torch
    torch.set_num_threads(threads); booth = Booth(folder)


def record(job):
    """The best of up to six takes of one line, or twelve of a very short one."""
    name, voice, text, first = job; plain = re.sub(r'\[.*?\]\s*', '', text); best = None; t0 = time.time()
    how = re.match(r'\[(\w+)', text); least = HIGHER.get(how[1] if how else '', 0) * booth.talks(voice)
    for seed in range(first, first + (12 if len(plain) < 14 else 6)):                        # a single shouted word goes wrong more often
        x = booth.say(voice, text, seed)
        if len(x) < .2 * SR: continue
        heard, last = booth.hear(x); y = tidy(x, last if last and last > .3 else None); s = len(y) / SR; m = alike(text, heard)
        score = m - (0 if .28 + len(plain) * .03 < s < 1.2 + len(plain) * .1 else .5)
        if words(heard)[:1] != words(text)[:1]: score -= .06                                    # it likes to start with a "Yo!"
        high = pitch(y); score -= .06 + .3 * (1 - high / least) if high < least else 0
        if best is None or score > best[0]: best = score, y, dict(text=text, heard=heard, match=m, pitch=high, seconds=round(s, 2), seed=seed)
        if score >= .95: break
    return name, best[1], best[2], round(time.time() - t0)


def lines(folder, only=()):
    from multiprocessing import get_context
    with open(os.path.join(HERE, '..', 'lines.json'), encoding='utf8') as f: groups = json.load(f)['groups']
    want = {f"{g['id']}_{i + 1:02d}": (g['voice'], t) for g in groups for i, t in enumerate(g['lines'])}; clips = {}; os.makedirs(OUT, exist_ok=True)
    if os.path.exists(TAKES):
        with open(TAKES, encoding='utf8') as f: clips = json.load(f)['clips']
    for n in os.listdir(OUT):
        if n[:-4] not in want: os.remove(os.path.join(OUT, n))
    path = lambda n: os.path.join(OUT, n + '.wav'); todo = [n for n in want if (n in only if only else clips.get(n, {}).get('text') != want[n][1] or not os.path.exists(path(n)))]
    if not todo: return print('Every line is recorded.')
    # A line named by hand gets takes it hasn't had before. Two booths side by side get more done than one: each needs about 5 GB of memory.
    jobs = [(n, *want[n], 100 * (clips.get(n, {}).get('seed', 0) // 100 + 1) if only else 1) for n in todo]; booths = min(int(os.environ.get('BOOTHS', 2)), len(jobs))
    with get_context('spawn').Pool(booths, open_booth, (folder, max(1, (os.cpu_count() or 4) // booths)), maxtasksperchild=25) as pool:
        for i, (n, y, c, took) in enumerate(pool.imap_unordered(record, jobs)):
            save(path(n), y); clips[n] = c
            with open(TAKES, 'w', encoding='utf8') as f:
                json.dump(dict(about='What was recorded for each line by Source/speech.py: the words, what a speech recogniser heard, how well the two match, the median pitch in Hz.', clips={k: clips[k] for k in want if k in clips}), f, ensure_ascii=False, indent=1); f.write('\n')
            print(f'{i + 1}/{len(todo)} {n} {took}s take {c["seed"]} match {c["match"]} {c["pitch"]}Hz "{c["heard"]}"', flush=True)


def web():
    """48 kbit/s and no header, so that the game can tell a line's length from the size of its file."""
    out = os.path.join(HERE, '..', '..', '..', 'public', 'speech'); os.makedirs(out, exist_ok=True); names = {n[:-4] for n in os.listdir(OUT)}
    for n in os.listdir(out):
        if n[:-4] not in names: os.remove(os.path.join(out, n))
    for n in sorted(names): subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', os.path.join(OUT, n + '.wav'), '-map_metadata', '-1', '-fflags', '+bitexact', '-write_xing', '0', '-id3v2_version', '0', '-b:a', '48k', os.path.join(out, n + '.mp3')], check=True)


if __name__ == '__main__':
    if sys.argv[1] == 'web': web()
    elif sys.argv[1] == 'voices': voices(sys.argv[2])
    else: lines(sys.argv[2], sys.argv[3:])
