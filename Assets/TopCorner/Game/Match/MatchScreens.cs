using System;
using System.Text;
using TopCorner.Core.Match;
using UnityEngine;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>Quick Match's full screens: the opponent picker, pause, and full time.</summary>
    public sealed class MatchScreens
    {
        readonly RectTransform _picker, _pause, _full;
        readonly UIText _result, _finalScore, _scorers, _statNames, _statHome, _statAway, _coins, _homeHead, _awayHead;
        readonly RectTransform[] _cards = new RectTransform[3];
        readonly UIImage[] _cardShirt = new UIImage[3], _cardTrim = new UIImage[3];
        readonly UIText[] _cardShort = new UIText[3], _cardName = new UIText[3], _cardStrength = new UIText[3];
        readonly UIText _pickerSub, _paused, _rematchNote;
        readonly Ui.UiButton _quit, _again, _menu, _continue;
        // BLOCK and REPORT, on the pause and full-time screens of a PLAY ONLINE match.
        readonly Ui.UiButton _pauseBlock, _pauseReport, _fullBlock, _fullReport;
        float _age;
        int _coinTarget;

        public MatchScreens(Ui ui, Action<int> onPick, Action onBack, Action onResume, Action onQuit, Action onAgain, Action onMenu, Action onContinue, Action onFriend, Action onRandom, Action onBlock, Action onReport)
        {
            // ---- picker
            _picker = MakeScreen(ui, "Match picker", 0.6f);
            UIText title = ui.Label("Title", _picker, "QUICK MATCH", 96, Palette.Accent);
            Ui.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(1400f, 110f), new Vector2(0f, -40f), new Vector2(0.5f, 1f));
            UIText sub = _pickerSub = ui.Label("Sub", _picker, "", 40, Palette.TextDim);
            Ui.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(1400f, 60f), new Vector2(0f, -150f), new Vector2(0.5f, 1f));
            for (int i = 0; i < Clubs.Opponents.Length && i < 3; i++)
            {
                int index = i;
                Club c = Clubs.Opponents[i];
                Ui.UiButton card = ui.Button("Card " + c.Short, _picker, "", new Vector2(440f, 430f), Palette.PanelLight, () => onPick(index));
                Ui.Place(card.Rect, new Vector2(0.5f, 0.5f), new Vector2(440f, 430f), new Vector2((i - 1) * 480f, -30f), new Vector2(0.5f, 0.5f));
                _cards[i] = card.Rect;
                RectTransform r = card.Rect;

                UIImage shirt = ui.Box("Kit", r, Palette.Hex(c.Kit));
                Ui.Place(shirt.rectTransform, new Vector2(0.5f, 1f), new Vector2(150f, 150f), new Vector2(0f, -36f), new Vector2(0.5f, 1f));
                UIImage trim = ui.Box("Trim", shirt.rectTransform, Palette.Hex(c.Trim), rounded: false);
                Ui.Place(trim.rectTransform, new Vector2(0.5f, 1f), new Vector2(150f, 22f), new Vector2(0f, -18f), new Vector2(0.5f, 1f));
                UIText shortName = ui.Label("Short", shirt.rectTransform, c.Short, 42, Palette.Hex(c.Trim));
                Ui.Place(shortName.rectTransform, new Vector2(0.5f, 0.4f), new Vector2(150f, 60f), Vector2.zero, new Vector2(0.5f, 0.5f));

                UIText name = ui.Label("Name", r, c.Name, 44, Palette.Text);
                Ui.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(420f, 60f), new Vector2(0f, -210f), new Vector2(0.5f, 1f));
                Color levelColor = i == 0 ? Palette.Good : i == 1 ? Palette.Accent : Palette.Bad;
                UIText level = ui.Label("Level", r, c.Level, 56, levelColor);
                Ui.Place(level.rectTransform, new Vector2(0.5f, 1f), new Vector2(420f, 70f), new Vector2(0f, -280f), new Vector2(0.5f, 1f));
                UIText bars = ui.Label("Strength", r, Strength(c.Rating), 40, levelColor, TextAnchor.MiddleCenter, shadow: false);
                Ui.Place(bars.rectTransform, new Vector2(0.5f, 0f), new Vector2(420f, 50f), new Vector2(0f, 34f), new Vector2(0.5f, 0f));
                _cardShirt[i] = shirt;
                _cardTrim[i] = trim;
                _cardShort[i] = shortName;
                _cardName[i] = name;
                _cardStrength[i] = bars;
            }
            Ui.UiButton back = ui.Button("Back", _picker, "BACK", new Vector2(260f, 100f), Palette.PanelLight, onBack, 42, Palette.Text);
            Ui.Place(back.Rect, new Vector2(0f, 0f), new Vector2(260f, 100f), new Vector2(40f, 36f), new Vector2(0f, 0f));
            Ui.UiButton friend = ui.Button("Friend", _picker, "PLAY A FRIEND", new Vector2(440f, 100f), Palette.Good, onFriend, 40);
            Ui.Place(friend.Rect, new Vector2(1f, 0f), new Vector2(440f, 100f), new Vector2(-40f, 36f), new Vector2(1f, 0f));
            Ui.UiButton random = ui.Button("Online", _picker, "PLAY ONLINE", new Vector2(400f, 100f), Palette.Accent, onRandom, 40);
            Ui.Place(random.Rect, new Vector2(1f, 0f), new Vector2(400f, 100f), new Vector2(-500f, 36f), new Vector2(1f, 0f));
            UIText howTo = ui.Label("How", _picker, "Left thumb: run.  Right: shoot, pass, sprint.  Your free kicks and penalties: swipe.", 30, Palette.TextDim);
            Ui.Place(howTo.rectTransform, new Vector2(0.5f, 0f), new Vector2(1300f, 50f), new Vector2(0f, 150f), new Vector2(0.5f, 0f));

            // ---- pause
            _pause = MakeScreen(ui, "Match pause", 0.65f);
            UIText paused = _paused = ui.Label("Paused", _pause, "PAUSED", 110, Palette.Text);
            paused.resizeTextForBestFit = true;
            paused.resizeTextMaxSize = 110;
            Ui.Place(paused.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(1000f, 130f), Vector2.zero, new Vector2(0.5f, 0.5f));
            Ui.UiButton resume = ui.Button("Resume", _pause, "RESUME", new Vector2(420f, 120f), Palette.Accent, onResume, 50);
            Ui.Place(resume.Rect, new Vector2(0.5f, 0.45f), new Vector2(420f, 120f), Vector2.zero, new Vector2(0.5f, 0.5f));
            _quit = ui.Button("Quit", _pause, "QUIT MATCH", new Vector2(520f, 110f), Palette.PanelLight, onQuit, 40, Palette.Text);
            Ui.Place(_quit.Rect, new Vector2(0.5f, 0.45f), new Vector2(520f, 110f), new Vector2(0f, -150f), new Vector2(0.5f, 0.5f));
            _pauseBlock = ui.Button("Block", _pause, "BLOCK", new Vector2(300f, 90f), Palette.PanelLight, onBlock, 34, Palette.Text);
            Ui.Place(_pauseBlock.Rect, new Vector2(0.5f, 0.45f), new Vector2(300f, 90f), new Vector2(-170f, -280f), new Vector2(0.5f, 0.5f));
            _pauseReport = ui.Button("Report", _pause, "REPORT", new Vector2(300f, 90f), Palette.PanelLight, onReport, 34, Palette.Text);
            Ui.Place(_pauseReport.Rect, new Vector2(0.5f, 0.45f), new Vector2(300f, 90f), new Vector2(170f, -280f), new Vector2(0.5f, 0.5f));

            // ---- full time
            _full = MakeScreen(ui, "Match full time", 0.7f);
            UIText ft = ui.Label("FT", _full, "FULL TIME", 48, Palette.TextDim);
            Ui.Place(ft.rectTransform, new Vector2(0.5f, 1f), new Vector2(1000f, 60f), new Vector2(0f, -36f), new Vector2(0.5f, 1f));
            _result = ui.Label("Result", _full, "", 100, Palette.Accent);
            Ui.Place(_result.rectTransform, new Vector2(0.5f, 1f), new Vector2(1200f, 120f), new Vector2(0f, -96f), new Vector2(0.5f, 1f));
            _finalScore = ui.Label("Final", _full, "", 76, Palette.Text);
            Ui.Place(_finalScore.rectTransform, new Vector2(0.5f, 1f), new Vector2(1400f, 90f), new Vector2(0f, -220f), new Vector2(0.5f, 1f));
            _scorers = ui.Label("Scorers", _full, "", 30, Palette.TextDim);
            Ui.Place(_scorers.rectTransform, new Vector2(0.5f, 1f), new Vector2(1500f, 44f), new Vector2(0f, -312f), new Vector2(0.5f, 1f));

            UIImage table = ui.Box("Stats", _full, Palette.Panel);
            Ui.Place(table.rectTransform, new Vector2(0.5f, 1f), new Vector2(760f, 330f), new Vector2(0f, -372f), new Vector2(0.5f, 1f));
            RectTransform t = table.rectTransform;
            _homeHead = ui.Label("Home head", t, "", 36, Palette.Text, TextAnchor.UpperCenter);
            Ui.Place(_homeHead.rectTransform, new Vector2(0f, 1f), new Vector2(200f, 44f), new Vector2(40f, -18f), new Vector2(0f, 1f));
            _awayHead = ui.Label("Away head", t, "", 36, Palette.Text, TextAnchor.UpperCenter);
            Ui.Place(_awayHead.rectTransform, new Vector2(1f, 1f), new Vector2(200f, 44f), new Vector2(-40f, -18f), new Vector2(1f, 1f));
            _statHome = ui.Label("Home stats", t, "", 34, Palette.Text, TextAnchor.UpperCenter, shadow: false);
            Ui.Place(_statHome.rectTransform, new Vector2(0f, 1f), new Vector2(200f, 260f), new Vector2(40f, -70f), new Vector2(0f, 1f));
            _statNames = ui.Label("Names", t, "", 32, Palette.TextDim, TextAnchor.UpperCenter, shadow: false);
            Ui.Place(_statNames.rectTransform, new Vector2(0.5f, 1f), new Vector2(320f, 260f), new Vector2(0f, -72f), new Vector2(0.5f, 1f));
            _statAway = ui.Label("Away stats", t, "", 34, Palette.Text, TextAnchor.UpperCenter, shadow: false);
            Ui.Place(_statAway.rectTransform, new Vector2(1f, 1f), new Vector2(200f, 260f), new Vector2(-40f, -70f), new Vector2(1f, 1f));
            foreach (UIText s in new[] { _statHome, _statNames, _statAway }) s.lineSpacing = 1.15f;

            _coins = ui.Label("Coins", _full, "", 54, Palette.Accent);
            Ui.Place(_coins.rectTransform, new Vector2(0.5f, 0f), new Vector2(700f, 70f), new Vector2(0f, 160f), new Vector2(0.5f, 0f));
            _again = ui.Button("Again", _full, "PLAY AGAIN", new Vector2(400f, 110f), Palette.Accent, onAgain, 46);
            Ui.Place(_again.Rect, new Vector2(0.5f, 0f), new Vector2(400f, 110f), new Vector2(-220f, 34f), new Vector2(0.5f, 0f));
            _fullBlock = ui.Button("Block", _full, "BLOCK", new Vector2(260f, 84f), Palette.PanelLight, onBlock, 32, Palette.Text);
            Ui.Place(_fullBlock.Rect, new Vector2(1f, 1f), new Vector2(260f, 84f), new Vector2(-36f, -36f), new Vector2(1f, 1f));
            _fullReport = ui.Button("Report", _full, "REPORT", new Vector2(260f, 84f), Palette.PanelLight, onReport, 32, Palette.Text);
            Ui.Place(_fullReport.Rect, new Vector2(1f, 1f), new Vector2(260f, 84f), new Vector2(-36f, -134f), new Vector2(1f, 1f));
            _rematchNote = ui.Label("Rematch note", _full, "", 36, Palette.Good);
            Ui.Place(_rematchNote.rectTransform, new Vector2(0.5f, 0f), new Vector2(1200f, 50f), new Vector2(0f, 236f), new Vector2(0.5f, 0f));
            _menu = ui.Button("Menu", _full, "MENU", new Vector2(400f, 110f), Palette.PanelLight, onMenu, 46, Palette.Text);
            Ui.Place(_menu.Rect, new Vector2(0.5f, 0f), new Vector2(400f, 110f), new Vector2(220f, 34f), new Vector2(0.5f, 0f));
            _continue = ui.Button("Continue", _full, "CONTINUE", new Vector2(460f, 110f), Palette.Accent, onContinue, 46);
            Ui.Place(_continue.Rect, new Vector2(0.5f, 0f), new Vector2(460f, 110f), new Vector2(0f, 34f), new Vector2(0.5f, 0f));

            HideAll();
        }

        static RectTransform MakeScreen(Ui ui, string name, float dim)
        {
            RectTransform root = Ui.Panel(name, ui.Root);
            Ui.Stretch(root);
            UIImage shade = ui.Box("Dim", root, Palette.WithAlpha(Palette.Shadow, dim), rounded: false);
            Ui.Stretch(shade.rectTransform, -2000f);
            return root;
        }

        static string Strength(float rating)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(Mathf.InverseLerp(0.5f, 1f, rating) * 5f), 1, 5);
            var sb = new StringBuilder();
            for (int i = 0; i < 5; i++) sb.Append(i < n ? "■ " : "□ ");
            return sb.ToString().TrimEnd();
        }

        /// <summary>The club's colour for text on a dark panel: its trim when the kit itself is too dark.</summary>
        public static Color Readable(Club c)
        {
            Color kit = Palette.Hex(c.Kit);
            return kit.grayscale < 0.25f ? Palette.Hex(c.Trim) : kit;
        }

        public void HideAll()
        {
            _picker.gameObject.SetActive(false);
            _pause.gameObject.SetActive(false);
            _full.gameObject.SetActive(false);
        }

        public void ShowPicker()
        {
            // Clubs can be renamed and recoloured on the TEAMS screen, so the cards are filled in each time.
            _pickerSub.text = "You are " + Clubs.Home.Name + ". Pick your opponent.";
            for (int i = 0; i < 3 && i < Clubs.Opponents.Length; i++)
            {
                Club c = Clubs.Opponents[i];
                _cardShirt[i].color = Palette.Hex(c.Kit);
                _cardTrim[i].color = Palette.Hex(c.Trim);
                _cardShort[i].text = c.Short;
                _cardShort[i].color = Palette.Hex(c.Trim);
                _cardName[i].text = c.Name;
                _cardStrength[i].text = Strength(c.Rating);
            }
            HideAll();
            _picker.gameObject.SetActive(true);
            _age = 0f;
        }

        public void ShowPause(bool on, bool career = false, bool online = false)
        {
            _pause.gameObject.SetActive(on);
            _paused.text = online ? "MENU  (THE MATCH PLAYS ON)" : "PAUSED";
            _quit.Label.text = online ? "LEAVE MATCH" : career ? "QUIT  (COUNTS AS 0-3)" : "QUIT MATCH";
        }

        public bool PauseShown => _pause.gameObject.activeSelf;

        /// <summary>The result as seen by <paramref name="team"/>, the side this phone played.</summary>
        public void ShowFullTime(MatchSim sim, int coins, bool career = false, int team = 0, bool online = false)
        {
            HideAll();
            _full.gameObject.SetActive(true);
            _again.Rect.gameObject.SetActive(!career);
            _again.Label.text = online ? "REMATCH" : "PLAY AGAIN";
            Ui.SetInteractable(_again, true);
            _rematchNote.text = "";
            _menu.Rect.gameObject.SetActive(!career);

            _continue.Rect.gameObject.SetActive(career);
            _age = 0f;
            _coinTarget = coins;
            Club home = sim.ClubOf(0), away = sim.ClubOf(1);
            int us = sim.Score[team], them = sim.Score[1 - team];
            _result.text = us > them ? "YOU WIN!" : us == them ? "DRAW" : "YOU LOSE";
            _result.color = us > them ? Palette.Accent : us == them ? Palette.Text : Palette.Bad;
            _finalScore.text = home.Name + "  " + sim.Score[0] + " - " + sim.Score[1] + "  " + away.Name;

            var sb = new StringBuilder();
            foreach (GoalRecord g in sim.Stats.Goals)
            {
                if (sb.Length > 0) sb.Append("    ");
                sb.Append(g.Minute).Append("'  ").Append(sim.ClubOf(g.Team).Short).Append(" #").Append(g.Number);
            }
            _scorers.text = sb.Length > 0 ? sb.ToString() : "No goals";

            MatchStats s = sim.Stats;
            _homeHead.text = home.Short;
            _homeHead.color = Readable(home);
            _awayHead.text = away.Short;
            _awayHead.color = Readable(away);
            _statNames.text = "Possession\nShots\nOn target\nCorners\nFouls";
            _statHome.text = s.PossessionPercent(0) + "%\n" + s.Shots[0] + "\n" + s.OnTarget[0] + "\n" + s.Corners[0] + "\n" + s.Fouls[0];
            _statAway.text = s.PossessionPercent(1) + "%\n" + s.Shots[1] + "\n" + s.OnTarget[1] + "\n" + s.Corners[1] + "\n" + s.Fouls[1];
            _coins.text = "";
        }

        /// <summary>Shows BLOCK and REPORT for a rival (a PLAY ONLINE match), with their state; hides them otherwise.</summary>
        public void SetRival(bool shown, bool blocked, bool reported)
        {
            foreach (Ui.UiButton b in new[] { _pauseBlock, _fullBlock })
            {
                b.Rect.gameObject.SetActive(shown);
                b.Label.text = blocked ? "BLOCKED" : "BLOCK";
                Ui.SetInteractable(b, !blocked);
            }
            foreach (Ui.UiButton b in new[] { _pauseReport, _fullReport })
            {
                b.Rect.gameObject.SetActive(shown);
                b.Label.text = reported ? "REPORTED" : "REPORT";
                Ui.SetInteractable(b, !reported);
            }
        }

        /// <summary>An online match's full-time screen: where the rematch stands.</summary>
        public void SetRematch(string label, bool canTap, string note, Color noteColor)
        {
            _again.Label.text = label;
            Ui.SetInteractable(_again, canTap);
            _rematchNote.text = note;
            _rematchNote.color = noteColor;
        }

        public void Update(float udt)
        {
            _age += udt;
            if (_picker.gameObject.activeSelf)
            {
                for (int i = 0; i < _cards.Length; i++)
                {
                    if (_cards[i] == null) continue;
                    float t = Mathf.Clamp01((_age - i * 0.08f) / 0.35f);
                    float s = Ease.OutBack(t);
                    if (_cards[i].localScale.x > 0.95f && t >= 1f) continue;
                    _cards[i].localScale = new Vector3(s, s, 1f);
                }
            }
            if (_full.gameObject.activeSelf)
            {
                float t = Mathf.Clamp01((_age - 0.6f) / 1.2f);
                int shown = Mathf.RoundToInt(_coinTarget * Ease.OutCubic(t));
                _coins.text = t > 0f ? "+" + shown + " COINS" : "";
                float pop = Ease.OutBack(Mathf.Clamp01(_age / 0.4f));
                _result.rectTransform.localScale = new Vector3(pop, pop, 1f);
            }
        }
    }
}
