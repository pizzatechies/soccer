using System;
using System.Collections.Generic;

namespace TopCorner.Core.Career
{
    public enum Position { GK, DEF, MID, FWD }

    public enum TransferResult { Ok, NotFound, NoMoney, SquadFull, TooFewPlayers, NeedPosition }

    /// <summary>A made-up footballer in your squad or on the market.</summary>
    [Serializable]
    public sealed class PlayerData
    {
        public int id;
        public string name;
        public int position;
        public int overall;
        public int age;
        public string club;

        public Position Pos => (Position)position;
    }

    /// <summary>
    /// Your squad and the transfer market: values, buying and selling in coins, the starting eleven,
    /// the market refreshing every three rounds, and players ageing between seasons.
    /// </summary>
    public static class Transfers
    {
        public const int MaxSquad = 18;
        public const int MinSquad = 14;
        public const int MarketSize = 12;
        public const int RefreshEvery = 3;
        public const float SellShare = 0.7f;
        public static readonly int[] Needed = { 1, 4, 4, 2 }; // a 4-4-2: GK, DEF, MID, FWD

        static readonly string[] Initials = { "A.", "B.", "C.", "D.", "E.", "F.", "G.", "H.", "I.", "J.", "K.", "L.", "M.", "N.", "O.", "P.", "R.", "S.", "T.", "V.", "Y.", "Z." };
        static readonly string[] Front = { "Mar", "Kel", "Dor", "Bran", "Ash", "Tor", "Vel", "Hal", "Rad", "Sel", "Fen", "Gar", "Lin", "Mor", "Cal", "Den", "Ost", "Pel", "Ren", "Sut", "Ober", "Quin", "Wes", "Ibar", "Nok", "Tam", "Zor", "Eld" };
        static readonly string[] Back = { "wick", "ford", "ani", "ez", "ov", "sen", "ley", "ini", "oya", "aro", "ell", "inho", "ski", "ard", "ton", "ic", "berg", "ado", "ek", "ura", "and", "ois" };

        // ------------------------------------------------------------------ values

        /// <summary>Overall rating (50-95) on the match engine's 0..1 skill scale.</summary>
        public static float EngineSkill(int overall) => 0.5f + (overall - 50) / 90f;

        public static int Value(PlayerData p)
        {
            double v = 150.0 * Math.Pow(1.10, p.overall - 60);
            if (p.age < 24) v *= 1.25;
            else if (p.age > 30) v *= 0.7;
            return Math.Max(20, (int)Math.Round(v / 10.0) * 10);
        }

        public static int SellPrice(PlayerData p) => Math.Max(10, (int)Math.Round(Value(p) * SellShare / 10.0) * 10);

        // ------------------------------------------------------------------ squads

        static PlayerData Make(CareerData c, Rng rng, Position pos, int overall, int age, string club)
        {
            return new PlayerData
            {
                id = c.nextPlayerId++,
                name = NewName(c, rng),
                position = (int)pos,
                overall = Clamp(overall, 45, 95),
                age = Clamp(age, 17, 38),
                club = club,
            };
        }

        /// <summary>A name from the team file's pool when there is one (avoiding names already in use), else a made-up one.</summary>
        static string NewName(CareerData c, Rng rng)
        {
            IReadOnlyList<string> pool = Data.TeamPacks.NamePool;
            if (pool != null && pool.Count > 0)
            {
                string pick = null;
                for (int tries = 0; tries < 8; tries++)
                {
                    pick = pool[rng.Range(0, pool.Count)];
                    if (!InUse(c, pick)) break;
                }
                return pick;
            }
            return Initials[rng.Range(0, Initials.Length)] + " " + Front[rng.Range(0, Front.Length)] + Back[rng.Range(0, Back.Length)];
        }

        static bool InUse(CareerData c, string name)
        {
            if (c.squad != null) foreach (PlayerData p in c.squad) if (p.name == name) return true;
            if (c.market != null) foreach (PlayerData p in c.market) if (p.name == name) return true;
            return false;
        }

        /// <summary>
        /// Harbour City's first squad: the team file's squad when it has a usable one, otherwise
        /// 2 keepers, 5 defenders, 5 midfielders and 4 forwards, with starters rated about 72-80.
        /// </summary>
        public static void NewSquad(CareerData c, Rng rng)
        {
            c.squad = new List<PlayerData>();
            var fromFile = Data.TeamPacks.UsableSquad();
            if (fromFile != null)
            {
                foreach (var (pos, name, overall, age) in fromFile)
                {
                    PlayerData p = Make(c, rng, pos, overall, age, CareerRules.UserId);
                    p.name = name;
                    c.squad.Add(p);
                }
                PickBestXI(c);
                return;
            }
            int[] counts = { 2, 5, 5, 4 };
            for (int pos = 0; pos < 4; pos++)
            for (int i = 0; i < counts[pos]; i++)
            {
                bool starter = i < Needed[pos];
                int overall = starter ? rng.Range(72, 81) : rng.Range(62, 71);
                c.squad.Add(Make(c, rng, (Position)pos, overall, rng.Range(19, 33), CareerRules.UserId));
            }
            PickBestXI(c);
        }

        /// <summary>The best eleven by position for the 4-4-2.</summary>
        public static void PickBestXI(CareerData c)
        {
            c.starters = new List<int>();
            for (int pos = 0; pos < 4; pos++)
            {
                List<PlayerData> group = ByPosition(c.squad, (Position)pos);
                for (int i = 0; i < Needed[pos] && i < group.Count; i++) c.starters.Add(group[i].id);
            }
        }

        /// <summary>Players of one position, best first.</summary>
        public static List<PlayerData> ByPosition(List<PlayerData> players, Position pos)
        {
            var list = new List<PlayerData>();
            foreach (PlayerData p in players)
                if (p.Pos == pos) list.Add(p);
            list.Sort((a, b) => b.overall != a.overall ? b.overall.CompareTo(a.overall) : a.id.CompareTo(b.id));
            return list;
        }

        public static PlayerData Find(List<PlayerData> list, int id)
        {
            if (list == null) return null;
            foreach (PlayerData p in list)
                if (p.id == id) return p;
            return null;
        }

        public static bool IsStarter(CareerData c, int id) => c.starters != null && c.starters.Contains(id);

        /// <summary>True when the starters make exactly a 4-4-2 from players in the squad.</summary>
        public static bool LineupValid(CareerData c)
        {
            if (c.starters == null || c.starters.Count != 11) return false;
            var counts = new int[4];
            var seen = new HashSet<int>();
            foreach (int id in c.starters)
            {
                PlayerData p = Find(c.squad, id);
                if (p == null || !seen.Add(id)) return false;
                counts[p.position]++;
            }
            for (int i = 0; i < 4; i++)
                if (counts[i] != Needed[i]) return false;
            return true;
        }

        /// <summary>The eleven by formation slot: 0 keeper, 1-4 defenders, 5-8 midfielders, 9-10 forwards.</summary>
        public static PlayerData[] Lineup(CareerData c)
        {
            if (!LineupValid(c)) PickBestXI(c);
            var slots = new PlayerData[11];
            int next = 0;
            for (int pos = 0; pos < 4; pos++)
            {
                var group = new List<PlayerData>();
                foreach (int id in c.starters)
                {
                    PlayerData p = Find(c.squad, id);
                    if (p != null && p.position == pos) group.Add(p);
                }
                group.Sort((a, b) => b.overall.CompareTo(a.overall));
                foreach (PlayerData p in group)
                    if (next < 11) slots[next++] = p;
            }
            return slots;
        }

        /// <summary>The starters' skills by slot, for the match engine.</summary>
        public static float[] Skills(CareerData c)
        {
            PlayerData[] xi = Lineup(c);
            var skills = new float[11];
            for (int i = 0; i < 11; i++) skills[i] = xi[i] != null ? EngineSkill(xi[i].overall) : 0.6f;
            return skills;
        }

        /// <summary>The starting eleven's average overall.</summary>
        public static int TeamOverall(CareerData c)
        {
            PlayerData[] xi = Lineup(c);
            int sum = 0, n = 0;
            foreach (PlayerData p in xi)
                if (p != null) { sum += p.overall; n++; }
            return n == 0 ? 0 : (int)Math.Round(sum / (double)n);
        }

        /// <summary>Puts a bench player in, in place of the weakest starter in the same position.</summary>
        public static bool Start(CareerData c, int benchId)
        {
            if (!LineupValid(c)) PickBestXI(c);
            PlayerData p = Find(c.squad, benchId);
            if (p == null || IsStarter(c, benchId)) return false;
            PlayerData weakest = null;
            foreach (int id in c.starters)
            {
                PlayerData s = Find(c.squad, id);
                if (s != null && s.Pos == p.Pos && (weakest == null || s.overall < weakest.overall)) weakest = s;
            }
            if (weakest == null) return false;
            c.starters[c.starters.IndexOf(weakest.id)] = benchId;
            return true;
        }

        // ------------------------------------------------------------------ buying and selling

        public static TransferResult Buy(CareerData c, int id, ref int coins)
        {
            PlayerData p = Find(c.market, id);
            if (p == null) return TransferResult.NotFound;
            if (c.squad.Count >= MaxSquad) return TransferResult.SquadFull;
            int price = Value(p);
            if (coins < price) return TransferResult.NoMoney;
            coins -= price;
            c.market.Remove(p);
            p.club = CareerRules.UserId;
            c.squad.Add(p);
            // A signing better than a starter in his position walks straight into the team.
            if (!LineupValid(c)) PickBestXI(c);
            else
            {
                foreach (int sid in c.starters)
                {
                    PlayerData s = Find(c.squad, sid);
                    if (s != null && s.Pos == p.Pos && s.overall < p.overall)
                    {
                        Start(c, p.id);
                        break;
                    }
                }
            }
            return TransferResult.Ok;
        }

        /// <summary>Why a player can't be sold, or Ok.</summary>
        public static TransferResult CanSell(CareerData c, int id)
        {
            PlayerData p = Find(c.squad, id);
            if (p == null) return TransferResult.NotFound;
            if (c.squad.Count <= MinSquad) return TransferResult.TooFewPlayers;
            if (ByPosition(c.squad, p.Pos).Count <= Needed[p.position]) return TransferResult.NeedPosition;
            return TransferResult.Ok;
        }

        public static TransferResult Sell(CareerData c, int id, ref int coins)
        {
            TransferResult why = CanSell(c, id);
            if (why != TransferResult.Ok) return why;
            PlayerData p = Find(c.squad, id);
            coins += SellPrice(p);
            c.squad.Remove(p);
            if (IsStarter(c, id))
            {
                // The best bench player in his position takes his place.
                List<PlayerData> group = ByPosition(c.squad, p.Pos);
                int index = c.starters.IndexOf(id);
                PlayerData sub = null;
                foreach (PlayerData q in group)
                    if (!IsStarter(c, q.id)) { sub = q; break; }
                if (sub != null) c.starters[index] = sub.id;
                else PickBestXI(c);
            }
            return TransferResult.Ok;
        }

        // ------------------------------------------------------------------ the market

        static int Stamp(CareerData c) => c.season * 100 + c.round / RefreshEvery;

        /// <summary>Refreshes the market when three rounds have passed or a new season began. True if it changed.</summary>
        public static bool EnsureMarket(CareerData c)
        {
            if (c.market != null && c.market.Count > 0 && c.marketStamp == Stamp(c)) return false;
            RefreshMarket(c, new Rng((uint)Stamp(c) * 2246822519u + c.seed));
            return true;
        }

        public static void RefreshMarket(CareerData c, Rng rng)
        {
            c.market = new List<PlayerData>();
            c.marketStamp = Stamp(c);
            Position[] mix = { Position.GK, Position.GK, Position.DEF, Position.DEF, Position.DEF, Position.MID, Position.MID, Position.MID, Position.MID, Position.FWD, Position.FWD, Position.FWD };
            bool top = c.userDivision == 0;
            for (int i = 0; i < MarketSize; i++)
            {
                // Mostly squad players, with a few stars that need saving up for.
                float roll = rng.NextFloat();
                int overall = roll < 0.55f ? rng.Range(top ? 66 : 60, top ? 78 : 74)
                    : roll < 0.88f ? rng.Range(top ? 76 : 72, top ? 86 : 82)
                    : rng.Range(top ? 85 : 80, top ? 93 : 88);
                int age = roll < 0.3f ? rng.Range(17, 23) : rng.Range(21, 35);
                List<string> others = OtherClubs(c);
                string club = others[rng.Range(0, others.Count)];
                c.market.Add(Make(c, rng, mix[i], overall, age, club));
            }
        }

        static List<string> OtherClubs(CareerData c)
        {
            var list = new List<string>();
            foreach (DivisionData d in c.divisions)
                foreach (string id in d.clubs)
                    if (id != CareerRules.UserId) list.Add(id);
            return list;
        }

        // ------------------------------------------------------------------ seasons

        /// <summary>A year older: young players improve, older ones fade.</summary>
        public static void AgeSquad(CareerData c, Rng rng)
        {
            foreach (PlayerData p in c.squad)
            {
                p.age++;
                int change = p.age < 24 ? rng.Range(1, 4) : p.age <= 30 ? rng.Range(-1, 2) : -rng.Range(1, 4);
                p.overall = Clamp(p.overall + change, 45, 95);
            }
            if (!LineupValid(c)) PickBestXI(c);
        }

        /// <summary>Gives an older or broken career a usable squad and market.</summary>
        public static void Repair(CareerData c)
        {
            if (c.nextPlayerId < 1) c.nextPlayerId = 1;
            c.squad?.RemoveAll(p => p == null);
            if (c.squad == null || c.squad.Count < MinSquad || !HasEnoughByPosition(c.squad))
            {
                NewSquad(c, new Rng(c.seed * 7919u + 17u));
                c.market = null;
            }
            var ids = new HashSet<int>();
            foreach (PlayerData p in c.squad)
            {
                if (p.id <= 0 || !ids.Add(p.id)) p.id = c.nextPlayerId++;
                p.overall = Clamp(p.overall, 45, 95);
                p.age = Clamp(p.age, 17, 38);
                p.position = Clamp(p.position, 0, 3);
                if (string.IsNullOrEmpty(p.name)) p.name = "Player " + p.id;
                if (p.id >= c.nextPlayerId) c.nextPlayerId = p.id + 1;
            }
            if (c.market != null)
            {
                foreach (PlayerData p in c.market)
                    if (p.id >= c.nextPlayerId) c.nextPlayerId = p.id + 1;
                c.market.RemoveAll(p => p == null || ids.Contains(p.id));
            }
            if (!LineupValid(c)) PickBestXI(c);
            EnsureMarket(c);
        }

        static bool HasEnoughByPosition(List<PlayerData> squad)
        {
            var counts = new int[4];
            foreach (PlayerData p in squad)
                if (p != null && p.position >= 0 && p.position < 4) counts[p.position]++;
            for (int i = 0; i < 4; i++)
                if (counts[i] < Needed[i]) return false;
            return true;
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
