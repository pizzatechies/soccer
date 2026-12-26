# Sound

Two parts: **the game's sounds**, which are ready, and **commentary and speech**, which is written but not recorded.

# The game's sounds

`Export/` holds 58 WAV files (48 kHz, 16-bit) for 20 sounds: the crowd, the ball, the net, the posts, the gloves, steps and the
whistle. `sounds.json` says what each one is, how loud it is and when it plays. All are cut from real recordings, with no
synthetic noise: the crowds were recorded in full football grounds.

- **Licence:** every recording is CC0 (public domain), so we may change, ship and share it. `sources.json` lists each one with its
  page, author and what we used it for. We checked the crowd parts for words with a speech recogniser: it heard no club names.
- **Build them again:** `python Source/sounds.py fetch`, then `python Source/sounds.py`. Needs numpy, scipy and ffmpeg.
- **Import:** drag `Export/` into the Content Browser. Turn on Looping for the sounds marked `loop`. Put each numbered set in a
  Random node without repeats, and add a little change of pitch (0.95 to 1.05) to kicks, bounces and steps.

## The crowd

The crowd is never silent and never the same twice. It is layers, not one clip:

1. `Crowd_Calm` always plays. Start it at a random place.
2. `Crowd_Excited` fades in over it in 1.5 s and out in 4 s, by how close the ball is to a goal.
3. `Crowd_Clap` is the slow clap that speeds up before a free kick. Start it as the player steps back, and fade it out in 0.3 s at the kick.
4. On top come single reactions. A goal: 0.15 s after the ball crosses the line, because a crowd needs a moment. Then
   `Crowd_Applause` as the roar dies. Near misses get `Crowd_Ooh`.

The away side's goal gets `Crowd_Cheer` at half the volume, and `Crowd_Calm` drops by 6 dB for 8 seconds: the home fans go quiet.

## The ball and the players

These are dry, with no echo in them. Play them in the scene: full volume within 5 m, then fading to a quarter at 40 m. Send
about 15% to a stadium reverb (a 2 second tail, 60 ms before it starts). Kicks and posts are quick, so play them on the exact frame.

# Commentary and speech

What the commentator, the players and the keepers say, and when. `lines.json` holds 216 lines, 6,499 characters in all. Each one is
recorded in `Speech/` as `<group>_<number>.wav`: mono, 24 kHz, all equally loud. `tests/` checks the lines and the recordings
(`python3 -m unittest` in that folder). The web and phone game speaks them too (`src/game/speech.ts`).

| Voice | Lines | Sounds like |
|---|---|---|
| Commentator | 165 | A warm British football commentator who can roar |
| Two players | 38 | One young and bright, one deeper, the captain |
| Keeper | 13 | Loud and rough, ordering the wall about |

All the text is our own. The only names are the 16 made-up clubs. No real players, clubs or commentators, and no copies of
their voices or famous lines.

## When somebody speaks

Each group in `lines.json` lists the moments it belongs to: events from `src/core` (`match.save`, `miss.wide`, `bonus.curl`) or
the ones under `moments`, which the game works out from them. `quiet` lists the events nobody talks about, and why.

- **One commentator line at a time.** Goals and penalties cut off whatever is being said, with a 0.1 s fade. Anything else waits
  for silence, and is dropped if it is more than a second late.
- **Room to breathe:** at least 4 seconds between commentator lines in open play. Goals, misses and whistles may come sooner.
- **Order on a goal:** the roar, 0.3 s later the line, then the club's name. A bonus line replaces the plain goal line.
- **No repeats:** go through a group in a shuffled order before any line comes again.
- **How often:** groups marked `often` speak half the time in open play, `sometimes` a third. After 12 seconds of silence the next
  chance is always taken. Results, the end of a run and career news always speak.
- **Players** speak from where they stand, quieter with distance, never more than two at once. Only your own team calls for the ball.
- **Not the game's dice.** Pick lines with a random stream of their own, never with `Rng`. Otherwise turning the sound off would
  change the match.

## On the phone

- **Mouths:** the heads have `Talk_Open`, `Talk_Smile`, `Blink` and `Brow_Up`. Drive `Talk_Open` from the clip's loudness, and add
  `Talk_Smile` for goals. That is enough at playing distance.
- **Settings:** separate switches for commentary, players' voices, and subtitles. Subtitles are the lines without the words in brackets.
- **Mix:** the crowd drops by 4 dB while the commentator speaks. The commentator is plain stereo, the players are in the scene.
- **Size:** about 6 minutes of speech. In mono at 64 kbit/s that is about 3 MB.

## Recording

The voices come from two open models that run on any computer, for free, and whose output may be sold in a game:

| Model | Licence | What it does |
|---|---|---|
| [Kokoro](https://huggingface.co/hexgrad/Kokoro-82M) | Apache 2.0 | Invents the four voices: blends of its own, in `Source/voices/` |
| [Chatterbox](https://huggingface.co/ResembleAI/chatterbox) | MIT | Says the lines in those voices, calm or shouting |

Nobody's real voice is copied. Chatterbox hides a watermark that can't be heard in what it makes, to mark it as computer speech; it is
still there. Some stores, Steam for one, ask whether a game contains AI-made content: the answer is yes, for the voices.

`Source/speech.py` does it all and says what it needs. Change a line in `lines.json`, then:

```
python Source/speech.py lines <chatterbox folder>    only records what is missing or has changed
python Source/speech.py web                          the small MP3s for the web and phone game
```

A speech recogniser listens to every take, and up to six are made until the words are right. `speech.json` keeps what it heard, so
the tests notice a line that was changed but not recorded again. Don't like how a line sounds? Name it to get another take:
`python Source/speech.py lines <chatterbox folder> fk_goal_01`.
