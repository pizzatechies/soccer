using System;
using System.Collections.Generic;
using TopCorner.Core.Career;
using TopCorner.Core.Match;
using UnityEngine;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>
    /// An eight-row league table: position, club, played, won, drawn, lost, goals for and against,
    /// goal difference and points. Your row is highlighted; promotion and relegation places are tinted;
    /// an optional column shows how each club moved this round.
    /// </summary>
    public sealed class LeagueTableView
    {
        static readonly string[] Heads = { "", "CLUB", "P", "W", "D", "L", "GF", "GA", "GD", "PTS", "" };
        static readonly float[] Widths = { 56f, 380f, 66f, 66f, 66f, 66f, 72f, 72f, 80f, 90f, 50f };
        const float RowHeight = 62f;

        public readonly RectTransform Root;
        readonly UIImage[] _rowBacks = new UIImage[Clubs.DivisionSize];
        readonly UIImage[] _chips = new UIImage[Clubs.DivisionSize];
        readonly UIText[,] _cells = new UIText[Clubs.DivisionSize, 11];

        public static float Width
        {
            get
            {
                float w = 0f;
                foreach (float x in Widths) w += x;
                return w + 30f;
            }
        }

        public static float Height => RowHeight * (Clubs.DivisionSize + 1) + 20f;

        public LeagueTableView(Ui ui, RectTransform parent, string name)
        {
            UIImage panel = ui.Box(name, parent, Palette.Panel);
            Root = panel.rectTransform;
            Root.sizeDelta = new Vector2(Width, Height);

            float x = 15f;
            for (int c = 0; c < Heads.Length; c++)
            {
                UIText h = ui.Label("Head " + c, Root, Heads[c], 28, Palette.TextDim, c == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, shadow: false);
                Ui.Place(h.rectTransform, new Vector2(0f, 1f), new Vector2(Widths[c], RowHeight), new Vector2(x + (c == 1 ? 40f : 0f), -10f), new Vector2(0f, 1f));
                x += Widths[c];
            }
            for (int r = 0; r < Clubs.DivisionSize; r++)
            {
                float y = -10f - RowHeight * (r + 1);
                UIImage back = ui.Box("Row " + r, Root, Palette.Clear);
                Ui.Place(back.rectTransform, new Vector2(0f, 1f), new Vector2(Width - 20f, RowHeight - 6f), new Vector2(10f, y - 3f), new Vector2(0f, 1f));
                _rowBacks[r] = back;
                x = 15f;
                for (int c = 0; c < Heads.Length; c++)
                {
                    bool bold = c == 1 || c == 9;
                    UIText t = ui.Label("Cell", Root, "", bold ? 34 : 32, Palette.Text, c == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, shadow: false);
                    Ui.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(c == 1 ? Widths[c] - 40f : Widths[c], RowHeight), new Vector2(x + (c == 1 ? 40f : 0f), y), new Vector2(0f, 1f));
                    _cells[r, c] = t;
                    if (c == 1)
                    {
                        UIImage chip = ui.Box("Kit", Root, Palette.White, rounded: false);
                        Ui.Place(chip.rectTransform, new Vector2(0f, 1f), new Vector2(18f, 36f), new Vector2(x + 6f, y - 13f), new Vector2(0f, 1f));
                        _chips[r] = chip;
                    }
                    x += Widths[c];
                }
            }
        }

        /// <summary>Fills the table. division picks the tints (0 = relegation zone at the bottom, 1 = promotion at the top).</summary>
        public void Show(List<Standing> table, int division, Dictionary<string, int> before = null)
        {
            for (int r = 0; r < Clubs.DivisionSize; r++)
            {
                bool has = table != null && r < table.Count;
                Standing s = has ? table[r] : null;
                Club club = has ? Clubs.ById(s.Id) : null;
                bool you = has && s.Id == CareerRules.UserId;
                int pos = r + 1;

                Color tint = Palette.Clear;
                if (division == 1 && pos <= CareerRules.PromotionPlaces) tint = Palette.WithAlpha(Palette.Good, 0.16f);
                if (division == 0 && pos > Clubs.DivisionSize - CareerRules.PromotionPlaces) tint = Palette.WithAlpha(Palette.Bad, 0.16f);
                if (division == 0 && pos == 1) tint = Palette.WithAlpha(Palette.Accent, 0.18f);
                if (you) tint = Palette.WithAlpha(Palette.Home, 0.55f);
                _rowBacks[r].color = tint;
                _chips[r].color = club != null ? Palette.Hex(club.Kit) : Palette.Clear;

                string[] v =
                {
                    has ? pos.ToString() : "", club != null ? club.Name : "",
                    has ? s.Played.ToString() : "", has ? s.Won.ToString() : "", has ? s.Drawn.ToString() : "", has ? s.Lost.ToString() : "",
                    has ? s.GoalsFor.ToString() : "", has ? s.GoalsAgainst.ToString() : "",
                    has ? (s.GoalDifference > 0 ? "+" : "") + s.GoalDifference : "", has ? s.Points.ToString() : "", "",
                };
                for (int c = 0; c < v.Length; c++)
                {
                    _cells[r, c].text = v[c];
                    _cells[r, c].color = you ? Palette.Accent : c == 0 || c == 1 || c == 9 ? Palette.Text : Palette.TextDim;
                }

                UIText arrow = _cells[r, 10];
                if (has && before != null && before.TryGetValue(s.Id, out int was) && was != pos)
                {
                    arrow.text = was > pos ? "▲" : "▼";
                    arrow.color = was > pos ? Palette.Good : Palette.Bad;
                }
                else
                {
                    arrow.text = has && before != null ? "-" : "";
                    arrow.color = Palette.TextDim;
                }
            }
        }
    }

    /// <summary>Career's screens: the hub, the wait for results, the round's results and the season's end.</summary>
    public sealed class CareerScreens
    {
        readonly RectTransform _hub, _wait, _round, _season;
        readonly LeagueTableView _hubTable, _roundTable, _seasonTable;
        readonly UIText _hubTitle, _hubSub, _nextName, _nextInfo, _lastHead, _lastList, _record, _waitText;
        readonly UIImage _nextChip;
        readonly UIText _roundTitle, _roundList, _seasonTitle, _seasonHead, _seasonSub, _seasonCoins;
        readonly Ui.UiButton _play, _simulate, _transfers;
        float _age;

        public CareerScreens(Ui ui, Action onPlay, Action onSimulate, Action onTransfers, Action onBack, Action onRoundContinue, Action onSeasonContinue)
        {
            // ---- hub
            _hub = MakeScreen(ui, "Career hub", 0.55f);
            _hubTitle = ui.Label("Title", _hub, "", 70, Palette.Accent, TextAnchor.UpperLeft);
            Ui.Place(_hubTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1200f, 84f), new Vector2(40f, -26f), new Vector2(0f, 1f));
            _hubSub = ui.Label("Sub", _hub, "", 36, Palette.TextDim, TextAnchor.UpperLeft);
            Ui.Place(_hubSub.rectTransform, new Vector2(0f, 1f), new Vector2(1200f, 50f), new Vector2(42f, -112f), new Vector2(0f, 1f));
            _hubTable = new LeagueTableView(ui, _hub, "Table");
            Ui.Place(_hubTable.Root, new Vector2(0f, 1f), new Vector2(LeagueTableView.Width, LeagueTableView.Height), new Vector2(40f, -176f), new Vector2(0f, 1f));

            UIImage next = ui.Box("Next", _hub, Palette.PanelLight);
            Ui.Place(next.rectTransform, new Vector2(1f, 1f), new Vector2(600f, 250f), new Vector2(-40f, -176f), new Vector2(1f, 1f));
            UIText nextHead = ui.Label("Head", next.rectTransform, "NEXT MATCH", 30, Palette.TextDim, TextAnchor.UpperLeft, shadow: false);
            Ui.Place(nextHead.rectTransform, new Vector2(0f, 1f), new Vector2(560f, 40f), new Vector2(26f, -18f), new Vector2(0f, 1f));
            _nextChip = ui.Box("Kit", next.rectTransform, Palette.White);
            Ui.Place(_nextChip.rectTransform, new Vector2(0f, 1f), new Vector2(30f, 78f), new Vector2(26f, -68f), new Vector2(0f, 1f));
            _nextName = ui.Label("Name", next.rectTransform, "", 48, Palette.Text, TextAnchor.UpperLeft);
            Ui.Place(_nextName.rectTransform, new Vector2(0f, 1f), new Vector2(500f, 60f), new Vector2(72f, -64f), new Vector2(0f, 1f));
            _nextInfo = ui.Label("Info", next.rectTransform, "", 32, Palette.TextDim, TextAnchor.UpperLeft, shadow: false);
            Ui.Place(_nextInfo.rectTransform, new Vector2(0f, 1f), new Vector2(520f, 90f), new Vector2(72f, -128f), new Vector2(0f, 1f));

            _lastHead = ui.Label("Last head", _hub, "LAST ROUND", 30, Palette.TextDim, TextAnchor.UpperLeft, shadow: false);
            Ui.Place(_lastHead.rectTransform, new Vector2(1f, 1f), new Vector2(600f, 40f), new Vector2(-40f, -446f), new Vector2(1f, 1f));
            _lastList = ui.Label("Last", _hub, "", 30, Palette.Text, TextAnchor.UpperLeft, shadow: false);
            _lastList.lineSpacing = 1.2f;
            Ui.Place(_lastList.rectTransform, new Vector2(1f, 1f), new Vector2(600f, 200f), new Vector2(-40f, -490f), new Vector2(1f, 1f));

            _play = ui.Button("Play", _hub, "PLAY MATCH", new Vector2(360f, 120f), Palette.Accent, onPlay, 46);
            Ui.Place(_play.Rect, new Vector2(1f, 0f), new Vector2(360f, 120f), new Vector2(-40f, 36f), new Vector2(1f, 0f));
            _simulate = ui.Button("Simulate", _hub, "SIMULATE", new Vector2(260f, 120f), Palette.PanelLight, onSimulate, 40, Palette.Text);
            Ui.Place(_simulate.Rect, new Vector2(1f, 0f), new Vector2(260f, 120f), new Vector2(-420f, 36f), new Vector2(1f, 0f));
            _transfers = ui.Button("Transfers", _hub, "TRANSFERS", new Vector2(300f, 120f), Palette.PanelLight, onTransfers, 40, Palette.Text);
            Ui.Place(_transfers.Rect, new Vector2(1f, 0f), new Vector2(300f, 120f), new Vector2(-700f, 36f), new Vector2(1f, 0f));
            Ui.UiButton back = ui.Button("Back", _hub, "BACK", new Vector2(220f, 100f), Palette.PanelLight, onBack, 40, Palette.Text);
            Ui.Place(back.Rect, new Vector2(0f, 0f), new Vector2(220f, 100f), new Vector2(40f, 36f), new Vector2(0f, 0f));
            _record = ui.Label("Record", _hub, "", 30, Palette.TextDim, TextAnchor.MiddleLeft, shadow: false);
            Ui.Place(_record.rectTransform, new Vector2(0f, 0f), new Vector2(560f, 100f), new Vector2(290f, 36f), new Vector2(0f, 0f));

            // ---- waiting for the other games
            _wait = MakeScreen(ui, "Career wait", 0.7f);
            _waitText = ui.Label("Text", _wait, "RESULTS COMING IN", 64, Palette.Text);
            Ui.Place(_waitText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(1400f, 100f), Vector2.zero, new Vector2(0.5f, 0.5f));

            // ---- round results
            _round = MakeScreen(ui, "Career round", 0.7f);
            _roundTitle = ui.Label("Title", _round, "", 64, Palette.Accent, TextAnchor.UpperLeft);
            Ui.Place(_roundTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1200f, 80f), new Vector2(40f, -30f), new Vector2(0f, 1f));
            _roundTable = new LeagueTableView(ui, _round, "Table");
            Ui.Place(_roundTable.Root, new Vector2(0f, 1f), new Vector2(LeagueTableView.Width, LeagueTableView.Height), new Vector2(40f, -140f), new Vector2(0f, 1f));
            UIText resultsHead = ui.Label("Results head", _round, "RESULTS", 30, Palette.TextDim, TextAnchor.UpperLeft, shadow: false);
            Ui.Place(resultsHead.rectTransform, new Vector2(1f, 1f), new Vector2(600f, 40f), new Vector2(-40f, -150f), new Vector2(1f, 1f));
            _roundList = ui.Label("Results", _round, "", 36, Palette.Text, TextAnchor.UpperLeft, shadow: false);
            _roundList.lineSpacing = 1.3f;
            Ui.Place(_roundList.rectTransform, new Vector2(1f, 1f), new Vector2(600f, 300f), new Vector2(-40f, -196f), new Vector2(1f, 1f));
            Ui.UiButton roundGo = ui.Button("Continue", _round, "CONTINUE", new Vector2(400f, 120f), Palette.Accent, onRoundContinue, 46);
            Ui.Place(roundGo.Rect, new Vector2(1f, 0f), new Vector2(400f, 120f), new Vector2(-40f, 36f), new Vector2(1f, 0f));

            // ---- season end
            _season = MakeScreen(ui, "Career season", 0.75f);
            _seasonTitle = ui.Label("Title", _season, "", 40, Palette.TextDim, TextAnchor.UpperLeft);
            Ui.Place(_seasonTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1200f, 50f), new Vector2(40f, -30f), new Vector2(0f, 1f));
            _seasonTable = new LeagueTableView(ui, _season, "Table");
            Ui.Place(_seasonTable.Root, new Vector2(0f, 1f), new Vector2(LeagueTableView.Width, LeagueTableView.Height), new Vector2(40f, -100f), new Vector2(0f, 1f));
            _seasonHead = ui.Label("Head", _season, "", 84, Palette.Accent);
            Ui.Place(_seasonHead.rectTransform, new Vector2(1f, 1f), new Vector2(640f, 110f), new Vector2(-40f, -130f), new Vector2(1f, 1f));
            _seasonSub = ui.Label("Sub", _season, "", 34, Palette.Text);
            _seasonSub.lineSpacing = 1.2f;
            Ui.Place(_seasonSub.rectTransform, new Vector2(1f, 1f), new Vector2(640f, 160f), new Vector2(-40f, -250f), new Vector2(1f, 1f));
            _seasonCoins = ui.Label("Coins", _season, "", 56, Palette.Accent);
            Ui.Place(_seasonCoins.rectTransform, new Vector2(1f, 1f), new Vector2(640f, 80f), new Vector2(-40f, -430f), new Vector2(1f, 1f));
            Ui.UiButton seasonGo = ui.Button("Continue", _season, "NEXT SEASON", new Vector2(440f, 120f), Palette.Accent, onSeasonContinue, 46);
            Ui.Place(seasonGo.Rect, new Vector2(1f, 0f), new Vector2(440f, 120f), new Vector2(-40f, 36f), new Vector2(1f, 0f));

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

        public void HideAll()
        {
            _hub.gameObject.SetActive(false);
            _wait.gameObject.SetActive(false);
            _round.gameObject.SetActive(false);
            _season.gameObject.SetActive(false);
        }

        void Only(RectTransform screen)
        {
            HideAll();
            screen.gameObject.SetActive(true);
            _age = 0f;
        }

        static string Ordinal(int n)
        {
            int t = n % 100;
            string suffix = t >= 11 && t <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            return n + suffix;
        }

        static string Score(FixtureData f)
        {
            Club h = Clubs.ById(f.home), a = Clubs.ById(f.away);
            return (h?.Name ?? f.home) + "  " + f.homeGoals + " - " + f.awayGoals + "  " + (a?.Name ?? f.away);
        }

        static string Results(IEnumerable<FixtureData> fixtures, bool markYou)
        {
            var lines = new List<string>();
            foreach (FixtureData f in fixtures)
            {
                if (!f.played) continue;
                string line = Score(f);
                if (markYou && f.Involves(CareerRules.UserId)) line = "<color=#FFD23F>" + line + "</color>";
                lines.Add(line);
            }
            return string.Join("\n", lines);
        }

        public void ShowHub(CareerData c)
        {
            Only(_hub);
            DivisionData div = CareerRules.UserDivision(c);
            int pos = CareerRules.PositionOf(div, CareerRules.UserId);
            _hubTitle.text = CareerRules.DivisionName(c.userDivision);
            _hubSub.text = "Team rating " + Transfers.TeamOverall(c) + "   ·   Season " + c.season + "   ·   Round " + Mathf.Min(c.round + 1, CareerRules.Rounds) + " of " + CareerRules.Rounds +
                           "   ·   " + (c.round == 0 ? "New season" : Ordinal(pos) + " place");
            _hubTable.Show(CareerRules.Table(div), c.userDivision);

            FixtureData f = CareerRules.UserFixture(c);
            Club opp = f != null ? Clubs.ById(f.OpponentOf(CareerRules.UserId)) : null;
            if (opp != null)
            {
                bool home = f.home == CareerRules.UserId;
                int oppPos = CareerRules.PositionOf(div, opp.Short);
                _nextName.text = opp.Name;
                _nextChip.color = Palette.Hex(opp.Kit);
                _nextInfo.text = (home ? "Home" : "Away") + "   ·   " + Strength(opp.Rating) + "\n" + (c.round == 0 ? "Opening day" : "They are " + Ordinal(oppPos));
            }
            else
            {
                _nextName.text = "Season over";
                _nextChip.color = Palette.Clear;
                _nextInfo.text = "";
            }
            Ui.SetInteractable(_play, opp != null);
            Ui.SetInteractable(_simulate, opp != null);

            bool hasLast = c.round > 0;
            _lastHead.text = hasLast ? "LAST ROUND" : "";
            _lastList.text = hasLast ? Results(CareerRules.RoundFixtures(div, c.round - 1), true) : "";

            string record = "Titles " + c.titles + "   ·   Promotions " + c.promotions;
            if (c.history.Count > 0)
            {
                SeasonRecord last = c.history[c.history.Count - 1];
                record += "   ·   Last season: " + Ordinal(last.position) + " in " + (last.division == 0 ? "Division One" : "Division Two");
            }
            _record.text = record;
        }

        static string Strength(float rating)
        {
            return rating >= 0.9f ? "Very strong" : rating >= 0.82f ? "Strong" : rating >= 0.68f ? "Average" : "Weak";
        }

        public void ShowWaiting(string text)
        {
            if (!_wait.gameObject.activeSelf) Only(_wait);
            _waitText.text = text;
        }

        public void ShowRound(List<Standing> table, int division, RoundReport r)
        {
            Only(_round);
            _roundTitle.text = "ROUND " + (r.Round + 1) + " RESULTS";
            _roundTable.Show(table, division, r.PositionsBefore);
            _roundList.text = Results(r.Results, true);
        }

        public void ShowSeason(SeasonSummary s, CareerData c)
        {
            Only(_season);
            _seasonTitle.text = "SEASON " + s.Season + "  ·  " + CareerRules.DivisionName(s.Division) + "  ·  FINAL TABLE";
            _seasonTable.Show(s.FinalTable, s.Division);
            if (s.Champions && s.Division == 0) { _seasonHead.text = "CHAMPIONS!"; _seasonHead.color = Palette.Accent; }
            else if (s.Promoted) { _seasonHead.text = s.Champions ? "TITLE AND UP!" : "PROMOTED!"; _seasonHead.color = Palette.Good; }
            else if (s.Relegated) { _seasonHead.text = "RELEGATED"; _seasonHead.color = Palette.Bad; }
            else { _seasonHead.text = "FINISHED " + Ordinal(s.Position).ToUpperInvariant(); _seasonHead.color = Palette.Text; }

            string next = "Next season: " + (c.userDivision == 0 ? "Division One" : "Division Two");
            var names = new List<string>();
            foreach (string id in s.Division == 1 ? s.Up : s.Down)
                if (id != CareerRules.UserId) names.Add(Clubs.ById(id)?.Name ?? id);
            string moved = names.Count > 0 ? (s.Division == 1 ? "Also going up: " : "Also going down: ") + string.Join(", ", names) : "";
            _seasonSub.text = next + (moved.Length > 0 ? "\n" + moved : "") + "\nTitles " + c.titles + "  ·  Promotions " + c.promotions;
            _seasonCoins.text = "+" + s.Coins + " COINS";
        }

        public void Update(float udt)
        {
            _age += udt;
            if (_wait.gameObject.activeSelf)
            {
                float a = 0.6f + 0.4f * Mathf.Sin(_age * 5f);
                _waitText.color = Palette.WithAlpha(Palette.Text, a);
            }
            if (_season.gameObject.activeSelf)
            {
                float pop = Ease.OutBack(Mathf.Clamp01(_age / 0.45f));
                _seasonHead.rectTransform.localScale = new Vector3(pop, pop, 1f);
            }
        }
    }
}
