using System;
using System.Collections.Generic;
using TopCorner.Core;
using TopCorner.Core.Match;
using TopCorner.Core.Online;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace TopCorner.Game
{
    /// <summary>
    /// Runs Quick Match: the opponent picker, then a full 11-a-side match. Steps the simulation at a
    /// fixed rate, draws the players, drives the TV camera, turns match events into sound and
    /// spectacle, hands your free kicks and penalties to the Top Corner swipe, plays the goal
    /// replay, and pays coins at full time.
    /// </summary>
    public sealed class MatchDirector : MonoBehaviour
    {
        enum Stage { Off, Picker, Friend, Playing, SetPiece, Replay, FullTime, Lost }

        const float GoalHold = 1.6f;
        const float ReplayBefore = 4.2f;
        const float ReplayAfter = 0.9f;
        const float ReplaySpeed = 0.7f;
        const float HalfTimeHold = 3f;
        const int MaxStepsPerFrame = 6;

        GameDirector _d;
        MatchHud _hud;
        MatchScreens _screens;
        MatchControls _controls;
        readonly MatchCamera _cam = new MatchCamera();
        readonly MatchReplay _replay = new MatchReplay();
        readonly FootballerView[] _views = new FootballerView[22];
        readonly PlayerPose[] _poses = new PlayerPose[22];
        Transform _teamRoot;

        Stage _stage;
        bool _paused;
        float _acc;
        float _stageTime;
        int _opponent;
        bool _snapViews;
        bool _orientationPending;

        float _goalTime;
        int _goalEnd;
        float _replayT, _replayEnd;
        bool _replayNetDone;
        bool _setPieceGoal;

        ShotSimulator _kick;
        KickPlan _plan;
        int _kickEvents;
        float _resolvedFor;
        bool _goalCheered;

        // Career: your league game, reported back when it ends (goals for, goals against, forfeited).
        Action<int, int, bool> _careerDone;
        bool _career;

        // Friend match: the connection, and the match over it once both phones have said hello.
        FriendScreen _friend;
        INetLink _link;
        OnlineMatch _online;
        bool _hosting;
        // Blocking and reporting a PLAY ONLINE rival.
        ReportScreen _report;
        readonly HashSet<string> _avoid = new HashSet<string>();
        bool _blockedRival, _reportedRival;
        string _friendError;
        /// <summary>The full-time line about the rating after a rated (PLAY ONLINE) match.</summary>
        string _ratingLine = "";

        /// <summary>The team this phone plays: always home, except as the guest in a friend match.</summary>
        int Me => _online != null ? _online.Team : 0;
        bool Guest => _online != null && !_online.IsHost;

        public MatchSim Sim { get; private set; }
        public bool Active => _stage != Stage.Off;

        public static MatchDirector Attach(GameDirector d, Ui ui)
        {
            MatchDirector m = d.gameObject.AddComponent<MatchDirector>();
            m._d = d;
            m._controls = new MatchControls(ui);
            m._hud = new MatchHud(ui, m.TogglePause);
            m._screens = new MatchScreens(ui, m.BeginQuick, () => d.LeaveMatch(), m.TogglePause, m.QuitMatch, m.Again, () => d.LeaveMatch(), m.ContinueCareer, m.OpenFriend, m.OpenRandom, m.BlockRival, m.ReportRival);
            m._friend = new FriendScreen(ui, m.HostFriend, m.JoinFriend, m.CloseFriend, m.SearchRandom, m.NextRegion, m.UnblockAll);
            m._report = new ReportScreen(ui, m.SendReport, m.CloseReport);
            m._controls.SetVisible(false);
            d.Match = m;
            return m;
        }

        // ------------------------------------------------------------------ flow

        /// <summary>Shows the opponent picker. Called by the game director on QUICK MATCH.</summary>
        public void Open()
        {
            SetLandscape(true);
            _screens.ShowPicker();
            _hud.SetVisible(false);
            _controls.SetVisible(false);
            _d.Rig.Orbit();
            Sfx.SetCrowd(0.35f);
            SetStage(Stage.Picker);
        }

        /// <summary>Gets ready for career games: landscape, no picker. The career screens sit on top.</summary>
        public void OpenForCareer()
        {
            SetLandscape(true);
            _screens.HideAll();
            _hud.SetVisible(false);
            _controls.SetVisible(false);
            _d.Rig.Orbit();
            Sfx.SetCrowd(0.35f);
            SetStage(Stage.Picker);
        }

        /// <summary>Plays one career game against this club. onDone gets (goals for, goals against, forfeited).</summary>
        public void BeginCareerMatch(Club opponent, float[] homeSkills, Action<int, int, bool> onDone)
        {
            _career = true;
            _careerDone = onDone;
            Begin(opponent, homeSkills);
        }

        /// <summary>Tears the match down. Called by the game director when leaving.</summary>
        public void Close()
        {
            LeaveOnline();
            _report.Hide();
            EndSetPieceViews();
            _screens.HideAll();
            _hud.SetVisible(false);
            _controls.SetVisible(false);
            if (_teamRoot != null) Destroy(_teamRoot.gameObject);
            _teamRoot = null;
            Sim = null;
            _paused = false;
            TimeFx.Clear();
            _career = false;
            _careerDone = null;
            SetLandscape(false);
            SetStage(Stage.Off);
        }

        void BeginQuick(int opponent)
        {
            _career = false;
            _careerDone = null;
            _opponent = Mathf.Clamp(opponent, 0, Clubs.Opponents.Length - 1);
            Begin(Clubs.Opponents[_opponent]);
        }

        void Begin(Club away, float[] homeSkills = null) =>
            Begin(new MatchConfig { Home = Clubs.Home, Away = away, HoldPauses = true, HomeSkills = homeSkills });

        void Begin(MatchConfig config)
        {
            Club away = config.Away;
            Sim = new MatchSim(config, (uint)Random.Range(1, int.MaxValue));
            // The guest's match only shows the host's; its own opening whistle would sound twice.
            if (Guest) Sim.Events.Clear();
            BuildTeams(config);
            _replay.Clear();
            _acc = 0f;
            _paused = false;
            _setPieceGoal = false;

            _screens.HideAll();
            _hud.SetVisible(true);
            _hud.SetClubs(config.Home, away);
            _screens.SetRival(_online != null && _online.Stranger, _blockedRival, _reportedRival);
            _hud.SetPauseVisible(true);
            _controls.SetVisible(true);

            BallView ball = _d.Ball;
            ball.gameObject.SetActive(true);
            ball.SetSkin(BallCatalog.Get(_d.Save.equipped));
            ball.SetOnFire(false);
            ball.SetTrail(false);
            _cam.Snap();
            _snapViews = true;

            Sfx.SetCrowd(0.55f);
            _d.Stadium.Crowd.SetHum(0.45f);
            _hud.Banner("KICK OFF", Palette.Text, 1.8f, config.Home.Name + "  v  " + away.Name);
            if (_online != null) _hud.Hint(_online.IsHost ? "You are " + config.Home.Short + ", at home" : "You are " + config.Away.Short + ", away");
            SetStage(Stage.Playing);
            Drain();
        }

        void Again()
        {
            if (_stage != Stage.FullTime || _career) return;
            if (_online != null) _online.AskRematch();
            else BeginQuick(_opponent);
        }

        /// <summary>Pause screen's quit: in Quick Match back to the title; in a career game it counts as a 0-3 loss.</summary>
        void QuitMatch()
        {
            if (!_career || _online != null)
            {
                _d.LeaveMatch();
                return;
            }
            FinishCareerGame(0, 3, true);
        }

        void ContinueCareer()
        {
            if (_stage == Stage.FullTime && _career && Sim != null) FinishCareerGame(Sim.Score[0], Sim.Score[1], false);
        }

        void FinishCareerGame(int goalsFor, int goalsAgainst, bool forfeited)
        {
            Action<int, int, bool> done = _careerDone;
            _careerDone = null;
            StopMatch();
            done?.Invoke(goalsFor, goalsAgainst, forfeited);
        }

        /// <summary>Clears the pitch and returns to the menu stage, staying in landscape.</summary>
        void StopMatch()
        {
            EndSetPieceViews();
            _screens.HideAll();
            _hud.SetVisible(false);
            _controls.SetVisible(false);
            if (_teamRoot != null) Destroy(_teamRoot.gameObject);
            _teamRoot = null;
            Sim = null;
            _paused = false;
            TimeFx.Clear();
            _d.Ball.SetTrail(false);
            _d.Rig.Orbit();
            SetStage(Stage.Picker);
        }

        void TogglePause()
        {
            if (_stage != Stage.Playing && _stage != Stage.SetPiece && _stage != Stage.Replay) return;
            _paused = !_paused;
            _screens.ShowPause(_paused, _career, _online != null);
            _hud.SetPauseVisible(!_paused);
            _controls.Release();
            if (_stage == Stage.SetPiece && _kick != null && !_kick.Kicked)
            {
                _d.Swipe.Cancel();
                _d.Swipe.Enabled = !_paused;
            }
        }

        void SetStage(Stage s)
        {
            _stage = s;
            _stageTime = 0f;
        }

        void BuildTeams(MatchConfig config)
        {
            if (_teamRoot != null) Destroy(_teamRoot.gameObject);
            _teamRoot = new GameObject("Teams").transform;
            _teamRoot.SetParent(_d.transform, false);
            var kits = new[] { KitMaterials.For(config.Home), KitMaterials.For(config.Away, config.Home) };
            for (int i = 0; i < 22; i++)
            {
                Footballer f = Sim.Players[i];
                _views[i] = FootballerView.Create(_teamRoot, kits[f.Team], f.IsKeeper, f.Number, i * 7 + 3);
            }
        }

        // ------------------------------------------------------------------ frame

        void Update()
        {
            if (_d == null || _stage == Stage.Off) return;
            float udt = Time.unscaledDeltaTime;
            float dt = Time.deltaTime;
            _stageTime += udt;
            _screens.Update(udt);

            if (_orientationPending && _stageTime > 0.6f)
            {
                _orientationPending = false;
                if (Application.isMobilePlatform) Screen.orientation = ScreenOrientation.AutoRotation;
            }
            if (_stage == Stage.Friend)
            {
                UpdateFriend(udt);
                return;
            }
            if (_stage == Stage.Picker || Sim == null) return;
            if (_online != null && UpdateConnection(udt)) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) TogglePause();

            switch (_stage)
            {
                case Stage.Playing:
                    // A friend match never stops: the pause screen just sits on top.
                    if (Guest) StepGuest(udt);
                    else if (!_paused || _online != null) StepMatch(dt);
                    if (_stage == Stage.Playing)
                    {
                        SyncWorld(dt);
                        UpdateCamera(udt);
                        UpdateHint();
                    }
                    break;
                case Stage.SetPiece:
                    if (!_paused) StepSetPiece(dt);
                    break;
                case Stage.Replay:
                    if (!_paused) StepReplay(udt);
                    break;
                case Stage.Lost:
                    SyncWorld(dt);
                    UpdateCamera(udt);
                    if (_stageTime > 3f) _d.LeaveMatch();
                    break;
                case Stage.FullTime:
                    if (Guest)
                    {
                        _online.Show(Sim, udt);
                        Sim.Events.Clear();
                    }
                    else
                    {
                        Sim.Step(default);
                        _online?.SendSnapshot(Sim, udt);
                    }
                    SyncWorld(dt);
                    UpdateCamera(udt);
                    if (_online != null && UpdateRematch()) return;
                    break;
            }
            _hud.Update(Sim, udt);
        }

        void StepMatch(float dt)
        {
            _controls.Update(Sim, Me);
            MatchInput input = _paused ? default : _controls.Input(_d.Rig.Camera);
            _acc += Mathf.Min(dt, 0.1f);
            int steps = 0;
            while (_acc >= MatchSim.Dt && steps < MaxStepsPerFrame)
            {
                _acc -= MatchSim.Dt;
                steps++;
                if (_online != null) Sim.Step(input, _online.AwayInput());
                else Sim.Step(input);
                if (steps == 1)
                {
                    // Taps count once.
                    _controls.ClearEdges();
                    input.Pass = input.Through = input.Tackle = input.Switch = false;
                }
                Drain();
                if (Sim.Phase != MatchPhase.SwipeSetPiece && _online == null) _replay.Record(Sim);
                if (HandlePhase()) return;
            }
            if (steps >= MaxStepsPerFrame) _acc = 0f;
            _online?.SendSnapshot(Sim, Time.unscaledDeltaTime);
        }

        /// <summary>The guest's frame: send the controls, show the host's match.</summary>
        void StepGuest(float udt)
        {
            _controls.Update(Sim, Me);
            MatchInput input = _paused ? default : _controls.Input(_d.Rig.Camera);
            _online.SendInput(input, udt);
            _controls.ClearEdges();
            _online.Show(Sim, udt);
            Drain();
            if (Sim.Phase == MatchPhase.FullTime && _online.HasFrame) EndMatch();
        }

        /// <summary>Acts on pauses the simulation holds for us. True when the stage changed.</summary>
        bool HandlePhase()
        {
            if (_online != null)
            {
                // Goals and half time move on by themselves, with no replay.
                if (Sim.Phase != MatchPhase.FullTime) return false;
                EndMatch();
                return true;
            }
            switch (Sim.Phase)
            {
                case MatchPhase.Goal:
                    if (_setPieceGoal)
                    {
                        // We already watched it from behind the ball.
                        _setPieceGoal = false;
                        Sim.ContinueAfterGoal();
                        _cam.Snap();
                        _snapViews = true;
                        Drain();
                        return false;
                    }
                    if (Sim.PhaseTime >= GoalHold)
                    {
                        StartReplay();
                        return true;
                    }
                    return false;
                case MatchPhase.HalfTime:
                    if (Sim.PhaseTime >= HalfTimeHold)
                    {
                        Sim.ContinueAfterHalfTime();
                        _cam.Snap();
                        _snapViews = true;
                        _replay.Clear();
                        _hud.Banner("SECOND HALF", Palette.Text, 1.5f);
                        Drain();
                    }
                    return false;
                case MatchPhase.FullTime:
                    EndMatch();
                    return true;
                case MatchPhase.SwipeSetPiece:
                    BeginSetPiece();
                    return true;
            }
            return false;
        }

        void SyncWorld(float dt)
        {
            for (int i = 0; i < 22; i++)
            {
                Footballer f = Sim.Players[i];
                _poses[i] = PlayerPose.From(f);
                _views[i].Sync(_poses[i], dt, _snapViews);
                bool controlled = i == Sim.ControlledOf(Me) && Sim.Human(Me);
                bool target = !controlled && i == Sim.PassTarget && f.Team == Me;
                _views[i].SetMarker(controlled || target, controlled ? Palette.Accent : Palette.WithAlpha(Palette.Ice, 0.8f));
            }
            _snapViews = false;
            _d.Ball.Sync(Sim.Ball.State, dt);
        }

        void UpdateCamera(float udt)
        {
            Camera cam = _d.Rig.Camera;
            float aspect = cam != null ? Mathf.Max(0.3f, cam.aspect) : 16f / 9f;
            _cam.Broadcast(Sim.Ball.Position.ToUnity(), Sim.Ball.Velocity.ToUnity(), aspect, udt, out Vector3 pos, out Quaternion rot, out float fov);
            _d.Rig.Manual(pos, rot, fov);
        }

        void UpdateHint()
        {
            string hint = "";
            if (Sim.TakingRestart(Me))
            {
                hint = Sim.Restart.Kind switch
                {
                    RestartKind.ThrowIn => "THROW-IN:  PASS to throw it to a team-mate",
                    RestartKind.Corner => "CORNER:  PASS to cross it in",
                    RestartKind.Penalty => "PENALTY:  hold SHOOT, aim with the stick",
                    RestartKind.KickOff => "KICK OFF:  PASS to start",
                    _ => "PASS, THROUGH or hold SHOOT",
                };
            }
            _hud.Hint(hint);
        }

        // ------------------------------------------------------------------ events

        void Drain()
        {
            if (Sim == null) return;
            List<MatchEvent> events = Sim.Events;
            if (_online != null && _online.IsHost) _online.Record(events);
            for (int i = 0; i < events.Count; i++) OnEvent(events[i]);
            events.Clear();
        }

        void OnEvent(MatchEvent e)
        {
            Vector3 at = e.Pos.ToUnity();
            Stadium st = _d.Stadium;
            CameraRig rig = _d.Rig;
            switch (e.Kind)
            {
                case MatchEventKind.KickOff:
                case MatchEventKind.Whistle:
                    Sfx.Play(SfxId.Whistle, 0.55f);
                    break;
                case MatchEventKind.Pass:
                case MatchEventKind.Clearance:
                    Sfx.Play(SfxId.Kick, Mathf.Lerp(0.25f, 0.6f, Mathf.InverseLerp(6f, 28f, e.Value)), Random.Range(1.05f, 1.2f));
                    break;
                case MatchEventKind.Header:
                    Sfx.Play(SfxId.Bounce, 0.6f, 1.2f);
                    break;
                case MatchEventKind.Shot:
                    Sfx.Play(SfxId.Kick, Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(14f, 32f, e.Value)));
                    if (e.Value > 26f) Sfx.Play(SfxId.Whoosh, 0.5f);
                    st.Crowd.Cheer(0.2f);
                    Fx.Dust(at, 0.6f);
                    break;
                case MatchEventKind.Tackle:
                    Sfx.Play(SfxId.Bounce, 0.45f, 0.75f);
                    Fx.Dust(at, 0.5f);
                    break;
                case MatchEventKind.Foul:
                    Sfx.Play(SfxId.Whistle, 0.8f);
                    Sfx.Play(SfxId.Groan, 0.25f);
                    _hud.Banner("FOUL", Palette.Bad, 1f);
                    break;
                case MatchEventKind.Save:
                case MatchEventKind.Catch:
                    Sfx.Play(SfxId.Save, 0.8f);
                    Sfx.Play(SfxId.Ooh, 0.7f);
                    st.Crowd.Cheer(0.3f);
                    rig.Shake(0.12f);
                    if (e.Team == Me) _hud.Banner("SAVE!", Palette.Good, 0.9f);
                    break;
                case MatchEventKind.Post:
                    Sfx.Play(SfxId.Post, 0.9f);
                    Sfx.Play(SfxId.Ooh, 0.9f);
                    Fx.Sparks(at);
                    rig.Shake(0.25f);
                    break;
                case MatchEventKind.Net:
                    (e.Team == 0 ? st.Net : st.FarNet).Punch(at, e.Value * 0.16f);
                    Sfx.Play(SfxId.Net, Mathf.Clamp01(0.4f + e.Value / 30f));
                    break;
                case MatchEventKind.Bounce:
                    if (e.Value > 5f) Sfx.Play(SfxId.Bounce, Mathf.Clamp01(e.Value / 20f) * 0.5f);
                    break;
                case MatchEventKind.Goal:
                    OnGoal(e);
                    break;
                case MatchEventKind.ThrowIn:
                    _hud.Banner("THROW-IN", Palette.TextDim, 0.9f);
                    break;
                case MatchEventKind.Corner:
                    _hud.Banner("CORNER", Palette.Text, 1.1f);
                    st.Crowd.Cheer(0.15f);
                    break;
                case MatchEventKind.GoalKick:
                    _hud.Banner("GOAL KICK", Palette.TextDim, 0.9f);
                    break;
                case MatchEventKind.FreeKick:
                    _hud.Banner("FREE KICK", Palette.Accent, 1.2f);
                    break;
                case MatchEventKind.Penalty:
                    Sfx.Play(SfxId.Whistle, 0.9f);
                    _hud.Banner("PENALTY!", Palette.Accent, 1.6f);
                    st.Crowd.Cheer(0.5f);
                    break;
                case MatchEventKind.HalfTime:
                    Sfx.Play(SfxId.Whistle, 0.9f);
                    _hud.Banner("HALF TIME", Palette.Text, HalfTimeHold, Sim.ClubOf(0).Short + "  " + Sim.Score[0] + " - " + Sim.Score[1] + "  " + Sim.ClubOf(1).Short);
                    break;
                case MatchEventKind.FullTime:
                    Sfx.Play(SfxId.FullTime, 0.9f);
                    break;
            }
        }

        void OnGoal(MatchEvent e)
        {
            _goalTime = Sim.Time;
            _goalEnd = MatchField.AttackEnd(e.Team);
            bool ours = e.Team == Me;
            if (!_goalCheered) GoalFeel(ours, MatchField.GoalCenter(_goalEnd).ToUnity());
            _goalCheered = false;
            _hud.Banner(ours ? "GOAL!" : "GOAL", ours ? Palette.Accent : Palette.Bad, GoalHold + 0.2f,
                Sim.ClubOf(e.Team).Name + "  " + Sim.Score[0] + " - " + Sim.Score[1]);
        }

        void GoalFeel(bool ours, Vector3 goal)
        {
            Stadium st = _d.Stadium;
            if (ours)
            {
                Sfx.Play(SfxId.Roar, 1f);
                st.Crowd.Cheer(1f);
                st.Boards.Flash(Palette.Accent, 2.5f);
                Fx.Confetti(goal + new Vector3(0f, 2f, 0f), 1.2f);
                _d.Rig.Shake(0.35f);
            }
            else
            {
                Sfx.Play(SfxId.Groan, 0.9f);
                st.Crowd.Groan();
                st.Boards.Flash(Palette.Hex(Sim.ClubOf(1 - Me).Kit), 1.5f);
            }
        }

        // ------------------------------------------------------------------ goal replay

        void StartReplay()
        {
            if (!_replay.HasFrames)
            {
                Sim.ContinueAfterGoal();
                Drain();
                return;
            }
            _replayT = Mathf.Max(_replay.OldestTime, _goalTime - ReplayBefore);
            _replayEnd = Mathf.Min(_replay.NewestTime, _goalTime + ReplayAfter);
            _replayNetDone = false;
            _controls.SetVisible(false);
            _hud.ShowReplayTag(true);
            _hud.Hint("Tap to skip");
            _d.Ball.SetTrail(true);
            _cam.Snap();
            _snapViews = true;
            SetStage(Stage.Replay);
        }

        void StepReplay(float udt)
        {
            float dt = udt * ReplaySpeed;
            float prev = _replayT;
            _replayT += dt;
            _replay.Sample(_replayT, _poses, out BallState ball);
            for (int i = 0; i < 22; i++)
            {
                _views[i].Sync(_poses[i], dt, _snapViews);
                _views[i].SetMarker(false, Palette.Accent);
            }
            _snapViews = false;
            _d.Ball.Sync(ball, dt);
            if (!_replayNetDone && prev < _goalTime - 0.05f && _replayT >= _goalTime - 0.05f)
            {
                _replayNetDone = true;
                (_goalEnd == 0 ? _d.Stadium.Net : _d.Stadium.FarNet).Punch(ball.Position.ToUnity(), 3f);
                Sfx.Play(SfxId.Net, 0.6f);
            }

            Camera cam = _d.Rig.Camera;
            float aspect = cam != null ? Mathf.Max(0.3f, cam.aspect) : 16f / 9f;
            _cam.Replay(_goalEnd, ball.Position.ToUnity(), aspect, udt, out Vector3 pos, out Quaternion rot, out float fov);
            _d.Rig.Manual(pos, rot, fov);

            Pointer p = Pointer.current;
            bool skip = _stageTime > 0.4f && p != null && p.press.wasPressedThisFrame && (_d.IsOverUi == null || !_d.IsOverUi(p.position.ReadValue()));
            if (_replayT >= _replayEnd || skip) EndReplay();
        }

        void EndReplay()
        {
            _hud.ShowReplayTag(false);
            _hud.Hint("");
            _d.Ball.SetTrail(false);
            Sim.ContinueAfterGoal();
            Drain();
            _cam.Snap();
            _snapViews = true;
            _controls.SetVisible(true);
            SetStage(Stage.Playing);
            HandlePhase();
        }

        // ------------------------------------------------------------------ swipe set pieces

        void BeginSetPiece()
        {
            SetPiece sp = Sim.PendingSetPiece;
            bool penalty = sp.Kind == RestartKind.Penalty;
            System.Numerics.Vector3 bp = sp.BallPos;
            bp.Y = Pitch.BallRadius;
            int wall = penalty ? 0 : Mathf.Clamp(sp.WallCount, 0, 5);

            float home = 0f;
            if (!penalty)
            {
                home = Mathf.Clamp(bp.X * 0.12f, -0.9f, 0.9f);
                if (wall > 0 && Mathf.Abs(bp.X) > 0.5f) home -= Mathf.Sign(bp.X) * 0.4f;
                home = Mathf.Clamp(home, -1.2f, 1.2f);
            }
            _plan = new KickPlan { BallPos = bp, WallCount = wall, Keeper = KeeperFor(Sim.Rating(1), penalty), KeeperHomeX = home };
            _kick = new ShotSimulator(Difficulty.ToSetup(_plan, new Rng((uint)Random.Range(1, int.MaxValue))));
            _kickEvents = 0;
            _resolvedFor = 0f;
            _goalCheered = false;

            // Clear the stage between the ball and the goal: the free-kick keeper and wall take over.
            Vector3 ballPos = bp.ToUnity();
            int theirKeeper = Sim.Keeper(1).Id;
            for (int i = 0; i < 22; i++)
            {
                Footballer f = Sim.Players[i];
                bool hide = i == theirKeeper || f.Pos.Z > ballPos.z - 2.5f;
                _views[i].gameObject.SetActive(!hide);
                _views[i].SetMarker(false, Palette.Accent);
            }

            _d.KeeperView.gameObject.SetActive(true);
            _d.KeeperView.Sync(_kick.Keeper, false);
            _d.WallView.Show(_kick.Setup.Wall, ballPos);
            _d.Ball.Place(ballPos);
            _d.Ball.SetTrail(false);
            _d.Rig.Aim(ballPos);
            _d.Swipe.Cancel();
            _d.Swipe.Enabled = !_paused;
            _controls.SetVisible(false);
            _hud.Banner(penalty ? "PENALTY!" : "FREE KICK", Palette.Accent, 1.6f, "Swipe to shoot");
            _hud.Hint("SWIPE TO SHOOT  -  curve it with a bend");
            SetStage(Stage.SetPiece);
        }

        /// <summary>The opposing keeper for a swipe kick, from their club's rating (0.6 easy to 1.0 hard).</summary>
        public static KeeperSkill KeeperFor(float rating, bool penalty)
        {
            float t = Mathf.InverseLerp(0.55f, 1f, rating);
            return new KeeperSkill
            {
                Reaction = Mathf.Lerp(0.42f, 0.2f, t) + (penalty ? 0.04f : 0f),
                DiveSpeed = Mathf.Lerp(3.2f, 5.4f, t),
                SlideMax = Mathf.Lerp(0.9f, 1.4f, t),
                JumpReach = 0.55f,
                ErrorStd = Mathf.Lerp(0.6f, 0.2f, t),
                CurlRead = Mathf.Lerp(0.1f, 0.5f, t),
            };
        }

        void StepSetPiece(float dt)
        {
            if (!_kick.Kicked)
            {
                _d.KeeperView.Sync(_kick.Keeper, false);
                _d.WallView.Sync(0f, false);
                if (_d.Swipe.Tracking) _d.AimView.Draw(_d.Swipe.Current, _d.Rig);
                else _d.AimView.Release();
                if (_d.Swipe.TryTakeSwipe(out List<SwipeSample> samples)) TryKick(samples);
                return;
            }

            _kick.Advance(dt);
            _d.Ball.Sync(_kick.Ball, dt);
            _d.KeeperView.Sync(_kick.Keeper, true);
            _d.WallView.Sync(_kick.Time, true);
            DispatchKickEvents();
            if (!_kick.IsResolved) return;

            if (_resolvedFor == 0f)
            {
                ShotReport r = _kick.Report;
                if (r.IsGoal)
                {
                    GoalFeel(true, Vector3.zero);
                    _goalCheered = true;
                    _hud.Banner("GOAL!", Palette.Accent, 2f);
                }
                else
                {
                    if (r.Miss == MissKind.Saved && _kick.BallHeld) _d.KeeperView.Celebrate();
                    Sfx.Play(SfxId.Groan, 0.5f);
                    _d.Stadium.Crowd.Groan();
                    _hud.Banner(r.Miss == MissKind.Saved ? "SAVED" : r.Miss == MissKind.Post ? "OFF THE POST!" : "MISSED", Palette.TextDim, 1.2f);
                }
            }
            _resolvedFor += Time.unscaledDeltaTime;
            if (_resolvedFor > 0.5f) _d.Rig.Hold();
            if (_resolvedFor >= (_kick.Report.IsGoal ? 2.2f : 1.4f)) FinishSetPiece();
        }

        void TryKick(List<SwipeSample> samples)
        {
            if (!SwipeReader.Read(samples, Screen.height, out SwipeShot shot)) return;
            Vector3 target = _d.Rig.AimPoint(shot.End.ToUnity());
            float speed = ShotSolver.SpeedFor(shot.Power01);
            BallState launch = ShotSolver.Solve(_plan.BallPos, target.ToNumerics(), speed, shot.Curl);
            _d.Swipe.Enabled = false;
            _d.AimView.Release();
            _kick.Kick(launch);
            _d.Ball.SetTrail(true);
            _d.Rig.Follow(_d.Ball);
            _hud.Hint("");
            DispatchKickEvents();
        }

        void DispatchKickEvents()
        {
            IReadOnlyList<ShotEvent> events = _kick.Events;
            while (_kickEvents < events.Count) _d.RaiseShotEvent(events[_kickEvents++]);
        }

        void FinishSetPiece()
        {
            ShotReport r = _kick.Report;
            SetPieceOutcome outcome = r.IsGoal ? SetPieceOutcome.Goal : r.Miss == MissKind.Saved ? SetPieceOutcome.Saved : SetPieceOutcome.Missed;
            EndSetPieceViews();
            _setPieceGoal = outcome == SetPieceOutcome.Goal;
            Sim.ResolveSetPiece(outcome);
            Drain();
            _cam.Snap();
            _snapViews = true;
            _controls.SetVisible(true);
            _hud.Hint("");
            SetStage(Stage.Playing);
        }

        void EndSetPieceViews()
        {
            if (_kick == null) return;
            _kick = null;
            _d.Swipe.Enabled = false;
            _d.Swipe.Cancel();
            _d.AimView.Release();
            _d.KeeperView.gameObject.SetActive(false);
            _d.WallView.Show(null, Vector3.zero);
            _d.Ball.SetTrail(false);
            foreach (FootballerView v in _views)
                if (v != null) v.gameObject.SetActive(true);
        }

        // ------------------------------------------------------------------ full time

        void EndMatch()
        {
            int us = Sim.Score[Me], them = Sim.Score[1 - Me];
            int coins = MatchRewards.Coins(us, them);
            SaveData save = _d.Save;
            save.coins += coins;
            _ratingLine = "";
            if (_online != null && _online.Stranger) _ratingLine = RatingLine(SkillRating.Settle(save, SkillRating.Score(us, them)));
            SaveStore.Save(save);
            _d.RaiseSaveChanged();

            if (us > them)
            {
                Sfx.Play(SfxId.Roar, 0.8f);
                _d.Stadium.Crowd.Cheer(1f);
                Fx.Confetti(new Vector3(0f, 3f, -20f), 1.5f);
            }
            else if (us < them)
            {
                _d.Stadium.Crowd.Groan();
            }
            Sfx.Play(SfxId.Coin, 0.7f);
            _controls.SetVisible(false);
            _hud.SetPauseVisible(false);
            _hud.Hint("");
            if (_paused)
            {
                _paused = false;
                _screens.ShowPause(false);
            }
            _screens.ShowFullTime(Sim, coins, _career, Me, _online != null);
            SetStage(Stage.FullTime);
        }

        // ------------------------------------------------------------------ friend match

        void OpenFriend() => OpenOnline(false);

        /// <summary>PLAY ONLINE: starts looking for a stranger straight away.</summary>
        void OpenRandom() => OpenOnline(true);

        void OpenOnline(bool random)
        {
            if (_stage != Stage.Picker) return;
            _link ??= NetLinks.Create(_d.Online);
            _link.Close();
            _link.ChosenRegion = _d.Save.onlineRegion;
            _link.ShouldAvoid = Avoided;
            _link.FetchRegions();
            _online = null;
            _friendError = null;
            _hosting = false;
            _screens.HideAll();
            _friend.Show(random, _d.Save.onlineRating);
            SetStage(Stage.Friend);
            if (random) SearchRandom();
        }

        /// <summary>REGION: AUTO, then each region the service offers, then AUTO again. Saved, and a running search restarts in it.</summary>
        void NextRegion()
        {
            var ids = new string[_link.RegionList.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = _link.RegionList[i].Id;
            if (ids.Length == 0) _link.FetchRegions();
            string next = Regions.Next(_link.ChosenRegion, ids);
            _link.ChosenRegion = next;
            _d.Save.onlineRegion = next;
            SaveStore.Save(_d.Save);
            if (_link.Random && (_link.State == LinkState.Working || _link.State == LinkState.Waiting)) SearchRandom();
        }

        void SearchRandom()
        {
            _friendError = null;
            _hosting = false;
            _link.FindRandom(_d.Save.onlineRating);
        }

        void HostFriend()
        {
            _friendError = null;
            _hosting = true;
            _link.Host();
        }

        void JoinFriend(string code)
        {
            _friendError = null;
            _hosting = false;
            _link.Join(code);
        }

        void CloseFriend()
        {
            LeaveOnline();
            _screens.ShowPicker();
            SetStage(Stage.Picker);
        }

        /// <summary>The lobby: wait for the connection, swap hellos, then kick off.</summary>
        void UpdateFriend(float udt)
        {
            if (_online == null)
            {
                _link.Tick();
                if (_link.State == LinkState.Connected) _online = new OnlineMatch(_link, _link.Hosting, Clubs.Home, _link.Random, _d.Save.onlineRating, _d.Online.Backend.PlayerId);
            }
            if (_online != null)
            {
                _online.Pump(udt);
                if (_link.Random && _online.FriendBusy)
                {
                    // They turned us down (blocked, or avoiding us). Skip them and keep looking.
                    Avoid(_online.BusyId ?? _online.FriendId);
                    SearchAgain();
                }
                else if (_link.Random && (_online.Lost || _online.FriendLeft))
                {
                    // Dropped before kick-off: don't pair with them again this session, and keep looking.
                    Avoid(_online.FriendId);
                    SearchAgain();
                }
                else if (_online.VersionMismatch)
                {
                    LeaveOnline();
                    _friendError = "You and your friend have different versions of the game. Both update, then try again.";
                }
                else if (_online.Lost || _online.FriendLeft)
                {
                    LeaveOnline();
                    _friendError = _link.Random ? "Lost the connection. Search again." : "Lost the connection. Try a new code.";
                }
                else if (_online.Friend != null)
                {
                    if (_link.Random && Avoided(_online.FriendId))
                    {
                        _online.SayBusy();
                        Avoid(_online.FriendId);
                        SearchAgain();
                    }
                    else
                    {
                        _online.SayReady();
                        if (_online.FriendReady)
                        {
                            _friend.Hide();
                            BeginOnline();
                            return;
                        }
                    }
                }
            }
            _friend.SetBlocked(PlayerBlocks.Count(_d.Save));
            _friend.Update(udt, _link, _hosting || _link.Hosting, _friendError);
        }

        /// <summary>Keeps a friend match's connection going. True when it dropped and the match is over.</summary>
        bool UpdateConnection(float udt)
        {
            _online.Pump(udt);
            if (_stage == Stage.Lost || !(_online.Lost || _online.FriendLeft)) return false;
            bool left = _online.FriendLeft;
            if (_stage == Stage.FullTime) return false; // the game's over anyway; the score stands
            string sub = "Back to the menu";
            if (_online.Stranger)
            {
                // A rated match: the player who walked off loses; a dropped connection counts as a loss for this phone.
                int delta = SkillRating.Settle(_d.Save, left ? 1f : 0f);
                SaveStore.Save(_d.Save);
                _d.RaiseSaveChanged();
                sub = RatingLine(delta);
            }
            LeaveOnline(keepTeam: true);
            _controls.SetVisible(false);
            _screens.ShowPause(false);
            _paused = false;
            _hud.SetPauseVisible(false);
            _hud.Hint("");
            _hud.Banner(left ? (_online.Stranger ? "YOUR OPPONENT LEFT" : "YOUR FRIEND LEFT") : "CONNECTION LOST", Palette.Bad, 3f, sub);
            SetStage(Stage.Lost);
            return true;
        }

        /// <summary>Full time online: shows where the rematch stands, and starts it once both have asked. True when it started.</summary>
        bool UpdateRematch()
        {
            if (_online.RematchReady)
            {
                _online.StartRematch();
                BeginOnline();
                return true;
            }
            string them = _online.Stranger ? "Your rival" : "Your friend";
            if (_online.FriendLeft || _online.Lost)
                _screens.SetRematch("REMATCH", false, _online.FriendLeft ? them + " left." : "Lost the connection.", Palette.TextDim);
            else if (_online.WantRematch)
                _screens.SetRematch("WAITING...", false, "Waiting for " + them.ToLowerInvariant() + new string('.', 1 + (int)(_stageTime * 2f) % 3), Palette.TextDim);
            else if (_online.FriendWantsRematch)
                _screens.SetRematch("REMATCH", true, them + " wants a rematch!", Palette.Good);
            else
                _screens.SetRematch("REMATCH", true, _ratingLine, Palette.Text);
            return false;
        }

        /// <summary>Blocked, or turned away this session.</summary>
        bool Avoided(string id) => id != null && (_avoid.Contains(id) || PlayerBlocks.IsBlocked(_d.Save, id));

        void Avoid(string id)
        {
            if (id != null) _avoid.Add(id);
        }

        /// <summary>Back to searching without restarting the search clock.</summary>
        void SearchAgain()
        {
            _online = null;
            _friendError = null;
            _link.FindRandom(_d.Save.onlineRating, again: true);
        }

        void UnblockAll()
        {
            PlayerBlocks.UnblockAll(_d.Save);
            _avoid.Clear();
            SaveStore.Save(_d.Save);
        }

        /// <summary>BLOCK on the pause or full-time screen: never matched with this rival again. The match goes on.</summary>
        void BlockRival()
        {
            string id = _online?.FriendId;
            if (id == null || !_online.Stranger) return;
            if (!PlayerBlocks.Block(_d.Save, id)) return;
            SaveStore.Save(_d.Save);
            _d.RaiseSaveChanged();
            _blockedRival = true;
            _screens.SetRival(true, _blockedRival, _reportedRival);
        }

        void ReportRival()
        {
            if (_online?.FriendId == null || !_online.Stranger || _reportedRival) return;
            _report.Show();
        }

        async void SendReport(int reason)
        {
            string id = _online?.FriendId;
            string why = ReportReasons.ServiceReason(reason);
            if (id == null || why == null || _report.Busy) return;
            _report.Sending();
            bool sent;
            try
            {
                await _d.Online.Backend.ReportAsync(id, why);
                sent = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Report: " + e.Message);
                sent = false;
            }
            if (!_report.Shown) return;
            _report.Done(sent);
            if (sent)
            {
                _reportedRival = true;
                _screens.SetRival(_online != null && _online.Stranger, _blockedRival, _reportedRival);
            }
        }

        void CloseReport()
        {
            if (!_report.Busy) _report.Hide();
        }

        /// <summary>Starts a match over the connection: the first one, or a rematch. PLAY ONLINE matches are rated.</summary>
        void BeginOnline()
        {
            _blockedRival = PlayerBlocks.IsBlocked(_d.Save, _online.FriendId);
            if (_online.Round == 0) _reportedRival = false;
            if (_online.Stranger)
            {
                SkillRating.Begin(_d.Save, _online.Friend.Rating);
                SaveStore.Save(_d.Save);
            }
            Begin(_online.Config());
            if (_online.Stranger) _hud.Hint("Rated match:  you " + _d.Save.onlineRating + ",  rival " + _online.Friend.Rating);
        }

        static string RatingLine(int delta) =>
            "Rating " + GameDirector.Instance.Save.onlineRating + "  (" + (delta >= 0 ? "+" : "") + delta + ")";

        /// <summary>Says goodbye to the friend, if any, and hangs up. Leaving a rated match before full time counts as a loss.</summary>
        void LeaveOnline(bool keepTeam = false)
        {
            if (_d != null && _d.Save.pendingRatingOpponent > 0)
            {
                SkillRating.SettlePending(_d.Save);
                SaveStore.Save(_d.Save);
                _d.RaiseSaveChanged();
            }
            if (_online != null)
            {
                if (!keepTeam) _online.Leave();
                else _link?.Close();
                if (!keepTeam) _online = null;
            }
            else _link?.Close();
            _friend.Hide();
        }

        void OnApplicationQuit() => LeaveOnline();

        // ------------------------------------------------------------------ screen

        void SetLandscape(bool on)
        {
            if (!Application.isMobilePlatform) return;
            Screen.autorotateToPortrait = !on;
            Screen.autorotateToPortraitUpsideDown = !on;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            if (on)
            {
                bool portrait = Screen.orientation == ScreenOrientation.Portrait || Screen.orientation == ScreenOrientation.PortraitUpsideDown || Screen.height > Screen.width;
                if (portrait) Screen.orientation = ScreenOrientation.LandscapeLeft;
                // Once turned, let the phone flip between the two landscape sides.
                _orientationPending = portrait;
                if (!portrait) Screen.orientation = ScreenOrientation.AutoRotation;
            }
            else
            {
                _orientationPending = false;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }
        }

        void OnDisable()
        {
            if (_stage != Stage.Off) TimeFx.Clear();
        }
    }
}
