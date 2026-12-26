"""The recorded lines: every one is there, says the right words, sounds as excited as it should, and is clean."""
import json, os, re, unittest, wave
import numpy as np

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SPEECH = os.path.join(HERE, 'Speech')


def load(name):
    with open(os.path.join(HERE, name), encoding='utf8') as f:
        return json.load(f)


LINES = {f"{g['id']}_{i + 1:02d}": (g['voice'], t) for g in load('lines.json')['groups'] for i, t in enumerate(g['lines'])}
TAKES = load('speech.json')


def style(text):
    m = re.match(r'\[(.*?)\]', text)
    return m[1].split()[0] if m else 'plain'


def read(name):
    with wave.open(os.path.join(SPEECH, name + '.wav')) as w:
        assert (w.getframerate(), w.getsampwidth(), w.getnchannels()) == (24000, 2, 1), name
        return np.frombuffer(w.readframes(w.getnframes()), '<i2') / 32768


def loud(x):
    """The level of the speech itself, without the gaps: the louder half of its 50 ms pieces, in dB."""
    p = np.array([np.mean(x[i:i + 1200] ** 2) for i in range(0, max(1, len(x) - 1200), 600)])
    return 10 * np.log10(np.mean(p[p >= np.median(p)]) + 1e-12)


class Speech(unittest.TestCase):
    def test_every_line_is_recorded_and_nothing_else(self):
        self.assertEqual({n + '.wav' for n in LINES}, set(os.listdir(SPEECH)))

    def test_the_recording_is_of_the_line_as_it_is_now(self):
        self.assertEqual({n: t for n, (_, t) in LINES.items()}, {n: c['text'] for n, c in TAKES['clips'].items()})

    def test_the_words_can_be_understood(self):
        """What a speech recogniser heard, with a person's word for the ones it can't make out."""
        for n, c in TAKES['clips'].items():
            self.assertGreaterEqual(c['match'], .8, (n, c['text'], c['heard']))

    def test_starts_at_once_and_ends_with_the_last_word(self):
        for n in LINES:
            x = np.abs(read(n)); on = np.flatnonzero(x > .03)
            self.assertLess(on[0] / 24000, .12, n)
            self.assertLess((len(x) - on[-1]) / 24000, .35, n)

    def test_nobody_drags_or_gabbles(self):
        for n, (_, t) in LINES.items():
            words = re.sub(r'\[.*?\]', '', t).strip(); s = len(read(n)) / 24000
            self.assertTrue(.25 + len(words) * .028 < s < 1.3 + len(words) * .105, (n, words, round(s, 2)))

    def test_equally_loud_and_never_clipped(self):
        for n in LINES:
            x = read(n)
            self.assertLess(np.abs(x).max(), .9, n)
            self.assertTrue(-21.5 < loud(x) < -15.5, (n, round(loud(x), 1)))

    def test_shouting_sounds_like_shouting(self):
        """People speak higher as they get louder. Compares each voice with its own plain or calmest lines."""
        by = {}
        for n, (v, t) in LINES.items():
            by.setdefault((v, style(t)), []).append(TAKES['clips'][n]['pitch'])
        calm, excited, shout = (np.median(by['commentator', s]) for s in ('plain', 'excited', 'shouting'))
        self.assertGreater(excited, calm * 1.15)
        self.assertGreater(shout, excited)
        for n, (v, t) in LINES.items():
            if v == 'commentator' and style(t) in ('excited', 'shouting'): self.assertGreater(TAKES['clips'][n]['pitch'], calm * {'excited': 1.15, 'shouting': 1.3}[style(t)], (n, t))
        self.assertLess(np.median(by['commentator', 'sad']), excited)
        self.assertGreater(np.median(by['player_a', 'shouting']), np.median(by['player_b', 'shouting']) * 1.1)


if __name__ == '__main__':
    unittest.main()
