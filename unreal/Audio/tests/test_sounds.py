"""The sounds the game plays: every one is there, clean, and from a recording we may ship."""
import json, os, re, unittest, wave
import numpy as np

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def text(*path):
    with open(os.path.join(HERE, *path), encoding='utf8') as f:
        return f.read()


def names(s):
    return [s['name']] if s.get('files', 1) == 1 else [f"{s['name']}_{i + 1:02d}" for i in range(s['files'])]


def read(name):
    with wave.open(os.path.join(HERE, 'Export', name + '.wav')) as w:
        assert (w.getframerate(), w.getsampwidth()) == (48000, 2), name
        x = np.frombuffer(w.readframes(w.getnframes()), '<i2').reshape(-1, w.getnchannels()) / 32768
    return x


def db(x):
    return 20 * np.log10(np.sqrt((np.asarray(x) ** 2).mean()) + 1e-9)


def bands(x):
    """How loud each octave from 125 Hz to 8 kHz is."""
    p = np.abs(np.fft.rfft(x.mean(1) * np.hanning(len(x)))) ** 2
    f = np.fft.rfftfreq(len(x), 1 / 48000)
    return np.array([10 * np.log10(p[(f >= a) & (f < 2 * a)].sum() + 1e-9) for a in 125 * 2 ** np.arange(6)])


SOUNDS = json.loads(text('sounds.json'))['sounds']


class Sounds(unittest.TestCase):
    def test_every_sound_is_there_and_nothing_else(self):
        want = {n + '.wav' for s in SOUNDS for n in names(s)}
        self.assertEqual(want, set(os.listdir(os.path.join(HERE, 'Export'))))

    def test_length_and_channels(self):
        for s in SOUNDS:
            for n in names(s):
                x = read(n)
                self.assertEqual(x.shape[1], 2 if s.get('stereo') else 1, n)
                self.assertTrue(s['seconds'][0] <= len(x) / 48000 <= s['seconds'][1], (n, len(x) / 48000))

    def test_no_clipping_and_no_near_silence(self):
        for s in SOUNDS:
            for n in names(s):
                top = 20 * np.log10(np.abs(read(n)).max())
                self.assertTrue(-9 < top < -0.5, (n, top))

    def test_versions_of_a_sound_are_equally_loud_but_not_the_same(self):
        for s in SOUNDS:
            got = [read(n) for n in names(s)]
            loud = [max(db(x[i:i + 2400]) for i in range(0, max(1, len(x) - 2400), 1200)) for x in got]
            self.assertLess(max(loud) - min(loud), 6, (s['name'], loud))
            for i, a in enumerate(got):
                for b in got[:i]:
                    k = min(len(a), len(b))
                    self.assertFalse(np.array_equal(a[:k], b[:k]), s['name'])

    def test_one_shots_start_at_once_and_end_in_silence(self):
        for s in SOUNDS:
            if s.get('loop'):
                continue
            for n in names(s):
                x = np.abs(read(n)).max(1)
                self.assertLess(np.abs(x[:24]).max(), .1, n)
                self.assertLess(x[-48:].max(), .004, n)
                if not s['name'].startswith('Crowd'):
                    self.assertLess(int(np.argmax(x > x.max() * .25)) / 48000, .06, n)

    def test_loops_have_no_seam(self):
        for s in SOUNDS:
            if not s.get('loop'):
                continue
            x = read(s['name'])
            self.assertLess(np.abs(x[0] - x[-1]).max(), 3 * np.abs(np.diff(x, axis=0)).max(), s['name'])
            n = 48000 // 2
            usual = [abs(db(x[i:i + n]) - db(x[i + n:i + 2 * n])) for i in range(0, len(x) - 2 * n, n)]
            self.assertLess(abs(db(x[-n:]) - db(x[:n])), max(3, max(usual) * 1.1), s['name'])
            k = len(x) // 2
            self.assertLess(np.abs(bands(x[:k]) - bands(x[k:])).max(), 9, s['name'])

    def test_the_crowd_gets_louder_from_calm_to_goal(self):
        """At the volumes the game plays them."""
        vol = {s['name']: s['volume'] for s in SOUNDS}
        calm = db(read('Crowd_Calm')) + vol['Crowd_Calm']
        excited = db(read('Crowd_Excited')) + vol['Crowd_Excited']
        goals = [db(read(f'Crowd_Goal_{i:02d}')[:5 * 48000]) + vol['Crowd_Goal'] for i in range(1, 5)]
        self.assertGreater(excited, calm + 2)
        self.assertGreater(min(goals), excited + 3)

    def test_the_kick_has_a_thump_and_the_whistle_is_high(self):
        def centre(n):
            x = read(n); p = np.abs(np.fft.rfft(x.mean(1))) ** 2
            return (p * np.fft.rfftfreq(len(x), 1 / 48000)).sum() / p.sum()
        for n in ('Kick_Hard_01', 'Kick_Hard_02'):
            b = bands(read(n))
            self.assertGreater(b[0], b[4], n)
            self.assertLess(centre(n), 700, n)
        for n in ('Whistle_Short_01', 'Whistle_Short_02', 'Whistle_Long_01', 'Whistle_Long_02', 'Whistle_End'):
            self.assertTrue(2300 < centre(n) < 4300, (n, centre(n)))

    def test_every_recording_is_public_domain_and_listed(self):
        src = json.loads(text('sources.json'))['recordings']
        for r in src:
            self.assertEqual(r['licence'], 'CC0 1.0', r)
            self.assertRegex(r['page'], r'^https://freesound\.org/s/\d+/$')
            self.assertRegex(r['sha256'], r'^[0-9a-f]{64}$')
            for k in ('title', 'author', 'used_for'):
                self.assertTrue(r[k], (r['page'], k))
        code = text('Source', 'sounds.py')
        used = set(re.findall(r"cut\((\d{4,})", code))
        self.assertEqual(used, {r['page'].split('/')[-2] for r in src})


if __name__ == '__main__':
    unittest.main()
