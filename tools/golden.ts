/**
 * Writes golden files: results of the game rules in src/core, as JSON. The C++ port in unreal/ has to
 * reproduce them, which is how we know both versions play the same.
 *
 *   npm run golden              writes to unreal/Tests/Golden
 *   npm run golden -- <folder>  writes somewhere else
 *
 * Run it again whenever a rule in src/core changes. Everything is seeded, so the same rules always give
 * the same files. The format is described in docs/superpowers/plans/2026-12-26-unreal-swervecore.md.
 */
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { BallState } from '../src/core/ball';
import { CareerData, CareerRules, Transfers } from '../src/core/career/career';
import { DailyChallenge } from '../src/core/daily';
import { Difficulty } from '../src/core/difficulty';
import { Clubs } from '../src/core/match/club';
import { MatchField } from '../src/core/match/field';
import { Kicks } from '../src/core/match/kicks';
import { MatchSim } from '../src/core/match/sim';
import { Pitch } from '../src/core/pitch';
import { Progression } from '../src/core/progression';
import { Rng } from '../src/core/rng';
import { RunState } from '../src/core/run';
import { newSave } from '../src/core/save';
import { ShotReport, ShotSimulator } from '../src/core/shot';
import { ShotSolver } from '../src/core/solver';
import { V2, V3 } from '../src/core/vec';

const xyz = (v: V3) => [v.x, v.y, v.z];
const xy = (v: V2) => [v.x, v.y];
const state = (s: BallState) => ({ p: xyz(s.p), v: xyz(s.v), spin: xyz(s.spin) });
const times = <T>(n: number, f: (i: number) => T): T[] => Array.from({ length: n }, (_, i) => f(i));
const copy = <T>(v: T): T => JSON.parse(JSON.stringify(v));

function rng() {
  return [0, 1, 42, 123456789, 4294967295].map((seed) => {
    const a = new Rng(seed), b = new Rng(seed), c = new Rng(seed), d = new Rng(seed);
    return {
      seed,
      uints: times(1000, () => a.nextUInt()),
      ints: times(100, () => b.int(0, 7)),
      floats: times(100, () => c.range(-1, 1)),
      gauss: times(100, () => d.gaussian()),
    };
  });
}

function solver() {
  const R = Pitch.ballRadius, out = [];
  for (const ball of [new V3(0, R, -20), new V3(-8, R, -22), new V3(10, R, -26), new V3(0, R, -11)])
    for (const x of [-3.4, -1.8, 0, 1.8, 3.4])
      for (const y of [0.3, 1.2, 2.2])
        for (const power of [0, 0.5, 1])
          for (const curl of [-1, -0.4, 0, 0.4, 1]) {
            const target = new V3(x, y, 0);
            out.push({
              ball: xyz(ball), target: xyz(target), power, curl,
              launch: state(ShotSolver.solve(ball, target, ShotSolver.speedFor(power), curl)),
            });
          }
  return out;
}

const report = (r: ShotReport) => ({ ...r, crossing: r.crossing ? xy(r.crossing) : null });

/** 500 whole free kicks, each made from one seed: the setup, the aim and the keeper's luck. */
function shots() {
  return times(500, (i) => {
    const seed = 1000 + i, goals = i % 31;
    const r = new Rng(seed);
    const setup = Difficulty.toSetup(Difficulty.plan(goals, r), r);
    // Aimed away from the middle, where the keeper would save nearly everything.
    const side = r.chance(0.5) ? 1 : -1;
    const target = new V3(side * r.range(1.4, 3.9), r.range(0.1, 2.7), 0);
    const power = r.nextFloat();
    const curl = r.range(-1, 1);
    const sim = new ShotSimulator(setup);
    sim.kick(ShotSolver.solve(setup.ballStart, target, ShotSolver.speedFor(power), curl));
    sim.runToEnd();
    return {
      raw: sim.report,
      entry: {
        seed, goals, target: xyz(target), power, curl, report: report(sim.report),
        events: sim.events.map((e) => ({ kind: e.kind, position: xyz(e.position), speed: e.speed, time: e.time })),
        time: sim.time,
      },
    };
  });
}

function difficulty() {
  return [1, 2, 3].flatMap((seed) => {
    const r = new Rng(seed);
    return times(31, (goals) => {
      const p = Difficulty.plan(goals, r);
      return { seed, goals, plan: { ...p, ballPos: xyz(p.ballPos), wind: xyz(p.wind) }, wall: Difficulty.buildWall(p.ballPos, p.wallCount) };
    });
  });
}

/**
 * 25 runs of 20 kicks, with one save carried through them all. Even runs are the shots above in order, mostly
 * misses. Odd runs miss only the first and the fourteenth kick and otherwise go through the goals above in
 * turn, so the streaks, the multipliers and the life a streak earns all come up.
 */
function runs(reports: ShotReport[]) {
  const save = newSave();
  const goals = reports.filter((r) => r.isGoal);
  let nextGoal = 0;
  return times(25, (k) => {
    const run = new RunState();
    const kicks = times(20, (i) => {
      const inOrder = k % 2 === 0;
      const scored = inOrder ? reports[k * 20 + i].isGoal : i !== 0 && i !== 13;
      // The place of the goal in shots.json, or -1 for a miss.
      const shot = !scored ? -1 : inOrder ? k * 20 + i : reports.indexOf(goals[nextGoal++ % goals.length]);
      const result = scored ? run.registerGoal(reports[shot]) : null;
      if (!scored) run.registerMiss();
      return { shot, result, state: copy(run) };
    });
    const dayKey = 20270101 + k;
    const rewards = Progression.apply(save, run, DailyChallenge.forDay(dayKey), dayKey);
    return { dayKey, kicks, rewards, save: copy(save) };
  });
}

function daily() {
  const out = [];
  for (let d = new Date(Date.UTC(2027, 0, 1)); d.getUTCFullYear() === 2027; d.setUTCDate(d.getUTCDate() + 1)) {
    const dayKey = DailyChallenge.dayKey(d.getUTCFullYear(), d.getUTCMonth() + 1, d.getUTCDate());
    out.push({ dayKey, ...DailyChallenge.forDay(dayKey) });
  }
  return out;
}

/** The first ten seconds of three matches, both sides played by the AI. */
function match() {
  return [1, 7, 2024].map((seed) => {
    const sim = new MatchSim({ userControlled: false }, seed);
    const events: object[] = [];
    const sample = (step: number) => ({
      step, phase: sim.phase, clock: sim.clock, score: [...sim.score], owner: sim.owner,
      ball: { p: xyz(sim.ball.state.p), v: xyz(sim.ball.state.v) },
      players: sim.players.map((p) => ({ pos: xyz(p.pos), vel: xyz(p.vel) })),
    });
    const samples = [sample(0)];
    for (let step = 1; step <= 600; step++) {
      sim.step();
      for (const e of sim.events) events.push({ step, kind: e.kind, team: e.team, player: e.player });
      if (step % 30 === 0) samples.push(sample(step));
    }
    return { seed, samples, events };
  });
}

/**
 * Whole matches with a made-up thumb on the controls. Every few seconds the match is put in a situation that decides
 * games: a corner, a free kick, a penalty, a chance, a throw-in, a shot at the keeper. Only what happened is kept, not
 * where everyone stood, so the file stays small. The thumb is seeded, and MatchGoldenTests.cpp moves it the same way:
 * the order of its draws matters.
 */
function matches() {
  return times(24, (n) => {
    const thumb = new Rng(5000 + n);
    const pick = (count: number) => thumb.nextUInt() % count;
    const home = Clubs.league[pick(16)], away = Clubs.league[pick(16)];
    const homeSkills = n % 2 ? times(11, () => 0.4 + pick(60) / 100) : null;
    const holdPauses = n % 3 === 0, swipeSetPieces = n % 4 !== 3;
    const sim = new MatchSim({ home, away, halfLength: 60, holdPauses, swipeSetPieces, homeSkills }, 100 + n);
    const log: string[] = [];
    const balls: number[][] = [];
    let move = V3.zero, sprint = false, press = false, charge = 0, wait = 0;
    let step = 0;
    for (; step < 20000 && sim.phase !== 'fullTime'; step++) {
      if (step % 20 === 0) {
        const x = pick(201) - 100, z = pick(201) - 70;
        move = new V3(x, 0, z).mul(1 / Math.max(100, Math.sqrt(x * x + z * z)));
        sprint = pick(2) === 0;
        press = pick(3) === 0;
      }
      const pass = pick(70) === 0, through = pick(110) === 0, tackle = pick(30) === 0, change = pick(90) === 0;
      if (charge > 0) charge--;
      else if (pick(80) === 0) charge = 5 + pick(60);
      if (sim.phase === 'swipeSetPiece' || (holdPauses && (sim.phase === 'goal' || sim.phase === 'halfTime'))) wait++;
      else wait = 0;
      if (wait === 40) {
        wait = 0;
        if (sim.phase === 'swipeSetPiece') {
          const s = sim.pendingSetPiece;
          balls.push([step, ...xyz(s.ballPos)]);
          log.push(`${step} swipe ${s.kind} wall ${s.wallCount} taker ${s.taker}`);
          sim.resolveSetPiece((['goal', 'saved', 'missed'] as const)[pick(3)]);
        } else if (sim.phase === 'goal') sim.continueAfterGoal();
        else sim.continueAfterHalfTime();
      }
      if (step % 450 === 449 && sim.phase === 'live') {
        const situation = pick(6), team = pick(2), side = pick(2) ? 1 : -1, across = pick(37) - 18, out = 4 + pick(27);
        const at = (x: number, y: number, z: number) => MatchField.toEnd(new V3(x, y, z), team);   // in front of the goal `team` attacks
        const striker = sim.players[team * 11 + 9];
        if (situation === 0) sim.debugPlaceBall(at(side * 12, 0.11, -1), MatchField.dirToEnd(new V3(0, 0, 10), team), pick(2) * 11 + 6);
        else if (situation === 1) sim.debugPlaceBall(new V3(side * 33.5, 0.11, -10 - pick(85)), new V3(side * 9, 0, 0), team * 11 + 5);
        else {
          striker.pos = at(across, 0, -out);
          if (situation === 5) sim.debugKick(striker.id, Kicks.shot(at(across, 0.11, -out), team, (pick(61) - 30) / 10, pick(24) / 10, pick(101) / 100, 0), 'shot');
          else sim.debugGiveBall(striker.id);
          if (situation === 2 || situation === 3) sim.debugFoul(striker.id, (1 - team) * 11 + 2);
        }
        log.push(`${step} situation ${situation}`);
      }
      sim.step({ move, sprint, pass, through, tackle, switch: change, shootHeld: charge > 0, pressHeld: press });
      for (const e of sim.events) log.push(`${step} ${e.kind} ${e.team} ${e.player} ${sim.controlled}`);
      if (step % 240 === 0) balls.push([step, ...xyz(sim.ball.state.p)]);
    }
    const s = sim.stats;
    return {
      n, steps: step, score: [...sim.score], shots: s.shots, onTarget: s.onTarget, fouls: s.fouls, corners: s.corners,
      possession: s.possession, goals: s.goals.map((g) => [g.team, g.minute, g.number]), balls, log,
    };
  });
}

function season(seed: number) {
  const c = CareerRules.create(seed);
  const start = copy(c);
  const rounds = times(CareerRules.rounds, (round) => {
    const user = copy(CareerRules.userFixture(c));
    const transfers: object[] = [];
    if (round === 3 || round === 8) transfers.push(Transfers.buy(c, c.market[0].id, 1000000));
    if (round === 5) transfers.push(Transfers.sell(c, c.squad.filter((p) => !Transfers.isStarter(c, p.id)).at(-1)!.id, 0));
    CareerRules.recordUser(c, (round * 3) % 4, (round * 5) % 3);
    const done = CareerRules.finishRound(c);
    Transfers.ensureMarket(c);
    return {
      round, user, transfers, results: copy(done.results), seasonOver: done.seasonOver,
      tables: c.divisions.map((d) => CareerRules.table(d)), market: copy(c.market), starters: [...c.starters],
    };
  });
  const summary = CareerRules.endSeason(c);
  return { seed, start, rounds, summary, end: c };
}

/** Careers that a damaged save could hold, and what the game makes of each. */
function repairCases() {
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const broken = (change: (c: any) => void) => { const c = copy(CareerRules.create(12345)); change(c); return c; };
  const inputs: unknown[] = [
    broken((c) => {
      c.squad.splice(1, 0, 5, null); c.market.splice(1, 0, 5, null);
      c.squad[0].overall = String(c.squad[0].overall); delete c.squad[4].name;
    }),
    {},
    broken((c) => { c.divisions.pop(); }),
    broken((c) => { c.divisions[0].clubs[2] = 'XXX'; }),
    broken((c) => { c.titles = '3'; delete c.starters; }),
  ];
  // repair() changes the career it is given, so it works on a copy.
  return inputs.map((input) => ({ input, result: CareerRules.repair(copy(input) as CareerData) }));
}

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const out = process.argv[2] ? resolve(process.argv[2]) : join(root, 'unreal/Tests/Golden');
mkdirSync(out, { recursive: true });

const kicks = shots();
const career = { seasons: [12345, 98765].map(season), repairCases: repairCases() };
const write = (file: string, data: unknown, count: number) => {
  // One entry per line keeps the files small and their changes readable.
  const rows = (list: unknown[]) => `[\n${list.map((x) => JSON.stringify(x)).join(',\n')}\n]`;
  const text = Array.isArray(data) ? rows(data)
    : `{\n${Object.entries(data as object).map(([k, v]) => `${JSON.stringify(k)}: ${rows(v)}`).join(',\n')}\n}`;
  writeFileSync(join(out, file), text + '\n');
  console.log(`${file}: ${count}`);
};
const list = (file: string, data: unknown[]) => write(file, data, data.length);

list('rng.json', rng());
list('solver.json', solver());
list('shots.json', kicks.map((k) => k.entry));
list('difficulty.json', difficulty());
list('run.json', runs(kicks.map((k) => k.raw)));
list('daily.json', daily());
list('match.json', match());
list('matches.json', matches());
write('career.json', career, career.seasons.length);
