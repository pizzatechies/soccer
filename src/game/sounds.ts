/**
 * The recordings the game plays, in public/sounds: how many versions each has, its volume in dB and, for a loop, its length in
 * seconds. `python unreal/Audio/Source/sounds.py web` makes the files; unreal/Audio/sounds.json is the full list.
 */
export const Sounds = {
  Crowd_Calm: { files: 1, db: -6, loop: 35 },
  Crowd_Excited: { files: 1, db: -5, loop: 23.5 },
  Crowd_Clap: { files: 1, db: -5 },
  Crowd_Goal: { files: 3, db: 0 },
  Crowd_Cheer: { files: 3, db: -5 },
  Crowd_Ooh: { files: 4, db: -4 },
  Kick: { files: 5, db: -4 },
  Kick_Hard: { files: 2, db: 0 },
  Bounce: { files: 4, db: -10 },
  Net: { files: 3, db: -3 },
  Post: { files: 3, db: -2 },
  Glove: { files: 5, db: -4 },
  Parry: { files: 3, db: -4 },
  Whistle_Short: { files: 2, db: -8 },
  Whistle_Long: { files: 2, db: -8 },
  Whistle_End: { files: 1, db: -7 },
} satisfies Record<string, { files: number; db: number; loop?: number }>;
export type SoundName = keyof typeof Sounds;

/** A loop's file starts this many seconds before the loop does, so that MP3's padding never falls inside it. */
export const LOOP_LEAD = 0.15;

/** The file names of a sound's versions. */
export function files(name: SoundName): string[] {
  const n = Sounds[name].files;
  return n === 1 ? [`${name}.mp3`] : Array.from({ length: n }, (_, i) => `${name}_${String(i + 1).padStart(2, '0')}.mp3`);
}

/** Picks a version at random, never the same one twice in a row. */
export function picker(random: () => number = Math.random) {
  const last: Record<string, number> = {};
  return (name: string, n: number): number => {
    if (n === 1) return 0;
    let i = Math.min(n - 1, Math.floor(random() * n));
    if (i === last[name]) i = (i + 1) % n;
    return (last[name] = i);
  };
}
