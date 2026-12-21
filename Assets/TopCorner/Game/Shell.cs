using TopCorner.Core;
using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>All screens and their wiring to the director: which screen shows in which state.</summary>
    public sealed class Shell : MonoBehaviour
    {
        GameDirector _d;
        Ui _ui;
        Hud _hud;
        Popups _popups;
        TitleScreen _title;
        GameOverScreen _over;
        LockerScreen _locker;
        TeamsScreen _teams;
        RanksScreen _ranks;
        SwipeHint _hint;
        bool _bestShown;

        public static Shell Attach(GameDirector d)
        {
            Shell s = d.gameObject.AddComponent<Shell>();
            s._d = d;
            s._ui = Ui.Create(d.transform);
            s._hud = new Hud(s._ui, d);
            s._popups = new Popups(s._ui);
            s._title = new TitleScreen(s._ui, d);
            s._over = new GameOverScreen(s._ui, d);
            s._locker = new LockerScreen(s._ui, d);
            s._hint = new SwipeHint(s._ui);
            MatchDirector.Attach(d, s._ui);
            CareerDirector.Attach(d, s._ui);
            s._teams = new TeamsScreen(s._ui, d, d.Teams);
            s._ranks = new RanksScreen(s._ui, d, d.Online);
            d.IsOverUi = s._ui.IsOverButton;

            d.StateChanged += s.OnState;
            d.KickReady += s.OnKickReady;
            d.ShotEventRaised += s.OnShotEvent;
            d.Goal += (r, report) => s._popups.Goal(r, report);
            d.Miss += (kind, report) => s._popups.Miss(kind);
            d.RunOver += s._over.Show;
            d.BadSwipe += s._hint.Nudge;
            d.SaveChanged += () =>
            {
                s._title.Refresh();
                s._locker.Refresh();
            };
            return s;
        }

        void OnState(GameState state)
        {
            bool inRun = state == GameState.Aim || state == GameState.Flight || state == GameState.Result;
            _hud.SetVisible(inRun);
            _title.SetVisible(state == GameState.Title);
            _locker.SetVisible(state == GameState.Locker);
            _teams.SetVisible(state == GameState.Teams);
            _ranks.SetVisible(state == GameState.Ranks);
            if (state != GameState.GameOver) _over.SetVisible(false);
            if (state == GameState.Title || state == GameState.Locker || state == GameState.GameOver) _popups.Clear();
            if (state != GameState.Aim) _hint.SetVisible(false);
        }

        void OnKickReady()
        {
            if (_d.Run.Kicks == 0)
            {
                _hud.ResetRun();
                _bestShown = _d.Save.best <= 0;
            }
            _hint.SetVisible(!_d.Save.tutorialDone);
        }

        void OnShotEvent(ShotEvent e)
        {
            if (e.Kind == ShotEventKind.Kick)
            {
                _hint.SetVisible(false);
                _popups.Show(Mathf.RoundToInt(e.Speed * 3.6f) + " km/h", e.Speed >= RunState.RocketSpeed ? Palette.Fire : Palette.TextDim, 44, 0.12f, 0f, 0.6f);
            }
        }

        void Update()
        {
            if (_d == null) return;
            if (_d.Run != null && !_bestShown && _d.Run.Score > _d.Save.best && _d.State == GameState.Result)
            {
                _bestShown = true;
                _popups.Show("NEW BEST!", Palette.Accent, 90, 0.75f, 0.5f, 1f, 4f);
                Sfx.Play(SfxId.LevelUp, 0.7f);
            }

            Vector2 canvas = ((RectTransform)_ui.Root).rect.size;
            bool landscape = canvas.x > canvas.y;
            _locker.Layout(landscape);
            _teams.Layout(landscape);
            _ranks.Layout(landscape);
            _d.Rig.ShowcaseOffset = landscape ? new Vector2(-0.22f, 0.04f) : new Vector2(0f, 0.2f);
            if (_d.State == GameState.Aim && _d.Swipe.Tracking && !_hint.Nudging) _hint.SetVisible(false);

            _hud.Update();
            _popups.Update();
            _title.Update();
            _over.Update();
            _locker.Update();
            _teams.Update(Time.unscaledDeltaTime);
            _hint.Update(canvas);
        }
    }
}
