using System.Collections.Generic;
using TopCorner.Core;
using UnityEngine;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>Title: logo, best, level and coins, today's challenge, tap to play, quick match, career, locker and sound.</summary>
    public sealed class TitleScreen
    {
        readonly GameDirector _d;
        readonly RectTransform _root;
        readonly UIText _best, _coins, _level, _challenge, _challengeState, _tap;
        readonly UIImage _xpFill;
        readonly Ui.UiButton _sound;
        readonly RectTransform _logo;

        public TitleScreen(Ui ui, GameDirector d)
        {
            _d = d;
            _root = Ui.Panel("Title", ui.Root);
            Ui.Stretch(_root);

            _logo = Ui.Panel("Logo", _root);
            Ui.Place(_logo, new Vector2(0.5f, 1f), new Vector2(900f, 330f), new Vector2(0f, -150f), new Vector2(0.5f, 1f));
            UIText top = ui.Label("Top", _logo, "TOP", 170, Palette.Text);
            Ui.Place(top.rectTransform, new Vector2(0.5f, 1f), new Vector2(900f, 170f), Vector2.zero, new Vector2(0.5f, 1f));
            UIText corner = ui.Label("Corner", _logo, "CORNER", 150, Palette.Accent);
            Ui.Place(corner.rectTransform, new Vector2(0.5f, 1f), new Vector2(900f, 160f), new Vector2(0f, -150f), new Vector2(0.5f, 1f));

            _best = ui.Label("Best", _root, "", 44, Palette.Text);
            Ui.Place(_best.rectTransform, new Vector2(0.5f, 1f), new Vector2(900f, 60f), new Vector2(0f, -500f), new Vector2(0.5f, 1f));

            // Level and coins, top corners.
            UIImage lvBox = ui.Box("Level", _root, Palette.Panel);
            Ui.Place(lvBox.rectTransform, new Vector2(0f, 1f), new Vector2(250f, 92f), new Vector2(36f, -30f), new Vector2(0f, 1f));
            _level = ui.Label("Level text", lvBox.rectTransform, "LV 1", 38, Palette.Text, TextAnchor.UpperLeft);
            Ui.Place(_level.rectTransform, new Vector2(0f, 1f), new Vector2(220f, 46f), new Vector2(22f, -10f), new Vector2(0f, 1f));
            UIImage xpBack = ui.Box("XP back", lvBox.rectTransform, Palette.Outline);
            Ui.Place(xpBack.rectTransform, new Vector2(0f, 0f), new Vector2(206f, 18f), new Vector2(22f, 14f), new Vector2(0f, 0f));
            xpBack.pixelsPerUnitMultiplier = 4f;
            _xpFill = ui.Box("XP fill", xpBack.rectTransform, Palette.Good);
            _xpFill.pixelsPerUnitMultiplier = 4f;
            Ui.Place(_xpFill.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 18f), Vector2.zero, new Vector2(0f, 0.5f));

            UIImage coinBox = ui.Box("Coins", _root, Palette.Panel);
            Ui.Place(coinBox.rectTransform, new Vector2(1f, 1f), new Vector2(250f, 92f), new Vector2(-36f, -30f), new Vector2(1f, 1f));
            UIImage coin = ui.Circle("Coin", coinBox.rectTransform, Palette.Accent, 50f);
            Ui.Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(50f, 50f), new Vector2(46f, 0f), new Vector2(0.5f, 0.5f));
            _coins = ui.Label("Coin text", coinBox.rectTransform, "0", 42, Palette.Accent, TextAnchor.MiddleRight);
            Ui.Place(_coins.rectTransform, new Vector2(1f, 0.5f), new Vector2(170f, 60f), new Vector2(-22f, 0f), new Vector2(1f, 0.5f));

            _tap = ui.Label("Tap", _root, "TAP TO PLAY", 76, Palette.Text);
            Ui.Place(_tap.rectTransform, new Vector2(0.5f, 0.42f), new Vector2(900f, 100f), Vector2.zero, new Vector2(0.5f, 0.5f));

            Ui.UiButton match = ui.Button("Quick match", _root, "QUICK MATCH", new Vector2(420f, 104f), Palette.Good, d.StartMatch, 44);
            Ui.Place(match.Rect, new Vector2(0.5f, 0.42f), new Vector2(420f, 104f), new Vector2(-220f, -112f), new Vector2(0.5f, 0.5f));
            Ui.UiButton career = ui.Button("Career", _root, "CAREER", new Vector2(420f, 104f), Palette.Accent, d.StartCareer, 44);
            Ui.Place(career.Rect, new Vector2(0.5f, 0.42f), new Vector2(420f, 104f), new Vector2(220f, -112f), new Vector2(0.5f, 0.5f));
            Ui.UiButton teams = ui.Button("Teams", _root, "TEAMS", new Vector2(420f, 96f), Palette.PanelLight, d.OpenTeams, 40, Palette.Text);
            Ui.Place(teams.Rect, new Vector2(0.5f, 0.42f), new Vector2(420f, 96f), new Vector2(-220f, -228f), new Vector2(0.5f, 0.5f));
            Ui.UiButton ranks = ui.Button("Ranks", _root, "LEADERBOARD", new Vector2(420f, 96f), Palette.PanelLight, d.OpenRanks, 40, Palette.Text);
            Ui.Place(ranks.Rect, new Vector2(0.5f, 0.42f), new Vector2(420f, 96f), new Vector2(220f, -228f), new Vector2(0.5f, 0.5f));

            UIImage card = ui.Box("Challenge", _root, Palette.Panel);
            Ui.Place(card.rectTransform, new Vector2(0.5f, 0f), new Vector2(920f, 190f), new Vector2(0f, 200f), new Vector2(0.5f, 0f));
            UIText head = ui.Label("Head", card.rectTransform, "DAILY CHALLENGE", 32, Palette.Accent, TextAnchor.UpperLeft);
            Ui.Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(600f, 40f), new Vector2(34f, -22f), new Vector2(0f, 1f));
            _challenge = ui.Label("Text", card.rectTransform, "", 40, Palette.Text, TextAnchor.UpperLeft);
            Ui.Place(_challenge.rectTransform, new Vector2(0f, 1f), new Vector2(860f, 50f), new Vector2(34f, -72f), new Vector2(0f, 1f));
            _challengeState = ui.Label("State", card.rectTransform, "", 34, Palette.TextDim, TextAnchor.UpperLeft);
            Ui.Place(_challengeState.rectTransform, new Vector2(0f, 1f), new Vector2(860f, 44f), new Vector2(34f, -128f), new Vector2(0f, 1f));

            Ui.UiButton locker = ui.Button("Locker", _root, "LOCKER", new Vector2(330f, 120f), Palette.Accent, d.OpenLocker, 50);
            Ui.Place(locker.Rect, new Vector2(0.5f, 0f), new Vector2(330f, 120f), new Vector2(-180f, 50f), new Vector2(0.5f, 0f));
            _sound = ui.Button("Sound", _root, "SOUND ON", new Vector2(330f, 120f), Palette.PanelLight, () => d.SetMuted(!d.Save.muted), 40, Palette.Text);
            Ui.Place(_sound.Rect, new Vector2(0.5f, 0f), new Vector2(330f, 120f), new Vector2(180f, 50f), new Vector2(0.5f, 0f));
        }

        public void SetVisible(bool on)
        {
            _root.gameObject.SetActive(on);
            if (on) Refresh();
        }

        public void Refresh()
        {
            SaveData s = _d.Save;
            _best.text = s.best > 0 ? "BEST  " + Ui.Num(s.best) : "Swipe the ball into the net";
            _coins.text = Ui.Num(s.coins);
            _level.text = "LV " + s.level;
            _xpFill.rectTransform.sizeDelta = new Vector2(206f * Mathf.Clamp01(s.xp / (float)Progression.XpToNext(s.level)), 18f);
            Challenge c = _d.Today;
            _challenge.text = c.Text;
            _challengeState.text = s.challengeDone ? "DONE!  +" + c.Reward + " coins collected" : "Best " + Mathf.Min(s.challengeProgress, c.Goal) + "/" + c.Goal + "   Reward +" + c.Reward + " coins";
            _challengeState.color = s.challengeDone ? Palette.Good : Palette.TextDim;
            _sound.Label.text = s.muted ? "SOUND OFF" : "SOUND ON";
        }

        public void Update()
        {
            if (!_root.gameObject.activeSelf) return;
            float t = Time.unscaledTime;
            float pulse = 1f + 0.06f * Mathf.Sin(t * 4f);
            _tap.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            _logo.localRotation = Quaternion.Euler(0f, 0f, 2f * Mathf.Sin(t * 1.3f));
        }
    }

    /// <summary>Full time: score, new best, coins counting up, the level bar filling, challenge, play again.</summary>
    public sealed class GameOverScreen
    {
        readonly GameDirector _d;
        readonly RectTransform _root;
        readonly UIText _score, _newBest, _stats, _coins, _level, _challenge, _tap, _levelUp;
        readonly UIImage _xpFill;
        RunRewards _r;
        float _age;
        int _lastTickCoins;
        int _shownLevel;

        public GameOverScreen(Ui ui, GameDirector d)
        {
            _d = d;
            _root = Ui.Panel("Game over", ui.Root);
            Ui.Stretch(_root);
            UIImage dim = ui.Box("Dim", _root, Palette.WithAlpha(Palette.Shadow, 0.55f), rounded: false);
            Ui.Stretch(dim.rectTransform, -2000f);

            RectTransform col = Ui.Panel("Column", _root);
            Ui.Place(col, new Vector2(0.5f, 0.5f), new Vector2(1000f, 1000f), new Vector2(0f, 60f), new Vector2(0.5f, 0.5f));

            UIText ft = ui.Label("Full time", col, "FULL TIME", 54, Palette.TextDim);
            Ui.Place(ft.rectTransform, new Vector2(0.5f, 1f), new Vector2(900f, 70f), new Vector2(0f, 0f), new Vector2(0.5f, 1f));
            _score = ui.Label("Score", col, "0", 170, Palette.Text);
            Ui.Place(_score.rectTransform, new Vector2(0.5f, 1f), new Vector2(1000f, 190f), new Vector2(0f, -70f), new Vector2(0.5f, 1f));
            _newBest = ui.Label("New best", col, "NEW BEST!", 66, Palette.Accent);
            Ui.Place(_newBest.rectTransform, new Vector2(0.5f, 1f), new Vector2(900f, 80f), new Vector2(0f, -262f), new Vector2(0.5f, 1f));
            _stats = ui.Label("Stats", col, "", 36, Palette.TextDim);
            Ui.Place(_stats.rectTransform, new Vector2(0.5f, 1f), new Vector2(1000f, 50f), new Vector2(0f, -352f), new Vector2(0.5f, 1f));

            RectTransform coinRow = Ui.Panel("Coins", col);
            Ui.Place(coinRow, new Vector2(0.5f, 1f), new Vector2(500f, 80f), new Vector2(0f, -430f), new Vector2(0.5f, 1f));
            UIImage coin = ui.Circle("Coin", coinRow, Palette.Accent, 56f);
            Ui.Place(coin.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(56f, 56f), new Vector2(-110f, 0f), new Vector2(0.5f, 0.5f));
            _coins = ui.Label("Coin text", coinRow, "+0", 60, Palette.Accent, TextAnchor.MiddleLeft);
            Ui.Place(_coins.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(300f, 80f), new Vector2(-66f, 0f), new Vector2(0f, 0.5f));

            _level = ui.Label("Level", col, "LEVEL 1", 40, Palette.Text, TextAnchor.MiddleLeft);
            Ui.Place(_level.rectTransform, new Vector2(0.5f, 1f), new Vector2(700f, 50f), new Vector2(-350f, -540f), new Vector2(0f, 1f));
            UIImage xpBack = ui.Box("XP back", col, Palette.Outline);
            xpBack.pixelsPerUnitMultiplier = 3f;
            Ui.Place(xpBack.rectTransform, new Vector2(0.5f, 1f), new Vector2(700f, 34f), new Vector2(0f, -600f), new Vector2(0.5f, 1f));
            _xpFill = ui.Box("XP fill", xpBack.rectTransform, Palette.Good);
            _xpFill.pixelsPerUnitMultiplier = 3f;
            Ui.Place(_xpFill.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 34f), Vector2.zero, new Vector2(0f, 0.5f));
            _levelUp = ui.Label("Level up", col, "", 48, Palette.Good);
            Ui.Place(_levelUp.rectTransform, new Vector2(0.5f, 1f), new Vector2(900f, 60f), new Vector2(0f, -650f), new Vector2(0.5f, 1f));
            _challenge = ui.Label("Challenge", col, "", 36, Palette.TextDim);
            Ui.Place(_challenge.rectTransform, new Vector2(0.5f, 1f), new Vector2(1000f, 50f), new Vector2(0f, -730f), new Vector2(0.5f, 1f));

            _tap = ui.Label("Tap", _root, "TAP TO PLAY AGAIN", 66, Palette.Text);
            Ui.Place(_tap.rectTransform, new Vector2(0.5f, 0f), new Vector2(1000f, 90f), new Vector2(0f, 250f), new Vector2(0.5f, 0f));
            Ui.UiButton locker = ui.Button("Locker", _root, "LOCKER", new Vector2(330f, 120f), Palette.Accent, d.OpenLocker, 50);
            Ui.Place(locker.Rect, new Vector2(0.5f, 0f), new Vector2(330f, 120f), new Vector2(0f, 60f), new Vector2(0.5f, 0f));
        }

        public void SetVisible(bool on)
        {
            _root.gameObject.SetActive(on);
        }

        public void Show(RunRewards r)
        {
            _r = r;
            _age = 0f;
            _lastTickCoins = 0;
            _shownLevel = r.StartLevel;
            RunState run = _d.Run;
            _score.text = Ui.Num(run.Score);
            _newBest.gameObject.SetActive(r.NewBest);
            _stats.text = "GOALS " + run.Goals + "   ·   BEST STREAK " + run.BestStreak + "   ·   TOP BINS " + run.TopCorners;
            Challenge c = _d.Today;
            if (r.ChallengeCompleted) { _challenge.text = "CHALLENGE COMPLETE!  +" + r.ChallengeCoins + " coins"; _challenge.color = Palette.Good; }
            else if (_d.Save.challengeDone) { _challenge.text = "Today's challenge: done"; _challenge.color = Palette.TextDim; }
            else { _challenge.text = c.Text + ":  " + Mathf.Min(DailyChallenge.Measure(c, run), c.Goal) + "/" + c.Goal; _challenge.color = Palette.TextDim; }
            _levelUp.text = "";
            SetVisible(true);
        }

        public void Update()
        {
            if (!_root.gameObject.activeSelf) return;
            _age += Time.unscaledDeltaTime;

            float sk = Ease.OutBack(Mathf.Clamp01(_age / 0.35f), 1.8f);
            _score.rectTransform.localScale = new Vector3(sk, sk, 1f);
            float nb = _r.NewBest ? 1f + 0.08f * Mathf.Sin(_age * 9f) : 1f;
            _newBest.rectTransform.localScale = new Vector3(nb, nb, 1f);

            int totalCoins = _r.Coins + _r.LevelCoins + _r.ChallengeCoins;
            float ck = Mathf.Clamp01((_age - 0.4f) / 1.0f);
            int coins = Mathf.RoundToInt(totalCoins * Ease.OutCubic(ck));
            _coins.text = "+" + Ui.Num(coins);
            if (coins - _lastTickCoins >= Mathf.Max(1, totalCoins / 12))
            {
                _lastTickCoins = coins;
                Sfx.Play(SfxId.Coin, 0.35f, 1f + ck * 0.3f);
            }

            // Walk the experience gained across level boundaries.
            float xk = Ease.OutCubic(Mathf.Clamp01((_age - 0.8f) / 1.3f));
            int level = _r.StartLevel;
            float xp = _r.StartXp + _r.Xp * xk;
            while (xp >= Progression.XpToNext(level))
            {
                xp -= Progression.XpToNext(level);
                level++;
            }
            if (level > _shownLevel)
            {
                _shownLevel = level;
                _levelUp.text = "LEVEL UP!  +" + Progression.LevelReward(level) + " coins";
                Sfx.Play(SfxId.LevelUp, 0.8f);
            }
            _level.text = "LEVEL " + level;
            _xpFill.rectTransform.sizeDelta = new Vector2(700f * Mathf.Clamp01(xp / Progression.XpToNext(level)), 34f);

            bool ready = _age > 1.1f;
            _tap.gameObject.SetActive(ready);
            float pulse = 1f + 0.06f * Mathf.Sin(_age * 4f);
            _tap.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
        }
    }

    /// <summary>The ball locker: eight designs to preview, buy with coins and equip.</summary>
    public sealed class LockerScreen
    {
        readonly GameDirector _d;
        readonly RectTransform _root;
        readonly UIText _coins;
        readonly UIText _name;
        readonly RectTransform _grid;
        readonly Ui.UiButton _action;
        bool? _landscape;
        readonly List<(BallSkin skin, Ui.UiButton button, UIText price, UIImage frame)> _cards = new List<(BallSkin, Ui.UiButton, UIText, UIImage)>();
        float _shake;

        public LockerScreen(Ui ui, GameDirector d)
        {
            _d = d;
            _root = Ui.Panel("Locker", ui.Root);
            Ui.Stretch(_root);

            Ui.UiButton back = ui.Button("Back", _root, "BACK", new Vector2(220f, 100f), Palette.PanelLight, d.CloseLocker, 44, Palette.Text);
            Ui.Place(back.Rect, new Vector2(0f, 1f), new Vector2(220f, 100f), new Vector2(36f, -30f), new Vector2(0f, 1f));
            UIText title = ui.Label("Title", _root, "LOCKER", 72, Palette.Text);
            Ui.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(600f, 100f), new Vector2(0f, -30f), new Vector2(0.5f, 1f));
            UIImage coinBox = ui.Box("Coins", _root, Palette.Panel);
            Ui.Place(coinBox.rectTransform, new Vector2(1f, 1f), new Vector2(250f, 92f), new Vector2(-36f, -34f), new Vector2(1f, 1f));
            UIImage coin = ui.Circle("Coin", coinBox.rectTransform, Palette.Accent, 50f);
            Ui.Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(50f, 50f), new Vector2(46f, 0f), new Vector2(0.5f, 0.5f));
            _coins = ui.Label("Coin text", coinBox.rectTransform, "0", 42, Palette.Accent, TextAnchor.MiddleRight);
            Ui.Place(_coins.rectTransform, new Vector2(1f, 0.5f), new Vector2(170f, 60f), new Vector2(-22f, 0f), new Vector2(1f, 0.5f));

            _name = ui.Label("Name", _root, "", 60, Palette.Text);
            Ui.Place(_name.rectTransform, new Vector2(0.5f, 0f), new Vector2(900f, 80f), new Vector2(0f, 720f), new Vector2(0.5f, 0f));

            RectTransform grid = Ui.Panel("Grid", _root);
            _grid = grid;
            Ui.Place(grid, new Vector2(0.5f, 0f), new Vector2(960f, 470f), new Vector2(0f, 220f), new Vector2(0.5f, 0f));
            IReadOnlyList<BallSkin> all = BallCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                BallSkin skin = all[i];
                int col = i % 4, row = i / 4;
                UIImage frame = ui.Box("Frame", grid, Palette.Accent);
                Ui.Place(frame.rectTransform, new Vector2(0f, 1f), new Vector2(228f, 228f), new Vector2(col * 244f - 2f, -row * 244f + 2f), new Vector2(0f, 1f));
                Ui.UiButton card = ui.Button("Card " + skin.Id, grid, "", new Vector2(220f, 220f), Palette.Panel, () =>
                {
                    d.Preview(skin.Id);
                    Refresh();
                });
                Ui.Place(card.Rect, new Vector2(0f, 1f), new Vector2(220f, 220f), new Vector2(col * 244f + 2f, -row * 244f - 2f), new Vector2(0f, 1f));
                UIImage ball = ui.Circle("Ball", card.Rect, Palette.Hex(skin.Primary), 110f);
                Ui.Place(ball.rectTransform, new Vector2(0.5f, 1f), new Vector2(110f, 110f), new Vector2(0f, -22f), new Vector2(0.5f, 1f));
                UIImage inner = ui.Circle("Pattern", ball.rectTransform, Palette.Hex(skin.Secondary), 46f);
                Ui.Place(inner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(46f, 46f), Vector2.zero, new Vector2(0.5f, 0.5f));
                UIText name = ui.Label("Name", card.Rect, skin.Name.ToUpperInvariant(), 28, Palette.Text);
                Ui.Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(210f, 36f), new Vector2(0f, 46f), new Vector2(0.5f, 0f));
                UIText price = ui.Label("Price", card.Rect, "", 28, Palette.Accent);
                Ui.Place(price.rectTransform, new Vector2(0.5f, 0f), new Vector2(210f, 36f), new Vector2(0f, 12f), new Vector2(0.5f, 0f));
                _cards.Add((skin, card, price, frame));
            }

            _action = ui.Button("Action", _root, "EQUIP", new Vector2(560f, 130f), Palette.Good, OnAction, 54);
            Ui.Place(_action.Rect, new Vector2(0.5f, 0f), new Vector2(560f, 130f), new Vector2(0f, 60f), new Vector2(0.5f, 0f));
        }

        void OnAction()
        {
            string id = _d.PreviewSkin;
            if (id == null || id == _d.Save.equipped) return;
            bool wasOwned = _d.Save.Owns(id);
            if (_d.BuyOrEquip(id))
            {
                if (!wasOwned)
                {
                    Sfx.Play(SfxId.LevelUp, 0.8f);
                    Sfx.Play(SfxId.Coin, 0.7f);
                }
            }
            else
            {
                _shake = 0.4f;
                Sfx.Play(SfxId.Bounce, 0.8f, 0.7f);
            }
            Refresh();
        }

        public void SetVisible(bool on)
        {
            _root.gameObject.SetActive(on);
            if (on) Refresh();
        }

        public void Refresh()
        {
            SaveData s = _d.Save;
            _coins.text = Ui.Num(s.coins);
            string preview = _d.PreviewSkin ?? s.equipped;
            foreach (var c in _cards)
            {
                bool owned = s.Owns(c.skin.Id);
                bool equipped = s.equipped == c.skin.Id;
                c.price.text = equipped ? "EQUIPPED" : owned ? "OWNED" : Ui.Num(c.skin.Price);
                c.price.color = equipped ? Palette.Good : owned ? Palette.TextDim : (s.coins >= c.skin.Price ? Palette.Accent : Palette.Bad);
                c.frame.gameObject.SetActive(c.skin.Id == preview);
            }
            BallSkin p = BallCatalog.Get(preview);
            _name.text = p.Name.ToUpperInvariant();
            bool own = s.Owns(p.Id);
            if (s.equipped == p.Id)
            {
                _action.Label.text = "EQUIPPED";
                Ui.SetInteractable(_action, false);
            }
            else if (own)
            {
                _action.Label.text = "EQUIP";
                Ui.SetInteractable(_action, true);
            }
            else
            {
                bool afford = s.coins >= p.Price;
                _action.Label.text = afford ? "BUY  " + Ui.Num(p.Price) : "NEED " + Ui.Num(p.Price);
                Ui.SetInteractable(_action, afford);
            }
        }

        /// <summary>Portrait: ball on top, cards below. Landscape: ball on the left, cards on the right.</summary>
        public void Layout(bool landscape)
        {
            if (_landscape == landscape) return;
            _landscape = landscape;
            if (landscape)
            {
                Ui.Place(_grid, new Vector2(1f, 0.5f), new Vector2(960f, 470f), new Vector2(-40f, 40f), new Vector2(1f, 0.5f));
                Ui.Place(_name.rectTransform, new Vector2(0.27f, 0f), new Vector2(700f, 80f), new Vector2(0f, 200f), new Vector2(0.5f, 0f));
                Ui.Place(_action.Rect, new Vector2(1f, 0f), new Vector2(560f, 130f), new Vector2(-240f, 50f), new Vector2(0.5f, 0f));
            }
            else
            {
                Ui.Place(_grid, new Vector2(0.5f, 0f), new Vector2(960f, 470f), new Vector2(0f, 220f), new Vector2(0.5f, 0f));
                Ui.Place(_name.rectTransform, new Vector2(0.5f, 0f), new Vector2(900f, 80f), new Vector2(0f, 720f), new Vector2(0.5f, 0f));
                Ui.Place(_action.Rect, new Vector2(0.5f, 0f), new Vector2(560f, 130f), new Vector2(0f, 60f), new Vector2(0.5f, 0f));
            }
            _actionHome = _action.Rect.anchoredPosition;
        }

        Vector2 _actionHome = new Vector2(0f, 60f);

        public void Update()
        {
            if (!_root.gameObject.activeSelf) return;
            _shake = Mathf.Max(0f, _shake - Time.unscaledDeltaTime);
            float x = _shake > 0f ? Mathf.Sin(_shake * 60f) * 14f * _shake : 0f;
            _action.Rect.anchoredPosition = _actionHome + new Vector2(x, 0f);
        }
    }

    /// <summary>The first-run hint: a finger swiping up from the ball, until the first goal.</summary>
    public sealed class SwipeHint
    {
        readonly RectTransform _root;
        readonly UIImage _finger;
        readonly UIImage[] _dots = new UIImage[10];
        readonly UIText _text;
        readonly UIText _sub;
        float _age;
        float _nudge;

        public SwipeHint(Ui ui)
        {
            _root = Ui.Panel("Swipe hint", ui.Root);
            Ui.Stretch(_root);
            for (int i = 0; i < _dots.Length; i++)
            {
                _dots[i] = ui.Circle("Dot", _root, Palette.WithAlpha(Palette.White, 0.5f), 18f);
                _dots[i].rectTransform.anchorMin = _dots[i].rectTransform.anchorMax = Vector2.zero;
            }
            _finger = ui.Circle("Finger", _root, Palette.WithAlpha(Palette.White, 0.85f), 90f);
            _finger.rectTransform.anchorMin = _finger.rectTransform.anchorMax = Vector2.zero;
            _text = ui.Label("Text", _root, "SWIPE UP TO SHOOT", 58, Palette.Text);
            Ui.Place(_text.rectTransform, new Vector2(0.5f, 0.3f), new Vector2(1000f, 80f), Vector2.zero, new Vector2(0.5f, 0.5f));
            _sub = ui.Label("Sub", _root, "Aim where the swipe ends. Swipe fast for power, curve it to bend the ball.", 32, Palette.TextDim);
            Ui.Place(_sub.rectTransform, new Vector2(0.5f, 0.3f), new Vector2(1000f, 50f), new Vector2(0f, -64f), new Vector2(0.5f, 0.5f));
            _root.gameObject.SetActive(false);
        }

        public void SetVisible(bool on)
        {
            if (on && !_root.gameObject.activeSelf) _age = 0f;
            _root.gameObject.SetActive(on);
        }

        /// <summary>Flashes the hint for a moment after a swipe the game couldn't read.</summary>
        public void Nudge()
        {
            _nudge = 1.8f;
            _age = 0f;
            _root.gameObject.SetActive(true);
        }

        public bool Nudging => _nudge > 0f;

        public void Update(Vector2 canvasSize)
        {
            if (_nudge > 0f)
            {
                _nudge -= Time.unscaledDeltaTime;
                if (_nudge <= 0f) _root.gameObject.SetActive(false);
            }
            if (!_root.gameObject.activeSelf) return;
            _age += Time.unscaledDeltaTime;
            float t = Mathf.Repeat(_age, 1.6f) / 1.1f;
            Vector2 a = new Vector2(canvasSize.x * 0.5f, canvasSize.y * 0.2f);
            Vector2 b = new Vector2(canvasSize.x * 0.62f, canvasSize.y * 0.6f);
            Vector2 bend = new Vector2(canvasSize.x * 0.12f, 0f);
            for (int i = 0; i < _dots.Length; i++)
            {
                float k = i / (float)(_dots.Length - 1) * Mathf.Min(t, 1f);
                _dots[i].rectTransform.anchoredPosition = Curve(a, b, bend, k);
                _dots[i].color = Palette.WithAlpha(Palette.White, t <= 1f ? 0.45f : 0.45f * (1f - (t - 1f) / 0.45f));
            }
            float f = Ease.InOutSine(Mathf.Min(t, 1f));
            _finger.rectTransform.anchoredPosition = Curve(a, b, bend, f);
            _finger.color = Palette.WithAlpha(Palette.White, t <= 1f ? 0.85f : 0.85f * Mathf.Clamp01(1f - (t - 1f) / 0.45f));
        }

        static Vector2 Curve(Vector2 a, Vector2 b, Vector2 bend, float k)
        {
            return Vector2.Lerp(a, b, k) + bend * Mathf.Sin(k * Mathf.PI);
        }
    }
}
