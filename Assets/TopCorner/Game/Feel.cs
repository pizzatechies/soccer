using TopCorner.Core;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>
    /// The game-feel table: how the world answers every moment. Each shot event, goal, miss and
    /// screen change gets sight and sound within a frame: particles, shake, slow motion, net
    /// ripple, crowd, boards and sound.
    /// </summary>
    public sealed class Feel : MonoBehaviour
    {
        GameDirector _d;
        bool _slowMoDone;
        bool _wasOnFire;

        public static Feel Attach(GameDirector d)
        {
            Fx.Create(d.transform);
            Sfx.Create(d.transform);
            Sfx.SetMuted(d.Save.muted);
            Feel f = d.gameObject.AddComponent<Feel>();
            f._d = d;
            d.StateChanged += f.OnState;
            d.KickReady += f.OnKickReady;
            d.ShotEventRaised += f.OnShotEvent;
            d.Goal += f.OnGoal;
            d.Miss += f.OnMiss;
            d.RunOver += f.OnRunOver;
            d.SaveChanged += () => Sfx.SetMuted(d.Save.muted);
            return f;
        }

        void OnState(GameState s)
        {
            switch (s)
            {
                case GameState.Title:
                case GameState.Locker:
                    Sfx.SetCrowd(0.3f);
                    _d.Stadium.Crowd.SetHum(0.15f);
                    break;
                case GameState.Flight:
                    _slowMoDone = false;
                    break;
            }
        }

        void OnKickReady()
        {
            RunState run = _d.Run;
            float heat = Mathf.Clamp01(run.Streak / 8f);
            Sfx.SetCrowd(0.3f + heat * 0.5f);
            _d.Stadium.Crowd.SetHum(0.15f + heat * 0.85f);
            if (run.Kicks == 0) Sfx.Play(SfxId.Whistle, 0.6f);
        }

        void OnShotEvent(ShotEvent e)
        {
            Vector3 at = e.Position.ToUnity();
            float speed = e.Speed;
            CameraRig rig = _d.Rig;
            switch (e.Kind)
            {
                case ShotEventKind.Kick:
                    Sfx.Play(SfxId.Kick, Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(15f, 32f, speed)));
                    if (speed >= RunState.RocketSpeed) Sfx.Play(SfxId.Whoosh, 0.7f);
                    Fx.Dust(at, 1f);
                    rig.PunchFov(-3f);
                    rig.Shake(0.12f);
                    break;
                case ShotEventKind.Post:
                case ShotEventKind.Crossbar:
                    Sfx.Play(SfxId.Post, Mathf.Clamp01(0.5f + speed / 30f));
                    Sfx.Play(SfxId.Ooh, 0.8f);
                    Fx.Sparks(at);
                    rig.Shake(0.5f);
                    TimeFx.HitStop(0.06f);
                    _d.Stadium.Crowd.Cheer(0.25f);
                    break;
                case ShotEventKind.KeeperParry:
                    Sfx.Play(SfxId.Save, 1f);
                    Fx.Dust(at, 0.6f);
                    rig.Shake(0.3f);
                    TimeFx.HitStop(0.05f);
                    break;
                case ShotEventKind.KeeperCatch:
                    Sfx.Play(SfxId.Save, 0.9f, 0.85f);
                    rig.Shake(0.18f);
                    break;
                case ShotEventKind.WallBlock:
                    Sfx.Play(SfxId.Bounce, 1f, 0.8f);
                    Sfx.Play(SfxId.Ooh, 0.5f, 0.9f);
                    rig.Shake(0.25f);
                    break;
                case ShotEventKind.Bounce:
                    Sfx.Play(SfxId.Bounce, Mathf.Clamp01(speed / 8f));
                    Fx.Dust(new Vector3(at.x, 0.02f, at.z), Mathf.Clamp01(speed / 8f));
                    break;
                case ShotEventKind.NetHit:
                    Sfx.Play(SfxId.Net, Mathf.Clamp01(0.4f + speed / 25f));
                    _d.Stadium.Net.Punch(at, speed * 0.16f);
                    break;
            }
        }

        void OnGoal(GoalResult result, ShotReport report)
        {
            int bonuses = result.Bonuses?.Count ?? 0;
            bool special = result.Bonuses != null && (result.Bonuses.Contains(Bonus.TopCorner) || result.Bonuses.Contains(Bonus.Target));
            var goal = new Vector3(report.Crossing.X, report.Crossing.Y, 0.2f);

            Sfx.Play(SfxId.Roar, Mathf.Clamp01(0.7f + bonuses * 0.15f));
            Sfx.Play(SfxId.Coin, 0.6f);
            _d.Stadium.Crowd.Cheer(0.65f + 0.15f * bonuses);
            _d.Stadium.Boards.Flash(special ? Palette.Accent : Palette.Good, special ? 2.2f : 1.4f);
            Fx.Confetti(new Vector3(0f, 0f, 0.5f), 0.8f + 0.5f * bonuses);
            Fx.Burst(goal, special ? Palette.Accent : Palette.White, special ? 1.4f : 0.9f);
            _d.Rig.Shake(0.3f + 0.12f * bonuses);
            if (report.TargetHit >= 0)
            {
                Fx.Burst(_d.Targets.WorldCenter(report.TargetHit), Palette.Accent, 1.6f);
                Sfx.Play(SfxId.Coin, 0.9f, 1.3f);
            }
            if (result.LifeRestored) Sfx.Play(SfxId.LevelUp, 0.7f);

            bool onFire = _d.Run.OnFire;
            if (onFire && !_wasOnFire)
            {
                Sfx.Play(SfxId.Fire, 0.9f);
                _d.Rig.Shake(0.3f);
            }
            _wasOnFire = onFire;
            _d.Ball.SetOnFire(onFire);
            Sfx.SetCrowd(0.8f);
        }

        void OnMiss(MissKind kind, ShotReport report)
        {
            if (kind != MissKind.Post) Sfx.Play(SfxId.Groan, 0.75f);
            _d.Stadium.Crowd.Groan();
            if (_wasOnFire) Sfx.Play(SfxId.Whoosh, 0.5f, 0.6f);
            _wasOnFire = false;
            _d.Ball.SetOnFire(false);
            _d.Rig.Shake(0.1f);
        }

        void OnRunOver(RunRewards rewards)
        {
            TimeFx.Clear();
            Sfx.Play(SfxId.FullTime, 0.6f);
            Sfx.SetCrowd(rewards.NewBest ? 0.8f : 0.35f);
            if (rewards.NewBest)
            {
                _d.Stadium.Crowd.Cheer(1f);
                Fx.Confetti(new Vector3(0f, 0f, 0.5f), 2.5f);
                _d.Stadium.Boards.Flash(Palette.Accent, 3f);
            }
        }

        void Update()
        {
            if (_d == null) return;
            GameState s = _d.State;
            if (s != GameState.Flight && s != GameState.Result) return;

            // Slow motion just before a top-corner or target goal lands (the twin simulation knew).
            ShotReport p = _d.Predicted;
            if (!_slowMoDone && s == GameState.Flight && p != null && p.IsGoal && _d.Sim.Time >= _d.PredictedAt - 0.2f)
            {
                var bonuses = RunState.BonusesFor(p);
                if (bonuses.Contains(Bonus.TopCorner) || bonuses.Contains(Bonus.Target) || bonuses.Count >= 2)
                {
                    TimeFx.SlowMo(0.22f, 0.75f);
                    _d.Rig.PunchFov(-7f);
                }
                _slowMoDone = true;
            }

            if (_d.Run != null && _d.Run.OnFire && _d.Sim.Kicked && !_d.Sim.BallHeld)
                Fx.Embers(_d.Ball.Position, _d.Sim.Ball.Velocity.ToUnity());
        }
    }
}
