import { V3 } from '../vec';
import { Club, Clubs } from './club';

export type Role = 'keeper' | 'defender' | 'midfielder' | 'forward';
export type MatchPhase = 'kickOff' | 'live' | 'restart' | 'goal' | 'halfTime' | 'fullTime' | 'swipeSetPiece';
export type RestartKind = 'kickOff' | 'throwIn' | 'corner' | 'goalKick' | 'freeKick' | 'penalty' | 'keeperBall';
export type SetPieceOutcome = 'goal' | 'saved' | 'missed';

export interface MatchConfig {
  home: Club;
  away: Club;
  /** Seconds of simulation per half; shown as 45 minutes. */
  halfLength: number;
  /** False lets the AI play your team too (soak tests, attract mode). */
  userControlled: boolean;
  /** True: goal, half time and swipe set pieces wait for continue/resolve calls. False: they move on by themselves. */
  holdPauses: boolean;
  /** Your direct free kicks in range and your penalties are taken with the swipe. */
  swipeSetPieces: boolean;
  /** Optional per-player skills by formation slot, on the 0..1 rating scale. */
  homeSkills?: number[] | null;
  awaySkills?: number[] | null;
}

export const matchConfig = (o: Partial<MatchConfig> = {}): MatchConfig => ({
  home: Clubs.home, away: Clubs.opponents[1], halfLength: 180, userControlled: true, holdPauses: false,
  swipeSetPieces: true, homeSkills: null, awaySkills: null, ...o,
});

/** One step of your controls. move is a ground direction in world space, length 0..1. */
export interface MatchInput {
  move: V3;
  sprint: boolean;
  /** Pressed this step. */
  pass: boolean;
  through: boolean;
  tackle: boolean;
  switch: boolean;
  /** Held: charging a shot; letting go shoots. */
  shootHeld: boolean;
  /** Held: your player chases the ball carrier. */
  pressHeld: boolean;
}
export const noInput = (): MatchInput => ({
  move: V3.zero, sprint: false, pass: false, through: false, tackle: false, switch: false, shootHeld: false, pressHeld: false,
});

export interface RestartInfo { kind: RestartKind; team: number; spot: V3; taker: number }
/** A free kick or penalty you take with the swipe. ballPos is in the frame of the goal at z=0. */
export interface SetPiece { kind: RestartKind; ballPos: V3; wallCount: number; taker: number }
export interface GoalRecord { team: number; minute: number; number: number }

export class MatchStats {
  readonly shots = [0, 0];
  readonly onTarget = [0, 0];
  readonly fouls = [0, 0];
  readonly corners = [0, 0];
  /** Seconds in possession. */
  readonly possession = [0, 0];
  readonly goals: GoalRecord[] = [];
  possessionPercent(team: number) {
    const total = this.possession[0] + this.possession[1];
    return total <= 0 ? 50 : Math.round((this.possession[team] / total) * 100);
  }
}

export type MatchEventKind =
  | 'whistle' | 'kickOff' | 'pass' | 'shot' | 'clearance' | 'header' | 'tackle' | 'foul' | 'save' | 'catch'
  | 'post' | 'net' | 'bounce' | 'goal' | 'throwIn' | 'corner' | 'goalKick' | 'freeKick' | 'penalty'
  | 'halfTime' | 'fullTime' | 'setPieceSwipe' | 'possession';

/** Something that happened this step, for sound, popups and the crowd. team and player are -1 when not relevant. */
export interface MatchEvent { kind: MatchEventKind; team: number; player: number; pos: V3; value: number }
export const matchEvent = (kind: MatchEventKind, team: number, player: number, pos: V3, value = 0): MatchEvent =>
  ({ kind, team, player, pos, value });

/** Coins paid at full time: a win, draw or loss, plus a bonus for each goal you scored. */
export const MatchRewards = {
  win: 60, draw: 30, loss: 10, perGoal: 10,
  coins(goalsFor: number, goalsAgainst: number) {
    const r = goalsFor > goalsAgainst ? 60 : goalsFor === goalsAgainst ? 30 : 10;
    return r + 10 * Math.max(0, goalsFor);
  },
};

/** One player on the pitch: where they are and what they're doing, for the simulation and the view. */
export class Footballer {
  id = 0;
  team = 0;
  slot = 0;
  number = 0;
  role: Role = 'midfielder';
  /** Top speed multiplier, from the club's rating. */
  pace = 1;
  pos = V3.zero;
  vel = V3.zero;
  /** Unit facing on the ground. */
  dir = new V3(0, 0, 1);
  /** Where the player wants to be this step, and how fast to get there (m/s). */
  target = V3.zero;
  targetSpeed = 0;
  sprinting = false;
  stun = 0;
  kickCooldown = 0;
  tackleCooldown = 0;
  // Animation cues for the view, counting down in seconds.
  kickAnim = 0;
  tackleAnim = 0;
  headerAnim = 0;
  diveAnim = 0;
  /** Keeper dive: sideways direction (-1 left, +1 right, in the keeper's goal frame) and height 0..1. */
  diveSide = 0;
  diveHeight = 0;
  holding = false;
  celebrating = false;
  runPhase = 0;
  get isKeeper() { return this.role === 'keeper'; }
  get canAct() { return this.stun <= 0; }
}
