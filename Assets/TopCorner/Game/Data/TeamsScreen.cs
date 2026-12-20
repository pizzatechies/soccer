using System;
using TopCorner.Core.Data;
using TopCorner.Core.Match;
using UnityEngine;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>
    /// TEAMS: load a team file from a web address or the clipboard, copy the teams out, and rename or
    /// recolour any club. Your changes stay on this device.
    /// </summary>
    public sealed class TeamsScreen
    {
        static readonly string[] Swatches =
        {
            "#E8483B", "#FF8A1F", "#FFD23F", "#9BE15D", "#2F8A3E", "#1FA6A0",
            "#7FD0FF", "#2F6BFF", "#1B1F3B", "#8C1C3A", "#B57BFF", "#FF6FA8",
            "#F4F6F0", "#8A8F98", "#20202A", "#C0602A",
        };

        sealed class ClubRow
        {
            public Ui.UiButton Button;
            public UIImage Chip;
            public UIText Code, Name, Edited;
        }

        readonly GameDirector _d;
        readonly TeamData _data;
        readonly RectTransform _root, _editor;
        readonly UiTextField _url, _name, _code;
        readonly UIText _status, _source, _editTitle;
        readonly ClubRow[] _rows = new ClubRow[16];
        readonly Ui.UiButton _download;
        readonly Ui.UiButton[] _shirtSwatch = new Ui.UiButton[Swatches.Length], _shortsSwatch = new Ui.UiButton[Swatches.Length];
        readonly UIImage _previewShirt, _previewTrim, _previewShorts;
        readonly UIText _previewCode;

        Club _editing;
        string _shirt, _shorts;
        bool _confirmReset;
        float _confirmLeft;

        public TeamsScreen(Ui ui, GameDirector d, TeamData data)
        {
            _d = d;
            _data = data;
            _root = Ui.Panel("Teams", ui.Root);
            Ui.Stretch(_root);
            UIImage shade = ui.Box("Dim", _root, Palette.WithAlpha(Palette.Shadow, 0.85f), rounded: false);
            Ui.Stretch(shade.rectTransform, -2000f);

            UIText title = ui.Label("Title", _root, "TEAMS", 84, Palette.Accent, TextAnchor.UpperLeft);
            Ui.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(600f, 100f), new Vector2(44f, -40f), new Vector2(0f, 1f));
            Ui.UiButton done = ui.Button("Done", _root, "DONE", new Vector2(240f, 100f), Palette.Accent, Done, 44);
            Ui.Place(done.Rect, new Vector2(1f, 1f), new Vector2(240f, 100f), new Vector2(-40f, -40f), new Vector2(1f, 1f));

            // ---- team file
            UIText fileHead = _fileHead = ui.Label("File head", _root, "TEAM FILE", 32, Palette.TextDim, TextAnchor.UpperLeft, shadow: false);
            Ui.Place(fileHead.rectTransform, new Vector2(0f, 1f), new Vector2(600f, 40f), new Vector2(44f, -170f), new Vector2(0f, 1f));
            _source = ui.Label("Source", _root, "", 30, Palette.TextDim, TextAnchor.UpperRight, shadow: false);
            Ui.Place(_source.rectTransform, new Vector2(1f, 1f), new Vector2(560f, 40f), new Vector2(-44f, -170f), new Vector2(1f, 1f));

            _url = new UiTextField(ui, _root, "Address", new Vector2(992f, 92f), "https://  web address of a team file", 512, 32, url: true);

            _download = ui.Button("Download", _root, "DOWNLOAD", new Vector2(320f, 96f), Palette.Good, () => _data.Download(_url.Text), 36);
            Ui.UiButton paste = _paste = ui.Button("Paste", _root, "PASTE FILE", new Vector2(320f, 96f), Palette.PanelLight, () => _data.Paste(), 34, Palette.Text);
            Ui.UiButton copy = _copy = ui.Button("Copy", _root, "COPY FILE", new Vector2(320f, 96f), Palette.PanelLight, () => _data.Copy(), 34, Palette.Text);

            _status = ui.Label("Status", _root, "", 30, Palette.Text, TextAnchor.UpperLeft, shadow: false);
            _status.horizontalOverflow = HorizontalWrapMode.Wrap;

            // ---- clubs, two columns of eight
            UIText clubsHead = _clubsHead = ui.Label("Clubs head", _root, "CLUBS  ·  tap one to rename or recolour it", 32, Palette.TextDim, TextAnchor.UpperLeft, shadow: false);
            for (int i = 0; i < 16; i++) _rows[i] = MakeRow(ui, i);

            Ui.UiButton resetAll = ui.Button("Reset all", _root, "RESET ALL", new Vector2(300f, 96f), Palette.PanelLight, ResetAll, 34, Palette.Text);
            Ui.Place(resetAll.Rect, new Vector2(0f, 0f), new Vector2(300f, 96f), new Vector2(44f, 44f), new Vector2(0f, 0f));
            _resetAll = resetAll;
            UIText note = _note = ui.Label("Note", _root, "Teams you change stay on this device.", 28, Palette.TextDim, TextAnchor.MiddleLeft, shadow: false);

            // ---- the club editor, over everything else
            _editor = Ui.Panel("Club editor", _root);
            Ui.Stretch(_editor);
            Ui.UiButton blocker = ui.Button("Blocker", _editor, "", new Vector2(10f, 10f), Palette.Clear, null);
            Ui.Stretch(blocker.Rect, -2000f);
            Ui.SetInteractable(blocker, false);
            blocker.Image.color = Palette.WithAlpha(Palette.Shadow, 0.7f);

            UIImage card = _card = ui.Box("Card", _editor, Palette.Hex("#141A38"));
            Ui.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(1000f, 1240f), Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform c = card.rectTransform;
            _editTitle = ui.Label("Title", c, "", 44, Palette.Accent, TextAnchor.UpperLeft);
            Ui.Place(_editTitle.rectTransform, new Vector2(0f, 1f), new Vector2(900f, 60f), new Vector2(40f, -30f), new Vector2(0f, 1f));

            // Preview: a shirt and shorts with the club's code.
            _previewShirt = ui.Box("Shirt", c, Color.white);
            Ui.Place(_previewShirt.rectTransform, new Vector2(1f, 1f), new Vector2(170f, 150f), new Vector2(-50f, -110f), new Vector2(1f, 1f));
            _previewTrim = ui.Box("Trim", _previewShirt.rectTransform, Color.white, rounded: false);
            Ui.Place(_previewTrim.rectTransform, new Vector2(0.5f, 1f), new Vector2(170f, 20f), new Vector2(0f, -16f), new Vector2(0.5f, 1f));
            _previewCode = ui.Label("Code", _previewShirt.rectTransform, "", 44, Color.white);
            Ui.Place(_previewCode.rectTransform, new Vector2(0.5f, 0.42f), new Vector2(170f, 60f), Vector2.zero, new Vector2(0.5f, 0.5f));
            _previewShorts = ui.Box("Shorts", c, Color.white);
            Ui.Place(_previewShorts.rectTransform, new Vector2(1f, 1f), new Vector2(150f, 70f), new Vector2(-60f, -270f), new Vector2(1f, 1f));

            Label(ui, c, "NAME", -110f);
            _name = new UiTextField(ui, c, "Name", new Vector2(680f, 92f), "Club name", TeamPacks.MaxNameLength, 38);
            Ui.Place(_name.Rect, new Vector2(0f, 1f), new Vector2(680f, 92f), new Vector2(40f, -150f), new Vector2(0f, 1f));
            Label(ui, c, "CODE  (2 to 4 letters)", -262f);
            _code = new UiTextField(ui, c, "Code", new Vector2(260f, 92f), "ABC", 4, 38);
            Ui.Place(_code.Rect, new Vector2(0f, 1f), new Vector2(260f, 92f), new Vector2(40f, -302f), new Vector2(0f, 1f));
            _code.Committed = t => DrawPreview();

            Label(ui, c, "SHIRT", -424f);
            for (int i = 0; i < Swatches.Length; i++) _shirtSwatch[i] = Swatch(ui, c, i, -464f, true);
            Label(ui, c, "SHORTS", -690f);
            for (int i = 0; i < Swatches.Length; i++) _shortsSwatch[i] = Swatch(ui, c, i, -730f, false);

            Ui.UiButton save = ui.Button("Save", c, "SAVE", new Vector2(300f, 110f), Palette.Accent, SaveClub, 44);
            Ui.Place(save.Rect, new Vector2(1f, 0f), new Vector2(300f, 110f), new Vector2(-40f, 40f), new Vector2(1f, 0f));
            Ui.UiButton cancel = ui.Button("Cancel", c, "CANCEL", new Vector2(260f, 110f), Palette.PanelLight, CloseEditor, 38, Palette.Text);
            Ui.Place(cancel.Rect, new Vector2(1f, 0f), new Vector2(260f, 110f), new Vector2(-360f, 40f), new Vector2(1f, 0f));
            Ui.UiButton reset = ui.Button("Reset club", c, "RESET", new Vector2(240f, 110f), Palette.PanelLight, ResetClub, 38, Palette.Text);
            Ui.Place(reset.Rect, new Vector2(0f, 0f), new Vector2(240f, 110f), new Vector2(40f, 40f), new Vector2(0f, 0f));

            _editor.gameObject.SetActive(false);
            _root.gameObject.SetActive(false);
            _data.Changed += Refresh;
            Layout(false);
        }

        readonly Ui.UiButton _resetAll, _paste, _copy;
        readonly UIText _fileHead, _clubsHead, _note;
        readonly UIImage _card;
        bool? _landscape;

        /// <summary>
        /// Portrait (phones): everything in one column, clubs in two columns of eight. Landscape (desktop,
        /// tablets on their side): the team file on the left, the clubs in two columns on the right.
        /// </summary>
        public void Layout(bool landscape)
        {
            if (_landscape == landscape) return;
            _landscape = landscape;
            Vector2 tl = new Vector2(0f, 1f), tr = new Vector2(1f, 1f);
            if (!landscape)
            {
                Ui.Place(_fileHead.rectTransform, tl, new Vector2(600f, 40f), new Vector2(44f, -170f), tl);
                Ui.Place(_source.rectTransform, tr, new Vector2(560f, 40f), new Vector2(-44f, -170f), tr);
                _source.alignment = TextAnchor.UpperRight;
                Ui.Place(_url.Rect, tl, new Vector2(992f, 92f), new Vector2(44f, -216f), tl);
                _url.Rect.anchorMax = tr;
                _url.Rect.offsetMax = new Vector2(-44f, _url.Rect.offsetMax.y);
                Ui.Place(_download.Rect, tl, new Vector2(320f, 96f), new Vector2(44f, -326f), tl);
                Ui.Place(_paste.Rect, new Vector2(0.5f, 1f), new Vector2(320f, 96f), new Vector2(0f, -326f), new Vector2(0.5f, 1f));
                Ui.Place(_copy.Rect, tr, new Vector2(320f, 96f), new Vector2(-44f, -326f), tr);
                Ui.Place(_status.rectTransform, tl, new Vector2(992f, 80f), new Vector2(44f, -436f), tl);
                Ui.Place(_clubsHead.rectTransform, tl, new Vector2(992f, 40f), new Vector2(44f, -530f), tl);
                Ui.Place(_note.rectTransform, Vector2.zero, new Vector2(640f, 96f), new Vector2(370f, 44f), Vector2.zero);
                for (int i = 0; i < _rows.Length; i++)
                {
                    int col = i / 8, row = i % 8;
                    Vector2 a = col == 0 ? tl : tr;
                    Ui.Place(_rows[i].Button.Rect, a, new Vector2(488f, 108f), new Vector2(col == 0 ? 44f : -44f, -582f - row * 122f), a);
                }
                _card.rectTransform.localScale = Vector3.one;
            }
            else
            {
                const float Left = 660f;
                Ui.Place(_fileHead.rectTransform, tl, new Vector2(Left, 40f), new Vector2(44f, -170f), tl);
                Ui.Place(_source.rectTransform, tl, new Vector2(Left, 40f), new Vector2(44f, -170f), tl);
                _source.alignment = TextAnchor.UpperRight;
                Ui.Place(_url.Rect, tl, new Vector2(Left, 92f), new Vector2(44f, -216f), tl);
                Ui.Place(_download.Rect, tl, new Vector2(210f, 96f), new Vector2(44f, -326f), tl);
                Ui.Place(_paste.Rect, tl, new Vector2(210f, 96f), new Vector2(269f, -326f), tl);
                Ui.Place(_copy.Rect, tl, new Vector2(210f, 96f), new Vector2(494f, -326f), tl);
                Ui.Place(_status.rectTransform, tl, new Vector2(Left, 200f), new Vector2(44f, -436f), tl);
                Ui.Place(_clubsHead.rectTransform, tl, new Vector2(1100f, 40f), new Vector2(Left + 84f, -170f), tl);
                Ui.Place(_note.rectTransform, Vector2.zero, new Vector2(Left, 60f), new Vector2(44f, 150f), Vector2.zero);
                for (int i = 0; i < _rows.Length; i++)
                {
                    int col = i / 8, row = i % 8;
                    Ui.Place(_rows[i].Button.Rect, tl, new Vector2(530f, 92f), new Vector2(Left + 84f + col * 544f, -216f - row * 102f), tl);
                }
                _card.rectTransform.localScale = Vector3.one * 0.8f;
            }
            foreach (Ui.UiButton b in new[] { _download, _paste, _copy }) b.Label.fontSize = landscape ? 30 : 34;
        }

        static void Label(Ui ui, RectTransform parent, string text, float y)
        {
            UIText t = ui.Label(text, parent, text, 30, Palette.TextDim, TextAnchor.UpperLeft, shadow: false);
            Ui.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(600f, 40f), new Vector2(42f, y), new Vector2(0f, 1f));
        }

        Ui.UiButton Swatch(Ui ui, RectTransform parent, int i, float top, bool shirt)
        {
            const int PerRow = 8;
            const float Size = 92f, Gap = 18f;
            int col = i % PerRow, row = i / PerRow;
            string hex = Swatches[i];
            Ui.UiButton b = ui.Button("Swatch " + hex, parent, "", new Vector2(Size, Size), Palette.Hex(hex), () =>
            {
                if (shirt) _shirt = hex;
                else _shorts = hex;
                DrawPreview();
            });
            Ui.Place(b.Rect, new Vector2(0f, 1f), new Vector2(Size, Size), new Vector2(40f + col * (Size + Gap), top - row * (Size + Gap)), new Vector2(0f, 1f));
            b.Label.fontSize = 56;
            return b;
        }

        ClubRow MakeRow(Ui ui, int i)
        {
            const float W = 488f, H = 108f;
            var r = new ClubRow();
            int index = i;
            r.Button = ui.Button("Club " + i, _root, "", new Vector2(W, H), Palette.Panel, () => OpenEditor(Clubs.League[index]));
            RectTransform rt = r.Button.Rect;
            r.Chip = ui.Box("Chip", rt, Color.white);
            Ui.Place(r.Chip.rectTransform, new Vector2(0f, 0.5f), new Vector2(84f, 70f), new Vector2(16f, 0f), new Vector2(0f, 0.5f));
            r.Code = ui.Label("Code", r.Chip.rectTransform, "", 28, Color.white, TextAnchor.MiddleCenter, shadow: false);
            Ui.Stretch(r.Code.rectTransform);
            r.Name = ui.Label("Name", rt, "", 32, Palette.Text, TextAnchor.MiddleLeft, shadow: false);
            Ui.Place(r.Name.rectTransform, new Vector2(0f, 0.5f), new Vector2(360f, H), new Vector2(116f, 0f), new Vector2(0f, 0.5f));
            r.Edited = ui.Label("Edited", rt, "", 24, Palette.Accent, TextAnchor.LowerRight, shadow: false);
            Ui.Place(r.Edited.rectTransform, new Vector2(1f, 0f), new Vector2(140f, 34f), new Vector2(-12f, 6f), new Vector2(1f, 0f));
            return r;
        }

        // ------------------------------------------------------------------ showing

        public bool Visible => _root.gameObject.activeSelf;

        public void SetVisible(bool on)
        {
            if (!on) UiTextField.CommitFocused();
            _root.gameObject.SetActive(on);
            if (!on) return;
            _editor.gameObject.SetActive(false);
            _editing = null;
            _url.Text = _d.Save.teamDataUrl;
            _confirmReset = false;
            Refresh();
        }

        void Refresh()
        {
            if (!Visible) return;
            for (int i = 0; i < 16 && i < Clubs.League.Length; i++)
            {
                Club club = Clubs.League[i];
                ClubRow r = _rows[i];
                r.Chip.color = Palette.Hex(club.Kit);
                r.Code.text = club.Short;
                r.Code.color = Palette.Hex(club.Trim);
                r.Name.text = club.Name + (club == Clubs.Home ? "  (you)" : "");
                r.Edited.text = TeamData.EditOf(club.Id) != null ? "EDITED" : "";
            }
            _status.text = _data.Status;
            _status.color = _data.StatusIsError ? Palette.Bad : Palette.Text;
            string title = TeamPacks.Title;
            _source.text = TeamData.HasDownload ? "File: " + (title ?? "loaded") : "Built-in teams";
            _download.Label.text = _data.Busy ? "..." : "DOWNLOAD";
            _resetAll.Label.text = _confirmReset ? "SURE?" : "RESET ALL";
        }

        public void Update(float udt)
        {
            if (!Visible) return;
            _url.Update(udt);
            _name.Update(udt);
            _code.Update(udt);
            if (_confirmReset)
            {
                _confirmLeft -= udt;
                if (_confirmLeft <= 0f)
                {
                    _confirmReset = false;
                    Refresh();
                }
            }
        }

        void Done()
        {
            UiTextField.CommitFocused();
            if (_editing != null)
            {
                CloseEditor();
                return;
            }
            _d.CloseTeams();
        }

        void ResetAll()
        {
            if (!_confirmReset)
            {
                _confirmReset = true;
                _confirmLeft = 3f;
                Refresh();
                return;
            }
            _confirmReset = false;
            _url.Text = "";
            _data.ResetAll();
        }

        // ------------------------------------------------------------------ editing one club

        void OpenEditor(Club club)
        {
            UiTextField.CommitFocused();
            _editing = club;
            _editTitle.text = "EDIT CLUB";
            _name.Text = club.Name;
            _code.Text = club.Short;
            _shirt = club.Kit;
            _shorts = club.Shorts;
            _editor.gameObject.SetActive(true);
            DrawPreview();
        }

        void CloseEditor()
        {
            _name.Cancel();
            _code.Cancel();
            _editing = null;
            _editor.gameObject.SetActive(false);
            Refresh();
        }

        void DrawPreview()
        {
            if (_editing == null) return;
            Color shirt = Palette.Hex(_shirt);
            Color trim = TrimFor(shirt);
            _previewShirt.color = shirt;
            _previewTrim.color = trim;
            _previewCode.text = TeamPacks.Code(_code.Text) ?? _editing.Short;
            _previewCode.color = trim;
            _previewShorts.color = Palette.Hex(_shorts);
            for (int i = 0; i < Swatches.Length; i++)
            {
                _shirtSwatch[i].Label.text = Swatches[i] == _shirt ? "•" : "";
                _shirtSwatch[i].Label.color = TrimFor(Palette.Hex(Swatches[i]));
                _shortsSwatch[i].Label.text = Swatches[i] == _shorts ? "•" : "";
                _shortsSwatch[i].Label.color = TrimFor(Palette.Hex(Swatches[i]));
            }
        }

        /// <summary>A trim colour that reads on the shirt: the club's own trim when it stands out, else white or near-black.</summary>
        Color TrimFor(Color shirt)
        {
            if (_editing != null)
            {
                Color own = Palette.Hex(_editing.Trim);
                if (!KitMaterials.Alike(own, shirt)) return own;
            }
            float lum = shirt.r * 0.3f + shirt.g * 0.59f + shirt.b * 0.11f;
            return lum > 0.6f ? Palette.Hex("#1B1F3B") : Palette.White;
        }

        void SaveClub()
        {
            if (_editing == null) return;
            UiTextField.CommitFocused();
            string code = TeamPacks.Code(_code.Text);
            if (TeamPacks.Name(_name.Text) == null || code == null)
            {
                _editTitle.text = code == null ? "THE CODE NEEDS 2 TO 4 LETTERS" : "THE CLUB NEEDS A NAME";
                return;
            }
            Color shirt = Palette.Hex(_shirt);
            var entry = TeamData.EditOf(_editing.Id) ?? new ClubEntry { id = _editing.Id };
            entry = new ClubEntry
            {
                id = _editing.Id,
                name = _name.Text,
                code = code,
                kit = _shirt,
                shorts = _shorts,
                trim = "#" + ColorUtility.ToHtmlStringRGB(TrimFor(shirt)),
                keeper = entry.keeper,
                rating = entry.rating,
            };
            _data.SetEdit(entry);
            _editing = null;
            _editor.gameObject.SetActive(false);
            Refresh();
        }

        void ResetClub()
        {
            if (_editing == null) return;
            _data.ResetClub(_editing.Id);
            _editing = null;
            _editor.gameObject.SetActive(false);
            Refresh();
        }
    }
}
