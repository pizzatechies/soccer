# Commentary and speech

What the commentator, the players and the keepers say, and when. **Nothing is recorded yet**: this folder has the lines, not the
sound. `lines.json` holds 216 lines, 6,456 characters in all, and `tests/` checks them (`python3 -m unittest` in that folder).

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
- **How often:** groups marked `often` speak half the time in open play, `sometimes` a third. Results, the end of a run
  and career news always speak.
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

One take of everything costs about 6,456 ElevenLabs credits (1 per character; `eleven_v4`, which follows the words in brackets).

**Not on the free plan.** Its output can never be used commercially, even after upgrading later
([their help page](https://elevenlabs.io/docs/help-center/legal/can-i-publish-the-content-i-generate-on-the-platform)), and the game is
meant for the stores. Any paid plan includes a commercial licence. Read the service-specific terms before release, and keep the
clips out of this public repository until it is clear that they allow it: until then, put them in the git-ignored
`Content/ThirdParty/Speech/`.
