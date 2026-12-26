"""The commentator's and players' lines: everything the game can say is covered, readable and ours."""
import json, os, re, unittest
from collections import Counter
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, '..', '..', '..')
with open(os.path.join(HERE, '..', 'lines.json'), encoding='utf8') as f: DATA = json.load(f)
GROUPS = DATA['groups']
def ts(path):
    with open(os.path.join(ROOT, 'src', path), encoding='utf8') as f: return f.read()
def union(text, name):
    """The members of a TypeScript type such as 'a' | 'b'."""
    return set(re.findall(r"'(\w+)'", re.search(rf'type {name} =(.*?);', text, re.S)[1]))
def clubs(): return set(re.findall(r"c\('([^']+)', '[A-Z]{3}'", ts('core/match/club.ts')))
plain = lambda text: re.sub(r'\s*\[[^]]*\]\s*', ' ', text).strip()

class Lines(unittest.TestCase):
    def test_everything_that_happens_in_the_game_has_a_line_or_is_meant_to_be_quiet(self):
        heard = {w for g in GROUPS for w in g['when']}
        for prefix, path, name in (('match', 'core/match/types.ts', 'MatchEventKind'), ('miss', 'core/shot.ts', 'MissKind'), ('bonus', 'core/run.ts', 'Bonus')):
            for k in union(ts(path), name): self.assertEqual((f'{prefix}.{k}' in heard) + (f'{prefix}.{k}' in DATA['quiet']), 1, f'{prefix}.{k}')

    def test_says_when_in_words_the_game_knows(self):
        known = set(DATA['moments']) | {f'{p}.{k}' for p, path, name in (('match', 'core/match/types.ts', 'MatchEventKind'), ('miss', 'core/shot.ts', 'MissKind'), ('bonus', 'core/run.ts', 'Bonus')) for k in union(ts(path), name)}
        for g in GROUPS:
            self.assertTrue(g['when'], g['id'])
            for w in g['when']: self.assertIn(w, known, g['id'])
        self.assertEqual(set(DATA['moments']) - {w for g in GROUPS for w in g['when']}, set(), 'a moment nobody speaks at')

    def test_what_happens_often_is_not_the_same_every_time(self):
        for g in GROUPS:
            if 'club' in g: continue
            self.assertGreaterEqual(len(g['lines']), {'often': 5, 'sometimes': 3, 'rare': 2}[g['how']], g['id'])

    def test_no_line_twice(self):
        for text, n in Counter((g['voice'], plain(t).lower()) for g in GROUPS for t in g['lines']).items(): self.assertEqual(n, 1, text)
        self.assertEqual(max(Counter(g['id'] for g in GROUPS).values()), 1)

    def test_lines_fit_the_moment(self):
        for g in GROUPS:
            self.assertIn(g['voice'], DATA['voices'], g['id'])
            for t in g['lines']:
                self.assertLessEqual(len(plain(t)), 32 if g['voice'] != 'commentator' else 75, t); self.assertRegex(plain(t), r'[.!?…]$'); self.assertRegex(t, r'^[\x20-\x7e…’]+$')

    def test_names_nobody_but_our_own_clubs(self):
        """A capital inside a sentence is a name. The only names are the made-up clubs, each in a group of its own."""
        named = set()
        for g in GROUPS:
            for t in g['lines']:
                text = plain(t); own = [c for c in clubs() if c in text]
                for c in own: text = text.replace(c, '')
                self.assertEqual(bool(own), 'club' in g, t); named |= set(own)
                self.assertEqual([w for w in re.findall(r"(?<=[a-z,] )[A-Z][\w']*", text) if w != 'I' and not w.startswith("I'")], [], t)
        self.assertEqual(named, clubs())

    def test_the_readme_gives_the_right_count(self):
        with open(os.path.join(HERE, '..', 'README.md'), encoding='utf8') as f: text = f.read()
        self.assertIn(f"{sum(len(g['lines']) for g in GROUPS)} lines", text); self.assertIn(f"{sum(len(t) for g in GROUPS for t in g['lines']):,} characters", text)

if __name__ == '__main__': unittest.main()
