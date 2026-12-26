/**
 * Finds the free kick shown in the demo video: a real one, played by the game's own rules. It curls over the wall and into the
 * top corner, with the keeper at full stretch. Writes where the ball and the keeper are, 240 times a second.
 *
 *   npx tsx tools/film.ts    writes unreal/Art/Source/film.json
 */
import { writeFileSync } from 'node:fs';
import { Difficulty } from '../src/core/difficulty';
import { KeeperBrain } from '../src/core/keeper';
import { Pitch } from '../src/core/pitch';
import { Rng } from '../src/core/rng';
import { ShotSimulator, shotSetup } from '../src/core/shot';
import { ShotSolver } from '../src/core/solver';
import { V3 } from '../src/core/vec';

const start = new V3(-4.5, Pitch.ballRadius, -23);
const skill = { reaction: 0.35, diveSpeed: 4.5, slideMax: 1.9, jumpReach: 0.55, errorStd: 0, curlRead: 0.8 };
let best: { score: number; run: ReturnType<typeof play> } | null = null;

function play(x: number, y: number, power: number, curl: number) {
  const wall = Difficulty.buildWall(start, 4), keeper = new KeeperBrain(skill, -0.5, new Rng(3));
  const sim = new ShotSimulator(shotSetup({ ballStart: start, wall, keeper }));
  sim.kick(ShotSolver.solve(start, new V3(x, y, 0), ShotSolver.speedFor(power), curl));
  const path: number[][] = [];
  let gap = 9, over = 9;
  while (sim.time < 2.6) {
    const p = sim.ball.p, k = keeper.pose;
    path.push([p.x, p.y, p.z, k.x, k.lift, k.roll, k.dive01].map((v) => +v.toFixed(4)));
    if (!sim.resolved) gap = Math.min(gap, p.sub(keeper.handsCenter).length());
    if (Math.abs(p.z - wall[1].z) < 0.3) over = Math.min(over, p.y - 1.79 - 0.4);
    sim.advance(1 / 240);
  }
  return { path, gap, over, report: sim.report, wall, events: sim.events.map((e) => ({ kind: e.kind, time: e.time, speed: e.speed, at: [e.position.x, e.position.y, e.position.z] })), kick: { x, y, power, curl } };
}
for (const x of [2.7, 2.9, 3.1])
  for (const y of [1.7, 1.85, 2.0, 2.15])
    for (const power of [0.4, 0.5, 0.6, 0.7])
      for (const curl of [-1, -0.8, 0.8, 1]) {
        const run = play(x, y, power, curl), r = run.report;
        if (!r.isGoal || r.touchedPost || r.touchedKeeper || r.hitWall) continue;
        // It should bend a lot, only just clear the wall, and only just beat the keeper.
        const score = r.curlBend * 0.8 - run.gap * 1.5 - Math.max(0, run.over - 0.4) * 1.5;
        if (!best || score > best.score) best = { score, run };
      }
if (!best) throw new Error('no goal found');
const { path, ...facts } = best.run;
console.log(JSON.stringify({ ...facts, wall: facts.wall.map((p) => [p.x, p.z]) }, null, 1));
writeFileSync('unreal/Art/Source/film.json', JSON.stringify({ about: 'The free kick in the demo video, from tools/film.ts. Ball x, height, z; keeper x, lift, roll, dive; 240 a second.', wall: facts.wall.map((p) => [p.x, p.z]), events: facts.events, path }));
