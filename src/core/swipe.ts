import { V2, clamp, clamp01 } from './vec';

/** One pointer sample: screen position in pixels (y up) and time in seconds. */
export interface SwipeSample { position: V2; time: number }
/** What a swipe asks for: where it ended (pixels), how hard (0-1) and how much bend (-1 left .. +1 right). */
export interface SwipeShot { end: V2; power01: number; curl: number }

/** Turns a finger or mouse swipe into a shot request. */
export const SwipeReader = {
  /** Shortest swipe that counts, in screen heights. */
  minLength: 0.06,
  /** The swipe must point at least this much upward (fraction of its length). */
  minUpward: 0.35,
  /** Swipe speed (screen heights per second) for zero and for full power. */
  slowSpeed: 0.6,
  fastSpeed: 3.2,
  curlDeadZone: 0.03,
  fullCurl: 0.3,
  /** The flick speed is measured over this final stretch of the swipe. */
  flickWindow: 0.15,

  read(s: SwipeSample[], screenHeight: number): SwipeShot | null {
    if (!s || s.length < 2 || screenHeight <= 0) return null;
    const R = SwipeReader;
    const p0 = s[0].position, pn = s[s.length - 1].position;
    const chord = pn.sub(p0).div(screenHeight);
    const len = chord.length();
    if (len < R.minLength || chord.y < R.minUpward * len) return null;
    const duration = Math.max(s[s.length - 1].time - s[0].time, 1 / 60);
    const speed = Math.max(len / duration, R.flickSpeed(s, screenHeight));
    const power01 = clamp01((speed - R.slowSpeed) / (R.fastSpeed - R.slowSpeed));
    const dir = chord.div(len);
    let best = 0;
    for (let i = 1; i < s.length - 1; i++) {
      const d = s[i].position.sub(p0).div(screenHeight);
      const perp = d.x * dir.y - d.y * dir.x; // + when the point is right of the chord
      if (Math.abs(perp) > Math.abs(best)) best = perp;
    }
    const bend = best / len;
    const curl = Math.abs(bend) < R.curlDeadZone ? 0 : clamp(bend / R.fullCurl, -1, 1);
    return { end: pn, power01, curl };
  },

  flickSpeed(s: SwipeSample[], screenHeight: number): number {
    const endTime = s[s.length - 1].time;
    let path = 0, start = endTime;
    for (let i = s.length - 1; i > 0; i--) {
      path += s[i].position.dist(s[i - 1].position);
      start = s[i - 1].time;
      if (endTime - start >= SwipeReader.flickWindow) break;
    }
    return path / screenHeight / Math.max(endTime - start, 1 / 60);
  },
};
