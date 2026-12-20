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
    /// Transfers: the market (BUY) and your squad (SELL, START), filtered by position, eight players a page.
    /// </summary>
    public sealed class TransferScreen
    {
        const int PerPage = 8;
        const float RowHeight = 66f;
        const float ListTop = -262f;
        static readonly string[] PosNames = { "GK", "DEF", "MID", "FWD" };
        static readonly Color[] PosColors = { Palette.Hex("#F2C230"), Palette.Hex("#6BE675"), Palette.Hex("#7FD0FF"), Palette.Hex("#FF6B6B") };

        sealed class Row
        {
            public UIImage Back;
            public UIText Pos, Name, Age, Overall, Club, Price;
            public Ui.UiButton Action, Start;
            public PlayerData Player;
        }

        readonly RectTransform _root;
        readonly UIText _coins, _team, _message, _page, _priceHead, _clubHead;
        readonly Ui.UiButton _marketTab, _squadTab, _prev, _next;
        readonly Ui.UiButton[] _filters = new Ui.UiButton[5];
        readonly Row[] _rows = new Row[PerPage];
        readonly Action<int> _buy, _sell, _start;

        bool _market = true;
        int _filter = -1;
        int _pageIndex;
        float _messageLeft;
        CareerData _career;
        int _coinsNow;

        public bool Visible => _root.gameObject.activeSelf;

        public TransferScreen(Ui ui, Action<int> onBuy, Action<int> onSell, Action<int> onStart, Action onDone)
        {
            _buy = onBuy;
            _sell = onSell;
            _start = onStart;
            _root = Ui.Panel("Transfers", ui.Root);
            Ui.Stretch(_root);
            UIImage shade = ui.Box("Dim", _root, Palette.WithAlpha(Palette.Shadow, 0.8f), rounded: false);
            Ui.Stretch(shade.rectTransform, -2000f);

            UIText title = ui.Label("Title", _root, "TRANSFERS", 70, Palette.Accent, TextAnchor.UpperLeft);
            Ui.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(600f, 84f), new Vector2(40f, -24f), new Vector2(0f, 1f));
            _team = ui.Label("Team", _root, "", 34, Palette.TextDim, TextAnchor.UpperLeft);
            Ui.Place(_team.rectTransform, new Vector2(0f, 1f), new Vector2(900f, 50f), new Vector2(42f, -108f), new Vector2(0f, 1f));

            UIImage coinBox = ui.Box("Coins", _root, Palette.Panel);
            Ui.Place(coinBox.rectTransform, new Vector2(1f, 1f), new Vector2(300f, 92f), new Vector2(-40f, -26f), new Vector2(1f, 1f));
            UIImage coin = ui.Circle("Coin", coinBox.rectTransform, Palette.Accent, 50f);
            Ui.Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(50f, 50f), new Vector2(46f, 0f), new Vector2(0.5f, 0.5f));
            _coins = ui.Label("Coin text", coinBox.rectTransform, "0", 42, Palette.Accent, TextAnchor.MiddleRight);
            Ui.Place(_coins.rectTransform, new Vector2(1f, 0.5f), new Vector2(220f, 60f), new Vector2(-22f, 0f), new Vector2(1f, 0.5f));

            _marketTab = ui.Button("Market tab", _root, "MARKET", new Vector2(260f, 84f), Palette.Accent, () => SetTab(true), 38);
            Ui.Place(_marketTab.Rect, new Vector2(0f, 1f), new Vector2(260f, 84f), new Vector2(40f, -164f), new Vector2(0f, 1f));
            _squadTab = ui.Button("Squad tab", _root, "MY SQUAD", new Vector2(260f, 84f), Palette.PanelLight, () => SetTab(false), 38, Palette.Text);
            Ui.Place(_squadTab.Rect, new Vector2(0f, 1f), new Vector2(260f, 84f), new Vector2(316f, -164f), new Vector2(0f, 1f));
            string[] filterNames = { "ALL", "GK", "DEF", "MID", "FWD" };
            for (int i = 0; i < 5; i++)
            {
                int f = i - 1;
                _filters[i] = ui.Button("Filter " + filterNames[i], _root, filterNames[i], new Vector2(116f, 72f), Palette.PanelLight, () => SetFilter(f), 30, Palette.Text);
                Ui.Place(_filters[i].Rect, new Vector2(1f, 1f), new Vector2(116f, 72f), new Vector2(-40f - (4 - i) * 126f, -170f), new Vector2(1f, 1f));
            }

            // Column heads.
            RectTransform heads = Ui.Panel("Heads", _root);
            Ui.Place(heads, new Vector2(0f, 1f), new Vector2(1800f, 40f), new Vector2(40f, ListTop + 44f), new Vector2(0f, 1f));
            Head(ui, heads, "POS", 0f, 100f);
            Head(ui, heads, "NAME", 110f, 380f, TextAnchor.MiddleLeft);
            Head(ui, heads, "AGE", 500f, 90f);
            Head(ui, heads, "OVR", 600f, 100f);
            _clubHead = Head(ui, heads, "CLUB", 710f, 340f, TextAnchor.MiddleLeft);
            _priceHead = Head(ui, heads, "PRICE", 1060f, 170f);

            for (int r = 0; r < PerPage; r++) _rows[r] = MakeRow(ui, r);

            _prev = ui.Button("Prev", _root, "<", new Vector2(100f, 90f), Palette.PanelLight, () => Page(-1), 44, Palette.Text);
            Ui.Place(_prev.Rect, new Vector2(0f, 0f), new Vector2(100f, 90f), new Vector2(40f, 40f), new Vector2(0f, 0f));
            _page = ui.Label("Page", _root, "", 34, Palette.TextDim);
            Ui.Place(_page.rectTransform, new Vector2(0f, 0f), new Vector2(140f, 90f), new Vector2(150f, 40f), new Vector2(0f, 0f));
            _next = ui.Button("Next", _root, ">", new Vector2(100f, 90f), Palette.PanelLight, () => Page(1), 44, Palette.Text);
            Ui.Place(_next.Rect, new Vector2(0f, 0f), new Vector2(100f, 90f), new Vector2(300f, 40f), new Vector2(0f, 0f));
            _message = ui.Label("Message", _root, "", 36, Palette.Text, TextAnchor.MiddleLeft);
            Ui.Place(_message.rectTransform, new Vector2(0f, 0f), new Vector2(1000f, 90f), new Vector2(440f, 40f), new Vector2(0f, 0f));
            Ui.UiButton done = ui.Button("Done", _root, "DONE", new Vector2(300f, 110f), Palette.Accent, onDone, 46);
            Ui.Place(done.Rect, new Vector2(1f, 0f), new Vector2(300f, 110f), new Vector2(-40f, 32f), new Vector2(1f, 0f));

            _root.gameObject.SetActive(false);
        }

        static UIText Head(Ui ui, RectTransform parent, string text, float x, float w, TextAnchor align = TextAnchor.MiddleCenter)
        {
            UIText t = ui.Label(text, parent, text, 26, Palette.TextDim, align, shadow: false);
            Ui.Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(w, 40f), new Vector2(x, 0f), new Vector2(0f, 0.5f));
            return t;
        }

        Row MakeRow(Ui ui, int r)
        {
            var row = new Row();
            float y = ListTop - r * RowHeight;
            row.Back = ui.Box("Row " + r, _root, Palette.Panel);
            RectTransform rt = row.Back.rectTransform;
            Ui.Place(rt, new Vector2(0f, 1f), new Vector2(1600f, RowHeight - 8f), new Vector2(40f, y), new Vector2(0f, 1f));
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMax = new Vector2(-40f, rt.offsetMax.y);

            row.Pos = Cell(ui, rt, 0f, 100f, 30, TextAnchor.MiddleCenter);
            row.Name = Cell(ui, rt, 110f, 380f, 34, TextAnchor.MiddleLeft);
            row.Age = Cell(ui, rt, 500f, 90f, 32, TextAnchor.MiddleCenter);
            row.Overall = Cell(ui, rt, 600f, 100f, 38, TextAnchor.MiddleCenter);
            row.Club = Cell(ui, rt, 710f, 340f, 30, TextAnchor.MiddleLeft);
            row.Price = Cell(ui, rt, 1060f, 170f, 32, TextAnchor.MiddleCenter);

            int index = r;
            row.Action = ui.Button("Action", rt, "BUY", new Vector2(170f, RowHeight - 16f), Palette.Accent, () => OnAction(index), 30);
            Ui.Place(row.Action.Rect, new Vector2(1f, 0.5f), new Vector2(170f, RowHeight - 16f), new Vector2(-10f, 0f), new Vector2(1f, 0.5f));
            row.Start = ui.Button("Start", rt, "START", new Vector2(150f, RowHeight - 16f), Palette.Good, () => OnStart(index), 28);
            Ui.Place(row.Start.Rect, new Vector2(1f, 0.5f), new Vector2(150f, RowHeight - 16f), new Vector2(-190f, 0f), new Vector2(1f, 0.5f));
            return row;
        }

        static UIText Cell(Ui ui, RectTransform parent, float x, float w, int size, TextAnchor align)
        {
            UIText t = ui.Label("Cell", parent, "", size, Palette.Text, align, shadow: false);
            Ui.Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(w, RowHeight), new Vector2(x, 0f), new Vector2(0f, 0.5f));
            return t;
        }

        // ------------------------------------------------------------------ showing

        public void Show(CareerData c, int coins, bool marketIsNew)
        {
            _root.gameObject.SetActive(true);
            _market = true;
            _filter = -1;
            _pageIndex = 0;
            Refresh(c, coins);
            if (marketIsNew) Message("New players on the market", Palette.Accent);
            else Message("", Palette.Text);
        }

        public void Hide() => _root.gameObject.SetActive(false);

        public void Refresh(CareerData c, int coins)
        {
            _career = c;
            _coinsNow = coins;
            _coins.text = Ui.Num(coins);
            _team.text = "Team rating " + Transfers.TeamOverall(c) + "   ·   Squad " + c.squad.Count + " / " + Transfers.MaxSquad;
            _marketTab.Image.color = _market ? Palette.Accent : Palette.PanelLight;
            _marketTab.Label.color = _market ? Palette.TextDark : Palette.Text;
            _squadTab.Image.color = !_market ? Palette.Accent : Palette.PanelLight;
            _squadTab.Label.color = !_market ? Palette.TextDark : Palette.Text;
            for (int i = 0; i < 5; i++)
            {
                bool on = _filter == i - 1;
                _filters[i].Image.color = on ? Palette.Text : Palette.PanelLight;
                _filters[i].Label.color = on ? Palette.TextDark : Palette.Text;
            }
            _clubHead.text = _market ? "CLUB" : "ROLE";
            _priceHead.text = _market ? "PRICE" : "SELL FOR";

            List<PlayerData> list = Listed();
            int pages = Mathf.Max(1, (list.Count + PerPage - 1) / PerPage);
            _pageIndex = Mathf.Clamp(_pageIndex, 0, pages - 1);
            _page.text = (_pageIndex + 1) + " / " + pages;
            Ui.SetInteractable(_prev, _pageIndex > 0);
            Ui.SetInteractable(_next, _pageIndex < pages - 1);

            for (int r = 0; r < PerPage; r++)
            {
                Row row = _rows[r];
                int i = _pageIndex * PerPage + r;
                PlayerData p = i < list.Count ? list[i] : null;
                row.Player = p;
                row.Back.gameObject.SetActive(p != null);
                if (p == null) continue;

                bool starter = !_market && Transfers.IsStarter(c, p.id);
                row.Back.color = starter ? Palette.WithAlpha(Palette.Home, 0.45f) : Palette.Panel;
                row.Pos.text = PosNames[Mathf.Clamp(p.position, 0, 3)];
                row.Pos.color = PosColors[Mathf.Clamp(p.position, 0, 3)];
                row.Name.text = p.name;
                row.Age.text = p.age.ToString();
                row.Overall.text = p.overall.ToString();
                row.Overall.color = p.overall >= 85 ? Palette.Accent : p.overall >= 75 ? Palette.Good : Palette.Text;
                if (_market)
                {
                    Club from = Clubs.ById(p.club);
                    row.Club.text = from != null ? from.Name : "Free agent";
                    int price = Transfers.Value(p);
                    row.Price.text = Ui.Num(price);
                    row.Price.color = price <= coins ? Palette.Accent : Palette.Bad;
                    row.Action.Label.text = "BUY";
                    Ui.SetInteractable(row.Action, price <= coins && c.squad.Count < Transfers.MaxSquad);
                    row.Start.Rect.gameObject.SetActive(false);
                }
                else
                {
                    row.Club.text = starter ? "Starting" : "Bench";
                    row.Price.text = Ui.Num(Transfers.SellPrice(p));
                    row.Price.color = Palette.TextDim;
                    row.Action.Label.text = "SELL";
                    Ui.SetInteractable(row.Action, Transfers.CanSell(c, p.id) == TransferResult.Ok);
                    row.Start.Rect.gameObject.SetActive(!starter);
                }
            }
        }

        List<PlayerData> Listed()
        {
            var source = _market ? _career.market : _career.squad;
            var list = new List<PlayerData>();
            foreach (PlayerData p in source)
                if (_filter < 0 || p.position == _filter) list.Add(p);
            if (_market) list.Sort((a, b) => b.overall.CompareTo(a.overall));
            else
            {
                list.Sort((a, b) =>
                {
                    bool sa = Transfers.IsStarter(_career, a.id), sb = Transfers.IsStarter(_career, b.id);
                    if (sa != sb) return sa ? -1 : 1;
                    if (a.position != b.position) return a.position.CompareTo(b.position);
                    return b.overall.CompareTo(a.overall);
                });
            }
            return list;
        }

        void SetTab(bool market)
        {
            _market = market;
            _pageIndex = 0;
            Refresh(_career, _coinsNow);
        }

        void SetFilter(int f)
        {
            _filter = f;
            _pageIndex = 0;
            Refresh(_career, _coinsNow);
        }

        void Page(int delta)
        {
            _pageIndex += delta;
            Refresh(_career, _coinsNow);
        }

        void OnAction(int row)
        {
            PlayerData p = _rows[row].Player;
            if (p == null) return;
            if (_market) _buy(p.id);
            else _sell(p.id);
        }

        void OnStart(int row)
        {
            PlayerData p = _rows[row].Player;
            if (p != null) _start(p.id);
        }

        public void Message(string text, Color color)
        {
            _message.text = text;
            _message.color = color;
            _messageLeft = string.IsNullOrEmpty(text) ? 0f : 3f;
        }

        public void Update(float udt)
        {
            if (!Visible || _messageLeft <= 0f) return;
            _messageLeft -= udt;
            if (_messageLeft <= 0f) _message.text = "";
        }
    }
}
