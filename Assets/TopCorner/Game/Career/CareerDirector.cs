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
        enum Stage { Off, Hub, Match, Waiting, Round, Season }

        sealed class Running
        {
            public SimJob Job;
            public Task<(int, int)> Task;
        }

        GameDirector _d;
        CareerScreens _screens;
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
            c._screens = new CareerScreens(ui, c.Play, c.Simulate, () => d.LeaveMatch(), c.AfterRound, c.AfterSeason);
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
            _stage = Stage.Off;
        }

        void ShowHub()
        {
            _stage = Stage.Hub;
            _screens.ShowHub(Data);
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
            _d.Match.BeginCareerMatch(opp, (us, them, forfeited) =>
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
                        CareerSim.Play(j.Home, j.Away, j.Seed, out int h, out int a);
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
