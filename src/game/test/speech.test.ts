import { readdirSync, readFileSync, statSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { MatchSim } from '../../core/match/sim';
import { noInput } from '../../core/match/types';
import { RunState } from '../../core/run';
import { ShotReport } from '../../core/shot';
import { Rng } from '../../core/rng';
import { Said, Talk, Watch, clips, goalMoments, kickMoments, matchMoments } from '../speech';

const dir = 'public/speech/';
const talk = (seed = 1, seconds = 2) => { const r = new Rng(seed); return new Talk(() => seconds, () => r.nextFloat()); };
const told = (list: Said[]) => list.find((x) => x.voice === 'commentator');
const report = (o: Partial<ShotReport>): ShotReport => ({ isGoal: true, miss: 'none', crossing: null, speedAtLine: 20, curlBend: 0, targetHit: -1, touchedPost: false, touchedKeeper: false, hitWall: false, ...o });

describe('Commentary and speech', () => {
  it('ships every recorded line, and is small enough for a phone game', () => {
    expect(readdirSync(dir).sort()).toEqual(clips.map((c) => c + '.mp3').sort());
    expect(readdirSync(dir).reduce((sum, f) => sum + statSync(dir + f).size, 0)).toBeLessThan(3_500_000);
  });

  it('plays the lines as they were recorded', () => {
    const recorded = JSON.parse(readFileSync('unreal/Audio/speech.json', 'utf8')).clips;
    expect(Object.keys(recorded).sort()).toEqual([...clips].sort());
  });

  it('answers a goal after the roar, cutting off what was being said, and then names the club', () => {
    const t = talk();
    expect(told(t.at(10, ['match.setPieceSwipe']))).toBeTruthy();
    const said = t.at(11, ['match.goal'], { club: 'Port Ellery' }).filter((x) => x.voice === 'commentator');
    expect(said.map((x) => x.clip.replace(/_\d+$/, ''))).toEqual(['m_goal', 'club_port_ellery']);
    expect([said[0].cut, said[1].cut]).toEqual([true, false]);
    expect(said[0].delay).toBeCloseTo(0.3);
    expect(said[1].delay).toBeGreaterThan(said[0].delay + 2);
  });

  it('never says a club name that has been changed', () => {
    expect(talk().at(0, ['match.goal'], { club: 'My Own Club' }).filter((x) => x.voice === 'commentator')).toHaveLength(1);
  });

  it('tells one goal once, though the free kick and the match both report it', () => {
    const t = talk();
    expect(told(t.at(0, ['freeKick.goal']))!.clip).toMatch(/^fk_goal/);
    expect(t.at(2, ['match.goal'], { club: 'Lanternhill' }).map((x) => x.clip)).toEqual(['club_lanternhill_01']);
    expect(told(t.at(30, ['match.goal']))!.clip).toMatch(/^m_goal/);
  });

  it('goes through all the lines before one comes again', () => {
    const t = talk(5), seen: string[] = [];
    for (let i = 0; i < 24; i++) seen.push(told(t.at(i * 20, ['freeKick.goal']))!.clip);
    for (let i = 0; i < 24; i += 8) expect(new Set(seen.slice(i, i + 8)).size).toBe(8);
    for (let i = 1; i < 24; i++) expect(seen[i]).not.toBe(seen[i - 1]);
  });

  it('leaves room to breathe in open play', () => {
    const t = talk(3);
    let spoken = 0;
    for (let i = 0; i < 400; i++) if (told(t.at(i * 6.5, ['match.shot']))) spoken++;
    expect(spoken).toBeGreaterThan(160);
    expect(spoken).toBeLessThan(280);
    expect(told(t.at(4000, ['match.goal']))).toBeTruthy();
    for (let at = 4001; at < 4006; at += 0.5) expect(told(t.at(at, ['match.shot']))).toBeUndefined();
    // Nothing said for a long time: then he always takes the next chance.
    for (let i = 0; i < 40; i++) expect(told(t.at(5000 + i * 20, ['match.tackle']))).toBeTruthy();
  });

  it('only lets your own team shout at a tackle, a foul or a goal', () => {
    const t = talk(4);
    for (let i = 0; i < 60; i++) for (const m of ['match.goal', 'match.tackle', 'match.foul', 'match.attack'])
      expect(t.at(i * 50, [m], { ours: false }).filter((x) => x.voice.startsWith('player')), m).toEqual([]);
  });

  it('stays silent when a recording has not arrived', () => {
    expect(new Talk(() => 0).at(0, ['match.goal'])).toEqual([]);
  });

  it('knows a special goal from a plain one', () => {
    expect(goalMoments([1, 0], 0, 20)).toEqual(['match.goal']);
    expect(goalMoments([1, 1], 1, 20)[0]).toBe('match.goalLevel');
    expect(goalMoments([2, 1], 0, 88)[0]).toBe('match.goalLate');
    expect(goalMoments([4, 1], 0, 88)).toEqual(['match.goal']);
    expect(kickMoments(report({ crossing: { x: 3, y: 2 } as ShotReport['crossing'] }), 0)[0]).toBe('bonus.topCorner');
    expect(kickMoments(report({ curlBend: 2 }), 2)[0]).toBe('freeKick.streak');
    expect(kickMoments(report({ curlBend: 2 }), 1)[0]).toBe('bonus.curl');
    expect(kickMoments(report({}), new RunState().streak)).toEqual(['freeKick.goal']);
    expect(kickMoments(report({ isGoal: false, miss: 'wide' }), 4)).toEqual(['miss.wide']);
  });

  it('talks a whole match through: enough, never over itself, never more than two players at once', () => {
    let lines = 0, attacks = 0, shouts = 0;
    for (let seed = 1; seed <= 2; seed++) {
      const s = new MatchSim({ userControlled: false, swipeSetPieces: false }, seed), t = talk(seed), watch = new Watch();
      const said: { from: number; to: number; who: string }[] = [];
      for (let i = 0; i < 60 * 60 * 9 && s.phase !== 'fullTime'; i++) {
        s.step(noInput());
        const now: [string[], boolean][] = [...s.events.map((e): [string[], boolean] => matchMoments(e, s)), ...watch.step(s, MatchSim.dt).map((w): [string[], boolean] => [[w.moment], w.ours])];
        for (const [moments, ours] of now) {
          if (moments[0] === 'match.attack') attacks++;
          for (const x of t.at(s.time, moments, { ours })) {
            if (x.cut) for (const y of said) if (y.who === 'commentator') y.to = Math.min(y.to, s.time + x.delay);
            said.push({ from: s.time + x.delay, to: s.time + x.delay + 2, who: x.voice });
          }
        }
      }
      expect(s.phase).toBe('fullTime');
      const story = said.filter((x) => x.who === 'commentator' && x.to > x.from).sort((a, b) => a.from - b.from), others = said.filter((x) => x.who !== 'commentator');
      for (let i = 1; i < story.length; i++) expect(story[i].from).toBeGreaterThanOrEqual(story[i - 1].to - 1e-6);
      for (const x of others) expect(others.filter((y) => y.from <= x.from && y.to > x.from).length).toBeLessThanOrEqual(2);
      lines += story.length; shouts += others.length;
    }
    // Six minutes a match: a line every 5 to 12 seconds.
    expect(lines / 2).toBeGreaterThan(30);
    expect(lines / 2).toBeLessThan(75);
    expect(attacks).toBeGreaterThan(9);
    expect(shouts).toBeGreaterThan(9);
  }, 20_000);
});
