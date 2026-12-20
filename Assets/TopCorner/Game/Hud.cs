using TopCorner.Core;
using UnityEngine;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>In-run display: score counting up, best, lives, multiplier badge and the wind.</summary>
    public sealed class Hud
    {
        readonly GameDirector _d;
        readonly RectTransform _root;
        readonly UIText _score;
        readonly UIText _best;
        readonly UIImage[] _lives = new UIImage[RunState.MaxLives];
        readonly UIImage _badge;
        readonly UIText _mult;
        readonly UIText _streak;
        readonly RectTransform _wind;
        readonly UIImage _windArrow;
        readonly UIText _windText;
        float _shown;
        float _scorePunch;
        float _badgePunch;
        int _lastMult = 1;
        int _lastLives = RunState.MaxLives;
        int _scoreText = -1, _bestText = -1, _streakText = -1, _windText10 = -1;
        bool _fireText;
        int _lastMultText = -1;

        public Hud(Ui ui, GameDirector d)
        {
            _d = d;
            _root = Ui.Panel("HUD", ui.Root);
            Ui.Stretch(_root);

            UIText label = ui.Label("Score label", _root, "SCORE", 30, Palette.TextDim, TextAnchor.UpperLeft);
            Ui.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(400f, 40f), new Vector2(44f, -28f));
            _score = ui.Label("Score", _root, "0", 96, Palette.Text, TextAnchor.UpperLeft);
            Ui.Place(_score.rectTransform, new Vector2(0f, 1f), new Vector2(600f, 110f), new Vector2(40f, -62f));
            _best = ui.Label("Best", _root, "BEST 0", 30, Palette.TextDim, TextAnchor.UpperLeft);
            Ui.Place(_best.rectTransform, new Vector2(0f, 1f), new Vector2(500f, 40f), new Vector2(44f, -172f));

            RectTransform lives = Ui.Panel("Lives", _root);
            Ui.Place(lives, new Vector2(0.5f, 1f), new Vector2(220f, 70f), new Vector2(0f, -40f));
            for (int i = 0; i < _lives.Length; i++)
            {
                _lives[i] = ui.Circle("Life", lives, Palette.White, 52f);
                Ui.Place(_lives[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(52f, 52f), new Vector2((i - 1) * 68f, 0f), new Vector2(0.5f, 0.5f));
                UIImage dot = ui.Circle("Panel", _lives[i].rectTransform, Palette.TextDark, 20f);
                Ui.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(20f, 20f), Vector2.zero, new Vector2(0.5f, 0.5f));
            }

            _badge = ui.Box("Multiplier", _root, Palette.Accent);
            Ui.Place(_badge.rectTransform, new Vector2(1f, 1f), new Vector2(170f, 110f), new Vector2(-40f, -34f), new Vector2(1f, 1f));
            _mult = ui.Label("x", _badge.rectTransform, "x1", 76, Palette.TextDark, TextAnchor.MiddleCenter, shadow: false);
            Ui.Stretch(_mult.rectTransform);
            _streak = ui.Label("Streak", _root, "", 30, Palette.TextDim, TextAnchor.UpperRight);
            Ui.Place(_streak.rectTransform, new Vector2(1f, 1f), new Vector2(400f, 40f), new Vector2(-44f, -154f), new Vector2(1f, 1f));

            _wind = Ui.Panel("Wind", _root);
            Ui.Place(_wind, new Vector2(0.5f, 1f), new Vector2(320f, 60f), new Vector2(0f, -120f));
            _windArrow = ui.Box("Arrow", _wind, Palette.Ice, rounded: false);
            _windArrow.sprite = Tex.ArrowSprite();
            Ui.Place(_windArrow.rectTransform, new Vector2(0f, 0.5f), new Vector2(56f, 56f), new Vector2(40f, 0f), new Vector2(0.5f, 0.5f));
            _windText = ui.Label("Wind text", _wind, "WIND", 30, Palette.Ice, TextAnchor.MiddleLeft);
            Ui.Place(_windText.rectTransform, new Vector2(0f, 0.5f), new Vector2(250f, 50f), new Vector2(80f, 0f), new Vector2(0f, 0.5f));
        }

        public void SetVisible(bool on)
        {
            _root.gameObject.SetActive(on);
        }

        public void ResetRun()
        {
            _shown = 0f;
            _scoreText = _bestText = _streakText = -1;
            _lastMult = 1;
            _lastLives = RunState.MaxLives;
        }

        public void Update()
        {
            RunState run = _d.Run;
            if (run == null || !_root.gameObject.activeSelf) return;
            float dt = Time.unscaledDeltaTime;

            float target = run.Score;
            if (_shown < target)
            {
                _shown = Mathf.Min(target, _shown + Mathf.Max(600f, (target - _shown) * 5f) * dt);
                _scorePunch = 1f;
            }
            else _shown = target;
            _scorePunch = Mathf.MoveTowards(_scorePunch, 0f, dt * 4f);
            int shownInt = Mathf.RoundToInt(_shown);
            if (shownInt != _scoreText)
            {
                _scoreText = shownInt;
                _score.text = Ui.Num(shownInt);
            }
            float sp = 1f + 0.12f * _scorePunch;
            _score.rectTransform.localScale = new Vector3(sp, sp, 1f);
            int best = Mathf.Max(_d.Save.best, run.Score);
            if (best != _bestText)
            {
                _bestText = best;
                _best.text = "BEST " + Ui.Num(best);
            }

            for (int i = 0; i < _lives.Length; i++)
            {
                bool alive = i < run.Lives;
                _lives[i].color = alive ? Palette.White : Palette.WithAlpha(Palette.Shadow, 0.6f);
                float s = alive ? 1f : 0.8f;
                if (run.Lives < _lastLives && i == run.Lives) _lives[i].rectTransform.localScale = new Vector3(1.7f, 1.7f, 1f);
                _lives[i].rectTransform.localScale = Vector3.Lerp(_lives[i].rectTransform.localScale, new Vector3(s, s, 1f), 1f - Mathf.Exp(-10f * dt));
            }
            _lastLives = run.Lives;

            int mult = run.Multiplier;
            if (mult != _lastMult) _badgePunch = 1f;
            _lastMult = mult;
            _badgePunch = Mathf.MoveTowards(_badgePunch, 0f, dt * 2.5f);
            if (mult != _lastMultText)
            {
                _lastMultText = mult;
                _mult.text = "x" + mult;
            }
            bool fire = run.OnFire;
            Color badge = fire ? Color.Lerp(Palette.Fire, Palette.FireCore, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f)) : (mult > 1 ? Palette.Accent : Palette.PanelLight);
            _badge.color = badge;
            _mult.color = mult > 1 ? Palette.TextDark : Palette.TextDim;
            float bs = 1f + 0.35f * Ease.OutElastic(1f - _badgePunch) * _badgePunch;
            _badge.rectTransform.localScale = new Vector3(bs, bs, 1f);
            if (run.Streak != _streakText || fire != _fireText)
            {
                _streakText = run.Streak;
                _fireText = fire;
                _streak.text = fire ? "ON FIRE!" : run.Streak > 0 ? "STREAK " + run.Streak : "";
            }
            _streak.color = fire ? Palette.Fire : Palette.TextDim;

            Vector3 wind = _d.Plan != null ? _d.Plan.Wind.ToUnity() : Vector3.zero;
            bool windy = wind.magnitude > 0.2f && (_d.State == GameState.Aim || _d.State == GameState.Flight || _d.State == GameState.Result);
            _wind.gameObject.SetActive(windy);
            if (windy)
            {
                Transform cam = _d.Rig.Camera.transform;
                Vector3 right = cam.right;
                Vector3 fwd = Vector3.Cross(right, Vector3.up);
                float angle = Mathf.Atan2(Vector3.Dot(wind, fwd), Vector3.Dot(wind, right)) * Mathf.Rad2Deg;
                _windArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                int kmh = Mathf.RoundToInt(wind.magnitude * 3.6f);
                if (kmh != _windText10)
                {
                    _windText10 = kmh;
                    _windText.text = "WIND " + kmh + " km/h";
                }
            }
        }
    }
}
