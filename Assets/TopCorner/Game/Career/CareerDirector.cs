using System.Collections.Generic;
using System.Threading.Tasks;
using TopCorner.Core;
using TopCorner.Core.Career;
using TopCorner.Core.Match;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// Runs Career: the hub, your league games (played through the match director), the other games
    /// of the round (played by the match engine on background threads while you play), the round's
    /// results, and the end of each season with promotion, relegation and coins.
    /// </summary>
    public sealed class CareerDirector : MonoBehaviour
    {
        enum Stage { Off, Hub, Transfers, Match, Waiting, Round, Season }

        sealed class Running
        {
            public SimJob Job;
            public Task<(int, int)> Task;
        }

        GameDirector _d;
        CareerScreens _screens;
        TransferScreen _transfers;
        Stage _stage;
        readonly List<Running> _running = new List<Running>();
        Dictionary<string, int> _before;
        int _userFor, _userAgainst;
        bool _userSimulated;
        bool _userKnown;
        int _session;
        float _waitTime;
        SeasonSummary _summary;

        public bool Active => _stage != Stage.Off;
        CareerData Data => _d.Save.career;

        public static CareerDirector Attach(GameDirector d, Ui ui)
        {
            CareerDirector c = d.gameObject.AddComponent<CareerDirector>();
            c._d = d;
            c._screens = new CareerScreens(ui, c.Play, c.Simulate, c.OpenTransfers, () => d.LeaveMatch(), c.AfterRound, c.AfterSeason);
            c._transfers = new TransferScreen(ui, c.Buy, c.Sell, c.StartPlayer, c.CloseTransfers);
            d.Career = c;
            return c;
        }

        /// <summary>Opens the career hub, starting a new career the first time.</summary>
        public void Open()
        {
            _session++;
            _running.Clear();
            if (Data == null)
            {
                _d.Save.career = CareerRules.New((uint)Random.Range(1, int.MaxValue));
                SaveStore.Save(_d.Save);
            }
            _d.Match.OpenForCareer();
            if (CareerRules.SeasonOver(Data)) CloseSeason();
            else ShowHub();
        }

        /// <summary>Leaves the career. Games still running in the background are ignored when they finish.</summary>
        public void Close()
        {
            _session++;
            _running.Clear();
            _screens.HideAll();
            _transfers.Hide();
            _stage = Stage.Off;
        }

        void ShowHub()
        {
            _stage = Stage.Hub;
            _screens.ShowHub(Data);
        }

        // ------------------------------------------------------------------ transfers

        void OpenTransfers()
        {
            if (_stage != Stage.Hub) return;
            bool fresh = Transfers.EnsureMarket(Data);
            if (fresh) SaveStore.Save(_d.Save);
            _stage = Stage.Transfers;
            _screens.HideAll();
            _transfers.Show(Data, _d.Save.coins, fresh);
        }

        void CloseTransfers()
        {
            if (_stage != Stage.Transfers) return;
            _transfers.Hide();
            ShowHub();
        }

        void Buy(int id)
        {
            if (_stage != Stage.Transfers) return;
            PlayerData p = Transfers.Find(Data.market, id);
            int coins = _d.Save.coins;
            TransferResult r = Transfers.Buy(Data, id, ref coins);
            if (r == TransferResult.Ok)
            {
                _d.Save.coins = coins;
                Saved();
                Sfx.Play(SfxId.Coin, 0.8f);
                _transfers.Message("Signed " + p.name + (Transfers.IsStarter(Data, id) ? ", straight into the team." : ", on the bench for now."), Palette.Good);
            }
            else _transfers.Message(Explain(r), Palette.Bad);
            _transfers.Refresh(Data, _d.Save.coins);
        }

        void Sell(int id)
        {
            if (_stage != Stage.Transfers) return;
            PlayerData p = Transfers.Find(Data.squad, id);
            int coins = _d.Save.coins;
            TransferResult r = Transfers.Sell(Data, id, ref coins);
            if (r == TransferResult.Ok)
            {
                int gained = coins - _d.Save.coins;
                _d.Save.coins = coins;
                Saved();
                Sfx.Play(SfxId.Coin, 0.6f);
                _transfers.Message("Sold " + p.name + " for " + Ui.Num(gained), Palette.Accent);
            }
            else _transfers.Message(Explain(r), Palette.Bad);
            _transfers.Refresh(Data, _d.Save.coins);
        }

        void StartPlayer(int id)
        {
            if (_stage != Stage.Transfers) return;
            if (Transfers.Start(Data, id))
            {
                Saved();
                PlayerData p = Transfers.Find(Data.squad, id);
                _transfers.Message(p.name + " is in the starting eleven", Palette.Good);
            }
            _transfers.Refresh(Data, _d.Save.coins);
        }

        void Saved()
        {
            SaveStore.Save(_d.Save);
            _d.RaiseSaveChanged();
        }

        static string Explain(TransferResult r)
        {
            switch (r)
            {
                case TransferResult.NoMoney: return "Not enough coins";
                case TransferResult.SquadFull: return "Squad is full (" + Transfers.MaxSquad + "). Sell someone first.";
                case TransferResult.TooFewPlayers: return "You need at least " + Transfers.MinSquad + " players";
                case TransferResult.NeedPosition: return "No one else can play there. Buy a replacement first.";
                default: return "That player is gone";
            }
        }

        // ------------------------------------------------------------------ a round

        void Play()
        {
            if (_stage != Stage.Hub) return;
            FixtureData f = CareerRules.UserFixture(Data);
            Club opp = f != null ? Clubs.ById(f.OpponentOf(CareerRules.UserId)) : null;
            if (opp == null) return;
            StartRound(includeUser: false);
            _stage = Stage.Match;
            _screens.HideAll();
            int session = _session;
            _d.Match.BeginCareerMatch(opp, Transfers.Skills(Data), (us, them, forfeited) =>
            {
                if (session != _session) return;
                _userFor = us;
                _userAgainst = them;
                _userKnown = true;
                if (forfeited) _d.Stadium.Crowd.Groan();
                BeginWaiting();
            });
        }

        void Simulate()
        {
            if (_stage != Stage.Hub || CareerRules.UserFixture(Data) == null) return;
            StartRound(includeUser: true);
            BeginWaiting();
        }

        void StartRound(bool includeUser)
        {
            _before = CareerRules.Positions(Data);
            _userSimulated = includeUser;
            _userKnown = false;
            _running.Clear();
            foreach (SimJob job in CareerRules.PlanRound(Data, includeUser))
            {
                SimJob j = job;
                _running.Add(new Running
                {
                    Job = j,
                    Task = Task.Run(() =>
                    {
                        CareerSim.Play(j.Home, j.Away, j.Seed, out int h, out int a, j.HomeSkills, j.AwaySkills);
                        return (h, a);
                    }),
                });
            }
        }

        void BeginWaiting()
        {
            _stage = Stage.Waiting;
            _waitTime = 0f;
            _screens.ShowWaiting("RESULTS COMING IN");
        }

        void Update()
        {
            if (_d == null || _stage == Stage.Off) return;
            float udt = Time.unscaledDeltaTime;
            _screens.Update(udt);
            _transfers.Update(udt);
            if (_stage != Stage.Waiting) return;

            _waitTime += udt;
            int done = 0;
            foreach (Running r in _running)
                if (r.Task.IsCompleted) done++;
            _screens.ShowWaiting("RESULTS COMING IN  " + done + " / " + _running.Count);
            // Linger a moment so the screen reads, then go once every game is in.
            if (done < _running.Count || _waitTime < 0.8f) return;
            ApplyRound();
        }

        void ApplyRound()
        {
            CareerData c = Data;
            foreach (Running r in _running)
            {
                if (r.Task.Status != TaskStatus.RanToCompletion) continue; // FinishRound gives it a quick result
                (int h, int a) = r.Task.Result;
                if (r.Job.Fixture.Involves(CareerRules.UserId) && _userSimulated)
                {
                    CareerRules.Record(r.Job.Fixture, h, a);
                    continue;
                }
                if (!r.Job.Fixture.played) CareerRules.Record(r.Job.Fixture, h, a);
            }
            _running.Clear();
            if (_userKnown) CareerRules.RecordUser(c, _userFor, _userAgainst);

            RoundReport report = CareerRules.FinishRound(c, _before);
            _summary = null;
            if (report.SeasonOver)
            {
                _summary = CareerRules.EndSeason(c);
                if (_summary != null) _d.Save.coins += _summary.Coins;
            }
            Transfers.EnsureMarket(c);
            SaveStore.Save(_d.Save);
            _d.RaiseSaveChanged();

            // At a season's end the career has already moved on, so the round screen shows the final table.
            _stage = Stage.Round;
            if (_summary != null) _screens.ShowRound(_summary.FinalTable, _summary.Division, report);
            else _screens.ShowRound(CareerRules.Table(CareerRules.UserDivision(c)), c.userDivision, report);
            Sfx.Play(SfxId.Whistle, 0.5f);
        }

        void AfterRound()
        {
            if (_stage != Stage.Round) return;
            if (_summary != null)
            {
                _stage = Stage.Season;
                _screens.ShowSeason(_summary, Data);
                Sfx.Play(_summary.Relegated ? SfxId.Groan : SfxId.Roar, 0.8f);
                if (_summary.Champions || _summary.Promoted)
                {
                    Fx.Confetti(new Vector3(0f, 3f, -11f), 1.5f);
                    _d.Stadium.Crowd.Cheer(1f);
                }
                Sfx.Play(SfxId.Coin, 0.7f);
                return;
            }
            ShowHub();
        }

        void AfterSeason()
        {
            if (_stage != Stage.Season) return;
            _summary = null;
            ShowHub();
        }

        /// <summary>A save left at the end of a season (the app closed mid-way) is closed here.</summary>
        void CloseSeason()
        {
            _summary = CareerRules.EndSeason(Data);
            if (_summary == null)
            {
                ShowHub();
                return;
            }
            _d.Save.coins += _summary.Coins;
            SaveStore.Save(_d.Save);
            _d.RaiseSaveChanged();
            _stage = Stage.Season;
            _screens.ShowSeason(_summary, Data);
        }
    }
}
