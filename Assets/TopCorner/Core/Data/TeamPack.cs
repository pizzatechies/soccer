using System;
using System.Collections.Generic;
using System.Text;
using TopCorner.Core.Career;
using TopCorner.Core.Match;

namespace TopCorner.Core.Data
{
    /// <summary>
    /// A team file: changes to the clubs, a pool of player names and an optional starting squad for your club.
    /// Public fields so Unity's JsonUtility can read and write it. Every field is optional.
    /// </summary>
    [Serializable]
    public sealed class TeamPack
    {
        public int version = 1;
        /// <summary>A label for the file, shown on the TEAMS screen.</summary>
        public string title;
        public List<ClubEntry> clubs = new List<ClubEntry>();
        /// <summary>Full names the transfer market and new squads pick from.</summary>
        public List<string> playerNames = new List<string>();
        /// <summary>Your club's squad for a new career.</summary>
        public List<SquadEntry> squad = new List<SquadEntry>();

        public bool IsEmpty => (clubs == null || clubs.Count == 0) && (playerNames == null || playerNames.Count == 0) && (squad == null || squad.Count == 0);
    }

    /// <summary>Changes to one club, found by its fixed id. Empty fields (and a rating of 0) keep what was there.</summary>
    [Serializable]
    public sealed class ClubEntry
    {
        public string id;
        public string name;
        public string code;
        public string kit;
        public string trim;
        public string shorts;
        public string keeper;
        public float rating;
    }

    /// <summary>One player of a starting squad. position is GK, DEF, MID or FWD.</summary>
    [Serializable]
    public sealed class SquadEntry
    {
        public string name;
        public string position;
        public int overall;
        public int age;
    }

    /// <summary>Checks team files and lays them over the built-in clubs.</summary>
    public static class TeamPacks
    {
        public const int MaxNameLength = 24;
        public const int MaxClubs = 64;
        public const int MaxNames = 2000;
        public const int MaxSquadEntries = 30;
        public const float MinRating = 0.5f;
        public const float MaxRating = 1.05f;

        static readonly object Gate = new object();
        static Dictionary<string, Club> _defaults;

        /// <summary>Names from the active team file, or null to use made-up names.</summary>
        public static IReadOnlyList<string> NamePool { get; private set; }

        /// <summary>A starting squad from the active team file, or null.</summary>
        public static IReadOnlyList<SquadEntry> Squad { get; private set; }

        /// <summary>The title of the newest layer that has one.</summary>
        public static string Title { get; private set; }

        // ------------------------------------------------------------------ cleaning

        /// <summary>
        /// A copy of the pack with everything unusable dropped: unknown clubs, bad colours, empty names.
        /// Never throws; a null pack gives an empty one. problems lists what was dropped, for the status line.
        /// </summary>
        public static TeamPack Clean(TeamPack pack, List<string> problems = null)
        {
            var clean = new TeamPack();
            if (pack == null) return clean;
            clean.title = Name(pack.title);

            if (pack.clubs != null)
            {
                var seen = new HashSet<string>();
                foreach (ClubEntry e in pack.clubs)
                {
                    if (clean.clubs.Count >= MaxClubs) { problems?.Add("too many clubs"); break; }
                    string id = e?.id?.Trim().ToUpperInvariant();
                    if (id == null || Clubs.ById(id) == null) { problems?.Add("unknown club " + (e?.id ?? "(no id)")); continue; }
                    if (!seen.Add(id)) { problems?.Add("club " + id + " twice"); continue; }
                    var c = new ClubEntry
                    {
                        id = id,
                        name = Name(e.name),
                        code = Code(e.code),
                        kit = Colour(e.kit),
                        trim = Colour(e.trim),
                        shorts = Colour(e.shorts),
                        keeper = Colour(e.keeper),
                        rating = e.rating > 0f && !float.IsNaN(e.rating) ? Math.Max(MinRating, Math.Min(MaxRating, e.rating)) : 0f,
                    };
                    if (e.code != null && e.code.Trim().Length > 0 && c.code == null) problems?.Add("bad code for " + id);
                    if (BadColour(e.kit, c.kit) || BadColour(e.trim, c.trim) || BadColour(e.shorts, c.shorts) || BadColour(e.keeper, c.keeper))
                        problems?.Add("bad colour for " + id);
                    clean.clubs.Add(c);
                }
            }

            if (pack.playerNames != null)
            {
                var seen = new HashSet<string>();
                foreach (string n in pack.playerNames)
                {
                    if (clean.playerNames.Count >= MaxNames) break;
                    string name = Name(n);
                    if (name != null && seen.Add(name)) clean.playerNames.Add(name);
                }
            }

            if (pack.squad != null)
            {
                foreach (SquadEntry s in pack.squad)
                {
                    if (clean.squad.Count >= MaxSquadEntries) break;
                    string name = Name(s?.name);
                    int pos = PositionIndex(s?.position);
                    if (name == null || pos < 0) { problems?.Add("bad squad player " + (s?.name ?? "")); continue; }
                    clean.squad.Add(new SquadEntry
                    {
                        name = name,
                        position = ((Position)pos).ToString(),
                        overall = s.overall <= 0 ? 70 : Math.Max(45, Math.Min(95, s.overall)),
                        age = s.age <= 0 ? 25 : Math.Max(17, Math.Min(38, s.age)),
                    });
                }
            }
            return clean;
        }

        static bool BadColour(string raw, string clean) => raw != null && raw.Trim().Length > 0 && clean == null;

        /// <summary>A trimmed, single-line name of at most 24 characters, or null.</summary>
        public static string Name(string raw)
        {
            if (raw == null) return null;
            var sb = new StringBuilder(raw.Length);
            foreach (char ch in raw)
            {
                if (char.IsControl(ch)) continue;
                if (sb.Length == 0 && char.IsWhiteSpace(ch)) continue;
                sb.Append(ch);
            }
            string s = sb.ToString().Trim();
            if (s.Length > MaxNameLength) s = s.Substring(0, MaxNameLength).TrimEnd();
            return s.Length == 0 ? null : s;
        }

        /// <summary>2 to 4 letters or digits, in capitals, or null.</summary>
        public static string Code(string raw)
        {
            if (raw == null) return null;
            string s = raw.Trim().ToUpperInvariant();
            if (s.Length < 2 || s.Length > 4) return null;
            foreach (char ch in s)
                if (!(ch >= 'A' && ch <= 'Z') && !(ch >= '0' && ch <= '9')) return null;
            return s;
        }

        /// <summary>A colour as #RRGGBB in capitals, or null. Accepts it without the #.</summary>
        public static string Colour(string raw)
        {
            if (raw == null) return null;
            string s = raw.Trim().ToUpperInvariant();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6) return null;
            foreach (char ch in s)
                if (!(ch >= '0' && ch <= '9') && !(ch >= 'A' && ch <= 'F')) return null;
            return "#" + s;
        }

        /// <summary>0-3 for GK, DEF, MID, FWD (a few spellings), or -1.</summary>
        public static int PositionIndex(string raw)
        {
            switch (raw?.Trim().ToUpperInvariant())
            {
                case "GK": case "G": case "KEEPER": case "GOALKEEPER": return 0;
                case "DEF": case "D": case "DF": case "DEFENDER": return 1;
                case "MID": case "M": case "MF": case "MIDFIELDER": return 2;
                case "FWD": case "F": case "FW": case "ST": case "FORWARD": case "STRIKER": return 3;
                default: return -1;
            }
        }

        // ------------------------------------------------------------------ applying

        /// <summary>
        /// Puts every club back to its built-in values, then lays each pack over them in order, so later packs
        /// win. Pass the downloaded file first and your own edits last. Packs are cleaned first.
        /// </summary>
        public static void Apply(params TeamPack[] layers)
        {
            lock (Gate)
            {
                ResetClubs();
                NamePool = null;
                Squad = null;
                Title = null;
                if (layers == null) return;
                foreach (TeamPack raw in layers)
                {
                    if (raw == null) continue;
                    TeamPack pack = Clean(raw);
                    foreach (ClubEntry e in pack.clubs)
                    {
                        Club c = Clubs.ById(e.id);
                        if (e.name != null) c.Name = e.name;
                        if (e.code != null) c.Short = e.code;
                        if (e.kit != null) c.Kit = e.kit;
                        if (e.trim != null) c.Trim = e.trim;
                        if (e.shorts != null) c.Shorts = e.shorts;
                        if (e.keeper != null) c.KeeperKit = e.keeper;
                        if (e.rating > 0f) c.Rating = e.rating;
                    }
                    if (pack.playerNames.Count > 0) NamePool = pack.playerNames;
                    if (pack.squad.Count > 0) Squad = pack.squad;
                    if (pack.title != null) Title = pack.title;
                }
            }
        }

        /// <summary>Every club back to the built-in teams, with no name pool or squad.</summary>
        public static void Reset() => Apply();

        /// <summary>The built-in values of a club, or null for an unknown id.</summary>
        public static Club Default(string id)
        {
            EnsureDefaults();
            return id != null && _defaults.TryGetValue(id, out Club c) ? c : null;
        }

        static void EnsureDefaults()
        {
            lock (Gate)
            {
                if (_defaults != null) return;
                _defaults = new Dictionary<string, Club>();
                foreach (Club c in Clubs.League) _defaults[c.Id] = Copy(c);
            }
        }

        static void ResetClubs()
        {
            EnsureDefaults();
            foreach (Club c in Clubs.League)
            {
                Club d = _defaults[c.Id];
                c.Name = d.Name;
                c.Short = d.Short;
                c.Kit = d.Kit;
                c.Trim = d.Trim;
                c.Shorts = d.Shorts;
                c.KeeperKit = d.KeeperKit;
                c.Rating = d.Rating;
            }
        }

        static Club Copy(Club c) => new Club
        {
            Id = c.Id, Name = c.Name, Short = c.Short, Level = c.Level, Kit = c.Kit, Trim = c.Trim, Shorts = c.Shorts, KeeperKit = c.KeeperKit, Rating = c.Rating,
        };

        /// <summary>The clubs as they are now, plus the active name pool and squad, as one team file.</summary>
        public static TeamPack Export()
        {
            var pack = new TeamPack { title = Title };
            foreach (Club c in Clubs.League)
            {
                pack.clubs.Add(new ClubEntry
                {
                    id = c.Id, name = c.Name, code = c.Short, kit = c.Kit, trim = c.Trim, shorts = c.Shorts, keeper = c.KeeperKit,
                    rating = (float)Math.Round(c.Rating, 2),
                });
            }
            if (NamePool != null) pack.playerNames.AddRange(NamePool);
            if (Squad != null) pack.squad.AddRange(Squad);
            return pack;
        }

        // ------------------------------------------------------------------ squads

        /// <summary>
        /// The active file's squad as players, if it can fill a 4-4-2 and has 14 to 18 players; otherwise null.
        /// </summary>
        public static List<(Position pos, string name, int overall, int age)> UsableSquad()
        {
            IReadOnlyList<SquadEntry> squad = Squad;
            if (squad == null || squad.Count < Transfers.MinSquad || squad.Count > Transfers.MaxSquad) return null;
            var counts = new int[4];
            var list = new List<(Position, string, int, int)>();
            foreach (SquadEntry s in squad)
            {
                int pos = PositionIndex(s.position);
                if (pos < 0) return null;
                counts[pos]++;
                list.Add(((Position)pos, s.name, s.overall, s.age));
            }
            for (int p = 0; p < 4; p++)
                if (counts[p] < Transfers.Needed[p]) return null;
            return list;
        }
    }
}
