using System.Collections.Generic;
using TopCorner.Core;
using UnityEngine;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>
    /// The words that land on screen: GOAL!, TOP BINS!, SAVED!, SO CLOSE! and friends, with the
    /// points they earned. They pop in with an overshoot, hold, then drift up and fade.
    /// </summary>
    public sealed class Popups
    {
        sealed class Pop
        {
            public UIText Text;
            public float Age;
            public float Delay;
            public float Hold;
            public float Size;
            public Vector2 Start;
            public float Wobble;
        }

        readonly Ui _ui;
        readonly RectTransform _root;
        readonly List<Pop> _live = new List<Pop>();
        readonly Stack<UIText> _pool = new Stack<UIText>();

        public Popups(Ui ui)
        {
            _ui = ui;
            _root = Ui.Panel("Popups", ui.Root);
            Ui.Stretch(_root);
        }

        /// <summary>Shows a word at a height (fraction of the screen from the bottom).</summary>
        public void Show(string text, Color color, int size, float height = 0.62f, float delay = 0f, float hold = 0.75f, float wobble = 0f)
        {
            UIText t = _pool.Count > 0 ? _pool.Pop() : _ui.Label("Popup", _root, "", size, color);
            t.gameObject.SetActive(true);
            t.text = text;
            t.fontSize = size;
            t.color = color;
            Ui.Place(t.rectTransform, new Vector2(0.5f, height), new Vector2(1000f, size * 1.3f), Vector2.zero, new Vector2(0.5f, 0.5f));
            t.rectTransform.localScale = Vector3.zero;
            _live.Add(new Pop { Text = t, Delay = delay, Hold = hold, Size = size, Start = Vector2.zero, Wobble = wobble });
        }

        public void Clear()
        {
            foreach (Pop p in _live) Recycle(p.Text);
            _live.Clear();
        }

        public void Goal(GoalResult r, ShotReport report)
        {
            string headline = "GOAL!";
            Color color = Palette.Text;
            if (r.Bonuses != null)
            {
                if (r.Bonuses.Contains(Bonus.Target)) { headline = "BULLSEYE!"; color = Palette.Accent; }
                else if (r.Bonuses.Contains(Bonus.TopCorner)) { headline = "TOP BINS!"; color = Palette.Accent; }
                else if (r.Bonuses.Contains(Bonus.PostIn)) { headline = "OFF THE POST!"; color = Palette.Good; }
                else if (r.Bonuses.Contains(Bonus.Curl)) { headline = "BANANA!"; color = Palette.Accent; }
                else if (r.Bonuses.Contains(Bonus.Rocket)) { headline = "ROCKET!"; color = Palette.Fire; }
            }
            Show(headline, color, headline.Length > 9 ? 120 : 150, 0.64f, 0f, 0.9f, 4f);

            float delay = 0.18f;
            float y = 0.555f;
            if (r.Bonuses != null)
            {
                foreach (Bonus b in r.Bonuses)
                {
                    Show("+" + RunState.BonusPoints(b) + "  " + BonusName(b), Palette.TextDim, 44, y, delay, 0.85f);
                    delay += 0.12f;
                    y -= 0.035f;
                }
            }
            string pts = "+" + Ui.Num(r.Points) + (r.Multiplier > 1 ? "   x" + r.Multiplier : "");
            Show(pts, r.Multiplier >= 3 ? Palette.Fire : Palette.Accent, 66, y - 0.01f, delay, 0.9f);
            if (r.LifeRestored) Show("+1 LIFE", Palette.Good, 60, y - 0.07f, delay + 0.2f, 0.9f);
        }

        public void Miss(MissKind kind)
        {
            switch (kind)
            {
                case MissKind.Saved: Show("SAVED!", Palette.Bad, 140, 0.62f, 0f, 0.8f, 3f); break;
                case MissKind.Blocked: Show("BLOCKED!", Palette.Bad, 130, 0.62f, 0f, 0.8f, 3f); break;
                case MissKind.Post: Show("SO CLOSE!", Palette.Accent, 130, 0.62f, 0f, 0.8f, 5f); break;
                case MissKind.Wide: Show("WIDE!", Palette.Bad, 140, 0.62f, 0f, 0.7f, 2f); break;
                case MissKind.Over: Show("OVER!", Palette.Bad, 140, 0.62f, 0f, 0.7f, 2f); break;
                default: Show("TOO SOFT!", Palette.Bad, 120, 0.62f, 0f, 0.7f, 2f); break;
            }
        }

        static string BonusName(Bonus b)
        {
            switch (b)
            {
                case Bonus.TopCorner: return "TOP CORNER";
                case Bonus.Target: return "TARGET";
                case Bonus.Curl: return "CURLER";
                case Bonus.PostIn: return "IN OFF THE POST";
                case Bonus.Rocket: return "ROCKET";
                default: return "";
            }
        }

        public void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                Pop p = _live[i];
                if (p.Delay > 0f)
                {
                    p.Delay -= dt;
                    continue;
                }
                p.Age += dt;
                const float popIn = 0.28f, fadeOut = 0.35f;
                float scale, alpha = 1f, rise = 0f;
                if (p.Age < popIn) scale = Ease.OutBack(p.Age / popIn, 2.2f);
                else if (p.Age < popIn + p.Hold) scale = 1f;
                else
                {
                    float k = (p.Age - popIn - p.Hold) / fadeOut;
                    if (k >= 1f)
                    {
                        Recycle(p.Text);
                        _live.RemoveAt(i);
                        continue;
                    }
                    scale = 1f + 0.1f * k;
                    alpha = 1f - Ease.InCubic(k);
                    rise = Ease.OutCubic(k) * 60f;
                }
                p.Text.rectTransform.localScale = new Vector3(scale, scale, 1f);
                p.Text.rectTransform.anchoredPosition = new Vector2(0f, rise);
                float wob = p.Wobble * Mathf.Sin(p.Age * 18f) * Mathf.Exp(-p.Age * 3f);
                p.Text.rectTransform.localRotation = Quaternion.Euler(0f, 0f, wob);
                Color c = p.Text.color;
                c.a = alpha;
                p.Text.color = c;
            }
        }

        void Recycle(UIText t)
        {
            t.gameObject.SetActive(false);
            _pool.Push(t);
        }
    }
}
