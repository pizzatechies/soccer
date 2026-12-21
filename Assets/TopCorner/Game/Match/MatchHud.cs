using System;
using TopCorner.Core.Match;
using UnityEngine;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>The match HUD: scoreboard and clock, big call-outs (GOAL!, FREE KICK...), a hint line, the replay tag and pause.</summary>
    public sealed class MatchHud
    {
        readonly RectTransform _root;
        readonly UIImage _homeChip, _awayChip;
        readonly UIText _home, _away, _score, _clock, _banner, _sub, _hint, _replay;
        readonly Ui.UiButton _pause;
        float _bannerLeft, _bannerAge;
        int _shownMinute = -1, _shownHome = -1, _shownAway = -1;
        float _scorePop;

        public MatchHud(Ui ui, Action onPause)
        {
            _root = Ui.Panel("Match HUD", ui.Root);
            Ui.Stretch(_root);

            UIImage board = ui.Box("Scoreboard", _root, Palette.Panel);
            Ui.Place(board.rectTransform, new Vector2(0.5f, 1f), new Vector2(560f, 90f), new Vector2(-70f, -22f), new Vector2(0.5f, 1f));
            RectTransform b = board.rectTransform;
            _homeChip = ui.Box("Home chip", b, Palette.Home, rounded: false);
            Ui.Place(_homeChip.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 56f), new Vector2(24f, 0f), new Vector2(0f, 0.5f));
            _home = ui.Label("Home", b, "HBC", 44, Palette.Text, TextAnchor.MiddleLeft);
            Ui.Place(_home.rectTransform, new Vector2(0f, 0.5f), new Vector2(150f, 70f), new Vector2(50f, 0f), new Vector2(0f, 0.5f));
            _score = ui.Label("Score", b, "0 - 0", 54, Palette.Accent);
            Ui.Place(_score.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(200f, 80f), Vector2.zero, new Vector2(0.5f, 0.5f));
            _away = ui.Label("Away", b, "RED", 44, Palette.Text, TextAnchor.MiddleRight);
            Ui.Place(_away.rectTransform, new Vector2(1f, 0.5f), new Vector2(150f, 70f), new Vector2(-50f, 0f), new Vector2(1f, 0.5f));
            _awayChip = ui.Box("Away chip", b, Palette.Rival, rounded: false);
            Ui.Place(_awayChip.rectTransform, new Vector2(1f, 0.5f), new Vector2(14f, 56f), new Vector2(-24f, 0f), new Vector2(1f, 0.5f));

            UIImage clockBox = ui.Box("Clock", _root, Palette.PanelLight);
            Ui.Place(clockBox.rectTransform, new Vector2(0.5f, 1f), new Vector2(130f, 90f), new Vector2(285f, -22f), new Vector2(0.5f, 1f));
            _clock = ui.Label("Clock text", clockBox.rectTransform, "0'", 44, Palette.Text);
            Ui.Stretch(_clock.rectTransform);

            _banner = ui.Label("Banner", _root, "", 120, Palette.Text);
            Ui.Place(_banner.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(1400f, 150f), Vector2.zero, new Vector2(0.5f, 0.5f));
            _sub = ui.Label("Banner sub", _root, "", 44, Palette.TextDim);
            Ui.Place(_sub.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(1400f, 60f), new Vector2(0f, -100f), new Vector2(0.5f, 0.5f));
            _hint = ui.Label("Hint", _root, "", 38, Palette.Text);
            Ui.Place(_hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(900f, 60f), new Vector2(0f, 60f), new Vector2(0.5f, 0f));
            _replay = ui.Label("Replay", _root, "REPLAY", 52, Palette.Accent, TextAnchor.UpperLeft);
            Ui.Place(_replay.rectTransform, new Vector2(0f, 1f), new Vector2(400f, 70f), new Vector2(40f, -30f), new Vector2(0f, 1f));

            _pause = ui.Button("Pause", _root, "II", new Vector2(110f, 90f), Palette.PanelLight, onPause, 44, Palette.Text);
            Ui.Place(_pause.Rect, new Vector2(1f, 1f), new Vector2(110f, 90f), new Vector2(-36f, -22f), new Vector2(1f, 1f));
            SetVisible(false);
        }

        public void SetVisible(bool on)
        {
            _root.gameObject.SetActive(on);
            if (!on) return;
            _banner.text = _sub.text = _hint.text = "";
            _bannerLeft = 0f;
            _replay.gameObject.SetActive(false);
        }

        public void SetClubs(Club home, Club away)
        {
            _home.text = home.Short;
            _away.text = away.Short;
            _homeChip.color = Palette.Hex(home.Kit);
            _awayChip.color = Palette.Hex(away.Kit);
            _shownMinute = _shownHome = _shownAway = -1;
        }

        public void SetPauseVisible(bool on) => _pause.Rect.gameObject.SetActive(on);

        public void Banner(string text, Color color, float seconds = 1.6f, string sub = "")
        {
            _banner.text = text;
            _banner.color = color;
            _sub.text = sub;
            _bannerLeft = seconds;
            _bannerAge = 0f;
        }

        public void Hint(string text) => _hint.text = text;

        public void ShowReplayTag(bool on) => _replay.gameObject.SetActive(on);

        public void Update(MatchSim sim, float udt)
        {
            if (!_root.gameObject.activeSelf || sim == null) return;
            int minute = Mathf.Max(0, sim.Minute);
            if (minute != _shownMinute)
            {
                _shownMinute = minute;
                _clock.text = minute + "'";
            }
            if (sim.Score[0] != _shownHome || sim.Score[1] != _shownAway)
            {
                if (_shownHome >= 0) _scorePop = 1f;
                _shownHome = sim.Score[0];
                _shownAway = sim.Score[1];
                _score.text = _shownHome + " - " + _shownAway;
            }
            _scorePop = Mathf.Max(0f, _scorePop - udt * 1.5f);
            float sp = 1f + 0.35f * Mathf.Sin(_scorePop * Mathf.PI) * _scorePop;
            _score.rectTransform.localScale = new Vector3(sp, sp, 1f);

            if (_bannerLeft > 0f)
            {
                _bannerAge += udt;
                _bannerLeft -= udt;
                float pop = Ease.OutBack(Mathf.Clamp01(_bannerAge / 0.25f));
                float fade = Mathf.Clamp01(_bannerLeft / 0.3f);
                _banner.rectTransform.localScale = new Vector3(pop, pop, 1f);
                _banner.color = Palette.WithAlpha(_banner.color, fade);
                _sub.color = Palette.WithAlpha(Palette.TextDim, fade);
                if (_bannerLeft <= 0f) _banner.text = _sub.text = "";
            }
            if (_replay.gameObject.activeSelf)
                _replay.color = Palette.WithAlpha(Palette.Accent, 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f));
        }
    }
}
