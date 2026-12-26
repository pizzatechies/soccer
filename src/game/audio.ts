import { LOOP_LEAD, SoundName, Sounds, files, picker } from './sounds';
import { Said, Talk, clips } from './speech';

/**
 * The crowd, the ball and the whistle are real recordings (public/sounds). The commentator and the players are recorded lines
 * (public/speech). Only the menu's beeps are made in code.
 */
let ctx: AudioContext | null = null;
let master: GainNode | null = null;
/** The crowd on its own, so that it can make room for the commentator. */
let stands: GainNode | null = null;
let muted = false;
/** Why the game must be silent right now, if it must: an ad is showing, or the app is in the background. */
const hushed = new Set<'ad' | 'away'>();

/** iPhones mute a web page's sound with the silent switch unless it says that sound is what it is for (iOS 17 and later). */
function session() {
  const s = (navigator as unknown as { audioSession?: { type: string } }).audioSession;
  if (s) s.type = muted ? 'ambient' : 'playback';
}
/** Inside the iPhone app, sound files come without a status (0), which counts as "not ok" although the file is there. */
const arrived = (r: Response) => r.ok || r.status === 0;

function ac() {
  if (!ctx) {
    session();
    const C = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
    if (!C) return null;
    ctx = new C();
    master = ctx.createGain();
    master.gain.value = muted ? 0 : 0.8;
    // Catches the loudest moments, when the roar, the net and the commentator come together.
    const limit = ctx.createDynamicsCompressor();
    limit.threshold.value = -4;
    limit.knee.value = 4;
    limit.ratio.value = 12;
    limit.attack.value = 0.002;
    limit.release.value = 0.15;
    master.connect(limit).connect(ctx.destination);
    stands = ctx.createGain();
    stands.connect(master);
    void load(ctx);
  }
  // Not only 'suspended': after a phone call an iPhone says 'interrupted'.
  if (!hushed.size && ctx.state !== 'running') void ctx.resume().catch(() => {});
  return ctx;
}

/** The recordings, once they have loaded. */
const loaded = new Map<string, AudioBuffer>();
const pick = picker();
const volume = (db: number) => 10 ** (db / 20);
let loading = false;

/** Fetches every recording, the crowd's loops first. A sound that has not arrived yet is simply not heard. */
async function load(c: AudioContext) {
  if (loading) return;
  loading = true;
  const get = async (name: SoundName, file: string) => {
    try {
      const got = await fetch(`${import.meta.env.BASE_URL}sounds/${file}`);
      if (!arrived(got)) return;
      loaded.set(file, await c.decodeAudioData(await got.arrayBuffer()));
      if ('loop' in Sounds[name]) startLoop(c, name);
    } catch { /* no sound rather than no game */ }
  };
  const all = Object.keys(Sounds) as SoundName[], isLoop = (n: SoundName) => 'loop' in Sounds[n];
  await Promise.all(all.filter(isLoop).map((n) => get(n, files(n)[0])));
  await Promise.all(all.filter((n) => !isLoop(n)).flatMap((n) => files(n).map((f) => get(n, f))));
  await loadSpeech();
}

/** Plays one version of a recording. quieter: dB on top of its own volume. rate: 1 is as recorded. */
function play(name: SoundName, quieter = 0, delay = 0, rate = 1) {
  const c = ac();
  const list = files(name), buffer = loaded.get(list[pick(name, list.length)]);
  if (!c || !master || !stands || !buffer) return null;
  const src = c.createBufferSource(), g = c.createGain();
  src.buffer = buffer;
  src.playbackRate.value = rate;
  g.gain.value = volume(Sounds[name].db + quieter);
  src.connect(g).connect(name.startsWith('Crowd') ? stands : master);
  src.start(c.currentTime + delay);
  return { src, g };
}
/** A little higher or lower each time, so that two in a row never sound the same. */
const vary = () => 0.95 + Math.random() * 0.1;

/** The crowd is two loops on top of each other, mixed by how exciting it is, with single reactions over them. */
const loops: Partial<Record<SoundName, GainNode>> = {};
let mood = 0;
let quietUntil = 0;
function startLoop(c: AudioContext, name: SoundName) {
  if (loops[name] || !stands) return;
  const src = c.createBufferSource(), g = c.createGain(), { loop } = Sounds[name] as { loop: number };
  src.buffer = loaded.get(files(name)[0])!;
  src.loop = true;
  src.loopStart = LOOP_LEAD;
  src.loopEnd = LOOP_LEAD + loop;
  g.gain.value = 0;
  src.connect(g).connect(stands);
  src.start(0, LOOP_LEAD + Math.random() * loop);
  loops[name] = g;
  mixCrowd(c);
}
function mixCrowd(c: AudioContext) {
  const hush = c.currentTime < quietUntil ? 0.5 : 1;
  const set = (name: SoundName, share: number, seconds: number) =>
    loops[name]?.gain.setTargetAtTime(volume(Sounds[name].db) * share * hush, c.currentTime, seconds);
  set('Crowd_Calm', Math.min(1, mood * 2), 0.4);
  const excited = Math.max(0, mood - 0.5) * 2;
  set('Crowd_Excited', excited, excited > 0.5 ? 0.5 : 1.3);
}

let clap: ReturnType<typeof play> = null;

/** The spoken lines stay packed until they are said: unpacked, all of them would take 80 MB. */
const speech = new Map<string, ArrayBuffer>();
/** The recordings are MP3s of 48 kbit/s, so a file's size gives its length. */
const length = (clip: string) => (speech.get(clip)?.byteLength ?? 0) / 6000;
const talk = new Talk(length);
let voices = true;
let speechLoading = false;
/** The commentator's lines that are playing or about to. */
let telling: { g: GainNode; src: AudioBufferSourceNode | null }[] = [];

/** A few at a time, so that the game's other files are never kept waiting. */
async function loadSpeech() {
  if (speechLoading || !voices) return;
  speechLoading = true;
  const queue = [...clips];
  const next = async () => {
    for (let clip = queue.shift(); clip; clip = queue.shift()) {
      try {
        const got = await fetch(`${import.meta.env.BASE_URL}speech/${clip}.mp3`);
        if (arrived(got)) speech.set(clip, await got.arrayBuffer());
      } catch { /* that line is not said */ }
    }
  };
  await Promise.all([next(), next(), next(), next()]);
}

/** Stops the commentator, softly. */
function breakOff(c: AudioContext) {
  for (const { src, g } of telling) { g.gain.setTargetAtTime(0, c.currentTime, 0.03); src?.stop(c.currentTime + 0.15); }
  telling = [];
  stands?.gain.cancelScheduledValues(c.currentTime);
  stands?.gain.setTargetAtTime(1, c.currentTime, 0.2);
}

async function speak(c: AudioContext, s: Said, where: { pan: number; far: number }) {
  const at = c.currentTime + s.delay, story = s.voice === 'commentator';
  if (s.cut) breakOff(c);
  const packed = speech.get(s.clip);
  if (!packed || !master || !stands) return;
  const src = c.createBufferSource(), g = c.createGain(), line: (typeof telling)[number] = { g, src: null };
  if (story) {
    telling.push(line);
    // The crowd steps back by 4 dB while the commentator speaks.
    const from = Math.max(c.currentTime, at - 0.1);
    stands.gain.cancelScheduledValues(from);
    stands.gain.setTargetAtTime(volume(-4), from, 0.06);
    stands.gain.setTargetAtTime(1, at + length(s.clip), 0.2);
  }
  try { src.buffer = await c.decodeAudioData(packed.slice(0)); } catch { return; }
  if (story) {
    if (!telling.includes(line)) return;
    line.src = src;
    g.gain.value = volume(3);
    src.connect(g).connect(master);
    src.onended = () => { telling = telling.filter((t) => t !== line); };
  } else {
    const pan = c.createStereoPanner();
    pan.pan.value = Math.max(-0.8, Math.min(0.8, where.pan));
    g.gain.value = volume(-1) * Math.min(1, 9 / Math.max(1, where.far));
    src.connect(g).connect(pan).connect(master);
  }
  src.start(Math.max(at, c.currentTime));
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
  /** Silences everything while an ad is showing or the app is away, and brings it back once neither is true. */
  hush(on: boolean, why: 'ad' | 'away') {
    if (on) hushed.add(why); else hushed.delete(why);
    if (ctx) void (hushed.size ? ctx.suspend() : ctx.resume()).catch(() => {});
  },
  setMuted(m: boolean) {
    muted = m;
    session();
    if (master && ctx) master.gain.setTargetAtTime(m ? 0 : 0.8, ctx.currentTime, 0.05);
  },
  kick(power = 1) {
    clap?.g.gain.setTargetAtTime(0, ctx!.currentTime, 0.1);
    clap = null;
    play(power > 0.7 ? 'Kick_Hard' : 'Kick', power > 0.7 ? -3 + power * 3 : -4 + power * 4, 0, vary());
  },
  pass() { play('Kick', -8, 0, vary()); },
  bounce(speed: number) { play('Bounce', -Math.max(0, 14 - speed * 1.5), 0, vary()); },
  post() { play('Post', 0, 0, vary()); play('Crowd_Ooh', 0, 0.2); },
  net() { play('Net', 0, 0, vary()); },
  caught() { play('Glove', 0, 0, vary()); play('Crowd_Cheer', -6, 0.25); },
  parried() { play('Parry', 0, 0, vary()); play('Crowd_Cheer', -3, 0.2); },
  blocked() { play('Parry', -3, 0, vary()); play('Crowd_Ooh', -4, 0.25); },
  whistle(kind: 'short' | 'long' | 'end' = 'short') { play(kind === 'short' ? 'Whistle_Short' : kind === 'long' ? 'Whistle_Long' : 'Whistle_End'); },
  /** A goal for you: the whole ground goes up, a moment after the ball is in. */
  roar() { play('Crowd_Goal', 0, 0.15); },
  /** A goal against you: a few away fans, and the home crowd goes quiet. */
  silence() {
    const c = ac();
    if (!c) return;
    play('Crowd_Cheer', -8, 0.3);
    quietUntil = c.currentTime + 8;
    mixCrowd(c);
  },
  ooh() { play('Crowd_Ooh', 0, 0.1); },
  /** The crowd claps faster and faster until the ball is kicked. */
  clap() { if (!clap) clap = play('Crowd_Clap', -3); },
  /** Tells the commentator and the players what happened, the most special first. pan and far: where the shouting comes from. */
  say(moments: string[], { ours = true, club = '', pan = 0, far = 9 } = {}) {
    const c = ac();
    if (!c || !voices || muted) return;
    for (const s of talk.at(c.currentTime, moments, { ours, club })) void speak(c, s, { pan, far });
  },
  /** Turns the commentary and the players' voices on or off. */
  setVoices(on: boolean) {
    voices = on;
    if (!ctx) return;
    if (on) void loadSpeech(); else breakOff(ctx);
  },
  coin() { tone(1320, 0.08, 0.2, 'square'); tone(1760, 0.14, 0.2, 'square', 0, 0.07); },
  click() { tone(660, 0.05, 0.12, 'triangle'); },
  bad() { tone(220, 0.25, 0.2, 'sawtooth', -80); },
  /** How loud and excited the crowd is, 0 to 1. Can be called every frame. */
  crowd(level: number) {
    const c = ac(), next = Math.min(1, Math.max(0, level));
    // Not every frame: only when the mood has really moved, or the hush after a goal against you is over.
    if (!c || (Math.abs(next - mood) < 0.03 && !(quietUntil && c.currentTime > quietUntil))) return;
    if (c.currentTime > quietUntil) quietUntil = 0;
    mood = next;
    mixCrowd(c);
  },
};
