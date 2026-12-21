using System;
using UnityEngine;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>
    /// PLAY A FRIEND: one phone makes a code, the other types it in. Shown over the Quick Match picker,
    /// in landscape.
    /// </summary>
    public sealed class FriendScreen
    {
        readonly RectTransform _root, _left, _right;
        readonly UIText _title, _sub, _code, _status, _hostNote;
        readonly Ui.UiButton _again, _region, _unblock;
        int _blocked;
        bool _random;
        int _rating;
        readonly UiTextField _field;
        readonly Ui.UiButton _host, _join;
        float _age;

        public FriendScreen(Ui ui, Action onHost, Action<string> onJoin, Action onBack, Action onSearch, Action onRegion, Action onUnblock)
        {
            _root = Ui.Panel("Friend match", ui.Root);
            Ui.Stretch(_root);
            UIImage shade = ui.Box("Dim", _root, Palette.WithAlpha(Palette.Shadow, 0.6f), rounded: false);
            Ui.Stretch(shade.rectTransform, -2000f);

            UIText title = _title = ui.Label("Title", _root, "PLAY A FRIEND", 90, Palette.Accent);
            Ui.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(1400f, 110f), new Vector2(0f, -40f), new Vector2(0.5f, 1f));
            UIText sub = _sub = ui.Label("Sub", _root, "Both phones online. One makes a code, the other types it in.", 36, Palette.TextDim);
            Ui.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(1500f, 56f), new Vector2(0f, -148f), new Vector2(0.5f, 1f));

            // ---- make a code
            UIImage left = ui.Box("Host", _root, Palette.Panel);
            Ui.Place(left.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(620f, 400f), new Vector2(-340f, -20f), new Vector2(0.5f, 0.5f));
            RectTransform l = _left = left.rectTransform;
            UIText lh = ui.Label("Head", l, "YOU HOST", 44, Palette.Text);
            Ui.Place(lh.rectTransform, new Vector2(0.5f, 1f), new Vector2(560f, 60f), new Vector2(0f, -24f), new Vector2(0.5f, 1f));
            _host = ui.Button("Make code", l, "MAKE A CODE", new Vector2(440f, 110f), Palette.Accent, onHost, 44);
            Ui.Place(_host.Rect, new Vector2(0.5f, 0.5f), new Vector2(440f, 110f), new Vector2(0f, -10f), new Vector2(0.5f, 0.5f));
            _code = ui.Label("Code", l, "", 96, Palette.Accent);
            Ui.Place(_code.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(560f, 120f), new Vector2(0f, -10f), new Vector2(0.5f, 0.5f));
            _hostNote = ui.Label("Note", l, "", 30, Palette.TextDim);
            Ui.Place(_hostNote.rectTransform, new Vector2(0.5f, 0f), new Vector2(580f, 50f), new Vector2(0f, 30f), new Vector2(0.5f, 0f));

            // ---- type a code
            UIImage right = ui.Box("Join", _root, Palette.Panel);
            Ui.Place(right.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(620f, 400f), new Vector2(340f, -20f), new Vector2(0.5f, 0.5f));
            RectTransform r = _right = right.rectTransform;
            UIText rh = ui.Label("Head", r, "YOU JOIN", 44, Palette.Text);
            Ui.Place(rh.rectTransform, new Vector2(0.5f, 1f), new Vector2(560f, 60f), new Vector2(0f, -24f), new Vector2(0.5f, 1f));
            _field = new UiTextField(ui, r, "Code field", new Vector2(440f, 100f), "Friend's code", 12, 48);
            Ui.Place(_field.Rect, new Vector2(0.5f, 0.5f), new Vector2(440f, 100f), new Vector2(0f, 30f), new Vector2(0.5f, 0.5f));
            _field.Committed = s => _field.Text = NetLinks.CleanCode(s);
            _join = ui.Button("Join", r, "JOIN", new Vector2(300f, 100f), Palette.Good, () =>
            {
                UiTextField.CommitFocused();
                onJoin(_field.Text);
            }, 44);
            Ui.Place(_join.Rect, new Vector2(0.5f, 0f), new Vector2(300f, 100f), new Vector2(0f, 40f), new Vector2(0.5f, 0f));

            _again = ui.Button("Search", _root, "SEARCH AGAIN", new Vector2(460f, 110f), Palette.Accent, onSearch, 44);
            Ui.Place(_again.Rect, new Vector2(0.5f, 0.5f), new Vector2(460f, 110f), new Vector2(0f, -20f), new Vector2(0.5f, 0.5f));
            _region = ui.Button("Region", _root, "REGION: AUTO", new Vector2(600f, 90f), Palette.PanelLight, onRegion, 32, Palette.Text);
            Ui.Place(_region.Rect, new Vector2(1f, 0f), new Vector2(600f, 90f), new Vector2(-40f, 40f), new Vector2(1f, 0f));
            _region.Label.resizeTextForBestFit = true;
            _region.Label.resizeTextMinSize = 18;
            _region.Label.resizeTextMaxSize = 32;
            _unblock = ui.Button("Unblock", _root, "UNBLOCK ALL", new Vector2(380f, 90f), Palette.PanelLight, onUnblock, 30, Palette.Text);
            Ui.Place(_unblock.Rect, new Vector2(0.5f, 0f), new Vector2(380f, 90f), new Vector2(0f, 40f), new Vector2(0.5f, 0f));
            _status = ui.Label("Status", _root, "", 36, Palette.Text);
            Ui.Place(_status.rectTransform, new Vector2(0.5f, 0f), new Vector2(1300f, 60f), new Vector2(0f, 160f), new Vector2(0.5f, 0f));
            Ui.UiButton back = ui.Button("Back", _root, "BACK", new Vector2(260f, 100f), Palette.PanelLight, () =>
            {
                UiTextField.CommitFocused();
                onBack();
            }, 42, Palette.Text);
            Ui.Place(back.Rect, new Vector2(0f, 0f), new Vector2(260f, 100f), new Vector2(40f, 36f), new Vector2(0f, 0f));

            Hide();
        }

        public bool Shown => _root.gameObject.activeSelf;

        /// <summary>random: PLAY ONLINE against a stranger. Otherwise PLAY A FRIEND with a code.</summary>
        public void Show(bool random = false, int rating = 0)
        {
            _rating = rating;
            _random = random;
            _title.text = random ? "PLAY ONLINE" : "PLAY A FRIEND";
            _sub.text = random ? "Your rating: " + rating + ".  You'll meet someone near your level." : "Both phones online. One makes a code, the other types it in.";
            _left.gameObject.SetActive(!random);
            _right.gameObject.SetActive(!random);
            _again.Rect.gameObject.SetActive(false);
            _field.Text = "";
            _root.gameObject.SetActive(true);
            _age = 0f;
        }

        public void Hide()
        {
            UiTextField.CommitFocused();
            _root.gameObject.SetActive(false);
        }

        /// <summary>Shows where the connection is. hosting says which side started it.</summary>
        public void Update(float udt, INetLink link, bool hosting, string extra = null)
        {
            if (!Shown) return;
            _age += udt;
            _field.Update(udt);
            LinkState s = link != null ? link.State : LinkState.Idle;
            bool codeReady = hosting && (s == LinkState.Waiting || s == LinkState.Connected) && !string.IsNullOrEmpty(link.Code);
            bool busy = s == LinkState.Working || s == LinkState.Waiting || s == LinkState.Connected;
            _again.Rect.gameObject.SetActive(_random && !busy);
            // While hosting a friend match the room is already open; a random search restarts in the new region.
            Ui.SetInteractable(_region, _random || !busy);
            _region.Label.text = "REGION: " + RegionLabel(link);
            _unblock.Rect.gameObject.SetActive(_random && _blocked > 0);
            _unblock.Label.text = "UNBLOCK ALL (" + _blocked + ")";
            _code.text = codeReady ? Spaced(link.Code) : "";
            _host.Rect.gameObject.SetActive(!codeReady);
            Ui.SetInteractable(_host, !busy);
            Ui.SetInteractable(_join, !busy);
            _hostNote.text = codeReady ? "Tell your friend this code" : "";

            string dots = new string('.', 1 + (int)(_age * 2f) % 3);
            string text;
            Color color = Palette.Text;
            if (!string.IsNullOrEmpty(extra))
            {
                text = extra;
                color = Palette.Bad;
            }
            else
            {
                switch (s)
                {
                    case LinkState.Working:
                        text = (_random ? "Looking for an opponent" + Range(link) : hosting ? "Making a code" : "Joining") + dots;
                        break;
                    case LinkState.Waiting:
                        text = (_random ? "Waiting for an opponent" + Range(link) : "Waiting for your friend") + dots;
                        break;
                    case LinkState.Connected:
                        text = (_random ? "Opponent found! Starting" : "Connected! Starting") + dots;
                        color = Palette.Good;
                        break;
                    case LinkState.Failed:
                        text = link.Error;
                        color = Palette.Bad;
                        break;
                    case LinkState.Closed:
                        text = _random ? "Your opponent left." : "Your friend hung up.";
                        color = Palette.Bad;
                        break;
                    default:
                        text = link != null && !link.Available ? "Online play is switched off in this build." : "";
                        break;
                }
            }
            _status.text = text;
            _status.color = color;
        }

        /// <summary>How many players are blocked, for the UNBLOCK ALL button.</summary>
        public void SetBlocked(int count) => _blocked = count;

        /// <summary>The ratings being searched, which widen the longer the search goes on.</summary>
        string Range(INetLink link)
        {
            int w = link.SearchWindow;
            string level = w == int.MaxValue ? " of any level" : " rated " + Mathf.Max(0, _rating - w) + " to " + (_rating + w);
            string region = link.SearchingRegion;
            return level + (region != null ? " in " + NameOf(link, region) : string.IsNullOrEmpty(link.ChosenRegion) && link.ClosestRegion != null ? " anywhere" : "");
        }

        /// <summary>What the REGION button says: the picked region, or AUTO with the closest once measured.</summary>
        static string RegionLabel(INetLink link)
        {
            if (link == null) return "AUTO";
            if (!string.IsNullOrEmpty(link.ChosenRegion)) return NameOf(link, link.ChosenRegion);
            return link.ClosestRegion != null ? "AUTO  (" + NameOf(link, link.ClosestRegion) + ")" : "AUTO  (closest)";
        }

        static string NameOf(INetLink link, string id)
        {
            foreach (RegionInfo r in link.RegionList)
                if (r.Id == id) return r.Name;
            return id;
        }

        static string Spaced(string code) => code.Length == 6 ? code.Substring(0, 3) + " " + code.Substring(3) : code;
    }
}
