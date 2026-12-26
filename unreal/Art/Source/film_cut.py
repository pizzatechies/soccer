"""
Puts the demo video together: the shots of film.py, the end card, and the sound from ../../Audio/Export at the volumes in sounds.json.

  python film_cut.py <folder with one folder of frames per shot> <out.mp4>
"""
import json, os, subprocess, sys, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage, signal
from tex_common import HERE, font

FPS, RATE, SIZE = 24, 48000, (1280, 720)
AUDIO = os.path.join(HERE, '..', '..', 'Audio')
# shot, first frame, frames. The kick is cut before the ball arrives, the wall and the dive follow in slow motion, and the whole kick comes back as the replay.
CUT = [('bowl', 0, 67), ('eyes', 0, 43), ('kick', 0, 35), ('wall', 0, 48), ('dive', 0, 58), ('joy', 0, 72), ('kick', 18, 42), ('card', 0, 72)]
START = np.cumsum([0] + [n for _, _, n in CUT]) / FPS; LENGTH = float(START[-1])
BOWL, EYES, KICK, WALL, DIVE, JOY, REPLAY, CARD, _ = (float(t) for t in START)
with open(os.path.join(HERE, 'film.json'), encoding='utf8') as f: IN = next(e['time'] for e in json.load(f)['events'] if e['kind'] == 'netHit')
STRIKE = KICK + .82; NET = DIVE + (IN - .62) / .40; AGAIN = REPLAY + .82 - 18 / FPS                                     # as the shots in film.py are timed

# ---------------------------------------------------------------- pictures
def card(i, last):
    """The end card over the last picture, which sinks into the dark."""
    k = min(1, i / 14); ease = k * k * (3 - 2 * k); back = Image.blend(last, last.filter(ImageFilter.GaussianBlur(14)), ease)
    back = Image.blend(back, Image.new('RGB', SIZE, '#070C24'), .80 * ease); top = Image.new('RGBA', SIZE, (0, 0, 0, 0)); d = ImageDraw.Draw(top)
    big, small, tiny = font(800, 168), font(600, 38), font(500, 24); w = d.textlength('SWERVE FC', font=big); x = (SIZE[0] - w) / 2
    d.text((x, 190), 'SWERVE FC', font=big, fill='#F4F6F0')
    run = min(1, max(0, (i - 6) / 14)); run = 1 - (1 - run) ** 3
    d.polygon([(x + 12, 392), (x + 12 + (w - 14) * run, 392), (x + 6 + (w - 14) * run, 402), (x + 6, 402)], fill='#FFC933')
    logo = Image.open(os.path.join(HERE, '..', '..', '..', 'art', 'PizzaLogo.png')).convert('RGBA'); logo.thumbnail((150, 150), Image.LANCZOS)
    text = 'Powered by Pizza Technologies'; tw = d.textlength(text, font=small); left = int((SIZE[0] - 150 - 26 - tw) / 2)
    top.alpha_composite(logo, (left, 448)); d.text((left + 176, 500), text, font=small, fill='#F4F6F0')
    note = "Look preview, rendered from the game's own models. Not gameplay footage."; d.text(((SIZE[0] - d.textlength(note, font=tiny)) / 2, 664), note, font=tiny, fill='#AEB6D6')
    top.putalpha(top.getchannel('A').point(lambda v: int(v * min(1, max(0, (i - 3) / 10))))); out = back.convert('RGBA'); out.alpha_composite(top); return out.convert('RGB')
def tag(im):
    """The word REPLAY in the corner."""
    d = ImageDraw.Draw(im, 'RGBA'); f = font(700, 34); w = d.textlength('REPLAY', font=f)
    d.polygon([(48, 40), (92 + w, 40), (80 + w, 88), (36, 88)], fill=(7, 12, 36, 215)); d.polygon([(36, 40), (48, 40), (36, 88), (24, 88)], fill='#FFC933'); d.text((62, 43), 'REPLAY', font=f, fill='#F4F6F0'); return im
def pictures(folder):
    last = None; n = 0; total = round(LENGTH * FPS)
    for c, (shot, first, count) in enumerate(CUT):
        for i in range(count):
            im = card(i, last) if shot == 'card' else Image.open(os.path.join(folder, shot, f'{shot}_{first + i:04d}.png')).convert('RGB')
            if shot != 'card': last = im.copy()
            if c == 6: im = tag(im)
            k = min(1, (n + 1) / 12, (total - n) / 12); n += 1
            yield Image.blend(Image.new('RGB', SIZE), im, k) if k < 1 else im

# ---------------------------------------------------------------- sound
with open(os.path.join(AUDIO, 'sounds.json'), encoding='utf8') as f: LEVEL = {s.get('id') or s.get('name'): s['volume'] for s in json.load(f)['sounds']}
def sound(name):
    with wave.open(os.path.join(AUDIO, 'Export', name + '.wav')) as w: x = np.frombuffer(w.readframes(w.getnframes()), '<i2').reshape(-1, w.getnchannels()) / 32768
    return np.repeat(x, 2, 1) if x.shape[1] == 1 else x
N = round(LENGTH * RATE); T = np.arange(N) / RATE
def curve(*keys): return np.interp(T, *zip(*[(t, 10 ** (db / 20) if db > -60 else 0) for t, db in keys]))
class Track:
    def __init__(self): self.x = np.zeros((N, 2))
    def put(self, name, at, db=0.0, pan=0.0, start=0.0, fade=.004, out=.004):
        s = sound(name)[round(start * RATE):].copy(); n, a = len(s), round(at * RATE); s *= 10 ** ((LEVEL[name if name in LEVEL else name.rsplit('_', 1)[0]] + db) / 20) * np.array((min(1, 1 - pan), min(1, 1 + pan)))
        up, down = min(n, round(fade * RATE)), min(n, round(out * RATE)); s[:up] *= np.linspace(0, 1, up)[:, None]; s[n - down:] *= np.linspace(1, 0, down)[:, None]
        if a < 0: s, a = s[-a:], 0
        s = s[:N - a]; self.x[a:a + len(s)] += s
    def say(self, name, at, db=0.0, pan=0.0):
        """A recorded line. Returns when it starts and ends."""
        with wave.open(os.path.join(AUDIO, 'Speech', name + '.wav')) as w: s = signal.resample_poly(np.frombuffer(w.readframes(w.getnframes()), '<i2') / 32768, RATE // w.getframerate(), 1)
        a = round(at * RATE); s = (s[:, None] * 10 ** (db / 20) * np.array((min(1, 1 - pan), min(1, 1 + pan))))[:N - a]; self.x[a:a + len(s)] += s; return at, at + len(s) / RATE
    def loop(self, name, gain):
        s = sound(name) * 10 ** (LEVEL[name] / 20); self.x += np.tile(s, (N // len(s) + 1, 1))[:N] * gain[:, None]
def low(x, hz): return signal.sosfilt(signal.butter(4, hz, 'low', fs=RATE, output='sos'), x, axis=0)
def room(x, seconds=1.7, db=-15):
    """The empty bowl of a stadium answering the sounds on the pitch."""
    rng = np.random.default_rng(5); n = round(seconds * RATE); t = np.arange(n) / RATE; ir = rng.normal(size=(n, 2)) * np.exp(-t * 4.2)[:, None] * np.clip((t - .035) / .03, 0, 1)[:, None]
    ir = signal.sosfilt(signal.butter(2, (160, 2600), 'band', fs=RATE, output='sos'), ir, axis=0); ir /= np.sqrt((ir ** 2).sum(0)); return np.stack([signal.fftconvolve(x[:, c], ir[:, c])[:len(x)] for c in (0, 1)], 1) * 10 ** (db / 20)
def mix():
    crowd, near, talk = Track(), Track(), Track()
    crowd.loop('Crowd_Calm', curve((0, -60), (.6, 2), (KICK, 2), (STRIKE, 0), (WALL, -4), (NET, -8), (JOY, -12), (LENGTH, -6)))
    crowd.loop('Crowd_Excited', curve((0, -60), (EYES, -9), (KICK, -4), (STRIKE, 1), (WALL, 0), (DIVE, 0), (NET - .25, 3), (NET + .3, 0), (REPLAY, -3), (LENGTH, -6)))
    crowd.put('Crowd_Clap', STRIKE - .25 - 9.9, 3, start=0, fade=1.2 + max(0, 9.9 - STRIKE), out=.9)                       # the clapping gets faster and faster up to the kick
    crowd.put('Crowd_Ooh_02', WALL + .55, -3, fade=.3, out=1.5)
    # In slow motion the stadium sounds as if under water, and opens up again as the ball goes in.
    s = curve((0, 0), (WALL - .03, 0), (WALL + .12, -60), (NET - .22, -60), (NET + .04, 0), (LENGTH, 0))[:, None]; crowd.x = crowd.x * s + low(crowd.x, 520) * (1 - s) * 1.25
    crowd.put('Crowd_Goal_01', NET + .15, 0, out=2.5); crowd.put('Crowd_Goal_03', NET + .22, -5, out=2.5); crowd.put('Crowd_Cheer_02', JOY + .5, -1, out=1.0); crowd.put('Crowd_Cheer_03', AGAIN + IN + .1, 0, fade=.05, out=1.5); crowd.put('Crowd_Applause', CARD - .3, 1, fade=.8, out=1.0)
    near.put('Whistle_Short_02', EYES + 1.5, 0, pan=.25)
    for i, (t, db) in enumerate(((-.68, 4), (-.42, 5), (-.16, 8))): near.put(f'Step_0{i + 2}', STRIKE + t, db, pan=-.2 + .05 * i)
    near.put('Kick_Hard_02', STRIKE - .004, 2, pan=-.08); near.put('Kick_01', STRIKE - .004, -4, pan=-.08)
    near.put('Net_01', NET, 2, pan=.3); near.put('Net_03', NET + .02, -3, pan=.3); near.put('Whistle_Long_02', NET + .95, -2, pan=-.3)
    near.put('Step_05', REPLAY, 4, pan=-.2); near.put('Kick_Hard_02', AGAIN - .004, 0, pan=-.08); near.put('Net_01', AGAIN + IN, 0, pan=.25)
    # The keeper and the scorer are on the pitch, so the stadium answers them. The commentator isn't, and the crowd makes room for him.
    near.say('k_wall_01', EYES + .15, -5, pan=.35); near.say('p_goal_a_01', JOY + 1.85, 3)
    spoken = [talk.say('fk_ready_02', .55, 1), talk.say('fk_top_corner_01', NET + .32, 5), talk.say('fk_curler_01', REPLAY + .12, 4), talk.say('fk_goal_08', CARD + .45, 3)]
    print('ART commentator', [(round(a, 1), round(b, 1)) for a, b in spoken]); room_for = np.zeros(N)
    for a, b in spoken: room_for[round(max(0, a - .1) * RATE):round((b + .1) * RATE)] = 1
    crowd.x *= 10 ** (-5 * ndimage.uniform_filter1d(room_for, round(.2 * RATE)) / 20)[:, None]
    x = crowd.x * 10 ** (-6 / 20) + near.x + room(near.x) + talk.x
    x *= curve((0, -60), (.35, 0), (LENGTH - 1.1, 0), (LENGTH - .05, -60), (LENGTH, -60))[:, None]
    # Turned down softly, and in time, wherever it would be too loud; the loudest sample ends up at -1.5 dB.
    peak = ndimage.maximum_filter1d(np.abs(x).max(1), 4801); gain = ndimage.uniform_filter1d(np.minimum(1, .72 / np.maximum(peak, 1e-9)), 4801); x = x * gain[:, None]
    return x * 10 ** (-1.5 / 20) / np.abs(x).max()
def write(path, x):
    with wave.open(path, 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(RATE); w.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())

if __name__ == '__main__':
    folder, out = sys.argv[1:3]; x = mix(); print('ART', round(LENGTH, 2), 's; loudest sample', round(float(np.abs(x).max()), 3)); write(out[:-4] + '.wav', x)
    if len(sys.argv) > 3 and sys.argv[3] == 'sound': sys.exit()
    p = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', '%dx%d' % SIZE, '-r', str(FPS), '-i', '-', '-i', out[:-4] + '.wav', '-map', '0:v', '-map', '1:a', '-c:v', 'libx264', '-preset', 'slow', '-crf', '20', '-pix_fmt', 'yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-c:a', 'aac', '-b:a', '224k', '-movflags', '+faststart', out], stdin=subprocess.PIPE)
    for im in pictures(folder): p.stdin.write(im.tobytes())
    p.stdin.close(); sys.exit(p.wait())
