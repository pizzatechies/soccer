import data from '../../unreal/Audio/lines.json';
import { MatchField as F } from '../core/match/field';
import { MatchSim } from '../core/match/sim';
import { MatchEvent } from '../core/match/types';
import { Bonus, RunState } from '../core/run';
import { ShotReport } from '../core/shot';

/**
 * Who says what, and when. The lines are in unreal/Audio/lines.json and the rules in unreal/Audio/README.md. The recordings are in
 * public/speech, made by `python unreal/Audio/Source/speech.py web`.
 */
export type Voice = 'commentator' | 'player_a' | 'player_b' | 'keeper';
interface Group { id: string; voice: Voice; how: 'often' | 'sometimes' | 'rare'; when: string[]; lines: string[]; club?: string }
const groups = data.groups as Group[];
const clip = (g: Group, i: number) => `${g.id}_${String(i + 1).padStart(2, '0')}`;
/** The names of all the recordings. */
export const clips = groups.flatMap((g) => g.lines.map((_, i) => clip(g, i)));

/** Something to say, in `delay` seconds. cut: the commentator breaks off for it. */
export interface Said { clip: string; voice: Voice; delay: number; cut: boolean }

/** Worth breaking off for. */
const urgent = (m: string) => /^(match\.(goal(Level|Late)?|penalty)|freeKick\.(goal|streak)|bonus\.\w+)$/.test(m);
const isGoal = (m: string) => urgent(m) && m !== 'match.penalty';
/** Comes so often that it is only talked about now and then, with a pause after the last line. */
const passing = /^(match\.(attack|shot|save|catch|post|tackle|clearance|corner|foul)|freeKick\.ready)$/;
const chance = { often: 1 / 2, sometimes: 1 / 3, rare: 1 };

export class Talk {
  /** Seconds of silence he leaves in open play, the most he stands, and how late a line may be. */
  static readonly breath = 4;
  static readonly silence = 12;
  static readonly tooLate = 1;
  private left = new Map<string, number[]>();
  private last = new Map<string, number>();
  /** When the commentator's last line ends, and each other voice's. */
  private busy = -99;
  private shouting = new Map<Voice, number>();
  private goalAt = -99;

  /** seconds: how long a recording is, 0 while it hasn't loaded. random must not be the match's own dice: sound never changes a match. */
  constructor(private seconds: (clip: string) => number, private random: () => number = Math.random) {}

  /**
   * What is said when something happens. moments: what it is, the most special first; the commentator takes the first with a line.
   * ours: it's good for your team or up to them, so its players may shout. club: the name of the club that scored.
   */
  at(now: number, moments: string[], { ours = true, club = '' } = {}): Said[] {
    const out: Said[] = [], goal = moments.some(isGoal), again = goal && now - this.goalAt < 4;
    const say = (g: Group, delay: number, cut = false): number => {
      const name = this.next(g), s = this.seconds(name);
      if (s > 0) out.push({ clip: name, voice: g.voice, delay, cut });
      return s > 0 ? now + delay + s : 0;
    };

    const main = again ? undefined : moments.map((m) => groups.find((g) => g.voice === 'commentator' && !g.club && g.when.includes(m))).find(Boolean);
    if (main) {
      const cut = moments.some(urgent), often = moments.some((m) => passing.test(m));
      const start = cut ? now + 0.3 : Math.max(now + 0.1, this.busy + 0.15);
      const fits = cut || (often ? now >= this.busy + Talk.breath && (now >= this.busy + Talk.silence || this.random() < chance[main.how]) : start - now <= Talk.tooLate);
      if (fits) this.busy = say(main, start - now, cut) || this.busy;
    }
    const named = goal && club ? groups.find((g) => g.club === club) : undefined;
    if (named) this.busy = say(named, Math.max(0.3, this.busy + 0.25 - now)) || this.busy;
    if (goal) this.goalAt = now;

    // One teammate and one keeper at most, and nobody over himself.
    if (again) return out;
    const others = groups.filter((g) => g.voice !== 'commentator' && moments.some((m) => g.when.includes(m)));
    const mates = others.filter((g) => g.voice !== 'keeper'), keepers = others.filter((g) => g.voice === 'keeper');
    for (const list of [ours ? mates : [], keepers]) {
      const g = list[Math.floor(this.random() * list.length)];
      const loud = [...this.shouting.values()].filter((end) => end > now).length;
      if (!g || loud >= 2 || (this.shouting.get(g.voice) ?? 0) > now || !(goal || this.random() < chance[g.how])) continue;
      const end = say(g, goal ? 0.6 + this.random() * 0.5 : 0.05 + this.random() * 0.2);
      if (end) this.shouting.set(g.voice, end);
    }
    return out;
  }

  /** The next line of a group: all of them in a random order, then all again, never the same one twice in a row. */
  private next(g: Group): string {
    let left = this.left.get(g.id);
    if (!left?.length) {
      left = g.lines.map((_, i) => i);
      for (let i = left.length - 1; i > 0; i--) { const j = Math.floor(this.random() * (i + 1)); [left[i], left[j]] = [left[j], left[i]]; }
      if (left.length > 1 && left.at(-1) === this.last.get(g.id)) left.reverse();
      this.left.set(g.id, left);
    }
    const i = left.pop()!;
    this.last.set(g.id, i);
    return clip(g, i);
  }
}

/** What to call a goal, by the score after it and the minute. */
export function goalMoments(score: readonly number[], team: number, minute: number): string[] {
  const lead = score[team] - score[1 - team], list = ['match.goal'];
  if (lead === 0) list.unshift('match.goalLevel');
  if (minute >= 85 && (lead === 0 || lead === 1)) list.unshift('match.goalLate');
  return list;
}

/** What to call a free kick that is over. streak: the goals in a row before it. */
export function kickMoments(r: ShotReport, streak: number): string[] {
  if (!r.isGoal) return [`miss.${r.miss}`];
  const got = RunState.bonusesFor(r), n = streak + 1;
  const bonus = (list: Bonus[]) => list.filter((b) => got.includes(b)).map((b) => `bonus.${b}`);
  return [...bonus(['topCorner', 'target']), ...(n >= 3 && n % 2 ? ['freeKick.streak'] : []), ...bonus(['postIn', 'rocket', 'curl']), 'freeKick.goal'];
}

/** What to call something that happened in a match, and whether your players have something to shout about it. */
export function matchMoments(e: MatchEvent, s: MatchSim): [string[], boolean] {
  if (e.kind === 'goal') return [goalMoments(s.score, e.team, s.minute), e.team === 0];
  if (e.kind === 'fullTime') return [[s.score[0] > s.score[1] ? 'match.won' : s.score[0] < s.score[1] ? 'match.lost' : 'match.drawn'], true];
  // A foul's team is the one that made it. You complain when it was made on you.
  return [[`match.${e.kind}`], e.kind === 'foul' ? e.team === 1 : e.team === 0];
}

/** Notices what no event tells: a team that keeps the ball near the goal, and an open way to it. Once each while they have the ball. */
export class Watch {
  private team = -1;
  private near = 0;
  private open = false;

  step(s: MatchSim, dt: number): { moment: string; ours: boolean }[] {
    const team = s.phase === 'live' ? s.possessionTeam : -1, out: { moment: string; ours: boolean }[] = [];
    if (team !== this.team) { this.team = team; this.near = 0; this.open = false; }
    if (team < 0) return out;
    const end = F.attackEnd(team), b = F.toEnd(s.ball.position, end);
    if (b.z > -F.length / 3) {
      const before = this.near;
      this.near += dt;
      if (before < 2 && this.near >= 2) out.push({ moment: 'match.attack', ours: team === 0 });
    }
    if (team === 0 && s.userHasBall && !this.open && Math.hypot(b.x, b.z) < 22) {
      const l = Math.hypot(b.x, b.z) || 1, dx = -b.x / l, dz = -b.z / l;
      this.open = !s.players.some((p) => {
        if (p.team === 0 || p.isKeeper) return false;
        const q = F.toEnd(p.pos, end), x = q.x - b.x, z = q.z - b.z, along = x * dx + z * dz;
        return along > 0 && along < l && Math.abs(x * dz - z * dx) < 1.2;
      });
      if (this.open) out.push({ moment: 'player.shootingChance', ours: true });
    }
    return out;
  }
}
