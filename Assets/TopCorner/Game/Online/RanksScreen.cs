using System;
using System.Collections.Generic;
using UnityEngine;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>
    /// The best free-kick runs worldwide, your own rank, and a button that links a Unity account so
    /// your progress follows you to another phone. Says plainly when the game is offline.
    /// </summary>
    public sealed class RanksScreen
    {
        const int Rows = 10;

        readonly GameDirector _d;
        readonly OnlineSync _sync;
        readonly RectTransform _root;
        readonly UIText _status, _mine, _empty;
        readonly UIImage[] _rowBack = new UIImage[Rows];
        readonly UIText[] _rowRank = new UIText[Rows], _rowName = new UIText[Rows], _rowScore = new UIText[Rows];
        readonly Ui.UiButton _link, _refresh;
        readonly RectTransform _list;
        int _request;
        bool _loading;

        public bool Visible => _root.gameObject.activeSelf;

        public RanksScreen(Ui ui, GameDirector d, OnlineSync sync)
        {
            _d = d;
            _sync = sync;
            _root = Ui.Panel("Ranks", ui.Root);
            Ui.Stretch(_root);
            UIImage shade = ui.Box("Dim", _root, Palette.WithAlpha(Palette.Shadow, 0.85f), rounded: false);
            Ui.Stretch(shade.rectTransform, -2000f);

            UIText title = ui.Label("Title", _root, "LEADERBOARD", 76, Palette.Accent, TextAnchor.UpperLeft);
            Ui.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(700f, 100f), new Vector2(44f, -40f), new Vector2(0f, 1f));
            Ui.UiButton done = ui.Button("Done", _root, "DONE", new Vector2(240f, 100f), Palette.Accent, d.CloseRanks, 44);
            Ui.Place(done.Rect, new Vector2(1f, 1f), new Vector2(240f, 100f), new Vector2(-40f, -40f), new Vector2(1f, 1f));
            UIText sub = ui.Label("Sub", _root, "BEST FREE-KICK RUN", 32, Palette.TextDim, TextAnchor.UpperLeft, shadow: false);
            Ui.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(700f, 40f), new Vector2(46f, -140f), new Vector2(0f, 1f));

            var list = _list = Ui.Panel("List", _root);
            Ui.Place(list, new Vector2(0.5f, 1f), new Vector2(992f, Rows * 84f), new Vector2(0f, -200f), new Vector2(0.5f, 1f));
            for (int i = 0; i < Rows; i++)
            {
                _rowBack[i] = ui.Box("Row " + i, list, Palette.Panel);
                Ui.Place(_rowBack[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(992f, 74f), new Vector2(0f, -i * 84f), new Vector2(0.5f, 1f));
                RectTransform r = _rowBack[i].rectTransform;
                _rowRank[i] = ui.Label("Rank", r, "", 36, Palette.TextDim, TextAnchor.MiddleLeft, shadow: false);
                Ui.Place(_rowRank[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(120f, 74f), new Vector2(24f, 0f), new Vector2(0f, 0.5f));
                _rowName[i] = ui.Label("Name", r, "", 36, Palette.Text, TextAnchor.MiddleLeft, shadow: false);
                Ui.Place(_rowName[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(620f, 74f), new Vector2(140f, 0f), new Vector2(0f, 0.5f));
                _rowScore[i] = ui.Label("Score", r, "", 40, Palette.Accent, TextAnchor.MiddleRight, shadow: false);
                Ui.Place(_rowScore[i].rectTransform, new Vector2(1f, 0.5f), new Vector2(200f, 74f), new Vector2(-24f, 0f), new Vector2(1f, 0.5f));
            }
            _empty = ui.Label("Empty", list, "", 36, Palette.TextDim);
            _empty.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(_empty.rectTransform, new Vector2(0.5f, 1f), new Vector2(900f, 300f), new Vector2(0f, -60f), new Vector2(0.5f, 1f));

            _mine = ui.Label("Mine", _root, "", 36, Palette.Text, TextAnchor.UpperLeft, shadow: false);
            Ui.Place(_mine.rectTransform, new Vector2(0f, 1f), new Vector2(992f, 50f), new Vector2(46f, -220f - Rows * 84f), new Vector2(0f, 1f));

            _status = ui.Label("Status", _root, "", 30, Palette.TextDim, TextAnchor.UpperLeft, shadow: false);
            _status.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(_status.rectTransform, new Vector2(0f, 0f), new Vector2(992f, 90f), new Vector2(46f, 160f), new Vector2(0f, 0f));
            _link = ui.Button("Link", _root, "KEEP MY PROGRESS", new Vector2(520f, 100f), Palette.Good, Link, 36);
            Ui.Place(_link.Rect, new Vector2(0f, 0f), new Vector2(520f, 100f), new Vector2(44f, 44f), new Vector2(0f, 0f));
            _refresh = ui.Button("Refresh", _root, "REFRESH", new Vector2(280f, 100f), Palette.PanelLight, Load, 36, Palette.Text);
            Ui.Place(_refresh.Rect, new Vector2(1f, 0f), new Vector2(280f, 100f), new Vector2(-44f, 44f), new Vector2(1f, 0f));

            _root.gameObject.SetActive(false);
            _sync.Changed += () => { if (Visible) DrawStatus(); };
        }

        /// <summary>Landscape (desktop, tablets on their side) shrinks the list so everything fits.</summary>
        public void Layout(bool landscape)
        {
            float k = landscape ? 0.65f : 1f;
            _list.localScale = new Vector3(k, k, 1f);
            Ui.Place(_mine.rectTransform, new Vector2(0f, 1f), new Vector2(992f, 50f), new Vector2(46f, -220f - Rows * 84f * k), new Vector2(0f, 1f));
        }

        public void SetVisible(bool on)
        {
            _root.gameObject.SetActive(on);
            if (on) Load();
        }

        void DrawStatus()
        {
            IOnlineBackend b = _sync.Backend;
            _status.text = !b.Available ? "Online features are off in this build. Your progress is saved on this device."
                : !b.SignedIn ? "Offline. Your progress is saved on this device and goes up next time you're online."
                : (b.Linked ? "Your progress is saved to your Unity account. " : "Your progress is backed up for this device. Link an account to play on another phone too. ") + "You are " + b.PlayerName + ".";
            _link.Rect.gameObject.SetActive(b.Available && !b.Linked);
            Ui.SetInteractable(_refresh, b.Available && !_loading);
        }

        void Clear(string message)
        {
            for (int i = 0; i < Rows; i++) _rowBack[i].gameObject.SetActive(false);
            _empty.text = message;
            _mine.text = _d.Save.best > 0 ? "Your best on this device: " + Ui.Num(_d.Save.best) : "";
        }

        async void Load()
        {
            DrawStatus();
            IOnlineBackend b = _sync.Backend;
            if (!b.Available) { Clear("The leaderboard needs online services."); return; }
            if (!b.SignedIn) await _sync.Connect();
            if (!b.SignedIn) { Clear("You're offline. The leaderboard shows when you're back online."); DrawStatus(); return; }

            int request = ++_request;
            _loading = true;
            Clear("Loading...");
            DrawStatus();
            try
            {
                List<RankRow> top = await b.TopAsync(Rows);
                RankRow? mine = await b.MineAsync();
                if (request != _request || !Visible) return;
                for (int i = 0; i < Rows; i++)
                {
                    bool has = i < top.Count;
                    _rowBack[i].gameObject.SetActive(has);
                    if (!has) continue;
                    RankRow r = top[i];
                    _rowBack[i].color = r.Me ? Palette.WithAlpha(Palette.Home, 0.55f) : Palette.Panel;
                    _rowRank[i].text = "#" + r.Rank;
                    _rowName[i].text = r.Name;
                    _rowScore[i].text = Ui.Num(r.Score);
                }
                _empty.text = top.Count == 0 ? "No scores yet. Be the first." : "";
                _mine.text = mine.HasValue ? "You: #" + mine.Value.Rank + "  ·  " + Ui.Num(mine.Value.Score) : "Score a run to get on the board.";
            }
            catch (Exception e)
            {
                Debug.Log("Top Corner: leaderboard failed. " + e.Message);
                if (request == _request) Clear("The leaderboard couldn't load. Try again later.");
            }
            finally
            {
                if (request == _request) _loading = false;
                DrawStatus();
            }
        }

        async void Link()
        {
            await _sync.LinkAccount();
            if (Visible) Load();
        }
    }
}
