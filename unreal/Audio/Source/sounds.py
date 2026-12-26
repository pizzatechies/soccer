"""Builds Export/*.wav from real recordings. Every sound here was recorded with a microphone; nothing is synthesised.

  python sounds.py fetch    get the recordings into Source/raw (git-ignored), and check them
  python sounds.py          build every sound
  python sounds.py web      then make the small MP3s for the web and phone game, in public/sounds

Needs numpy, scipy and ffmpeg. The recordings and their licences are listed in ../sources.json.
"""
import hashlib, json, os, re, subprocess, sys, urllib.request, wave
import numpy as np
from scipy.signal import butter, resample_poly, sosfiltfilt

HERE = os.path.dirname(os.path.abspath(__file__))
RAW, OUT = os.path.join(HERE, 'raw'), os.path.join(HERE, '..', 'Export')
SR = 48000
_cache = {}


def fetch():
    os.makedirs(RAW, exist_ok=True)
    for r in json.load(open(os.path.join(HERE, '..', 'sources.json'), encoding='utf8'))['recordings']:
        path = os.path.join(RAW, r['page'].split('/')[-2] + '.mp3')
        if not os.path.exists(path):
            q = urllib.request.Request(r['file'], headers={'User-Agent': 'Mozilla/5.0'})
            with urllib.request.urlopen(q) as a, open(path, 'wb') as b:
                b.write(a.read())
        got = hashlib.sha256(open(path, 'rb').read()).hexdigest()
        print(os.path.basename(path), 'ok' if got == r['sha256'] else 'CHANGED: listen to it before you use it')


# ------------------------------------------------------------------ tools
def cut(number, start=0., end=None):
    """Part of a recording, in seconds, as stereo."""
    if number not in _cache:
        raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', os.path.join(RAW, f'{number}.mp3'), '-ac', '2', '-ar', str(SR), '-f', 'f32le', '-'],
                             capture_output=True, check=True).stdout
        _cache[number] = np.frombuffer(raw, np.float32).reshape(-1, 2).astype(float)
    x = _cache[number]
    return x[int(start * SR):None if end is None else int(end * SR)].copy()


def mono(x):
    return x.mean(1, keepdims=True)


def fade(x, a=.002, b=.03):
    n, m = max(1, int(a * SR)), max(1, int(b * SR))
    x = x.copy()
    x[:n] *= np.sin(np.linspace(0, np.pi / 2, n))[:, None] ** 2
    x[-m:] *= np.cos(np.linspace(0, np.pi / 2, m))[:, None] ** 2
    return x


def attack(x, before=.004, over=.12):
    """Cuts the quiet before the sound's own start: where it first goes over this share of its peak."""
    e = np.abs(x).max(1)
    return x[max(0, int(np.argmax(e > e.max() * over)) - int(before * SR)):]


def dies_away(x, db=-46):
    """Cuts the end once the sound has died away."""
    e = np.sqrt(np.convolve((x ** 2).mean(1), np.ones(960) / 960, 'same'))
    return x[:int(np.nonzero(e > e.max() * 10 ** (db / 20))[0][-1]) + 960]


def passes(x, low=None, high=None):
    if low: x = sosfiltfilt(butter(2, low, 'high', fs=SR, output='sos'), x, 0)
    if high: x = sosfiltfilt(butter(2, high, 'low', fs=SR, output='sos'), x, 0)
    return x


def pitch(x, times):
    """Plays it faster (above 1: higher and shorter) or slower."""
    return resample_poly(x, 1000, int(round(times * 1000)), axis=0)


def gain(x, db):
    return x * 10 ** (db / 20)


def peak(x, db=-3.):
    return x * 10 ** (db / 20) / np.abs(x).max()


def strike(x, loud, top=-1.5):
    """Brings a short sound's loudest 50 ms to a loudness, so that every version of it hits as hard."""
    n = min(len(x), SR // 20)
    e = np.convolve((x ** 2).mean(1), np.ones(n) / n, 'valid').max()
    whole = np.sqrt((x ** 2).mean())
    return level(x, loud + 20 * np.log10(whole / np.sqrt(e)), top)


def level(x, rms, top=-1.5):
    """Brings it to a loudness, rounding off the few peaks that go above top."""
    x = x * 10 ** (rms / 20) / np.sqrt((x ** 2).mean())
    t = 10 ** (top / 20)
    knee = t * .7
    a = np.abs(x)
    return np.where(a > knee, np.sign(x) * (knee + (t - knee) * np.tanh((a - knee) / (t - knee))), x)


def mix(*parts):
    """(sound, start in seconds) pairs on top of each other."""
    n = max(len(x) + int(t * SR) for x, t in parts)
    out = np.zeros((n, max(x.shape[1] for x, _ in parts)))
    for x, t in parts:
        i = int(t * SR)
        out[i:i + len(x)] += x
    return out


def loop(x, seconds):
    """A loop without a seam: the end blends into the start."""
    n = int(seconds * SR)
    w = np.linspace(0, np.pi / 2, n)[:, None]
    body = x[:-n].copy()
    body[:n] = x[:n] * np.sin(w) + x[-n:] * np.cos(w)
    return body


def many(x, people, seed, spread=.12, tune=.07):
    """A small crowd made big: the same voices again and again, each time a little higher, lower, later and from elsewhere."""
    rng = np.random.default_rng(seed)
    parts = []
    for _ in range(people):
        y = mono(pitch(x, 1 + rng.uniform(-tune, tune)))
        side = rng.uniform(.1, .9)
        parts.append((np.hstack([y * np.cos(side * np.pi / 2), y * np.sin(side * np.pi / 2)]), rng.uniform(0, spread)))
    return mix(*parts)


def far(x, seed, seconds=1.6, wet=.5):
    """Throws the sound around a stadium, using the noise of a real crowd as the echo's texture."""
    n = int(seconds * SR)
    rng = np.random.default_rng(seed)
    at = rng.uniform(100, 300)
    tail = cut(829454, at, at + seconds)[:n] * np.exp(-np.linspace(0, 7, n))[:, None]
    tail = passes(tail, 200, 4500)
    size = len(x) + n
    y = np.fft.irfft(np.fft.rfft(x, size, 0) * np.fft.rfft(tail, size, 0), size, 0)
    y *= np.sqrt((x ** 2).mean() / (y[:len(x)] ** 2).mean())
    return mix((x * (1 - wet), 0), (y * wet, .02))


# ------------------------------------------------------------------ the sounds
def crowd():
    yield 'Crowd_Calm', level(loop(cut(829456, 150, 190), 5), -23)
    yield 'Crowd_Excited', level(loop(cut(829454, 271, 298.5), 4), -18)
    yield 'Crowd_Clap', level(fade(cut(353418, 26.9, 37.7), .3, .8), -17)
    yield 'Crowd_Applause', level(loop(cut(57587, .1, 5.8), .8), -18)
    yield 'Crowd_Goal_01', level(fade(cut(353418, 12.4, 26.4), .05, 4), -14)
    yield 'Crowd_Goal_02', level(fade(cut(353418, 46.7, 58.5), .05, 4), -14)
    yield 'Crowd_Goal_03', level(fade(cut(528799, 3.6, 20), .15, 5), -14)
    yield 'Crowd_Goal_04', level(fade(cut(829454, 251.5, 266), .05, 4), -14)
    yield 'Crowd_Cheer_01', level(fade(cut(829453, 6.9, 12.8), .05, 1.5), -15)
    yield 'Crowd_Cheer_02', level(fade(cut(829453, 14.6, 20.3), .1, 1.2), -15)
    yield 'Crowd_Cheer_03', level(fade(cut(829453, 21.9, 28.4), .05, 2), -15)
    # A studio audience's "ooh", many times over, on top of a full stadium's own reaction.
    under = [cut(829453, 0, 5.2), cut(829456, 25.4, 30.4), cut(829456, 45.8, 50.8), cut(829456, 109.7, 114.7)]
    for i, (a, b) in enumerate([(0, 1.65), (5.95, 7.7), (11.2, 13.1), (18.1, 20.4)]):
        voices = far(many(passes(cut(264499, a, b), 120, 5000), 14, i), i)
        both = mix((level(voices, -16), .08), (gain(level(fade(under[i], .1, 2.5), -16), -5), 0))
        yield f'Crowd_Ooh_{i + 1:02d}', level(fade(both[:int(4.4 * SR)], .02, 1.6), -16)


def ball():
    close, thump, thump2 = attack(mono(cut(555042, 0, .5))), attack(mono(cut(813402, .5, 1.2))), attack(mono(cut(813402, 1.9, 2.6)))
    hall, small = attack(mono(cut(418552, .78, 1.3))), attack(mono(cut(261267, 0, .3)))
    kicks = [close, thump, thump2, hall, small]
    for i, k in enumerate(kicks):
        yield f'Kick_{i + 1:02d}', strike(fade(dies_away(k, -50), .001, .04), -16, -3)
    # Full power: the snap of the boot from one kick, the thump of the ball from another, both slowed a touch.
    for i, (snap, low, t) in enumerate([(close, thump, .93), (thump2, close, .88)]):
        body = passes(pitch(low, t), None, 380)
        yield f'Kick_Hard_{i + 1:02d}', peak(fade(dies_away(mix((peak(snap, -5), 0), (peak(body, -1), .001)), -40), .001, .05), -1.5)
    for i, (a, b) in enumerate([(3.08, 3.5), (6.45, 6.85), (9.23, 9.6), (9.83, 10.2)]):
        yield f'Bounce_{i + 1:02d}', strike(fade(dies_away(attack(mono(cut(154786, a, b)), over=.4), -34), .001, .06), -18, -4)
    # A goal's net is bigger and heavier than a basket's: slower, with the ball's thump in it and a real goal net on top.
    real = passes(attack(mono(cut(813410, 1.3, 1.95))), 700)
    for i, (a, b, t) in enumerate([(5.0, 5.6, .74), (1.6, 2.1, .66), (4.1, 4.6, .7)]):
        swish = attack(mono(cut(518048, a, b)))
        x = mix((peak(pitch(swish, t), -3), 0), (peak(pitch(swish, t * .8), -11), .07), (peak(pitch(real, .9 + .1 * i), -10), .015), (peak(passes(thump, None, 250), -12), 0))
        yield f'Net_{i + 1:02d}', peak(fade(dies_away(x, -38), .001, .12), -3)
    pipe, pole = attack(mono(cut(244983, 0, 1.0))), attack(mono(cut(57918, 0, 1.15)))
    for i, (a, b, down) in enumerate([(1., .92, -9), (1.09, 1.05, -7), (.93, .84, -10)]):
        x = mix((peak(pitch(pipe, a), -3), 0), (peak(passes(pitch(pole, b), 250), down), .001), (peak(passes(close, None, 700), -6), 0))
        yield f'Post_{i + 1:02d}', peak(fade(dies_away(x, -42), .001, .25), -2)


def players():
    catches = [attack(mono(cut(432502, a, a + .4))) for a in (.45, 1.42, 2.38, 4.45, 9.48, 3.46, 5.55, 8.54)]
    for i, c in enumerate(catches[:5]):
        yield f'Glove_{i + 1:02d}', peak(fade(dies_away(c, -34), .001, .04), -4)
    for i, c in enumerate(catches[5:]):
        low = passes(attack(mono(cut(813402, .5, 1.0))), None, 320)
        yield f'Parry_{i + 1:02d}', peak(fade(dies_away(mix((peak(pitch(c, .86), -4), 0), (peak(pitch(low, 1.1 - .08 * i), -7), 0)), -36), .001, .05), -4)
    run = mono(cut(556042, 21, 30.4))
    env = np.sqrt(np.convolve((passes(run, 200)[:, 0]) ** 2, np.ones(960) / 960, 'same'))
    steps, i = [], 0
    while i < len(env) - SR // 3:
        if env[i] > env.max() * .12:
            steps.append(run[max(0, i - 480):i + int(.26 * SR)])
            i += int(.3 * SR)
        else:
            i += 96
    steps.sort(key=lambda s: -np.sqrt((s ** 2).mean()))
    for i, s in enumerate(steps[:8]):
        yield f'Step_{i + 1:02d}', strike(fade(attack(s, over=.5)[:SR // 5], .002, .07), -20, -3)
    for i, a in enumerate((48.6, 51.0, 54.65)):
        yield f'Slide_{i + 1:02d}', peak(fade(attack(mono(cut(556042, a, a + .75)), over=.25), .004, .25), -5)
    yield 'Fall_01', peak(fade(attack(mono(cut(504626, .33, 1.5))), .002, .2), -3)
    yield 'Fall_02', peak(fade(attack(passes(mono(cut(417994, .2, 1.5)), 45)), .002, .2), -3)


def whistle():
    def blow(a, b):
        return fade(attack(passes(mono(cut(568995, a, b)), 900)), .003, .04)
    yield 'Whistle_Short_01', peak(blow(3.66, 3.88), -4)
    yield 'Whistle_Short_02', peak(blow(.74, 1.45), -4)
    yield 'Whistle_Long_01', peak(fade(attack(passes(mono(cut(218318, .05, 2.6)), 900)), .003, .4), -4)
    yield 'Whistle_Long_02', peak(blow(12.69, 13.75), -4)
    yield 'Whistle_End', peak(mix((peak(blow(3.9, 4.7), -4), 0), (peak(blow(9.45, 10.1), -4), 1.0), (peak(blow(12.69, 13.75), -4), 1.85)), -4)


def write(name, x):
    x = np.clip(x, -1, 1)
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(x.shape[1]); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).round().astype('<i2').tobytes())


def web():
    """Small MP3s for the web and phone game: the sounds and the number of versions its own list asks for."""
    out = os.path.join(HERE, '..', '..', '..', 'public', 'sounds')
    listed = open(os.path.join(HERE, '..', '..', '..', 'src', 'game', 'sounds.ts'), encoding='utf8').read()
    os.makedirs(out, exist_ok=True)
    for name, n, extra in re.findall(r'^  (\w+): \{ files: (\d+), db: -?\d+(, loop)?', listed, re.M):
        for one in [name] if n == '1' else [f'{name}_{i + 1:02d}' for i in range(int(n))]:
            with wave.open(os.path.join(OUT, one + '.wav')) as w:
                ch = w.getnchannels()
                x = np.frombuffer(w.readframes(w.getnframes()), '<i2').reshape(-1, ch)
            if extra:  # the loop's end before it and its start after it, so that MP3's padding never falls inside the loop
                x = np.vstack([x[-int(.15 * SR):], x, x[:int(.3 * SR)]])
            subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 's16le', '-ar', str(SR), '-ac', str(ch), '-i', '-', '-map_metadata', '-1', '-fflags', '+bitexact',
                            '-b:a', '80k' if ch == 2 else '64k', os.path.join(out, one + '.mp3')], input=x.tobytes(), check=True)


if __name__ == '__main__':
    if sys.argv[1:] == ['fetch']:
        sys.exit(fetch())
    if sys.argv[1:] == ['web']:
        sys.exit(web())
    os.makedirs(OUT, exist_ok=True)
    for part in (crowd, ball, players, whistle):
        for name, x in part():
            write(name, x)
            print(f'{name:18} {len(x) / SR:6.2f} s  peak {20 * np.log10(np.abs(x).max()):6.1f}  level {20 * np.log10(np.sqrt((x ** 2).mean())):6.1f} dB')
