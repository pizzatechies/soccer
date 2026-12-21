using System;
using System.Collections.Generic;
using TopCorner.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TopCorner.Game
{
    public enum GameState { Title, Aim, Flight, Result, GameOver, Locker, Match, Teams, Ranks }

    /// <summary>
    /// Runs the game: builds the world, sets up each kick from the difficulty curve, turns swipes
    /// into shots, steps the simulator, scores, and banks finished runs. Effects, sound and
    /// screens listen to its events.
    /// </summary>
    public sealed class GameDirector : MonoBehaviour
    {
        const float GoalPause = 1.75f;
        const float MissPause = 1.45f;
        const float RestartDelay = 1.1f;
        static readonly Vector3 ShowcaseSpot = new Vector3(0f, 1.05f, -7f);

        public static GameDirector Instance { get; private set; }

        public event Action<GameState> StateChanged;
        public event Action KickReady;
        public event Action<ShotEvent> ShotEventRaised;
        public event Action<GoalResult, ShotReport> Goal;
        public event Action<MissKind, ShotReport> Miss;
        public event Action<RunRewards> RunOver;
        public event Action BadSwipe;
        public event Action SaveChanged;

        public GameState State { get; private set; }
        public RunState Run { get; private set; }
        public SaveData Save { get; private set; }
        public Challenge Today { get; private set; }
        public KickPlan Plan { get; private set; }
        public ShotSimulator Sim { get; private set; }
        public RunRewards LastRewards { get; private set; }
        public float StateTime { get; private set; }

        /// <summary>The shot's outcome, worked out at the kick by an identical simulation.</summary>
        public ShotReport Predicted { get; private set; }
        public float PredictedAt { get; private set; }

        public Stadium Stadium { get; private set; }
        public CameraRig Rig { get; private set; }
        public BallView Ball { get; private set; }
        public KeeperView KeeperView { get; private set; }
        public WallView WallView { get; private set; }
        public TargetView Targets { get; private set; }
        public AimView AimView { get; private set; }
        public SwipeInput Swipe { get; private set; }

        /// <summary>Quick Match: set up by the shell, which owns the interface it draws on.</summary>
        public MatchDirector Match { get; internal set; }

        /// <summary>Career: league seasons played through Quick Match. Set up by the shell.</summary>
        public CareerDirector Career { get; internal set; }

        /// <summary>Cloud save and leaderboards, when online services are switched on and there is a connection.</summary>
        public OnlineSync Online { get; internal set; }

        /// <summary>Team files: downloads, the clipboard and your own club edits.</summary>
        public TeamData Teams { get; internal set; }

        /// <summary>Set by the screens: true when a screen point is over a button.</summary>
        public Func<Vector2, bool> IsOverUi;

        Rng _rng;
        uint _kickSeed;
        int _eventIndex;
        bool _scored;
        float _resultLeft;
        BallView _showcase;
        string _previewSkin;
        KeeperBrain _idleKeeper;

        void Awake()
        {
            Instance = this;
            TeamData.LoadCached();
            Save = SaveStore.Load();
            // A rated online match the app closed in the middle of counts as a loss.
            if (Core.Online.SkillRating.SettlePending(Save) != 0) SaveStore.Save(Save);
            RefreshDay();

            Stadium = Stadium.Build(transform);
            Rig = CameraRig.Create(transform);
            Ball = BallView.Create(transform);
            KeeperView = KeeperView.Create(transform);
            WallView = WallView.Create(transform);
            Targets = TargetView.Create(transform);
            AimView = AimView.Create(transform);
            Swipe = gameObject.AddComponent<SwipeInput>();
            Swipe.IsOverUi = p => IsOverUi != null && IsOverUi(p);
            Ball.SetSkin(BallCatalog.Get(Save.equipped));

            _showcase = BallView.Create(transform);
            _showcase.transform.localScale = Vector3.one * 4f;
            _showcase.Place(ShowcaseSpot);
            _showcase.gameObject.SetActive(false);

            _rng = new Rng((uint)(DateTime.Now.Ticks & 0x7fffffff) | 1u);
            _idleKeeper = new KeeperBrain(Difficulty.Plan(0, new Rng(1)).Keeper, 0f, new Rng(2));

            gameObject.AddComponent<TimeFx>();
            Feel.Attach(this);
            TeamData.Attach(this);
            OnlineSync.Attach(this);
            Shell.Attach(this);

            ShowTitle();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveStore.Save(Save);
        }

        // ------------------------------------------------------------------ flow

        public void ShowTitle()
        {
            Swipe.Enabled = false;
            _showcase.gameObject.SetActive(false);
            Ball.gameObject.SetActive(true);
            Ball.SetSkin(BallCatalog.Get(Save.equipped));
            Ball.Place(new Vector3(0f, Pitch.BallRadius, -11f));
            WallView.Show(null, Vector3.zero);
            Targets.Hide();
            Rig.Orbit();
            SetState(GameState.Title);
        }

        public void StartRun()
        {
            if (State == GameState.Aim || State == GameState.Flight || State == GameState.Result) return;
            RefreshDay();
            Run = new RunState();
            _showcase.gameObject.SetActive(false);
            Ball.gameObject.SetActive(true);
            NextKick(snapCamera: State == GameState.Locker);
        }

        void NextKick(bool snapCamera)
        {
            Plan = Difficulty.Plan(Run.Goals, _rng);
            _kickSeed = _rng.NextUInt();
            Sim = new ShotSimulator(Difficulty.ToSetup(Plan, new Rng(_kickSeed)));
            Predicted = null;
            _eventIndex = 0;
            _scored = false;

            Vector3 ballPos = Plan.BallPos.ToUnity();
            Ball.Place(ballPos);
            Ball.SetOnFire(Run.OnFire);
            WallView.Show(Sim.Setup.Wall, ballPos);
            Targets.Show(Sim.Setup.Targets);
            KeeperView.Sync(Sim.Keeper, false);
            Rig.Aim(ballPos, snapCamera);
            Swipe.Cancel();
            Swipe.Enabled = true;
            SetState(GameState.Aim);
            KickReady?.Invoke();
        }

        void Shoot(List<SwipeSample> samples)
        {
            if (!SwipeReader.Read(samples, Screen.height, out SwipeShot shot))
            {
                // A stray tap is ignored; a real swipe the game can't use gets the hint.
                if (samples.Count >= 2 && (samples[samples.Count - 1].Position - samples[0].Position).Length() > Screen.height * 0.03f)
                    BadSwipe?.Invoke();
                return;
            }

            Vector3 target = Rig.AimPoint(shot.End.ToUnity());
            float speed = ShotSolver.SpeedFor(shot.Power01);
            BallState launch = ShotSolver.Solve(Plan.BallPos, target.ToNumerics(), speed, shot.Curl);

            // The simulation is deterministic, so a twin run now tells us how this shot ends.
            var twin = new ShotSimulator(Difficulty.ToSetup(Plan, new Rng(_kickSeed)));
            twin.Kick(launch);
            while (!twin.IsResolved && twin.Time < ShotSimulator.TimeLimit + 1f) twin.Advance(1f / 60f);
            Predicted = twin.Report;
            PredictedAt = twin.IsResolved ? twin.ResolvedAt : float.MaxValue;

            Swipe.Enabled = false;
            AimView.Release();
            Sim.Kick(launch);
            Ball.SetTrail(true);
            Rig.Follow(Ball);
            SetState(GameState.Flight);
            DispatchEvents();
        }

        void Resolve()
        {
            _scored = true;
            ShotReport report = Sim.Report;
            if (report.IsGoal)
            {
                GoalResult result = Run.RegisterGoal(report);
                if (report.TargetHit >= 0) Targets.Hit(report.TargetHit);
                if (!Save.tutorialDone)
                {
                    Save.tutorialDone = true;
                    SaveStore.Save(Save);
                }
                _resultLeft = GoalPause;
                SetState(GameState.Result);
                Goal?.Invoke(result, report);
            }
            else
            {
                Run.RegisterMiss();
                if (report.Miss == MissKind.Saved && Sim.BallHeld) KeeperView.Celebrate();
                _resultLeft = MissPause;
                SetState(GameState.Result);
                Miss?.Invoke(report.Miss, report);
            }
        }

        void EndRun()
        {
            RefreshDay();
            LastRewards = Progression.Apply(Save, Run, Today, SaveStore.TodayKey());
            SaveStore.Save(Save);
            Swipe.Enabled = false;
            Ball.SetOnFire(false);
            Rig.Orbit();
            SetState(GameState.GameOver);
            RunOver?.Invoke(LastRewards);
            SaveChanged?.Invoke();
        }

        // ------------------------------------------------------------------ quick match

        /// <summary>Leaves the title for Quick Match: the opponent picker comes first.</summary>
        public void StartMatch()
        {
            if (State != GameState.Title || Match == null) return;
            Swipe.Enabled = false;
            Swipe.Cancel();
            _showcase.gameObject.SetActive(false);
            WallView.Show(null, Vector3.zero);
            Targets.Hide();
            KeeperView.gameObject.SetActive(false);
            SetState(GameState.Match);
            Match.Open();
        }

        /// <summary>Leaves the title for Career: its hub comes first.</summary>
        public void StartCareer()
        {
            if (State != GameState.Title || Match == null || Career == null) return;
            Swipe.Enabled = false;
            Swipe.Cancel();
            _showcase.gameObject.SetActive(false);
            WallView.Show(null, Vector3.zero);
            Targets.Hide();
            KeeperView.gameObject.SetActive(false);
            SetState(GameState.Match);
            Career.Open();
        }

        /// <summary>Back to the title from Quick Match or Career.</summary>
        public void LeaveMatch()
        {
            if (State != GameState.Match) return;
            Career?.Close();
            Match.Close();
            KeeperView.gameObject.SetActive(true);
            Swipe.Enabled = false;
            Ball.SetTrail(false);
            ShowTitle();
            SaveChanged?.Invoke();
        }

        /// <summary>Lets Quick Match's swipe free kicks reuse the shot effects.</summary>
        internal void RaiseShotEvent(ShotEvent e) => ShotEventRaised?.Invoke(e);

        internal void RaiseSaveChanged() => SaveChanged?.Invoke();

        // ------------------------------------------------------------------ locker

        public void OpenLocker()
        {
            if (State != GameState.Title && State != GameState.GameOver) return;
            Swipe.Enabled = false;
            _previewSkin = Save.equipped;
            _showcase.SetSkin(BallCatalog.Get(_previewSkin));
            _showcase.gameObject.SetActive(true);
            _showcase.Place(ShowcaseSpot);
            Rig.Showcase(ShowcaseSpot);
            SetState(GameState.Locker);
        }

        public void CloseLocker()
        {
            if (State == GameState.Locker) ShowTitle();
        }

        // ------------------------------------------------------------------ online

        /// <summary>Replaces the save with one from the cloud. Only called from the title or the leaderboard.</summary>
        internal void AdoptSave(SaveData save)
        {
            if (save == null) return;
            Save = save;
            SaveStore.Save(Save);
            RefreshDay();
            Ball.SetSkin(BallCatalog.Get(Save.equipped));
            RaiseSaveChanged();
        }

        public void OpenRanks()
        {
            if (State != GameState.Title) return;
            Swipe.Enabled = false;
            SetState(GameState.Ranks);
        }

        public void CloseRanks()
        {
            if (State == GameState.Ranks) ShowTitle();
        }

        // ------------------------------------------------------------------ teams

        public void OpenTeams()
        {
            if (State != GameState.Title) return;
            Swipe.Enabled = false;
            SetState(GameState.Teams);
        }

        public void CloseTeams()
        {
            if (State == GameState.Teams) ShowTitle();
        }

        public string PreviewSkin => _previewSkin;

        public void Preview(string id)
        {
            if (!BallCatalog.Exists(id)) return;
            _previewSkin = id;
            _showcase.SetSkin(BallCatalog.Get(id));
        }

        /// <summary>Buys (if needed and affordable) and equips a ball. Returns false if coins are short.</summary>
        public bool BuyOrEquip(string id)
        {
            if (!BallCatalog.Exists(id)) return false;
            if (!Save.Owns(id) && !Shop.TryBuy(Save, id)) return false;
            Shop.Equip(Save, id);
            SaveStore.Save(Save);
            Ball.SetSkin(BallCatalog.Get(id));
            Preview(id);
            SaveChanged?.Invoke();
            return true;
        }

        public void SetMuted(bool muted)
        {
            Save.muted = muted;
            SaveStore.Save(Save);
            SaveChanged?.Invoke();
        }

        // ------------------------------------------------------------------ frame

        void Update()
        {
            float dt = Time.deltaTime;
            StateTime += Time.unscaledDeltaTime;

            switch (State)
            {
                case GameState.Title:
                    _idleKeeper.Update(0f, dt, default, System.Numerics.Vector3.Zero);
                    KeeperView.Sync(_idleKeeper, false);
                    if (TappedAway(0.3f)) StartRun();
                    break;

                case GameState.GameOver:
                    KeeperView.Sync(Sim?.Keeper ?? _idleKeeper, Sim != null && Sim.Kicked);
                    if (TappedAway(RestartDelay)) StartRun();
                    break;

                case GameState.Locker:
                {
                    var spin = new BallState { Position = ShowcaseSpot.ToNumerics(), Spin = new System.Numerics.Vector3(0f, 0.9f, 0f) };
                    _showcase.Sync(spin, Time.unscaledDeltaTime);
                    break;
                }

                case GameState.Aim:
                    KeeperView.Sync(Sim.Keeper, false);
                    WallView.Sync(0f, false);
                    if (Swipe.Tracking) AimView.Draw(Swipe.Current, Rig);
                    else AimView.Release();
                    if (Swipe.TryTakeSwipe(out List<SwipeSample> samples)) Shoot(samples);
                    break;

                case GameState.Flight:
                case GameState.Result:
                    Sim.Advance(dt);
                    Ball.Sync(Sim.Ball, dt);
                    KeeperView.Sync(Sim.Keeper, true);
                    WallView.Sync(Sim.Time, true);
                    DispatchEvents();
                    if (!_scored && Sim.IsResolved) Resolve();
                    if (State == GameState.Result)
                    {
                        if (StateTime > 0.5f) Rig.Hold();
                        _resultLeft -= Time.unscaledDeltaTime;
                        if (_resultLeft <= 0f)
                        {
                            Ball.SetTrail(false);
                            if (Run.IsOver) EndRun();
                            else NextKick(snapCamera: false);
                        }
                    }
                    break;
            }
        }

        void DispatchEvents()
        {
            IReadOnlyList<ShotEvent> events = Sim.Events;
            while (_eventIndex < events.Count)
            {
                ShotEvent e = events[_eventIndex++];
                ShotEventRaised?.Invoke(e);
            }
        }

        bool TappedAway(float minTime)
        {
            if (StateTime < minTime) return false;
            Pointer p = Pointer.current;
            if (p == null || !p.press.wasPressedThisFrame) return false;
            return IsOverUi == null || !IsOverUi(p.position.ReadValue());
        }

        void SetState(GameState s)
        {
            State = s;
            StateTime = 0f;
            StateChanged?.Invoke(s);
        }

        void RefreshDay()
        {
            int key = SaveStore.TodayKey();
            Progression.RollDay(Save, key);
            Today = DailyChallenge.ForDay(key);
        }
    }
}
