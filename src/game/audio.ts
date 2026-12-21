/** All sound is made in code with WebAudio, so the game ships with no audio files. */
let ctx: AudioContext | null = null;
let master: GainNode | null = null;
let crowdGain: GainNode | null = null;
let muted = false;

function ac() {
  if (!ctx) {
    const C = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
    if (!C) return null;
    ctx = new C();
    master = ctx.createGain();
    master.gain.value = muted ? 0 : 0.8;
    master.connect(ctx.destination);
  }
  if (ctx.state === 'suspended') void ctx.resume();
  return ctx;
}

function noiseBuffer(c: AudioContext, seconds: number) {
  const b = c.createBuffer(1, Math.floor(c.sampleRate * seconds), c.sampleRate);
  const d = b.getChannelData(0);
  let last = 0;
  for (let i = 0; i < d.length; i++) { last = last * 0.97 + (Math.random() * 2 - 1) * 0.03; d[i] = last * 6; }
  return b;
}

function burst(freq: number, q: number, dur: number, vol: number, type: BiquadFilterType = 'bandpass') {
  const c = ac();
  if (!c || !master) return;
  const src = c.createBufferSource();
  src.buffer = noiseBuffer(c, dur);
  const f = c.createBiquadFilter();
  f.type = type;
  f.frequency.value = freq;
  f.Q.value = q;
  const g = c.createGain();
  g.gain.setValueAtTime(vol, c.currentTime);
  g.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + dur);
  src.connect(f).connect(g).connect(master);
  src.start();
}

function tone(freq: number, dur: number, vol: number, type: OscillatorType = 'sine', slide = 0, delay = 0) {
  const c = ac();
  if (!c || !master) return;
  const o = c.createOscillator();
  o.type = type;
  const t0 = c.currentTime + delay;
  o.frequency.setValueAtTime(freq, t0);
  if (slide) o.frequency.exponentialRampToValueAtTime(Math.max(20, freq + slide), t0 + dur);
  const g = c.createGain();
  g.gain.setValueAtTime(0.0001, t0);
  g.gain.exponentialRampToValueAtTime(vol, t0 + 0.01);
  g.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
  o.connect(g).connect(master);
  o.start(t0);
  o.stop(t0 + dur + 0.05);
}

export const sfx = {
  unlock() { ac(); },
  setMuted(m: boolean) {
    muted = m;
    if (master && ctx) master.gain.setTargetAtTime(m ? 0 : 0.8, ctx.currentTime, 0.05);
  },
  kick(power = 1) { tone(140, 0.12, 0.5 * (0.5 + power * 0.5), 'sine', -90); burst(1800, 1, 0.06, 0.25); },
  pass() { tone(170, 0.08, 0.25, 'sine', -80); },
  post() { tone(880, 0.5, 0.3, 'triangle'); tone(1320, 0.4, 0.12, 'sine'); },
  net() { burst(500, 0.6, 0.35, 0.5, 'lowpass'); },
  save() { burst(900, 0.8, 0.18, 0.5); },
  whistle(long = false) {
    tone(2900, long ? 0.6 : 0.25, 0.18, 'square');
    if (long) { tone(2900, 0.25, 0.18, 'square', 0, 0.75); tone(2900, 0.9, 0.18, 'square', 0, 1.15); }
  },
  roar() { burst(700, 0.4, 2.6, 0.7); burst(1500, 0.5, 2.2, 0.35); },
  groan() { burst(300, 0.7, 1.4, 0.5); },
  coin() { tone(1320, 0.08, 0.2, 'square'); tone(1760, 0.14, 0.2, 'square', 0, 0.07); },
  click() { tone(660, 0.05, 0.12, 'triangle'); },
  bad() { tone(220, 0.25, 0.2, 'sawtooth', -80); },
  /** A steady crowd murmur; level 0..1. */
  crowd(level: number) {
    const c = ac();
    if (!c || !master) return;
    if (!crowdGain) {
      const src = c.createBufferSource();
      src.buffer = noiseBuffer(c, 4);
      src.loop = true;
      const f = c.createBiquadFilter();
      f.type = 'bandpass';
      f.frequency.value = 600;
      f.Q.value = 0.5;
      crowdGain = c.createGain();
      crowdGain.gain.value = 0;
      src.connect(f).connect(crowdGain).connect(master);
      src.start();
    }
    crowdGain.gain.setTargetAtTime(level * 0.18, c.currentTime, 0.4);
  },
};
